# Getting started

## 1. Start the API

You need the .NET 8 SDK. From the repository root:

```bash
dotnet tool restore
dotnet run --project ProjectOptimizerAPI --launch-profile http
```

On startup the API applies the database migrations to the SQLite file `projectoptimizer.db` (connection string
`Data Source=projectoptimizer.db` in `appsettings.json`; the path is relative to the API's working directory; with
`dotnet run --project ProjectOptimizerAPI` that is the `ProjectOptimizerAPI` folder). The database starts **empty**: there are no demo accounts and no demo projects, so the
first calls below register an account and create a project.

> **Upgrading from an older build?** The database has two migrations: `InitialCreate` (tables `Projects` and
> `Diagrams`) and `AddUsers` (table `Users`, an owner for every project). `AddUsers` **deletes every project created
> before accounts existed**, because such a project has no owner. In development, simply register, log in and
> create the projects again. A `projectoptimizer.db` from a build older than `InitialCreate` is not compatible:
> stop the API, delete the file as described in [Resetting the data](#resetting-the-data), and start the API again.

Every endpoint except register and login needs a bearer token; step 3 shows how to get one.

## 2. Open Swagger

Open **http://localhost:5212/swagger** (the browser opens it automatically with `dotnet run`). Swagger UI is only
enabled in the `Development` environment, which both launch profiles set.

In Swagger, expand an operation, click **Try it out**, fill the parameters and click **Execute**.

To call the project endpoints in Swagger:

1. Run `POST /api/auth/register` once, then `POST /api/auth/login` with the same e-mail address and password.
2. Copy `data.accessToken` from the login response (only the token, without quotes).
3. Click **Authorize** (top right), paste the token into the value field and confirm. Swagger adds the `Bearer `
   prefix itself, so do not type it.
4. Every request you execute now carries the token. After 60 minutes the token expires and requests answer 401:
   log in again and repeat step 3.

## 3. First calls

This is the same flow as `ProjectOptimizerAPI/ProjectOptimizerAPI.http`.

1. **Register an account.** The password must be 15 to 128 characters long; spaces are allowed, so a passphrase
   works well.

   ```bash
   curl -X POST http://localhost:5212/api/auth/register \
     -H "Content-Type: application/json" \
     -d '{"displayName":"Alice Planner","email":"alice@example.com","password":"correct horse battery staple"}'
   ```

   The answer is 201 with the new user (`id`, `displayName`, `email`, `createdAt`). Registering does not log you
   in. Registering the same e-mail address again answers 409 `An account with this e-mail address already exists.`

2. **Log in** to get the access token.

   ```bash
   curl -X POST http://localhost:5212/api/auth/login \
     -H "Content-Type: application/json" \
     -d '{"email":"alice@example.com","password":"correct horse battery staple"}'
   ```

   ```json
   {
     "data": {
       "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.…",
       "tokenType": "Bearer",
       "expiresAt": "2026-12-05T22:40:15.5943268Z",
       "user": { "id": "e7139ad9-eb58-4223-bf24-ce496286bc7c", "displayName": "Alice Planner", "email": "alice@example.com", "createdAt": "2026-12-05T21:40:14.403896" }
     },
     "statusCode": 200, "message": "Success", "date": "2026-12-05T21:40:15.6186245Z", "errors": null
   }
   ```

   Copy `data.accessToken`; the next steps call it `<accessToken>` and send it as
   `Authorization: Bearer <accessToken>`. It is valid for 60 minutes (`expiresAt`); then log in again. Without
   the header every project call answers 401 `Authentication is required.` In a Bash shell you can keep it in a
   variable (`TOKEN=…`) and write `-H "Authorization: Bearer $TOKEN"`.

3. **Create a project.** It starts with the default diagram (a single start event, not yet analysable) and belongs
   to you.

   ```bash
   curl -X POST http://localhost:5212/api/projects \
     -H "Authorization: Bearer <accessToken>" \
     -H "Content-Type: application/json" \
     -d '{"name":"Office move","description":"Moving to the new office.","timeUnit":"Days","currency":"EUR"}'
   ```

   ```json
   {
     "data": {
       "id": "c3bd0471-8550-4202-9154-c5a6b7f653c9",
       "name": "Office move",
       "description": "Moving to the new office.",
       "timeUnit": "Days",
       "currency": "EUR",
       "createdAt": "2026-10-11T18:21:57.3681522",
       "updatedAt": "2026-10-11T18:21:57.3681522",
       "maxCost": null,
       "maxDurationBound": null,
       "diagram": { "updatedAt": "2026-10-11T18:21:57.3681522", "sizeBytes": 786, "flowNodeCount": 1, "errorCount": 1, "warningCount": 0, "isOptimizable": false }
     },
     "statusCode": 201, "message": "Success", "date": "2026-10-11T18:21:57.5810129Z", "errors": null
   }
   ```

   Ids are generated GUIDs, so yours differ from the ones in this guide. Copy `data.id`; the next steps call it
   `{projectId}`. `GET /api/projects` lists your projects if you lose it.

4. **Save the diagram** in the frontend's JSON export format; this overwrites the default diagram. Put this body
   into `save-diagram.json`:

   ```json
   {
     "states": [
       { "id": "Start", "name": "Start", "type": "bpmn:StartEvent", "time": "", "price": "", "Depends_on": [], "Connects_to": ["Split"] },
       { "id": "Split", "name": "Mover?", "type": "bpmn:ExclusiveGateway", "time": "", "price": "", "Depends_on": ["Start"], "Connects_to": ["Cheap", "Fast"] },
       { "id": "Cheap", "name": "Cheap mover", "type": "bpmn:Task", "time": "2d", "price": "100 EUR", "Depends_on": ["Split"], "Connects_to": ["Join"] },
       { "id": "Fast", "name": "Fast mover", "type": "bpmn:Task", "time": "1d", "price": "300 EUR", "Depends_on": ["Split"], "Connects_to": ["Join"] },
       { "id": "Join", "name": "", "type": "bpmn:ExclusiveGateway", "time": "", "price": "", "Depends_on": ["Cheap", "Fast"], "Connects_to": ["End"] },
       { "id": "End", "name": "Done", "type": "bpmn:EndEvent", "time": "", "price": "", "Depends_on": ["Join"], "Connects_to": [] }
     ],
     "branches": [
       { "id": "F1", "name": "", "source": "Start", "target": "Split", "type": "sequence", "condition": null },
       { "id": "F2", "name": "", "source": "Split", "target": "Cheap", "type": "nor", "condition": null },
       { "id": "F3", "name": "", "source": "Split", "target": "Fast", "type": "xor", "condition": "deadline < 2d" },
       { "id": "F4", "name": "", "source": "Cheap", "target": "Join", "type": "sequence", "condition": null },
       { "id": "F5", "name": "", "source": "Fast", "target": "Join", "type": "sequence", "condition": null },
       { "id": "F6", "name": "", "source": "Join", "target": "End", "type": "sequence", "condition": null }
     ]
   }
   ```

   ```bash
   curl -X PUT http://localhost:5212/api/projects/{projectId}/diagram/json \
     -H "Authorization: Bearer <accessToken>" \
     -H "Content-Type: application/json" \
     -d @save-diagram.json
   ```

   The answer is 200 with `errorCount` 0, `warningCount` 0, `isOptimizable` `true`, and the generated
   BPMN XML in `bpmnXml`.

5. **List its scenarios.**

   ```bash
   curl "http://localhost:5212/api/projects/{projectId}/scenarios" \
     -H "Authorization: Bearer <accessToken>"
   ```

   You get an array of two full scenarios: index `0` with key `Split=Cheap` (2 days, 100) and index `1` with key
   `Split=Fast` (1 day, 300). With more than 1000 scenarios this call answers 409; check
   `GET …/scenario-count` first and request them one by one.

6. **Open one scenario** to see activities, slack and the critical path:

   ```bash
   curl "http://localhost:5212/api/projects/{projectId}/scenarios/1" \
     -H "Authorization: Bearer <accessToken>"
   ```

7. **Ask for the resource limits** ("at most how long, at most how expensive"):

   ```bash
   curl "http://localhost:5212/api/projects/{projectId}/resource-limits" \
     -H "Authorization: Bearer <accessToken>"
   ```

   `maxCost` is `300`, `maxCriticalPathDuration` is `2`, `maxDurationBound` is `2`.

## 4. Where to go next

- [workflows.md](workflows.md) — recipes such as "edit and save the diagram" or "the token expired".
- [endpoints/auth.md](endpoints/auth.md) — register, log in, token lifetime and logout.
- [endpoints/diagram.md](endpoints/diagram.md) — the frontend JSON format and how `time`/`price` are converted.
- [data-reference.md](data-reference.md) — the `po:` BPMN extension, validation rule codes and limits.
- [errors.md](errors.md) — what each error message means.

The file `ProjectOptimizerAPI/ProjectOptimizerAPI.http` contains ready-made requests for the Visual Studio / Rider
HTTP client: register, log in and "who am I" first, then every project request with
`Authorization: Bearer {{token}}`. Run the login request, paste `data.accessToken` into the `@token` variable at the
top of the file (and a project id into `@projectId`), and send the other requests.

## Resetting the data

Stop the API, delete `projectoptimizer.db` (and `projectoptimizer.db-shm` / `projectoptimizer.db-wal` if present)
from the API's working directory (`ProjectOptimizerAPI/` when started with `dotnet run --project`), and start it again; the database is recreated empty, **without
accounts**. Register again; tokens issued before the reset no longer belong to an existing account
(`GET /api/auth/me` answers 404), so log in again as well.
