# GymAppManager

Offline-first desktop gym management system built with `.NET 8`, `WPF`, and `SQLite`.

## What is implemented

This repository now contains a full layered solution with:

- `GymAppManager.Desktop` (WPF + MVVM shell)
- `GymAppManager.Application` (contracts, DTOs, validators)
- `GymAppManager.Domain` (entities, enums, permissions)
- `GymAppManager.Infrastructure` (SQLite migrations/seeding, services, logging, backup/restore)
- `GymAppManager.Hardware.Abstractions` (RFID/turnstile interfaces + simulator/no-op implementations)
- Unit and integration tests

MVP flows implemented end-to-end:

- Authentication and sessions
- RBAC guard logic
- User management (create/update/password/status)
- Member management
- Subscription types + subscription sales with payment + cash journal transaction
- Products, stock-in, sales with stock decrement + payment + cash journal transaction
- Expense capture with cash journal output entry
- Dashboard KPI aggregation
- Backup/restore with schema compatibility check
- FR/AR localization service with runtime switching

## Tech stack

- `.NET 8` (main app/library projects)
- `WPF` + `CommunityToolkit.Mvvm`
- `SQLite` via `Microsoft.Data.Sqlite`
- `Dapper`
- `FluentValidation`
- `Serilog`

## Solution structure

```text
GymAppManager.sln
src/
  GymAppManager.Desktop/
  GymAppManager.Application/
  GymAppManager.Domain/
  GymAppManager.Infrastructure/
  GymAppManager.Hardware.Abstractions/
tests/
  GymAppManager.Tests.Unit/
  GymAppManager.Tests.Integration/
```

## Prerequisites

- .NET SDK 8+
- Windows 10/11 to run the WPF desktop app

Note: tests target `.NET 10` in this repo so they run in this environment, while production app targets `.NET 8`.

## Run the desktop app

From repository root:

```bash
dotnet restore
dotnet build GymAppManager.sln
dotnet run --project src/GymAppManager.Desktop/GymAppManager.Desktop.csproj
```

## Default credentials

Seeded on first launch:

- Username: `admin`
- Password: `admin12345`

## Database and logs

By default, runtime data is created under:

- `src/GymAppManager.Desktop/bin/<configuration>/net8.0-windows/data/`

Inside that folder:

- `gymappmanager.db`
- `gymappmanager-*.log`

Storage defaults are configurable through `src/GymAppManager.Desktop/appsettings.json`.

## Tests

```bash
dotnet test GymAppManager.sln
```

## Notes on RFID

RFID/turnstile hardware is intentionally deferred for MVP runtime integration.

- Abstractions exist: `IRfidReader`, `ITurnstileController`
- Simulator/no-op implementations are included
- Access control service is already in place and can be connected to real devices in a later phase
