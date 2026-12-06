# Authentication and ownership

JWT bearer tokens over an own `User` entity. There are no ASP.NET Core Identity tables, no roles, no refresh
tokens and no external identity provider. Every endpoint except `POST /api/auth/register` and
`POST /api/auth/login` needs a token, and every project belongs to exactly one user, who is the only one able to
see or change it (spec doc 03, BR-03).

## Options

`ProjectOptimizerAPI/Lib/Helper/JwtOptions.cs` binds the `Jwt` section (`JwtOptions.SectionName = "Jwt"`):

| Key | Type | Default in code | `appsettings.json` | `appsettings.Development.json` |
|---|---|---|---|---|
| `Jwt:Issuer` | string | `""` | `ProjectOptimizerAPI` | – |
| `Jwt:Audience` | string | `""` | `ProjectOptimizerClients` | – |
| `Jwt:SigningKey` | string | `""` | `""` | `development-only-signing-key-do-not-use-in-production` |
| `Jwt:ExpirationMinutes` | int | `60` | `60` | – |

`ServiceCollection.AddJwtAuthentication` checks the options at startup:

- The section cannot be bound → `InvalidOperationException("The Jwt configuration section is missing.")`.
- The signing key has fewer than `JwtOptions.MinimumSigningKeyBytes` (32) UTF-8 bytes →
  `InvalidOperationException("Jwt:SigningKey must be at least 32 bytes long.")`.

The base `appsettings.json` deliberately has an empty key, so any environment other than `Development` refuses to
start until a key is supplied, for example with the environment variable `Jwt__SigningKey` or a secret store. The
development key is clearly labelled and must never be used anywhere real. See
[configuration-and-running.md](configuration-and-running.md#jwt-settings).

Passwords are hashed by the singleton `IPasswordHasher<User>` (`PasswordHasher<User>`, PBKDF2-HMAC-SHA512).
`AddJwtAuthentication` sets `PasswordHasherOptions.IterationCount = ServiceCollection.PasswordHashIterations`
(210 000, the OWASP value; the framework default is 100 000).

## Registration and login

`AuthController` (route `api/auth`) delegates to `IAuthService` (`AuthService`, scoped):

| Endpoint | Behaviour |
|---|---|
| `POST /api/auth/register` (`[AllowAnonymous]`) | `AuthService.RegisterAsync` trims the display name and rejects it with 400 when fewer than 2 characters remain (`EnsureDisplayName`), normalises the e-mail with `EmailNormalizer.Normalize` (`Trim().ToLowerInvariant()`), checks that it is free (`EnsureEmailIsAvailableAsync`, 409, BR-01), creates the `User` with `CreatedAt = timeProvider.UtcNow()`, hashes the password, and commits with `SaveChangesOrConflictAsync(ErrorMessages.EmailTaken)`, so a concurrent duplicate hits the unique index `IX_Users_Email` and gives the same 409. It logs `Registered the user {UserId}.` and returns `UserDTO`. The controller answers 201 with `Location: /api/auth/me`. |
| `POST /api/auth/login` (`[AllowAnonymous]`) | `AuthService.LoginAsync` normalises the e-mail, loads the tracked user with `UserRepository.FindByEmailAsync` and verifies the hash. When the e-mail is unknown, the private `RejectWithEqualCost` hashes the submitted password once against the static dummy `UnknownUser`, so an unknown e-mail costs the same PBKDF2 time as a wrong password and the response time does not reveal which e-mails are registered. An unknown e-mail and a wrong password give the **same** 401 `Invalid e-mail or password.` (BR-02) and a warning log that contains only the SHA-256 of the normalised e-mail (`ContentHash.Sha256Hex`), never the address or the password (NFR-01). On `SuccessRehashNeeded` the password is hashed again with the current settings and saved (BR-22). Returns `tokenService.CreateToken(user)`. |
| `GET /api/auth/me` | `AuthService.GetCurrentUserAsync` projects the user of `ICurrentUserService.UserId` to `UserDTO` with `UserRepository.GetRequiredAsync<UserDTO>`. If the account no longer exists, it answers 404 `User with id '<id>' was not found.` |

Passwords and hashes are never returned: `UserDTO` has no password field. There is no logout endpoint; the
client logs out by discarding the token, which stays valid until it expires.

## Token creation

`JwtTokenService.CreateToken(User)` (singleton, implements `ITokenService`) returns a `LoginResultDTO`:

- `issuedAt = timeProvider.UtcNow()`; `Expires = issuedAt.AddMinutes(ExpirationMinutes)`; `NotBefore = issuedAt`.
  The clock is the injected `TimeProvider`, so tests can fix it.
- `Issuer` and `Audience` from `JwtOptions`.
- Signature: `JwtTokenService.Algorithm` (`SecurityAlgorithms.HmacSha256`) over
  `JwtTokenService.CreateSigningKey(options.SigningKey)` (a `SymmetricSecurityKey` over the UTF-8 bytes).
- The token is written by `JsonWebTokenHandler.CreateToken(descriptor)`.

| Claim | Value |
|---|---|
| `sub` (`JwtRegisteredClaimNames.Sub`) | `user.Id`, read back by `CurrentUserService.UserId` |
| `email` | `user.Email` (normalised) |
| `name` | `user.DisplayName` |
| `iat`, `nbf`, `exp`, `iss`, `aud` | From the descriptor |

The result has `accessToken`, `tokenType = "Bearer"` (`LoginResultDTO.BearerTokenType`), `expiresAt` and `user`
(`user.Adapt<UserDTO>()`).

The validation parameters use the same static `CreateSigningKey` and `Algorithm`, so signing and validation cannot
drift apart.

## Validation parameters

`AddJwtAuthentication` registers `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(...)`:

| Setting | Value | Effect |
|---|---|---|
| `MapInboundClaims` | `false` | Claim names stay as in the token, so `CurrentUserService` reads `sub` directly instead of `ClaimTypes.NameIdentifier` |
| `ValidIssuer` / `ValidAudience` | `Jwt:Issuer` / `Jwt:Audience` | Issuer and audience are validated (`ValidateIssuer` and `ValidateAudience` keep their default `true`) |
| `IssuerSigningKey` | `JwtTokenService.CreateSigningKey(Jwt:SigningKey)` | The signature is checked against the configured key; unsigned tokens are refused (`RequireSignedTokens` default) |
| `ValidAlgorithms` | `[HS256]` | The algorithm is pinned (RFC 8725); a token with any other `alg`, including `none`, is refused |
| `ClockSkew` | 1 minute (`TokenClockSkew`) | Instead of the framework's 5 minutes; lifetime is validated (`ValidateLifetime` default `true`) |
| `NameClaimType` | `name` | `User.Identity.Name` is the display name |
| `Events.OnChallenge` | `WriteUnauthorizedAsync` | Writes the 401 envelope (see below) |

`AddJwtAuthentication` also calls `AddAuthorization()`; `AddLocalServices` registers `IHttpContextAccessor`. `Program.cs` adds
`app.UseAuthentication()` before `app.UseAuthorization()`.

## How ownership is enforced

```mermaid
flowchart TD
    R([Request with Authorization: Bearer token]) --> A{UseAuthentication +<br/>UseAuthorization<br/>valid token?}
    A -->|no| U[401 Authentication is required.<br/>OnChallenge]
    A -->|yes| V{Model validation}
    V -->|invalid| F[400 validation envelope]
    V -->|valid| S[Service]
    S -->|project id in the route| G[ProjectAccessGuard<br/>FindOwnedAsync / IsOwnedAsync<br/>id + CurrentUserService.UserId]
    G -->|unknown or another user's| N[404 Project with id '...' was not found.]
    G -->|owned| W[Rest of the use case]
    S -->|no project id: list, create, name check| O[ProjectRepository queries<br/>filtered by OwnerId]
```

1. **Attribute level.** `ApiControllerBase` carries `[Authorize]`, so every action of every controller requires an
   authenticated caller. `AuthController.Register` and `Login` carry `[AllowAnonymous]`. There are no roles and no
   policies, so the API never answers 403.
2. **Identity bridge.** `ICurrentUserService` is the only link to the HTTP identity. `CurrentUserService`
   (scoped) parses the `sub` claim of `IHttpContextAccessor.HttpContext.User` into a `Guid` and throws
   `UnauthorizedException("Authentication is required.")` when there is no usable claim. Services never touch
   `HttpContext`.
3. **One guard for every project id.** `ProjectAccessGuard` loads or checks a project by `(id, OwnerId)` with
   `ProjectRepository.FindOwnedAsync` / `IsOwnedAsync`. A project of another user throws exactly the same
   `NotFoundException.For<Project>(id)` (`Project with id '<id>' was not found.`) as an unknown id, so project ids
   of other users cannot be enumerated (BR-03, OWASP IDOR prevention). Every project-scoped service method starts
   there:

   | Caller | Guard method |
   |---|---|
   | `ProjectService.GetProjectAsync` | `EnsureExistsAsync` |
   | `ProjectService.UpdateProjectAsync`, `DeleteProjectAsync` | `GetProjectAsync` |
   | `DiagramService.GetDiagramAsync` | `EnsureExistsAsync` |
   | `DiagramService.SaveDiagramAsync`, `SaveJsonDiagramAsync`, `GetDiagramFileAsync` | `GetProjectAsync` |
   | `DiagramResolver.ResolveAsync` → `ScenarioCatalog` → `ScenarioService`, `OptimizationService` | `GetProjectAsync` |

4. **Queries without a project id** filter by the current user: `ProjectRepository.ListAsync(ownerId)` and
   `IsNameTakenAsync(ownerId, …)`. `ProjectService.CreateProjectAsync` sets `project.OwnerId` from
   `ICurrentUserService.UserId`. No request DTO has an owner field; the owner always comes from the token.
5. **Database.** `Projects.OwnerId` is a required foreign key to `Users` with cascade delete, and project names are
   unique per owner through the index (`OwnerId`, `NormalizedName`). See [database.md](database.md).

A new project-scoped feature gets ownership for free when its service starts at the guard (see
[extending.md](extending.md#8-service)). A new query that does not start from a project id must filter by
`ICurrentUserService.UserId` itself.

## Error envelopes

| Case | Status | Message | Produced by |
|---|---|---|---|
| Missing, malformed, expired or wrongly signed token on any action except register and login | 401 | `Authentication is required.` | `JwtBearerEvents.OnChallenge` → `WriteUnauthorizedAsync`: calls `HandleResponse()`, sets `WWW-Authenticate: Bearer` and writes `ApiResponseFactory.Error(401, ErrorMessages.AuthenticationRequired)` |
| Token without a usable `sub` claim (safety net) | 401 | `Authentication is required.` | `CurrentUserService` → `UnauthorizedException` → `ApiExceptionHandler` |
| Unknown e-mail or wrong password | 401 | `Invalid e-mail or password.` | `AuthService.LoginAsync` → `UnauthorizedException` |
| Another user's project | 404 | `Project with id '<id>' was not found.` | `ProjectAccessGuard` |

Authentication runs before model binding, so the check order on every project-scoped endpoint is: 401 → formal 400 →
404 project unknown or not owned → the existing checks of the endpoint
([validation-and-errors.md](validation-and-errors.md#check-order-on-project-scoped-endpoints)).

## Swagger

`AddApiDocumentation` declares the bearer scheme and requires it globally. The OpenAPI types come from the
`Microsoft.OpenApi` namespace (Microsoft.OpenApi 2.x, pulled in by Swashbuckle 10); the requirement is built per
document so that the scheme reference resolves against it:

```csharp
options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, BearerSecurityScheme);
options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
{
    [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, document)] = []
});

// BearerSecurityScheme: Name = "Authorization", Type = SecuritySchemeType.Http, Scheme = "bearer",
// BearerFormat = "JWT", In = ParameterLocation.Header,
// Description = "Paste the accessToken returned by POST /api/auth/login."
```

In Swagger UI (Development only): call `POST /api/auth/register` once, call `POST /api/auth/login`, copy
`data.accessToken`, press **Authorize** and paste the token (Swagger adds the `Bearer ` prefix itself). Every
following call sends `Authorization: Bearer <token>`. Because the requirement is global, register and login also
show the lock; a token sent to them is ignored. `AuthControllerTests.OpenApiDocument_DeclaresBearerSecurityScheme`
checks that the scheme is in the generated document.

`ProjectOptimizerAPI.http` starts with register, login and `GET /api/auth/me`; paste the token into `@token`, and
every `/api/projects` request sends it.

## Testing helpers

| Helper | Purpose |
|---|---|
| `TestCurrentUserService` | `ICurrentUserService` with a settable `UserId`, used by service tests instead of the HTTP identity |
| `ServiceTestBase` | Inserts a default user `Owner` (`owner@test.local`) and sets `CurrentUser.UserId = Owner.Id`; the guard and the `TestDataBuilder` use that owner |
| `TestDataBuilder.NewUser(email?)` | A `User` with a random id, display name `Test user`, a unique e-mail unless one is given, and the placeholder hash `not-a-real-hash` |
| `TestDataBuilder.AddUserAsync(email?)` | Inserts such a user |
| `TestDataBuilder.AddProjectAsync(…, ownerId?)` | Inserts a project for `ownerId`, or for the default owner |
| `ApiWebApplicationFactory.CreateAnonymousClient()` | A client without a token |
| `ApiWebApplicationFactory.CreateAuthenticatedClient(email?)` | Inserts a **fresh** user and mints a token with the real `ITokenService` (Development key), so the real JWT pipeline validates it. Two calls give two different users, which is how `OwnershipTests` builds Alice and Bob |

`AuthServiceTests` uses a `PasswordHasher<User>` with 1000 iterations to keep the tests fast; the rehash test
verifies a hash made with fewer iterations than the service's hasher uses. See [testing.md](testing.md) for the test
classes.

## Not built

These parts of spec doc 03 are deliberately not implemented:

- Password change (FR-04) and account deletion (FR-05). The cascade `Users` → `Projects` → `Diagrams` already
  exists in the database, so a delete endpoint would only need the service method.
- Account lockout after failed logins (BR-20) and the common-password blocklist (BR-21).
- Rate limiting (NFR-09).
- Refresh tokens and server-side revocation. After 60 minutes the user logs in again.
- Seeded demo users (spec 03 §3.4). There is no seeder; register accounts through the API.
- The asynchronous optimization-run job model; the optimizer runs synchronously inside the request.
