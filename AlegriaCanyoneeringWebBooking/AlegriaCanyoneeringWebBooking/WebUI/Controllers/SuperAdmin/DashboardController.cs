using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace AlegriaCanyoneeringWebBooking.Controllers
{
    [Route("Dashboard")]
    [Authorize(Roles = "Super Admin,Admin,Operator,Staff")]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IAppCacheService _appCache;

        // Philippine Time Zone keeps counts accurate regardless of server host TZ.
        private static readonly TimeZoneInfo PhilippineTime =
            TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows() ? "Singapore Standard Time" : "Asia/Manila");

        public DashboardController(ApplicationDbContext context, IAppCacheService appCache)
        {
            _context = context;
            _appCache = appCache;
        }

        [HttpGet]
        [Route("")]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        [Route("GetDashboardData")]
        [Authorize(Roles = "Super Admin,Admin,Operator,Staff")]
        public async Task<IActionResult> GetDashboardData([FromQuery] bool refresh = false)
        {
            try
            {
                var (payload, fromCache) = await _appCache.GetOrCreateAsync(
                    CacheKeys.DashboardData,
                    TimeSpan.FromSeconds(60),
                    BuildDashboardPayloadAsync,
                    bypassCache: refresh);

                Response.Headers["X-Cache"] = fromCache ? "HIT" : "MISS";
                Response.Headers["Cache-Control"] = refresh ? "no-cache" : "private, max-age=30";

                return Json(payload);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DashboardController.GetDashboardData] {ex.Message}\n{ex.StackTrace}");
                return StatusCode(500, new { error = "Unable to load dashboard data." });
            }
        }

        private async Task<object> BuildDashboardPayloadAsync()
        {
                var rawGuests = await _context.Guests
                    .AsNoTracking()
                    .Where(g => g.BookingStatus != 4) // exclude canceled
                    .Select(g => new
                    {
                        g.Batch,
                        g.ArrivalDate,
                        g.DateShort,
                        g.Date,
                        g.BookingStatus
                    })
                    .ToListAsync();

                var nowPh = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, PhilippineTime);
                var todayPh = DateOnly.FromDateTime(nowPh);
                var yesterdayPh = todayPh.AddDays(-1);
                var thisYearPh = todayPh.Year;
                var prevYearPh = thisYearPh - 1;
                var thisMonthPh = todayPh.Month;
                var prevMonthPh = todayPh.AddMonths(-1);

                var resolvedGuests = rawGuests.Select(g => new
                {
                    g.Batch,
                    g.BookingStatus,
                    ResolvedDate = ResolveArrivalDate(g.ArrivalDate, g.DateShort, g.Date)
                }).ToList();

                // Confirmed guests (BookingStatus == 1)
                var confirmedWithDates = resolvedGuests
                    .Where(g => g.BookingStatus == 1 && g.ResolvedDate.HasValue)
                    .ToList();

                var guestsTodayList = confirmedWithDates
                    .Where(g => g.ResolvedDate!.Value == todayPh)
                    .ToList();

                var guestsToday = guestsTodayList.Count;
                var todayBatches = guestsTodayList
                    .Where(g => !string.IsNullOrWhiteSpace(g.Batch))
                    .Select(g => g.Batch!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count();

                var guestsYesterday = confirmedWithDates
                    .Count(g => g.ResolvedDate!.Value == yesterdayPh);

                var guestsThisMonth = confirmedWithDates
                    .Count(g => g.ResolvedDate!.Value.Year == thisYearPh && g.ResolvedDate!.Value.Month == thisMonthPh);

                var guestsPrevMonth = confirmedWithDates
                    .Count(g => g.ResolvedDate!.Value.Year == prevMonthPh.Year && g.ResolvedDate!.Value.Month == prevMonthPh.Month);

                var guestsThisYear = confirmedWithDates
                    .Count(g => g.ResolvedDate!.Value.Year == thisYearPh);

                var guestsPrevYear = confirmedWithDates
                    .Count(g => g.ResolvedDate!.Value.Year == prevYearPh);

                // Pipeline counts: Reserved (2) and Saved / Anticipated (0)
                var reservedList = resolvedGuests.Where(g => g.BookingStatus == 2).ToList();
                var reservedGuests = reservedList.Count;
                var reservedBatches = reservedList
                    .Where(g => !string.IsNullOrWhiteSpace(g.Batch))
                    .Select(g => g.Batch!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count();

                var savedGuests = resolvedGuests.Count(g => g.BookingStatus == 0);

                // Monthly breakdown: current year & previous year (Jan - Dec)
                var monthLabels = new List<string>(12);
                var monthlyGuestCounts = new List<int>(12);
                var prevYearMonthlyGuestCounts = new List<int>(12);

                for (int m = 1; m <= 12; m++)
                {
                    monthLabels.Add(DateTimeFormatInfo.InvariantInfo.GetAbbreviatedMonthName(m));
                    monthlyGuestCounts.Add(confirmedWithDates.Count(g =>
                        g.ResolvedDate!.Value.Year == thisYearPh && g.ResolvedDate!.Value.Month == m));
                    prevYearMonthlyGuestCounts.Add(confirmedWithDates.Count(g =>
                        g.ResolvedDate!.Value.Year == prevYearPh && g.ResolvedDate!.Value.Month == m));
                }

                // Peak month & elapsed-month average for current year
                int peakMonthIndex = 0;
                int peakMonthCount = 0;
                for (int i = 0; i < monthlyGuestCounts.Count; i++)
                {
                    if (monthlyGuestCounts[i] > peakMonthCount)
                    {
                        peakMonthCount = monthlyGuestCounts[i];
                        peakMonthIndex = i;
                    }
                }
                string peakMonthLabel = peakMonthCount > 0 ? monthLabels[peakMonthIndex] : "—";
                int avgMonthlyGuests = thisMonthPh > 0
                    ? (int)Math.Round((double)guestsThisYear / thisMonthPh)
                    : 0;

                // Operational roster counts
                int driversCount = 0;
                int guidesCount = 0;
                try
                {
                    driversCount = await _context.Drivers.AsNoTracking().CountAsync();
                    guidesCount = await _context.Guides.AsNoTracking().CountAsync();
                }
                catch
                {
                    // Non-fatal if roster tables are empty/unavailable
                }

                return new
                {
                    guestsToday,
                    guestsYesterday,
                    todayBatches,
                    guestsThisMonth,
                    guestsPrevMonth,
                    guestsThisYear,
                    guestsPrevYear,
                    reservedGuests,
                    reservedBatches,
                    savedGuests,
                    currentYear = thisYearPh,
                    prevYear = prevYearPh,
                    peakMonthLabel,
                    peakMonthCount,
                    avgMonthlyGuests,
                    driversCount,
                    guidesCount,
                    monthLabels,
                    monthlyGuestCounts,
                    prevYearMonthlyGuestCounts,
                    updatedAt = nowPh.ToString("MMM dd, yyyy · h:mm tt", CultureInfo.InvariantCulture) + " PHT"
                };
        }

        /// <summary>
        /// Resolves a guest's arrival date to a PH-local DateOnly.
        /// Priority: Unix ArrivalDate -> DateShort -> Date -> null
        /// </summary>
        private static DateOnly? ResolveArrivalDate(string? arrivalDate, string? dateShort, string? date)
        {
            if (!string.IsNullOrWhiteSpace(arrivalDate) &&
                long.TryParse(arrivalDate.Trim(), out long unix))
            {
                try
                {
                    var utcDt = DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime;
                    var localDt = TimeZoneInfo.ConvertTimeFromUtc(utcDt, PhilippineTime);
                    return DateOnly.FromDateTime(localDt);
                }
                catch { /* fall through */ }
            }

            if (!string.IsNullOrWhiteSpace(dateShort) &&
                DateTime.TryParse(dateShort.Trim(), CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime ds))
            {
                return DateOnly.FromDateTime(ds);
            }

            if (!string.IsNullOrWhiteSpace(date) &&
                DateTime.TryParse(date.Trim(), CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime d))
            {
                return DateOnly.FromDateTime(d);
            }

            return null;
        }
    }
}
