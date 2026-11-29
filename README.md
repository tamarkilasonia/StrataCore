<div align="center">

# StrataCore

**Enterprise document management with role-based approval workflows, built on ASP.NET Core.**

[![CI](https://github.com/tamarkilasonia/StrataCore/actions/workflows/stratacore.yml/badge.svg?branch=stratacore-development)](https://github.com/tamarkilasonia/StrataCore/actions/workflows/stratacore.yml)
![.NET](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-15-239120?logo=csharp&logoColor=white)
![Tests](https://img.shields.io/badge/tests-113%20passing-2ea44f)
[![License](https://img.shields.io/badge/license-BSD--3--Clause-blue)](LICENSE)

</div>

StrataCore manages the full lifecycle of a business document. A document is classified, versioned and shared,
reviewed through multi-stage approval workflows, and published. Analytics track the whole process. Everything is
available in a web workspace and through a REST API.

## Contents

- [Highlights](#highlights)
- [Architecture](#architecture)
- [Document lifecycle](#document-lifecycle)
- [Getting started](#getting-started)
- [REST API](#rest-api)
- [Security](#security)
- [Testing](#testing)
- [Tech stack](#tech-stack)
- [Acknowledgements and license](#acknowledgements-and-license)

## Highlights

| | |
|---|---|
| **Documents** | Classification (Public, Internal, Confidential, Restricted), departments, normalized tags, sharing, archiving, search with filters and paging, and an audit trail of every change. |
| **Access control** | A single policy decides who can see a document. It runs in C# and is translated to SQL, so search results never include a document the user can't open. |
| **Version control** | Immutable versions with SHA-256 hashes, expiring check-out locks, check-in, and non-destructive restore. Approval publishes the current file as the next major version. |
| **Approval workflows** | Multi-stage reviews by role, with required approval counts and due dates, segregation of duties, mandatory rejection reasons and an urgency-sorted reviewer inbox. |
| **Departments** | Teams with unique codes, members and a manager. Members can see their department's confidential documents. |
| **Dashboard** | Document statistics, daily activity, pending and overdue reviews, approval rate and average review time. |
| **REST API** | 36 endpoints with RFC 9457 problem details and stable error codes, authenticated by bearer token or by cookie with CSRF protection. |

## Architecture

StrataCore uses a layered, clean architecture. The business rules depend on no framework, and the framework is
reached only through small interfaces (ports).

```mermaid
flowchart TB
    subgraph Web["Web layer: Orchard Core modules"]
        UI["Workspace UI<br/>(MVC, Razor)"]
        API["REST API<br/>(minimal APIs)"]
    end
    subgraph App["Application layer"]
        UC["Use cases<br/>DocumentService · ApprovalService · DashboardService ..."]
        Ports["Ports<br/>IDocumentRepository · IUnitOfWork · IDocumentContentStore ..."]
    end
    subgraph Domain["Domain layer"]
        Agg["Aggregates and rules<br/>ManagedDocument · ApprovalRequest · Department"]
    end
    subgraph Infra["Infrastructure"]
        DB[("Database<br/>YesSql")]
        FS[("File storage")]
    end
    UI --> UC
    API --> UC
    UC --> Agg
    UC --> Ports
    Ports -.implemented by.-> DB
    Ports -.implemented by.-> FS
```

```
src/StrataCore/
├── StrataCore.Domain/            Aggregates, value objects and business rules (no dependencies)
├── StrataCore.Application/       Use cases, access policy and ports (no framework dependencies)
├── Modules/
│   ├── StrataCore.Workspace      Permissions, user context, API conventions, workspace shell
│   ├── StrataCore.Documents      Documents, versions, persistence and file storage
│   ├── StrataCore.Organization   Departments and memberships
│   ├── StrataCore.Approvals      Approval workflows and reviewer inbox
│   └── StrataCore.Analytics      Dashboard
├── Themes/StrataCore.Theme       Workspace layout and styles
└── StrataCore.Web/               ASP.NET Core host
test/StrataCore.Tests/            Unit and integration tests
```

**Design decisions**

- **Rich domain model.** Aggregates guard their own invariants: the lifecycle state machine, check-out
  locks and segregation of duties. Expected failures are returned as `Result` values with stable error codes,
  and exceptions are kept for actual faults.
- **Authorization as business logic.** The web layer turns claims and permissions into a `UserContext`, and the
  use cases decide from it, so every rule is unit tested without a web server.
- **Unit of work and optimistic concurrency.** Repositories only stage changes, and each use case commits once.
  Concurrent edits are returned as `409 Conflict` instead of silently overwriting each other.
- **Purpose-built storage.** Each aggregate type has its own document collection, with index tables and
  database indexes designed for its queries: visibility, tags, shares, and the inbox by role and due date.
- **Modular by design.** Every feature is a module that can be turned on or off, and modules extend each other
  through small interfaces such as `IDocumentPanelProvider` and `IUserContextEnricher`.

## Document lifecycle

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> InReview: submit (requires a file)
    InReview --> Approved: all stages approved, publishes N.0
    InReview --> Rejected: rejected with a reason
    InReview --> Draft: review cancelled
    Rejected --> InReview: resubmit
    Rejected --> Draft: new version uploaded
    Approved --> Draft: new version uploaded
    Approved --> InReview: resubmit
    Draft --> Archived
    Approved --> Archived
    Rejected --> Archived
    Archived --> Draft: restore
```

A workflow is an ordered list of stages, for example *Legal review (Legal role, 1 approval, 24 h)* followed by
*Board sign-off (Board role, 2 approvals, 48 h)*. Reviewers see the requests waiting for them in an inbox
sorted by due date. The submitter can never approve their own document.

## Getting started

**Prerequisites:** the .NET SDK version in [`global.json`](global.json).

```bash
# Build and test
dotnet build StrataCore.slnx
dotnet test --project test/StrataCore.Tests/StrataCore.Tests.csproj

# Run locally at http://localhost:5100
# (sets up a SQLite site on first run, with the admin account 'admin' / 'Password1!')
src/StrataCore/scripts/run-dev.sh
```

To set up the site manually instead, run `dotnet run --project src/StrataCore/StrataCore.Web` and choose the
**StrataCore** recipe. To start over, delete `src/StrataCore/StrataCore.Web/App_Data`. To use your own admin
password, set the `STRATA_ADMIN_PASSWORD` environment variable.

<details>
<summary><b>Configuration</b></summary>

Section `OrchardCore:StrataCore:Documents` in `appsettings.json`:

| Setting | Default | Description |
|---|---|---|
| `MaxFileSizeBytes` | `26214400` (25 MB) | Largest file accepted for a version |
| `CheckOutDuration` | `08:00:00` | How long a check-out lock lasts |

</details>

## REST API

All endpoints are under `/api/strata`. A browser client calls `GET /api/strata/session` to get its antiforgery
token. Bearer-token clients don't need one.

```bash
cd src/StrataCore/scripts
./login.sh admin 'Password1!' /tmp/jar
./api.sh /tmp/jar POST api/strata/documents '{"title":"Travel policy","confidentiality":"Internal","tags":["hr"]}'
./api.sh /tmp/jar GET  "api/strata/documents?q=travel&sort=Title"
```

<details>
<summary><b>Endpoint reference</b></summary>

| Resource | Endpoints |
|---|---|
| Session | `GET /session` |
| Documents | `GET` `POST /documents` · `GET` `PUT /documents/{id}` · `GET /documents/{id}/history` · `POST /documents/{id}/archive` · `POST /documents/{id}/unarchive` · `POST /documents/{id}/shares` · `DELETE /documents/{id}/shares/{userId}` |
| Versions | `GET` `POST /documents/{id}/versions` · `POST /documents/{id}/versions/{number}/restore` · `GET /documents/{id}/versions/{number}/content` · `GET /documents/{id}/content` · `POST` `DELETE /documents/{id}/checkout` |
| Approvals | `GET` `POST /workflows` · `PUT /workflows/{id}` · `POST /documents/{id}/submit` · `GET /documents/{id}/approvals` · `GET /approvals/inbox` · `GET /approvals/{id}` · `POST /approvals/{id}/decision` · `POST /approvals/{id}/cancel` |
| Departments | `GET` `POST /departments` · `GET /departments/mine` · `GET` `PUT` `DELETE /departments/{id}` · `POST /departments/{id}/members` · `DELETE /departments/{id}/members/{userId}` · `PUT /departments/{id}/manager` |
| Dashboard | `GET /dashboard?days=30` |

Errors follow RFC 9457 and include a stable `code`:

```json
{ "status": 409, "title": "The document is archived and read only.", "code": "Document.Archived" }
```

</details>

## Security

- **Least privilege:** six permissions, mapped by default to the Administrator, Editor, Author, Contributor and
  Authenticated roles.
- **No information leaks:** a document the user isn't allowed to see is reported as *not found*, never as *forbidden*.
- **Safe uploads:** an allowlist of formats, media types derived on the server, file signature (magic number)
  checks, sanitized file names, size limits enforced while streaming, and downloads sent with
  `X-Content-Type-Options: nosniff`.
- **CSRF protection:** API requests authenticated by cookie must send an antiforgery token. Unauthenticated API
  calls get `401` instead of a login redirect.
- **Tenant-scoped storage:** files are stored per tenant, under keys generated by the server, so path traversal
  is impossible.

## Testing

113 tests, run on every push by GitHub Actions:

| Level | Covers |
|---|---|
| **Domain** | Aggregates, the lifecycle state machine, validation rules and JSON serialization round trips |
| **Application** | Every use case, against in-memory repositories that serialize to JSON like the real database |
| **Integration** | Repositories on a real SQLite database created by the real migrations: the SQL access filter checked against the C# policy for every kind of user, optimistic concurrency, the inbox query, and multi-aggregate transactions |

## Tech stack

C# · ASP.NET Core (MVC, Razor, minimal APIs) · Orchard Core Framework · YesSql · SQLite (the databases
supported by Orchard Core, such as SQL Server and PostgreSQL, can be configured) · xUnit v3 · GitHub Actions · Bootstrap 5

## Acknowledgements and license

StrataCore is built on the [Orchard Core Framework](https://github.com/OrchardCMS/OrchardCore), which provides
modularity, multi-tenancy, identity and data access. The framework source is included in this repository
(© .NET Foundation and Orchard Core contributors). Its full history is in the
[original repository](https://github.com/OrchardCMS/OrchardCore), and its README is kept in
[README.OrchardCore.md](README.OrchardCore.md). The StrataCore code is in [`src/StrataCore`](src/StrataCore)
and [`test/StrataCore.Tests`](test/StrataCore.Tests).

Distributed under the [BSD-3-Clause license](LICENSE).
