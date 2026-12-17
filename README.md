# Postviora — Automated Social Media & Meta Marketing Platform

Enterprise-grade social media auto-poster and marketing orchestration hub for **Postviora**, built with ASP.NET Core (.NET 10) and standalone Blazor WebAssembly (.NET 10) using 100% pure MudBlazor components and PostgreSQL.

---

## 🏛️ Architecture Overview

The solution follows the exact architectural standards and conventions established in `Argos-Crm`:

```text
Postviora/
├── Postviora.slnx                       # Modern .NET solution file
├── Postviora.slnLaunch                 # Multi-project launch profile (API + Client)
├── AGENTS.md                          # AI agent & developer guidelines
├── .agents/
│   └── rules/
│       └── csharp-dto-and-service-conventions.md  # Mandatory DTO & service rules
├── Postviora.Api/                       # ASP.NET Core (.NET 10) Feature-slice Web API
│   ├── Common/                        # ApiControllerBase, ApiResponse, Filters, Middleware
│   ├── Database/                      # schema.sql, seed.sql, Alter/ migrations
│   ├── Features/                      # Auth, MediaLibrary, Posts, SocialAccounts, etc.
│   ├── Infrastructure/                # PostvioraDbContext (EF Core PostgreSQL with snake_case)
│   └── Program.cs                     # JWT, CORS, OpenAPI, Swagger
├── Postviora.Client/                    # Blazor WebAssembly (.NET 10) with 100% pure MudBlazor
│   ├── Common/                        # CustomAuthenticationStateProvider, Theme, Handlers
│   ├── Layout/                        # MainLayout (224px sidebar), NavMenu, TopHeader
│   ├── Pages/                         # Login, Dashboard, MediaLibrary, Scheduler, etc.
│   ├── Services/                      # Typed HTTP client services returning ApiResponse<T>
│   └── wwwroot/css/app.css            # Zero-build vanilla CSS design system
└── Postviora.Client.Tests/              # xUnit unit test suite
```

---

## 🚀 Getting Started

### 1. Prerequisites
- **.NET 10 SDK** (v10.0.401+)
- **PostgreSQL 15+** (Local service on port 5432 or Cloud PostgreSQL/Neon)

### 2. Database Initialization
Execute the cumulative schema and seed scripts in PostgreSQL:
```bash
psql -h localhost -U postgres -d postvioradb -f Postviora.Api/Database/schema.sql
psql -h localhost -U postgres -d postvioradb -f Postviora.Api/Database/seed.sql
```

### 3. Running the Solution

#### Option A: Visual Studio / IDE Multi-Project Launch
Open `Postviora.slnx` and select **Start Both (API + Client)** from the launch profiles dropdown.

#### Option B: .NET CLI
Run the API and Blazor WASM client in two separate terminal windows:

**Terminal 1 (Backend API):**
```bash
dotnet run --project Postviora.Api
# API runs on: http://localhost:5094 (Swagger UI: http://localhost:5094/swagger)
```

**Terminal 2 (Blazor WebAssembly Frontend):**
```bash
dotnet run --project Postviora.Client
# Client runs on: http://localhost:5035
```

---

## Local configuration

Set API settings through environment variables or your local secret store. Do not add values to files committed to Git:

- ConnectionStrings__DbConnection: your PostgreSQL connection string.
- Jwt__Key: a randomly generated signing secret of at least 32 bytes.
- BootstrapAdmin__Email and BootstrapAdmin__Password: optional first-run admin setup. Use a unique password at least 12 characters long. Remove these variables once the account exists.

Apply the SQL schema to an isolated development database before starting. The scheduler is off by default on a fresh setup. No social credentials or personal media are bundled.
---

## 📋 Architectural Conventions

All contributions must strictly follow [.agents/rules/csharp-dto-and-service-conventions.md](.agents/rules/csharp-dto-and-service-conventions.md):
1. **Strict DTO Suffixes**: Every input is named `*Request`. Every output is named `*Response`.
2. **Zero ValueTuples**: Public service methods return typed `*Response` records, never anonymous tuples.
3. **Co-Located FluentValidation**: Place `AbstractValidator<T>` directly beneath its `*Request` inside the same DTO file.
4. **Strict Inline UI Validation**: Form validation errors display directly underneath individual controls (`For="@(() => Model.Property)"`). No top-level `<MudAlert>` banners.
5. **Mandatory User Approval for DB Changes**: Agent must explicitly ask user before creating or altering database tables.
6. **100% Pure MudBlazor**: Every UI element uses MudBlazor components (`<MudTable>`, `<MudButton>`, `<MudTextField>`, `<MudDialog>`).
