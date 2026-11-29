# StrataCore

**StrataCore** is an enterprise document management application built in C# on ASP.NET Core and the
[Orchard Core Framework](https://github.com/OrchardCMS/OrchardCore). It manages the whole life of a
document: classification and access control, file versions, multi-stage approval workflows, departments
and analytics. Everything is available both in a web workspace and through a REST API.

> **Attribution.** This repository is a fork of [Orchard Core](https://github.com/OrchardCMS/OrchardCore)
> (BSD-3-Clause, © .NET Foundation and Orchard Core contributors). Its history and authorship are preserved,
> and its original README is in [README.OrchardCore.md](README.OrchardCore.md). StrataCore is the code under
> [`src/StrataCore`](src/StrataCore) and [`test/StrataCore.Tests`](test/StrataCore.Tests). It uses Orchard Core
> as its framework for modularity, multi-tenancy, identity, roles and data access.

## Features

| Area | What it does |
|---|---|
| **Document management** | Documents with a title, description, category, normalized tags, department and confidentiality level (Public, Internal, Confidential, Restricted). Sharing with users, archiving, full-text title search, filters, sorting and paging, and an audit history of every change. |
| **Access control** | One policy decides who sees a document: its owner, the users it is shared with, the members of its department for confidential documents, and holders of the classified-access permission. The same rule runs in SQL, so a search never returns a document the user can't see. Documents a user can't see are reported as *not found*, so their existence doesn't leak. |
| **Version control** | Immutable file versions (0.1, 0.2, …) with a SHA-256 hash each. Expiring check-out locks, check-in, and restoring an old version as a new one. Approval publishes the current file as the next major version (1.0, 2.0, …). |
| **Upload security** | An allowlist of office, PDF, image and text formats. The media type comes from the extension, never from the client. Magic-number checks reject, for example, an executable renamed to `.pdf`. File names are sanitized, and the size limit is enforced while streaming. Downloads are sent with `nosniff` and an ETag. |
| **Approval workflows** | Ordered stages, each reviewed by a role, with a number of required approvals and a due time. Built-in rules: the submitter can't approve their own document, each reviewer decides once per stage, and a rejection needs a reason. Overdue reviews are detected, and reviewers get an inbox sorted by urgency. |
| **Users and departments** | Departments with unique codes, members and a manager. Membership grants access to the department's confidential documents. Users, roles and sign-in come from Orchard Core identity. StrataCore adds its own permissions and maps them to the default roles. |
| **Dashboard** | Documents by status, confidentiality and department, documents created per day, pending and overdue reviews, approval rate and average review time. The figures are computed from index tables only. |
| **REST API** | 36 endpoints under `/api/strata`. Errors are RFC 9457 problem details with stable error codes. Clients authenticate with a bearer token or the site cookie, and cookie requests are protected against CSRF. |

## Architecture

StrataCore follows a layered (clean) architecture. The business rules don't depend on any framework:

```
src/StrataCore/
├── StrataCore.Domain/         Aggregates and business rules, with no dependencies
│                              ManagedDocument, ApprovalWorkflow, ApprovalRequest, Department, Result/Error
├── StrataCore.Application/    Use cases and ports (interfaces), with no framework dependencies
│                              DocumentService, DocumentVersioningService, ApprovalService,
│                              DepartmentService, DashboardService, DocumentAccessPolicy, IUnitOfWork
├── Modules/                   Orchard Core modules: infrastructure, REST API and screens
│   ├── StrataCore.Workspace     Permissions, user context, API conventions, workspace shell
│   ├── StrataCore.Documents     YesSql persistence, file storage, document and version API/UI
│   ├── StrataCore.Organization  Departments
│   ├── StrataCore.Approvals     Approval workflows
│   └── StrataCore.Analytics     Dashboard
├── Themes/StrataCore.Theme    Workspace layout and styles
└── StrataCore.Web/            The ASP.NET Core host
```

Key design decisions:

- **Rich domain model.** Aggregates protect their invariants, such as the lifecycle state machine,
  segregation of duties and check-out rules. Business failures are returned as `Result` values with
  stable error codes instead of exceptions, and the API maps them to HTTP status codes.
- **Ports and adapters.** The application layer defines `IDocumentRepository`, `IDocumentContentStore`,
  `IUnitOfWork` and the other ports. The modules implement them with YesSql and the file system.
- **Unit of work and optimistic concurrency.** Repositories only stage changes, and each use case commits
  once. Concurrent edits of the same aggregate are reported as `409 Conflict`.
- **Database design.** Each aggregate type has its own YesSql collection (document tables) with map index
  tables. The database indexes match the queries: inbox by role and due date, visibility by owner,
  confidentiality and department, tags and shares.
- **Authorization in the application layer.** The web layer turns claims and permissions into a
  `UserContext`, and the use cases authorize against it, so the rules are unit tested without a web host.
- **Extensibility.** Modules extend each other through small interfaces. For example, Approvals adds a
  panel to the document page with `IDocumentPanelProvider`, and Organization adds department memberships
  to the user context with `IUserContextEnricher`.

## Getting started

Prerequisites: the .NET SDK listed in [global.json](global.json).

```bash
# Build StrataCore and the parts of Orchard Core it uses
dotnet build StrataCore.slnx

# Run the tests
dotnet test --project test/StrataCore.Tests/StrataCore.Tests.csproj

# Run the site at http://localhost:5100.
# The first run sets up a local SQLite site with the StrataCore recipe.
# The development admin is 'admin', with the password in STRATA_ADMIN_PASSWORD (default 'Password1!').
src/StrataCore/scripts/run-dev.sh
```

To set the site up by hand instead, run `dotnet run --project src/StrataCore/StrataCore.Web` and choose
the **StrataCore** recipe in the setup screen. Reset the local site with `rm -rf src/StrataCore/StrataCore.Web/App_Data`.

Configuration (`appsettings.json`, section `OrchardCore:StrataCore:Documents`):

| Setting | Default | Description |
|---|---|---|
| `MaxFileSizeBytes` | `26214400` (25 MB) | The largest file accepted for a version. |
| `CheckOutDuration` | `08:00:00` | How long a check-out lock lasts. |

## Using the REST API

Sign in, then call the API with the cookie and the antiforgery token returned by `GET /api/strata/session`.
Bearer tokens from the Orchard Core OpenID feature also work, and don't need the antiforgery header.
[`src/StrataCore/scripts`](src/StrataCore/scripts) contains `login.sh` and `api.sh` helpers:

```bash
cd src/StrataCore/scripts
./login.sh admin 'Password1!' /tmp/jar
./api.sh /tmp/jar POST api/strata/documents '{"title":"Travel policy","confidentiality":"Internal","tags":["hr"]}'
./api.sh /tmp/jar GET "api/strata/documents?q=travel&sort=Title"
```

| Resource | Endpoints |
|---|---|
| Session | `GET /api/strata/session` |
| Documents | `GET, POST /documents` · `GET, PUT /documents/{id}` · `GET /documents/{id}/history` · `POST /documents/{id}/archive`, `/unarchive` · `POST /documents/{id}/shares` · `DELETE /documents/{id}/shares/{userId}` |
| Versions | `GET, POST /documents/{id}/versions` (multipart) · `POST /documents/{id}/versions/{number}/restore` · `GET /documents/{id}/versions/{number}/content` · `GET /documents/{id}/content` · `POST, DELETE /documents/{id}/checkout` |
| Approvals | `GET, POST /workflows` · `PUT /workflows/{id}` · `POST /documents/{id}/submit` · `GET /documents/{id}/approvals` · `GET /approvals/inbox` · `GET /approvals/{id}` · `POST /approvals/{id}/decision` · `POST /approvals/{id}/cancel` |
| Departments | `GET, POST /departments` · `GET /departments/mine` · `GET, PUT, DELETE /departments/{id}` · `POST /departments/{id}/members` · `DELETE /departments/{id}/members/{userId}` · `PUT /departments/{id}/manager` |
| Dashboard | `GET /dashboard?days=30` |

All paths are relative to `/api/strata`. Example error:

```json
{ "status": 409, "title": "The document is archived and read only.", "code": "Document.Archived" }
```

## Permissions

| Permission | Granted by default to | Allows |
|---|---|---|
| Access the StrataCore workspace | Authenticated | Seeing the workspace and the public and internal documents |
| Create documents and manage own documents | Author, Contributor | Creating documents and editing one's own |
| Manage all documents | Editor, Administrator | Editing, archiving and unlocking any document |
| View confidential and restricted documents | Editor, Administrator | Seeing every document |
| Manage departments | Administrator | Creating departments and managing their members |
| Manage approval workflows | Administrator | Defining workflows |

Reviewers are chosen by role: a stage reviewed by `Editor` appears in the inbox of every user with the
Editor role, except the submitter.

## Testing

`test/StrataCore.Tests` holds over 110 tests:

- **Domain:** aggregates, the lifecycle state machine, tag and text validation, and serialization round trips.
- **Application:** every use case, with in-memory repositories that store JSON, so state never leaks
  between calls through object references.
- **Integration:** the YesSql repositories on a real SQLite database created by the real migrations. These
  tests include a matrix showing that the SQL visibility filter returns exactly what the access policy
  allows for every kind of user, optimistic concurrency conflicts, the approval inbox query, and a
  regression test for multi-aggregate commits.

## License

StrataCore is distributed under the [BSD-3-Clause license](LICENSE) of the Orchard Core project it builds upon.
