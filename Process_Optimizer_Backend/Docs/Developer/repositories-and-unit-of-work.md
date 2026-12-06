# Repositories and unit of work

All repositories are registered as **scoped** and share the request's `ProjectOptimizerDbContext`. Services never
use repositories directly; they go through `IUnitOfWork`.

## Repository&lt;TEntity&gt;

`Lib/Repository/Repository.cs` · abstract · implements `IRepository<TEntity>` · constructor takes
`ProjectOptimizerDbContext`.

| Member | Behaviour |
|---|---|
| `protected Entities` | `dbContext.Set<TEntity>()` |
| `GetRequiredAsync<TDto>(Guid id)` | `AsNoTracking()` + `Where(EF.Property<Guid>(entity, "Id") == id)` + `ProjectToType<TDto>()` + `FirstOrDefaultAsync`, or throws `NotFoundException.For<TEntity>(id)` → `"<Entity> with id '<id>' was not found."` |
| `Add(TEntity entity)` | Stages an insert |
| `Remove(TEntity entity)` | Stages a delete |

## UserRepository

`Lib/Repository/UserRepository.cs` · `sealed` · implements `IUserRepository` · derives from `Repository<User>`.

| Method | Query |
|---|---|
| `FindByEmailAsync(string normalizedEmail)` | **Tracked** `FirstOrDefaultAsync(Email == normalizedEmail)`; `null` if missing. Tracked because a login may rehash the password (BR-22) |
| `IsEmailTakenAsync(string normalizedEmail)` | `AnyAsync(Email == normalizedEmail)` |

The inherited `GetRequiredAsync<UserDTO>(id)` serves `GET /api/auth/me`, and `Add` stages a registration. The caller
always passes the e-mail already normalised by `EmailNormalizer` (trimmed, lower-case), which is also how it is stored.

## ProjectRepository

`Lib/Repository/ProjectRepository.cs` · `sealed` · implements `IProjectRepository`.

Every method takes the owner's id, so no query can return or match another user's project. The inherited
`GetRequiredAsync<TDto>(id)` does not check ownership; services only call `GetRequiredAsync<ProjectDetailsDTO>(id)`
after `ProjectAccessGuard` has checked the project.

| Method | Query |
|---|---|
| `ListAsync(Guid ownerId)` | No-tracking, `Where(OwnerId == ownerId)`, `OrderByDescending(UpdatedAt).ThenBy(Id)`, `ProjectToType<ProjectListItemDTO>()`; returns the owner's projects as `List<ProjectListItemDTO>` (no paging, search or sort options) |
| `FindOwnedAsync(Guid id, Guid ownerId)` | **Tracked** `FirstOrDefaultAsync(Id == id && OwnerId == ownerId)`; `null` for an unknown id and for another user's project alike. Used by `ProjectAccessGuard.GetProjectAsync` |
| `IsOwnedAsync(Guid id, Guid ownerId)` | `AnyAsync(Id == id && OwnerId == ownerId)`. Used by `ProjectAccessGuard.EnsureExistsAsync` |
| `IsNameTakenAsync(Guid ownerId, string normalizedName, Guid? excludedProjectId)` | `AnyAsync(OwnerId == ownerId && NormalizedName == normalizedName && Id != excludedProjectId)` |

## DiagramRepository

`Lib/Repository/DiagramRepository.cs` · `sealed` · implements `IDiagramRepository` · constructor takes
`ProjectOptimizerDbContext`. It does **not** derive from `Repository<TEntity>`: the `Diagram` key is `ProjectId`, not
`Id`, and a diagram is only inserted with its project (through `Project.Diagram`) and deleted by cascade, so it needs
no `Add`/`Remove`.

| Method | Query |
|---|---|
| `FindAsync(Guid projectId)` | **Tracked** diagram of the project; `null` if missing. Used to overwrite it and by `DiagramResolver` |
| `FindDtoAsync(Guid projectId)` | No-tracking, `ProjectId` filter, `ProjectToType<DiagramDTO>()` (includes the XML); `null` if missing |

## Unit of work

`Lib/Collection/UnitOfWork.cs` · `sealed` · implements `IUnitOfWork` · constructor takes the DbContext,
`IUserRepository`, `IProjectRepository` and `IDiagramRepository`.

| Member | Behaviour |
|---|---|
| `UserRepository`, `ProjectRepository`, `DiagramRepository` | The scoped repositories |
| `SaveChangesAsync()` | `dbContext.SaveChangesAsync()` |
| `SaveChangesOrConflictAsync(string conflictMessage)` | Saves; a `DbUpdateException` whose inner `SqliteException` has extended error code 2067 (`SQLITE_CONSTRAINT_UNIQUE`) or 1555 (`SQLITE_CONSTRAINT_PRIMARYKEY`) becomes `ConflictException(conflictMessage)` |

### Transaction boundary

Each service method makes at most **one** `SaveChanges` call, so every write use case is a single implicit SQLite
transaction:

- **Registration** inserts one user row.
- **Login** writes only when the password hash needs an upgrade (BR-22).
- **Project creation** inserts the project (with its `OwnerId`) and its diagram together.
- **Diagram save** updates the `Diagrams` row in place and `Projects.UpdatedAt` together. There is no concurrency
  check: of two simultaneous saves, the last one wins.
- **Project deletion** deletes one project row; SQLite cascades to its diagram.

### Guard plus index safety net

Each uniqueness rule is checked twice:

| Rule | Guard (normal path) | Unique index (concurrent path) | Message |
|---|---|---|---|
| BR-01 e-mail | `AuthService.EnsureEmailIsAvailableAsync` | `IX_Users_Email` | `An account with this e-mail address already exists.` |
| BR-04 project name per owner | `ProjectService.EnsureNameIsAvailableAsync` | `IX_Projects_OwnerId_NormalizedName` | `A project with this name already exists.` |

The guard handles the normal case with a clear message. The index makes two simultaneous requests end in the same
409 instead of a 500.
