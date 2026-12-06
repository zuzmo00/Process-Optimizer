# AuthController

Accounts and sign-in. Register once, log in to get a JWT, then send `Authorization: Bearer <accessToken>` with every
other request. The token lives **60 minutes**; there is no refresh token and no logout endpoint (discard the token).

## Register

```http
POST /api/auth/register
Content-Type: application/json

{ "displayName": "Alice Planner", "email": "alice@example.com", "password": "correct horse battery staple" }
```

No token needed.

| Field | Rule |
|---|---|
| `displayName` | required, 2–100 (at least 2 after trimming) |
| `email` | required, valid e-mail, ≤ 254, unique; stored trimmed and lower-case |
| `password` | required, 15–128, spaces and any printable character allowed, no composition rules |

→ `201`, `Location: /api/auth/me`

```json
{
  "id": "e7139ad9-eb58-4223-bf24-ce496286bc7c",
  "displayName": "Alice Planner",
  "email": "alice@example.com",
  "createdAt": "2026-12-05T21:40:14.403896Z"
}
```

Errors: `400` invalid body or display name too short after trimming · `409` e-mail taken
("An account with this e-mail address already exists.").

## Log in

```http
POST /api/auth/login
Content-Type: application/json

{ "email": "alice@example.com", "password": "correct horse battery staple" }
```

No token needed. The e-mail is compared trimmed and case-insensitively; `password` is only checked for ≤ 128 here.

→ `200`

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.…",
  "tokenType": "Bearer",
  "expiresAt": "2026-12-05T22:40:15.5943268Z",
  "user": {
    "id": "e7139ad9-eb58-4223-bf24-ce496286bc7c",
    "displayName": "Alice Planner",
    "email": "alice@example.com",
    "createdAt": "2026-12-05T21:40:14.403896"
  }
}
```

Errors: `400` invalid body · `401` "Invalid e-mail or password." (same for unknown e-mail and wrong password).

## Current user

```http
GET /api/auth/me
Authorization: Bearer <accessToken>
```

→ `200`, same shape as the register response.

Errors: `401` no valid token · `404` the account of the token no longer exists.
