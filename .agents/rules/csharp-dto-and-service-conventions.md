---
description: Strict architectural guidelines for C# DTO naming, service method contracts, co-located FluentValidation, strict inline UI validation, and database schema migrations across Postviora.
globs: ["**/*.cs", "**/*.razor", "**/*.sql"]
---

# C# DTO, Service & Database Architecture Conventions

This rule is mandatory across all projects in the **Postviora** solution (`Postviora.Client` and `Postviora.Api`). All agents and developers must strictly adhere to these patterns.

---

## 1. DTO Naming & Suffix Conventions

1. **Request Contracts**:
   - Any data contract sent *into* an API endpoint, controller, or client service method MUST end with `Request`.
   - Examples: `LoginRequest`, `CreatePostRequest`, `UpdatePostRequest`, `ScanFolderRequest`, `PublishPostRequest`.
   - **Forbidden Suffixes**: `*Payload`, `*Input`, `*Parameters`, `*Dto` (for incoming data).

2. **Response Contracts**:
   - Any data contract returned *from* an API endpoint, controller, or client service method MUST end with `Response`.
   - Examples: `AuthResponse`, `PostResponse`, `MediaItemResponse`, `SocialAccountResponse`, `DashboardSummaryResponse`.
   - **Forbidden Suffixes**: `*Model` (in DTO namespaces), `*ViewModel` (in service layer), `*Dto`, `*Output`.

3. **Pure POCOs / Records**:
   - DTOs should prefer sealed records or clean classes with `init;` or `{ get; set; }`.
   - DTOs MUST NOT contain UI validation attributes (e.g. `[Required]`, `[EmailAddress]`, `[MinLength]`). Validation logic belongs exclusively in FluentValidation `AbstractValidator<T>` classes.

---

## 2. Service Boundary Contracts: Zero ValueTuples

1. **Prohibition of ValueTuples**:
   - Service interfaces and public methods MUST NOT return anonymous ValueTuples (e.g., `Task<(bool Success, string? Token, string? ErrorMessage)>` or `Task<(bool Success, string Message)>`).
   - Every service result must be encapsulated in a strongly typed `*Response` record (e.g. `AuthResponse`, `PublishResultResponse`, `OperationResponse`).
2. **Single Parameter Object Rule**:
   - Mutating operations (POST, PUT, PATCH) should encapsulate all payload arguments into a single `*Request` object (plus route identifier `Guid id` where appropriate).

---

## 3. FluentValidation: Co-Location in DTO Files

1. **Co-Location Pattern (No Separate Validators Folders)**:
   - Every `*Request` contract that requires validation must have its corresponding `AbstractValidator<TRequest>` placed **directly beneath the request class inside the same DTO file**.
   - Do NOT create separate `Validators/` subdirectories or standalone validator files.
   - Example:
     ```csharp
     public record CreatePostRequest(string Caption, List<Guid> MediaItemIds, List<Guid> TargetAccountIds);

     public class CreatePostRequestValidator : AbstractValidator<CreatePostRequest>
     {
         public CreatePostRequestValidator()
         {
             RuleFor(x => x.Caption).NotEmpty().WithMessage("Caption is required.");
             RuleFor(x => x.TargetAccountIds).NotEmpty().WithMessage("Select at least one social destination.");
         }
     }
     ```
2. **Dependency Injection**:
   - Register validators via assembly scanning: `builder.Services.AddValidatorsFromAssemblyContaining<LoginRequest>();`.
3. **Disambiguation of `Severity`**:
   - `Postviora.Client/GlobalUsings.cs` and `_Imports.razor` must include:
     ```csharp
     global using Severity = MudBlazor.Severity;
     ```
     This prevents ambiguous references between `MudBlazor.Severity` and `FluentValidation.Severity`.

---

## 4. Strict Inline UI Validation (No Summary Validation)

1. **Directly Below Controls**:
   - In UI forms and modals, validation errors must **ALWAYS display directly below the individual control** where the error occurred.
   - Use MudBlazor's native helper/error slot:
     - On forms: `<MudTextField @bind-Value="Model.Email" For="@(() => Model.Email)" />`
     - On modal inputs: `<MudTextField @bind-Value="name" ErrorText="@nameError" Error="@(!string.IsNullOrEmpty(nameError))" />`
     - On selects: `<MudSelect @bind-Value="target" ErrorText="@targetError" Error="@(!string.IsNullOrEmpty(targetError))" />`
2. **Strict Prohibition of Validation Summary Alerts**:
   - Do NOT display top-level `<MudAlert>` error summaries, banner boxes, or summary bullet lists at the top of forms or modals.
   - Each control is responsible for rendering its own error text underneath, highlighting its borders in red upon invalid submission.

---

## 5. Database Schema Migration & Script Policy

1. **MANDATORY USER CONFIRMATION BEFORE ANY DB / SCHEMA CHANGE**:
   - The agent MUST ALWAYS explicitly ask the user for permission and explain what will be altered BEFORE creating, modifying, or executing any database schema change, table alter script, migration, or modifying `schema.sql`.
   - Never modify database tables, columns, or alter scripts silently or proactively without explicit user consent.
2. **Zero Runtime DDL**:
   - Never execute runtime DDL / `ALTER TABLE` statements at application startup.
3. **Incremental Alter Scripts**:
   - Every database modification (after user approval) must be written as a versioned, sequential migration script under `Postviora.Api/Database/Alter/` (e.g. `001_initial_schema.sql`).
4. **Master `schema.sql`**:
   - The master file `Postviora.Api/Database/schema.sql` must always reflect the cumulative, up-to-date state of the entire database schema so any fresh environment can be spun up in a single execution.

---

## 6. Grid & Collection Query Naming Conventions (`GetAll*`)

1. **Grid & Multi-Record Queries**:
   - Any service interface, service implementation, or API controller method that queries or lists a collection of records (especially for paginated/filtered MudTable grids) MUST use the naming pattern:
     ```csharp
     Task<PagedResponse<TResponse>> GetAll<Entities>Async(Get<Entities>Request request, CancellationToken cancellationToken = default);
     // or for unpaged collections:
     Task<List<TResponse>> GetAll<Entities>Async(CancellationToken cancellationToken = default);
     ```
   - Examples: `GetAllPostsAsync`, `GetAllMediaAsync`, `GetAllAccountsAsync`, `GetAllLogsAsync`.
   - **Forbidden Names**: `GetPostsAsync`, `FetchMedia`, `ListAccounts`.
2. **Singular Record Lookups**:
   - Singular record lookups by primary key MUST be named `Get<Entity>ByIdAsync(Guid id, CancellationToken cancellationToken = default)`.
   - Examples: `GetPostByIdAsync`, `GetMediaByIdAsync`, `GetAccountByIdAsync`.
3. **Contextual Identity Lookups**:
   - Current session/identity lookups MUST be named `GetCurrent<Entity>Async` (e.g. `GetCurrentUserAsync`).
4. **No `#region` Directives in DTOs**:
   - DTO and request/response files must never contain `#region` or `#endregion` wrapping blocks.
