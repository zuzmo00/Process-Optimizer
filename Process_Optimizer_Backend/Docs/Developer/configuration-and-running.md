# Configuration and running

## Prerequisites

- .NET SDK 8.0 (the build used SDK 8.0.425; all projects target `net8.0`).
- No database server. SQLite runs in-process.
- No solver installation. SCIP ships as native binaries inside the `Google.OrTools` NuGet package
  (`Google.OrTools.runtime.*` for win-x64, linux-x64/arm64, osx-x64/arm64) and is copied next to the build output.
- No global tools. `dotnet-ef` 8.0.31 is a local tool restored from `.config/dotnet-tools.json`.

## appsettings keys

| Key | `appsettings.json` | `appsettings.Development.json` | Used by |
|---|---|---|---|
| `ConnectionStrings:DefaultConnection` | `Data Source=projectoptimizer.db` | – | `AddDatabase` |
| `Cors:AllowedOrigins` | `[]` | `["http://localhost:5173", "http://localhost:3000"]` | `AddCorsPolicy` (policy `Frontend`) |
| `Jwt:Issuer` | `ProjectOptimizerAPI` | – | `AddJwtAuthentication`, `JwtTokenService` |
| `Jwt:Audience` | `ProjectOptimizerClients` | – | `AddJwtAuthentication`, `JwtTokenService` |
| `Jwt:SigningKey` | `""` | `development-only-signing-key-do-not-use-in-production` | `AddJwtAuthentication`, `JwtTokenService` |
| `Jwt:ExpirationMinutes` | `60` | – | `JwtTokenService` |
| `Logging:LogLevel:Default` | `Information` | `Information` | logging |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` | `Warning` | logging |
| `AllowedHosts` | `*` | – | host filtering |

Any key can be overridden with environment variables, for example
`ConnectionStrings__DefaultConnection="Data Source=/tmp/other.db"` or `Cors__AllowedOrigins__0=http://localhost:4200`.

### Jwt settings

`JwtOptions` (`Lib/Helper/JwtOptions.cs`) binds the `Jwt` section. [authentication.md](authentication.md) describes
how the values are used.

| Key | Meaning |
|---|---|
| `Jwt:Issuer` | Written to the `iss` claim and required on validation |
| `Jwt:Audience` | Written to the `aud` claim and required on validation |
| `Jwt:SigningKey` | HMAC-SHA256 key (UTF-8 bytes). It must be **at least 32 bytes** (`JwtOptions.MinimumSigningKeyBytes`); otherwise startup throws `InvalidOperationException("Jwt:SigningKey must be at least 32 bytes long.")` |
| `Jwt:ExpirationMinutes` | Token lifetime; default 60 |

The base `appsettings.json` has an empty signing key on purpose, so the API only starts in `Development` (which uses
the labelled development key) or when a key is supplied. In production set it from an environment variable or a
secret store, never in a committed file:

```bash
Jwt__SigningKey="<at least 32 random bytes, for example the output of: openssl rand -base64 48>"
```

Changing the key invalidates every token issued with the old one; users simply log in again.

Constants that are code, not configuration:

- `ServiceCollection.ApiTitle = "Project Optimizer API"`, `CorsPolicyName = "Frontend"`, the memory-cache size
  limit 200 000, `PasswordHashIterations = 210_000` (`PasswordHasherOptions.IterationCount`), and the token clock
  skew of 1 minute.
- `AnalysisLimits` (see [services.md](services.md#limits-analysislimits)).
- `FieldLimits` (see [dtos-and-mapping.md](dtos-and-mapping.md)).

## Launch profiles and ports

`ProjectOptimizerAPI/Properties/launchSettings.json`:

| Profile | URLs | Environment | Opens |
|---|---|---|---|
| `http` (default) | `http://localhost:5212` | `Development` | `swagger` |
| `https` | `https://localhost:7236`, `http://localhost:5212` | `Development` | `swagger` |

Swagger UI is at `http://localhost:5212/swagger`, and the OpenAPI document at
`http://localhost:5212/swagger/v1/swagger.json`. Both exist only in `Development` (`UseApiDocumentation`).
`app.UseHttpsRedirection()` is in the pipeline; with the `http` profile no HTTPS port is configured, so requests
stay on HTTP.

`ProjectOptimizerAPI/ProjectOptimizerAPI.http` contains a request for every endpoint against `http://localhost:5212`,
in the order of a typical session. Run "Register" once and "Log in", and put `data.accessToken` into `@token`; every
project request sends `Authorization: Bearer {{token}}`. Then run "Create project" and put the returned id into
`@projectId`. In Swagger UI, paste the token into the **Authorize** dialog instead.

## Startup sequence

`Program.Main` performs these steps:

1. Registers the services: `AddApiControllers` → `AddDatabase` → `AddJwtAuthentication` → `AddMappings` →
   `AddApiDocumentation` → `AddCorsPolicy` → `AddAnalysisComponents` → `AddLocalServices`. `AddJwtAuthentication`
   throws here when the `Jwt` section is missing or the signing key is shorter than 32 bytes.
2. Builds the pipeline: `UseExceptionHandler` → `UseApiDocumentation` → `UseHttpsRedirection` →
   `UseCors("Frontend")` → `UseAuthentication` → `UseAuthorization` → `MapControllers`.
3. Runs `InitializeDatabaseAsync()`, which applies the migrations with `MigrateAsync()` (there is no seed data and
   there are no seeded users).
4. Runs `RunAsync()`.

## Commands

Run all commands from the repository root.

| Task | Command |
|---|---|
| Restore packages | `dotnet restore` |
| Restore the local `dotnet-ef` | `dotnet tool restore` |
| Build (zero warnings) | `dotnet build ProjectOptimizer.sln -warnaserror` |
| Run the tests | `dotnet test ProjectOptimizer.sln` |
| Run the API (`http` profile) | `dotnet run --project ProjectOptimizerAPI` |
| Run with the `https` profile | `dotnet run --project ProjectOptimizerAPI --launch-profile https` |
| Run on another URL | `dotnet run --project ProjectOptimizerAPI --no-launch-profile --urls http://localhost:5300` (set `ASPNETCORE_ENVIRONMENT=Development` for Swagger) |
| List migrations | `dotnet ef migrations list --project ProjectOptimizerAPI` |
| Add a migration | `dotnet ef migrations add <Name> --project ProjectOptimizerAPI --output-dir Migrations` |
| Apply migrations manually | `dotnet ef database update --project ProjectOptimizerAPI` (the app also applies them on startup) |
| Reset the local database | stop the API, delete `ProjectOptimizerAPI/projectoptimizer.db*`, start again (the database starts empty). Required once for a database created before the migrations were regenerated as a single `InitialCreate` |
| Run with a production-style key | `Jwt__SigningKey="<32+ bytes>" ASPNETCORE_ENVIRONMENT=Production dotnet run --project ProjectOptimizerAPI --no-launch-profile` |

## Environment notes

- **Every endpoint except register and login needs a bearer token.** Register an account through
  `POST /api/auth/register` (or the `.http` file); there are no seeded users.
- **Upgrading an existing database.** The `AddUsers` migration first **deletes all existing projects and their
  diagrams**, because phase-1 projects have no owner and no user exists yet to own them. Back up
  `projectoptimizer.db` first if its projects matter; a development database can simply be deleted and recreated.
- **Serve it over HTTPS outside a local machine.** Bearer tokens and passwords travel in plain text over HTTP.
- **The memory cache is per process.** Restarting the API clears it; nothing in it needs to survive a restart.
- **The SQLite database file** is the only persistent state.
