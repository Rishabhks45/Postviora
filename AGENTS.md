# Postviora — Developer & AI Agent Guidelines

## Architecture Overview
- **Backend**: ASP.NET Core (.NET 10) Feature-slice Web API, EF Core PostgreSQL with snake_case conventions.
- **Frontend**: Blazor WebAssembly (.NET 10), 100% pure MudBlazor components, pixel-perfect Radix/Lovable design system tokens in `app.css` and `PostvioraTheme.cs`.
- **Validation**: FluentValidation with native MudBlazor delegate integration. Validators are co-located in DTO files directly beneath their corresponding requests (without `#region` blocks).
- **Styling**: Zero-build Vanilla CSS tokens. No Node.js, Tailwind CLI, or PostCSS tooling.

## Active Rules & Conventions
All code contributions and agent turns must follow the guidelines established in:
- [C# DTO, Service & Database Architecture Conventions](file:///.agents/rules/csharp-dto-and-service-conventions.md)

### Summary of Core Conventions:
1. **Strict DTO Suffixes**: Every service/API input MUST be named `*Request`. Every service/API output MUST be named `*Response`. Suffixes like `*Payload`, `*Model` (in DTOs), `*Dto`, or `*ViewModel` are strictly prohibited.
2. **Zero ValueTuples at Boundaries**: Public service methods must never return anonymous ValueTuples (e.g. `(bool, string)`). Always return a strongly typed `*Response` DTO.
3. **Co-Located FluentValidation in DTOs**: Place validators directly beneath their corresponding `*Request` within the same DTO file (do NOT wrap in `#region` directives). Never create separate `Validators/` subdirectories.
4. **Strict Inline UI Validation (No Summary Alerts)**: Form validation errors must ALWAYS display directly beneath the individual input control (`For="@(() => Model.Property)"` or `ErrorText="..."`). Top-level summary `<MudAlert>` banners are strictly prohibited.
5. **Mandatory User Approval for Database Changes**: Before modifying or creating ANY database table, column, migration script, or updating `schema.sql`, the agent MUST ALWAYS explicitly ask the user and obtain confirmation first. Never make database changes silently or proactively without user consent.
6. **Database Alter Scripts**: Once approved, place all delta migrations in `Postviora.Api/Database/Alter/<sequence>_<description>.sql`. Never run runtime `ALTER TABLE` in code. Keep `Postviora.Api/Database/schema.sql` updated with the cumulative schema.
7. **100% MudBlazor**: Every UI element must use MudBlazor controls (`<MudButton>`, `<MudTextField>`, `<MudTable>`, `<MudDialog>`, `<MudSelect>`, etc.) without custom Bootstrap wrappers.
8. **Grid & Collection Method Naming (`GetAll*`)**: Any service or controller method fetching records for a grid or collection must be named `GetAll<Entities>Async` (e.g. `GetAllPostsAsync`, `GetAllMediaAsync`, `GetAllAccountsAsync`). Singular lookups must be named `Get<Entity>ByIdAsync`.
