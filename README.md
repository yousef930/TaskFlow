# TaskFlow — Full-Stack Project & Task Management Platform

TaskFlow is a production-grade, database-driven **ASP.NET Core MVC + Web API** project and task management platform built with **.NET 10**, **Entity Framework Core**, **ASP.NET Core Identity**, **Microsoft SQL Server**, **Bootstrap 5**, **SortableJS**, and **Chart.js**.

---

## Features

### Authentication & Authorization
- Secure user registration, sign-in, sign-out, lockout protection, and PBKDF2 password hashing via **ASP.NET Core Identity**.
- Cookie-based authentication with `HttpOnly`, `SameSite=Lax`, and proper `401`/`403` JSON responses on `/api/*` endpoints.
- **Server-side project role enforcement** (`Owner`, `Admin`, `Member`) across every MVC action and REST API endpoint:

| Capability | Owner | Admin | Member | Non-Member |
| --- | :---: | :---: | :---: | :---: |
| View project, tasks, Kanban board, activity | Yes | Yes | Yes | Denied |
| Edit project details & status | Yes | Yes | Denied | Denied |
| Delete project | Yes | Denied | Denied | Denied |
| Add / remove Members & change roles | Yes | Members only | Denied | Denied |
| Create tasks, comment, upload attachments | Yes | Yes | Yes | Denied |
| Edit / move any task on Kanban board | Yes | Yes | Own / assigned | Denied |
| Delete any task | Yes | Yes | Own created | Denied |

### Project & Team Management
- Full project CRUD with statuses (`Planning`, `Active`, `On Hold`, `Completed`), date range validation, progress percentage calculation, search, filtering, sorting, and pagination.
- Invite existing registered users by email, adjust roles (`Admin` / `Member`), and remove members (automatically unassigning their tasks in that project).
- Dedicated **Project Team** page and global **Team Members** directory.

### Task Management, Comments & Secure File Uploads
- Complete task CRUD with priorities (`Low`, `Medium`, `High`, `Urgent`), statuses (`To Do`, `In Progress`, `Review`, `Done`), start dates, deadlines, overdue indicators, and dynamic member assignment validated against project membership.
- Threaded task comments and activity logs.
- Secure file attachments stored outside `wwwroot` (`App_Data/uploads/attachments/`) with extension allowlists, 10 MB size cap, path-traversal protection, and membership-checked downloads.

### Interactive Kanban Board
- Four-column Kanban board (`To Do`, `In Progress`, `Review`, `Done`) powered by **SortableJS**.
- Drag-and-drop card moves persist status and ordering directly to the database via `POST /api/kanban/move` with CSRF protection, optimistic UI updates, live column counters, and automatic rollback on failure.

### Real-Time Dashboard & Analytics
- 100% database-calculated KPI cards: Total Projects, Active Projects, Completed Projects, Total Tasks, Completed Tasks, Pending Tasks, Overdue Tasks, and Tasks Assigned to Me.
- Interactive **Chart.js** visualizations (Task Status Doughnut + Priority Breakdown Bar Chart), project progress indicators, upcoming deadlines, recent projects, activity feed, and recent notifications.

### Notifications & Activity History
- Automatic notifications for: project membership invites, task assignments, task updates, approaching deadlines (user-configurable 1–168 hour reminder window + background service), task completion, and comments.
- Live topbar notification dropdown with unread badge counter, mark-as-read, mark-all-as-read, and paginated Notifications page.

### UI/UX & Settings
- Modern SaaS design system with full **Light & Dark theme** persistence (saved to user profile in the database and cookie).
- Responsive mobile drawer sidebar, Bootstrap 5.3 + Bootstrap Icons, reusable confirmation modal for destructive actions, toast notifications, loading states, empty states, and branded 403/404/500 error pages.
- Interactive **Swagger / OpenAPI** documentation available in Development at `/swagger`.

---

## Architecture Overview (N-Tier)

```text
TaskFlow/
├── TaskFlow.slnx
├── dotnet-tools.json                    # Local dotnet-ef 10.0.15 CLI tool
├── src/
│   ├── TaskFlow.Core/                   # Domain entities, enums, repository/UoW interfaces, common models
│   ├── TaskFlow.Data/                   # TaskFlowDbContext, Fluent API configs, Repositories, UnitOfWork, SQL Server Migrations, Seeder
│   ├── TaskFlow.Business/               # DTOs, Service interfaces, Business services, DomainValidator
│   └── TaskFlow.Web/                    # MVC Controllers, REST API Controllers, ViewModels, Razor Views, Middleware, Static Assets
└── tests/
    └── TaskFlow.Tests/                  # Unit, Validation, Repository, and WebApplicationFactory Integration tests
```

---

## Database Design & Relationships

Normalized relational schema managed via **Entity Framework Core Code-First**:

- **ApplicationUser** (extends `AspNetCore.Identity.IdentityUser`): `FullName`, `ProfileImage`, `JobTitle`, `Bio`, `PreferredTheme`, `EmailNotificationsEnabled`, `DeadlineReminderHours`, `CreatedAt`.
- **Projects**: `Id`, `Name`, `Description`, `StartDate`, `EndDate`, `Status`, `OwnerId` (FK -> `AspNetUsers`, `Restrict`), `CreatedAt`, `UpdatedAt`.
- **ProjectMembers** (join table): `Id`, `ProjectId` (FK -> `Projects`, `Cascade`), `UserId` (FK -> `AspNetUsers`, `Restrict`), `Role`, `JoinedAt`. Enforces **Unique Index** on `(ProjectId, UserId)`.
- **Tasks**: `Id`, `Title`, `Description`, `ProjectId` (FK -> `Projects`, `Cascade`), `AssignedToId` (nullable FK -> `AspNetUsers`, `Restrict`), `CreatedById` (FK -> `AspNetUsers`, `Restrict`), `Priority`, `Status`, `OrderIndex`, `StartDate`, `DueDate`, `CreatedAt`, `UpdatedAt`.
- **TaskComments**: `Id`, `TaskId` (FK -> `Tasks`, `Cascade`), `UserId` (FK -> `AspNetUsers`, `Restrict`), `Content`, `CreatedAt`.
- **TaskAttachments**: `Id`, `TaskId` (FK -> `Tasks`, `Cascade`), `FileName`, `FilePath`, `ContentType`, `FileSizeBytes`, `UploadedById` (FK -> `AspNetUsers`, `Restrict`), `UploadedAt`.
- **Notifications**: `Id`, `UserId` (FK -> `AspNetUsers`, `Cascade`), `Title`, `Message`, `Type`, `RelatedEntityId`, `ActionUrl`, `IsRead`, `CreatedAt`.
- **ActivityLogs**: `Id`, `ProjectId` (nullable FK -> `Projects`, `Cascade`), `TaskId` (nullable FK -> `Tasks`, `NoAction` to prevent SQL Server multiple cascade paths), `UserId` (FK -> `AspNetUsers`, `Restrict`), `ActionType`, `Description`, `CreatedAt`.

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (verified with `10.0.403`)
- **Microsoft SQL Server** (Express, Developer, Docker, or SQL Server LocalDB) for SQL Server mode

---

## Configuration & Database Setup

1. **Copy the example configuration** if deploying to a new environment:
   - See `src/TaskFlow.Web/appsettings.Example.json` (contains zero real secrets).
   - Never commit production credentials; use `dotnet user-secrets` or environment variables (`ConnectionStrings__DefaultConnection`).

2. **Microsoft SQL Server Setup (Production / Primary Target)**:
   - `src/TaskFlow.Web/appsettings.json` is pre-configured with `"Database": { "Provider": "SqlServer" }`.
   - Set your SQL Server connection string in `ConnectionStrings:DefaultConnection` (or via environment variable `ConnectionStrings__DefaultConnection`).
   - Restore the local EF Core CLI tool and apply the included Code-First migration:

   ```bash
   dotnet tool restore
   dotnet dotnet-ef database update --project src/TaskFlow.Data --startup-project src/TaskFlow.Data
   ```

   - To add a new migration after model changes:

   ```bash
   dotnet dotnet-ef migrations add <MigrationName> --project src/TaskFlow.Data --startup-project src/TaskFlow.Data --output-dir Migrations
   ```

3. **Local Development Fallback (When SQL Server Is Not Installed)**:
   - `src/TaskFlow.Web/appsettings.Development.json` defaults `"Database": { "Provider": "Sqlite" }` storing a persistent relational SQLite file at `src/TaskFlow.Web/App_Data/taskflow.db` so the application runs immediately even on machines without SQL Server installed.
   - To run Development against Microsoft SQL Server / LocalDB instead, simply change `"Provider": "SqlServer"` in `appsettings.Development.json` and update `DefaultConnection`.

---

## Running the Application

```bash
dotnet restore TaskFlow.slnx
dotnet run --project src/TaskFlow.Web
```

Then open:
- **Web App:** `http://localhost:5155` (or the URL printed in your terminal)
- **Swagger / OpenAPI UI (Development):** `http://localhost:5155/swagger`

---

## Running Automated Tests

```bash
dotnet test TaskFlow.slnx --verbosity normal
```

The test suite covers:
- Domain & date-range validation tests
- Business service tests (Project/Task CRUD, role authorization, non-member assignment prevention, Kanban moves, dashboard analytics calculations, approaching-deadline alert deduplication)
- Repository constraint, search, filter, and notification tests
- End-to-end HTTP integration tests via `WebApplicationFactory<Program>` (authentication redirects, API `401`/`403` enforcement, CSRF rejection without token, full create-project -> create-task -> Kanban-move -> dashboard-analytics workflow, and cross-user isolation)
