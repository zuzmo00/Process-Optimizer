# Database

## Provider and connection

The database is **SQLite**, accessed through `Microsoft.EntityFrameworkCore.Sqlite` 8.0.31. The connection string
`ConnectionStrings:DefaultConnection` in `appsettings.json` is `Data Source=projectoptimizer.db`.
`ServiceCollection.AddDatabase` reads it by name.

The path is relative to the process's working directory. With `dotnet run --project ProjectOptimizerAPI` the file
is created as `ProjectOptimizerAPI/projectoptimizer.db` (plus `-shm` / `-wal` files while the app runs). `*.db*`
files are git-ignored.

`ProjectOptimizerDbContext` exposes `Users`, `Projects` and `Diagrams`, and applies every
`IEntityTypeConfiguration<T>` from the assembly.

## Entity relationship diagram

```mermaid
erDiagram
    Users ||--o{ Projects : "owns (cascade delete)"
    Projects ||--|| Diagrams : "has exactly one (cascade delete)"

    Users {
        TEXT Id PK "Guid"
        TEXT DisplayName "max 100, trimmed"
        TEXT Email UK "max 254, trimmed + lower-case"
        TEXT PasswordHash "max 256, PBKDF2"
        TEXT CreatedAt "UTC"
    }
    Projects {
        TEXT Id PK "Guid"
        TEXT OwnerId FK "Guid, required"
        TEXT Name "max 100"
        TEXT NormalizedName "max 100, trimmed + upper-case, unique with OwnerId"
        TEXT Description "max 1000, nullable"
        TEXT TimeUnit "enum as string, max 30"
        TEXT Currency "max 3"
        TEXT CreatedAt "UTC"
        TEXT UpdatedAt "UTC, indexed"
    }
    Diagrams {
        TEXT ProjectId PK, FK "Guid"
        TEXT BpmnXml "verbatim XML"
        TEXT ContentSha256 "max 64, lower-case hex"
        INTEGER SizeBytes
        INTEGER FlowNodeCount
        INTEGER ErrorCount
        INTEGER WarningCount
        INTEGER IsOptimizable "bool"
        TEXT MaxCost "decimal, nullable"
        TEXT MaxDurationBound "decimal, nullable"
        TEXT UpdatedAt "UTC"
    }
```

## Tables

### Users (`UserConfiguration`)

| Column | CLR type | SQLite type | Null | Max length | Notes |
|---|---|---|---|---|---|
| `Id` | `Guid` | TEXT | no | – | Primary key `PK_Users`; the token's `sub` claim |
| `DisplayName` | `string` | TEXT | no | 100 | Trimmed |
| `Email` | `string` | TEXT | no | 254 | Stored normalised (`EmailNormalizer`: trimmed, lower-case invariant); unique index `IX_Users_Email` (BR-01) |
| `PasswordHash` | `string` | TEXT | no | 256 | `PasswordHasher<User>` output (PBKDF2-HMAC-SHA512, 210 000 iterations, Base64); never returned or logged |
| `CreatedAt` | `DateTime` | TEXT | no | – | UTC |

Navigation: `Projects` (`ICollection<Project>`).

### Projects (`ProjectConfiguration`)

| Column | CLR type | SQLite type | Null | Max length | Notes |
|---|---|---|---|---|---|
| `Id` | `Guid` | TEXT | no | – | Primary key `PK_Projects` |
| `OwnerId` | `Guid` | TEXT | no | – | FK `FK_Projects_Users_OwnerId` → `Users.Id`, **ON DELETE CASCADE**; set from the token on create, never from the request (BR-03) |
| `Name` | `string` | TEXT | no | 100 | Trimmed display name |
| `NormalizedName` | `string` | TEXT | no | 100 | `Name.Trim().ToUpperInvariant()`; unique together with `OwnerId` through `IX_Projects_OwnerId_NormalizedName` (BR-04, per owner) |
| `Description` | `string?` | TEXT | yes | 1000 | |
| `TimeUnit` | `ETimeUnit` | TEXT | no | 30 | `HasConversion<string>()` → `Minutes` / `Hours` / `Days` / `Weeks` |
| `Currency` | `string` | TEXT | no | 3 | ISO 4217 code |
| `CreatedAt` | `DateTime` | TEXT | no | – | UTC |
| `UpdatedAt` | `DateTime` | TEXT | no | – | UTC; index `IX_Projects_UpdatedAt` (default list order) |

Navigations: `Owner` (`User`, required) and `Diagram` (`Diagram`, exactly one).

### Diagrams (`DiagramConfiguration`)

One row per project. Saving a diagram updates this row in place; no history is kept.

| Column | CLR type | SQLite type | Null | Max length | Notes |
|---|---|---|---|---|---|
| `ProjectId` | `Guid` | TEXT | no | – | Primary key `PK_Diagrams` and FK `FK_Diagrams_Projects_ProjectId` (one-to-one with `Project.Diagram`), **ON DELETE CASCADE** |
| `BpmnXml` | `string` | TEXT | no | – | Stored verbatim |
| `ContentSha256` | `string` | TEXT | no | 64 | Cache key of the analysis |
| `SizeBytes` | `int` | INTEGER | no | – | UTF-8 byte count |
| `FlowNodeCount` | `int` | INTEGER | no | – | |
| `ErrorCount` | `int` | INTEGER | no | – | |
| `WarningCount` | `int` | INTEGER | no | – | |
| `IsOptimizable` | `bool` | INTEGER | no | – | No `Error` issue |
| `MaxCost` | `decimal?` | TEXT | yes | – | Planned basis; `null` when not optimizable (FR-72) |
| `MaxDurationBound` | `decimal?` | TEXT | yes | – | Planned basis; `null` when not optimizable (FR-72) |
| `UpdatedAt` | `DateTime` | TEXT | no | – | UTC; time of the last save |

### Delete behaviour

| Relationship | Behaviour | Rule |
|---|---|---|
| User → Projects | Cascade (database FK + EF configuration). No endpoint deletes a user yet; the cascade is tested by `DeletingTheOwner_CascadesToProjectsAndDiagrams` | BR-16 |
| Project → Diagram | Cascade (database FK + EF configuration) | BR-16 |

No entity uses soft delete.

### Storage notes

- **Decimals** are stored as TEXT by the SQLite provider. No decimal column is filtered or sorted in SQL.
- **`DateTime`** values are written as UTC and read back with `DateTimeKind.Unspecified`. Timestamps loaded from
  the database therefore serialise without the `Z` suffix (for example `"2026-10-10T19:14:26.6588775"`), while the
  envelope `date` has it.
- **Enums.** Only `Projects.TimeUnit` is an enum column, stored as a string.

## Migrations

| Migration | Content |
|---|---|
| `20261012193947_InitialCreate` | Creates `Projects` and `Diagrams`, the cascade foreign key `FK_Diagrams_Projects_ProjectId`, and the two indexes `IX_Projects_NormalizedName` (unique) and `IX_Projects_UpdatedAt` |
| `20261205213256_AddUsers` | 1. **Deletes every row of `Diagrams` and `Projects`** (`DELETE FROM "Diagrams"; DELETE FROM "Projects";`). 2. Drops `IX_Projects_NormalizedName`. 3. Adds the required column `Projects.OwnerId`. 4. Creates `Users` with the unique index `IX_Users_Email`. 5. Creates the unique index `IX_Projects_OwnerId_NormalizedName`. 6. Adds the cascade foreign key `FK_Projects_Users_OwnerId`. `Down` reverses the schema changes but cannot restore the deleted projects |

`ProjectOptimizerDbContextModelSnapshot.cs` is the current model snapshot. The application never calls
`EnsureCreated`. On startup, `DatabaseInitializer.InitializeDatabaseAsync()` runs `Database.MigrateAsync()`; it does
nothing else.

Commands, run from the repository root:

```bash
dotnet tool restore
dotnet ef migrations list --project ProjectOptimizerAPI
dotnet ef migrations add <MigrationName> --project ProjectOptimizerAPI --output-dir Migrations
dotnet ef database update --project ProjectOptimizerAPI
dotnet ef migrations remove --project ProjectOptimizerAPI
```

`InitialCreate` replaced the earlier migrations when the diagram model was simplified. A local
`projectoptimizer.db` created by an older build does not match it: delete the file (see below) before starting the
API.

`AddUsers` deletes the existing projects on purpose: phase-1 projects have no owner, and when the migration runs no
user exists who could own them, while `OwnerId` is required. Phase-1 databases were development or demo data only
(spec 09 §9.3 allows recreating them). Back up the database file first if its projects are still needed; a
development database can simply be deleted and recreated.

To reset the local database, stop the API, delete `ProjectOptimizerAPI/projectoptimizer.db` (and any `-shm` /
`-wal` files), then start the API again. The migration runs automatically and the database starts empty.

## Initial data

There is no seed data. A fresh database is empty until the first `POST /api/auth/register`. A project is created
by its owner's `POST /api/projects`, together with its diagram (the default diagram, a single start event, which
reports DV-03 and is not optimizable).

There are no seeded users or test accounts (spec 03 §3.4 describes two, but no seeder is built). Register accounts
through the API; [authentication.md](authentication.md) explains the flow.
