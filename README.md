# Alegria Canyoneering Web Booking

An ASP.NET Core MVC web booking and operations platform built for tourism operators, dispatchers, and administrators in **Alegria, Cebu**. It streamlines guest reservations, batch management, QR wristband printing and check-in, fair FIFO guide/driver dispatching, and tourism reporting.

---

## Key Features

- **Operations Dashboard & Analytics**
  - Real-time Philippine Time (PHT) metrics: guests today, monthly confirmed arrivals (with period-over-period deltas), reserved pipeline, year-to-date totals, and interactive Line/Bar YoY monthly trend charts.
  - Role-aware quick operations shortcuts and roster snapshot.
- **Guest & Batch Booking Workflow**
  - Create single or multi-guest batches with persistent nationality selection, queued batch preview modal, and support for appending guests to existing saved batches.
  - Manage **Saved Guests** (anticipated drafts), **Reserve Bookings** (pending confirmation with QR scanner support), and **Booked Guests** (confirmed arrivals).
- **QR Wristband Printing & Check-In**
  - Print-accurate `260mm × 40mm` guest wristband strips with Alegria branding, unique per-guest QR codes, arrival timestamp, wristband code, and batch numbering.
  - Dedicated **Guest Check-In** QR scanner view for on-site verification.
- **Fair FIFO Guide & Driver Dispatch**
  - Manage **Drivers**, **Guides**, and **Outside Guides** with drag-and-drop queue arrangement (`Arrange Drivers` / `Arrange Guides`), FIFO auto-selection, absent marking, and passenger-count editing.
- **Tourism & Attendance Reports**
  - Filterable, print-ready, and PDF/Excel-exportable reports for **Guest**, **Area**, **Nationality**, **Operator**, **Driver/Guide Attendance**, and **Driver/Guide/Outside Guide DTR**.
- **Performance & Caching**
  - Stampede-safe in-memory server caching (`AppCacheService`) with automatic invalidation on booking and reference data updates (`X-Cache: HIT/MISS` headers), Brotli/Gzip response compression, versioned static asset caching, and stale-while-revalidate dashboard snapshots.

---

## Tech Stack

- **Backend:** ASP.NET Core MVC (`.NET 8`), Entity Framework Core 8, Pomelo MySQL Provider, Dapper, SignalR, BCrypt, QRCoder, MailKit, Swashbuckle (Swagger)
- **Database:** MySQL / MariaDB (`alegriawebbooking`)
- **Frontend:** Razor Views, Bootstrap 5, Bootstrap Icons, Font Awesome, DataTables, Chart.js, SortableJS, jsPDF, ExcelJS / SheetJS

---

## User Roles

| Role | Access |
| :--- | :--- |
| **Super Admin** | Full system access: Dashboard, Bookings, Check-In, all Settings/Management CRUD, FIFO Arrangement, and all Reports |
| **Admin** | Dashboard, Save Guest, Reserve Bookings, Booked Guests, Check-In, User Management, and all Reports |
| **Operator** | Dashboard, New Booking, Save Guest, Reserve Bookings, Booked Guests, and Outside Guides (scoped to operator) |
| **Staff** | Dashboard and Booked Guests view |

---

## Project Structure

```text
AlegriaCanyoneeringWebBooking/
├── README.md
└── AlegriaCanyoneeringWebBooking/
    ├── AlegriaCanyoneeringWebBooking.sln
    └── AlegriaCanyoneeringWebBooking/
        ├── Program.cs
        ├── appsettings.Template.json
        ├── Domain/Models/              # Entity models
        ├── Infrastructure/
        │   ├── DbContext/              # ApplicationDbContext
        │   └── Service/                # GuestService, EmailService, AppCacheService
        ├── Properties/launchSettings.json
        └── WebUI/
            ├── Controllers/            # Authentication, Dashboard, Guest, Reserve, Reports, Management
            ├── ViewModel/              # View models
            ├── Views/                  # Razor views & shared layout shell
            └── wwwroot/                # CSS, JS, images, static assets
```

---

## Local Development Setup

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or newer SDK with `net8.0` target support)
- MySQL / MariaDB running locally on port `3306` (e.g., XAMPP or MySQL Server)

### 1. Configure Local Database Connection

Copy `appsettings.Template.json` to `appsettings.Development.json` inside `AlegriaCanyoneeringWebBooking/AlegriaCanyoneeringWebBooking/` and update the connection string if needed:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=alegriawebbooking;User=root;Pwd=;Port=3306;"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

### 2. Restore, Build & Run

```powershell
cd AlegriaCanyoneeringWebBooking\AlegriaCanyoneeringWebBooking
dotnet restore
dotnet build
dotnet run --launch-profile http
```

### 3. Open in Browser

- **Application:** `http://localhost:5045`
- **Login:** `http://localhost:5045/Authentication/Login`
- **Swagger UI (Development):** `http://localhost:5045/swagger`

---

## Mission & Vision

- **Mission:** Deliver a seamless, reliable booking and dispatch platform that empowers Alegria tourism operators and enhances every guest's canyoneering experience.
- **Vision:** Serve as the trusted digital backbone for eco-tourism operations in Alegria—connecting guests, operators, guides, and drivers with transparent workflows and accurate insights.

---

Published by **JustClick Integrated Solutions Inc.**
