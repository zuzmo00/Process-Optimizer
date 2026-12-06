# Workflows

Task-oriented recipes in the order you usually meet them. `{projectId}` and other ids come from earlier responses;
the base URL is `http://localhost:5212`. Every request except register and login sends
`Authorization: Bearer <accessToken>` ([recipe 1](#1-register-and-log-in)), and every project you see is one you
created.

```mermaid
flowchart LR
    S[Register, log in<br/>POST /api/auth/…] --> A[Create project<br/>POST /api/projects]
    A --> C[Save diagram<br/>PUT …/diagram/json]
    C --> D{isOptimizable?}
    D -- no, fix errors --> C
    D -- yes --> B[Count<br/>GET …/scenario-count]
    B -- up to 1000 --> E[All scenarios<br/>GET …/scenarios]
    B -- any count --> F[One scenario<br/>GET …/scenarios/index]
    D -- yes --> G[Resource limits<br/>GET …/resource-limits]
    D -- yes --> H[Optimal plan<br/>GET …/optimization?objective=]
```

---

## 1. Register and log in

1. Once: `POST /api/auth/register` with `{ "displayName": "Alice Planner", "email": "alice@example.com",
   "password": "correct horse battery staple" }` → 201 with the new user. The password must be 15 to 128
   characters long; spaces and any printable character are allowed, there are no composition rules.
   - **409** `An account with this e-mail address already exists.` → the e-mail address is registered already
     (compared trimmed and case-insensitively); log in instead.
2. `POST /api/auth/login` with `{ "email": "alice@example.com", "password": "correct horse battery staple" }` →
   `data.accessToken` and `data.expiresAt` (60 minutes later).
   - **401** `Invalid e-mail or password.` → one of the two is wrong; the API does not tell which.
3. Send `Authorization: Bearer <accessToken>` with every following request. In Swagger, click **Authorize** and
   paste the token ([getting-started.md](getting-started.md#2-open-swagger)).
4. Optional: `GET /api/auth/me` shows whom the token belongs to (`displayName` for the UI header).
5. To log out, discard the token; there is no logout endpoint.

## 2. When the token expires

1. A request answers **401** `Authentication is required.` (header `WWW-Authenticate: Bearer`): the token is
   missing, malformed or expired. Nothing was changed by that request.
2. Log in again ([recipe 1](#1-register-and-log-in), step 2) and repeat the request with the new token.
3. To avoid the interruption, compare `expiresAt` with the clock and ask the user to log in again shortly before.
   There are no refresh tokens.
4. `GET /api/auth/me` answers **404** although the token is accepted → the account no longer exists (for example
   after the database was reset); register again.

## 3. Find a project

1. `GET /api/projects` → `data` is an array of **your** projects, the most recently updated first. There is no search
   or paging; filter the array on the client.
2. Take `data[i].id` → this is `{projectId}` for every other call. An id of another user's project answers 404,
   exactly like an unknown id.
3. `isOptimizable`, `maxCost` and `maxDurationBound` in the list already tell you whether the diagram is
   free of errors and what its worst cost and duration are.

## 4. Create a project and draw its first diagram

1. `POST /api/projects` with `{ "name": "Office move" }` (time unit defaults to `Days`, currency to `EUR`). The
   name must be unique among your projects; other users' names do not matter.
   → `data.id` is `{projectId}`; `data.diagram` is the default diagram (one start event, `errorCount` 1).
2. Draw the process in the frontend. Give tasks a `time` (`2d`, `1h 30m`, `3`) and a `price` (`100 EUR`, `€25`,
   `100`); decisions need an exclusive (or inclusive) gateway and a matching join gateway.
3. `PUT /api/projects/{projectId}/diagram/json` with the frontend export
   (body format in [diagram.md](endpoints/diagram.md#save-the-diagram-from-the-frontend-json-export))
   → 200, the diagram is overwritten, and `data.errorCount` / `data.warningCount` summarise the problems.
   - Alternatively save a BPMN XML with `po:` attributes through `PUT …/diagram`
     ([data-reference.md](data-reference.md#the-po-bpmn-extension)).
4. Continue with [recipe 6](#6-fix-diagram-problems) when `data.isOptimizable` is `false`.

## 5. Edit and save the diagram

1. `GET /api/projects/{projectId}/diagram` → `data.bpmnXml` is the current diagram.
2. Edit the diagram in the editor.
3. `PUT /api/projects/{projectId}/diagram/json` (or `PUT …/diagram` for XML).
   - **200** → the diagram is overwritten. There is no revision history and no concurrency check: if two tabs
     save, the last save wins.
   - **400** → the body cannot be turned into a diagram (invalid or duplicate id, bad state type, two `nor`
     branches from one state, XML too large / not well-formed / DTD / wrong root, > 1000 flow nodes); see
     [errors.md](errors.md#business-rule-and-request-errors).
4. Optional: `GET /api/projects/{projectId}/diagram/file` downloads the diagram as `<project name>.bpmn`.

## 6. Fix diagram problems

No endpoint lists the individual problems of the diagram; it only carries `errorCount`, `warningCount`
and `isOptimizable`.

1. Check the rules in [data-reference.md](data-reference.md#diagram-validation-codes) against the diagram. The
   usual errors are a missing start or end event (`DV-02`, `DV-03`), a node that is unreachable or does not reach
   the end (`DV-06`, `DV-07`), a cycle (`DV-08`), a `time`/`price` that could not be converted (`DV-09`), and a
   split without a matching join gateway (`DV-12`).
2. Fix every error; warnings are optional (for example `DV-10`: an activity without a duration or cost counts
   as 0).
3. If a value looks wrong, look at the `bpmnXml` of the diagram (`GET …/diagram`): `po:duration` and `po:cost`
   are what the API calculates with, `optimizer:time` and `optimizer:price` are the texts you sent.
4. Save again ([recipe 5](#5-edit-and-save-the-diagram)). When
   `isOptimizable` is `true`, the scenario endpoints work.

## 7. Explore the scenarios of a diagram

1. `GET /api/projects/{projectId}/scenario-count` → `data.count` (2 for the example in
   [getting-started.md](getting-started.md#3-first-calls)).
2. Then either:
   - `count` ≤ 1000: `GET /api/projects/{projectId}/scenarios` → an array of **all** scenarios in index order, each
     a full scenario (same shape as `GET …/scenarios/{index}`); above 1000 this call answers 409.
   - any `count`: `GET /api/projects/{projectId}/scenarios/{index}` one by one for `index` = 0 … `count − 1`.
3. Each scenario has `index`, `key`, `totalDuration`, `totalCost`, the activities with earliest/latest start and
   finish and slack, the `criticalPath`, and `elementIds` / `sequenceFlowIds` to highlight in the diagram. To find
   the cheapest or fastest scenario, sort on the client or use
   [recipe 8](#8-answer-at-most-how-long-at-most-how-expensive).

The scenario endpoints always use the current diagram. Indexes belong to one version of the diagram: after a
save, index 3 may be a different scenario. The `key` stays meaningful across saves.

## 8. Answer "at most how long, at most how expensive?"

1. `GET /api/projects/{projectId}/resource-limits` → `maxCost`, `minCost`, `maxCriticalPathDuration`,
   `minCriticalPathDuration`, `maxDurationBound`, `maxSequentialDuration`.
2. Each limit names the scenario that reaches it (`maxCostScenario.index`, …). Open it with
   `GET /api/projects/{projectId}/scenarios/{index}`.
3. For a risk view, repeat with `?basis=Pessimistic`: activities that have a `po:estimate` in the BPMN XML use
   its pessimistic duration.
4. Read `notes`: missing estimates mean the limits may be too low.

The project list and project details show `maxCost` and `maxDurationBound` of the diagram (planned
basis) without this extra call.

## 9. Find the fastest or the cheapest plan

1. Optional: `GET /api/projects/{projectId}/matrix` shows the diagram as the dependency matrix the optimizer works
   on (who depends on whom, with duration and cost per node).
2. `GET /api/projects/{projectId}/optimization?objective=Time` (or `Cost`).
3. Show `totalDuration` and `totalCost`: the minimum of the chosen objective, and the other value of that plan
   (the lowest possible among the plans that reach the minimum).
4. Show the optimized process: load `bpmnXml` into the editor with `bpmn-js` `importXML`, or use `process`, which
   has the same `states`/`branches` shape as the frontend's own export. Colour `scenario.criticalPath`; the
   schedule of every activity is in `scenario.activities`.
5. `scenario.index` is the same index as in `GET …/scenarios/{index}`.

## 10. Change units or currency

1. `GET /api/projects/{projectId}` → current `name`, `description`, `timeUnit`, `currency`.
2. `PUT /api/projects/{projectId}` with **all four** fields (missing `description` clears it).
3. The numbers in the diagram are **not** converted: if durations were in days and you switch to `Hours`,
   re-enter them in the diagram and save it again. When you save the frontend JSON again, texts with a
   unit or currency (`2d`, `100 EUR`) are converted to the new settings; plain numbers are taken as they are, and
   an amount in the old currency becomes a `DV-09` error.
