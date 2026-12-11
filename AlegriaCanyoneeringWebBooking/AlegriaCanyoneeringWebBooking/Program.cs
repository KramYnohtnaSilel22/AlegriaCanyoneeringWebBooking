using AlegriaCanyoneeringWebBooking;
using AlegriaCanyoneeringWebBooking.Domain.Models;
using AlegriaCanyoneeringWebBooking.Middleware;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi.Models;
using System.IO.Compression;

var builder = WebApplication.CreateBuilder(args);

var candidateWebRoots = new[]
{
    Path.Combine(builder.Environment.ContentRootPath, "WebUI", "wwwroot"),
    Path.Combine(Directory.GetCurrentDirectory(), "WebUI", "wwwroot"),
    Path.Combine(builder.Environment.ContentRootPath, "wwwroot"),
    Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
};
var matchedWebRoot = candidateWebRoots.FirstOrDefault(Directory.Exists);
if (matchedWebRoot != null)
{
    builder.Environment.WebRootPath = matchedWebRoot;
    builder.Environment.WebRootFileProvider = new PhysicalFileProvider(matchedWebRoot);
}

// ✅ CRITICAL: Add User Secrets FIRST
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>();
}

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache(); // already there if you use sessions, but add it if not
// ✅ SWAGGER CONFIGURATION
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Guest API",
        Version = "v1",
        Description = "API for managing guest bookings"
    });

    options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Description = "API Key needed to access the endpoints. X-API-Key: YOUR_API_KEY",
        In = ParameterLocation.Header,
        Name = "X-API-Key",
        Type = SecuritySchemeType.ApiKey
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                },
                In = ParameterLocation.Header
            },
            new List<string>()
        }
    });
});

// MVC Services
builder.Services.AddControllersWithViews()
    .AddRazorOptions(options =>
    {
        options.ViewLocationFormats.Clear();
        options.ViewLocationFormats.Add("/WebUI/Views/{1}/{0}.cshtml");
        options.ViewLocationFormats.Add("/WebUI/Views/Shared/{0}.cshtml");
    });

// Session
builder.Services.AddSession();

// SignalR
builder.Services.AddSignalR();

// Database Connection
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(
        connectionString,
        new MySqlServerVersion(new Version(8, 0, 33)),
        mysqlOptions => mysqlOptions.EnableRetryOnFailure(5, TimeSpan.FromSeconds(30), null)
    ));

// Services
builder.Services.AddScoped<IGuestService, GuestService>();
builder.Services.AddSingleton<IAppCacheService, AppCacheService>();
builder.Services.AddResponseCaching();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

// Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Authentication/Login";
        options.LogoutPath = "/Authentication/Logout";
        options.AccessDeniedPath = "/Authentication/AccessDenied";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.None
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
    });

// Session
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".Alegria.Session";
    options.IdleTimeout = TimeSpan.FromMinutes(30); // session timeout
    options.Cookie.HttpOnly = true; // prevents JavaScript access
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.None
        : CookieSecurePolicy.Always; // secure in production
    options.Cookie.SameSite = SameSiteMode.Strict; // prevent CSRF
});

// Authorization
builder.Services.AddAuthorization();

// Fast Brotli + Gzip compression for JSON APIs and static assets
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "application/json",
        "application/javascript",
        "text/css",
        "image/svg+xml"
    });
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

var app = builder.Build();

// Compress responses before static files & API endpoints
app.UseResponseCompression();

#region Static Files (works locally + IIS)
var activeStaticRoot = builder.Environment.WebRootPath
    ?? candidateWebRoots.FirstOrDefault(Directory.Exists);

if (activeStaticRoot != null && Directory.Exists(activeStaticRoot))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(activeStaticRoot),
        RequestPath = "", // root
        OnPrepareResponse = ctx =>
        {
            // Cache static assets for 7 days (versioned with asp-append-version)
            ctx.Context.Response.Headers["Cache-Control"] = "public,max-age=604800";
        }
    });
}
else
{
    Console.WriteLine("[Warning] wwwroot folder not found in any candidate paths");
    app.UseStaticFiles();
}
#endregion

// Development Pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Guest API v1");
        options.RoutePrefix = "swagger";
    });
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseCors("AllowAll");
app.UseHttpsRedirection();

app.UseSession();

// ✅ API KEY MIDDLEWARE - Only for API routes
app.UseWhen(context => context.Request.Path.StartsWithSegments("/api"), appBuilder =>
{
    appBuilder.UseMiddleware<ApiKeyMiddleware>();
});

app.UseRouting();
app.UseResponseCaching();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=LandingPage}/{id?}");
app.MapHub<BatchCodeHub>("/batchCodeHub");

app.Run();