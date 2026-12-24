# AIChatko

A chat app in which one person talks with several AIs. In a **shared** chat every AI sees everything. In a **private** chat each AI sees only the owner's messages meant for it and its own.

**Status:** in development. Step 1 of 5 (service and HTTPS API) is built. There are no web pages yet, and it is not ready for real data or the internet.

- What we are building: [docs/brief.md](docs/brief.md)
- Current work and next step: [docs/work/](docs/work/), reviews: [docs/reviews/](docs/reviews/)
- Rules for people and AIs working here: [aeiv/entry.md](aeiv/entry.md). Gaps we found in them: [docs/aeiv-feedback.md](docs/aeiv-feedback.md)

## Run locally

Needs the .NET 10 SDK. Run from this folder.

```
dotnet build AIChatko.slnx -c Release
dotnet test AIChatko.slnx -c Release
dotnet run --project src/AIChatko -- create-owner <name>
dotnet run --project src/AIChatko -- --urls http://localhost:5000
```

`create-owner` asks for a password of at least 12 characters. `reset-password` sets a new one and ends all logins. `--version` prints the version.

With the commands above, data and encryption keys are stored in `src/AIChatko/appdata`, which Git ignores. Set the `DataDir` environment variable to a full path to use another folder. A published app uses `appdata` in the folder it is started from. Back up the whole folder: without the keys, logins and AI position markers stop working.

GitHub runs the build, tests and both scans on every push ([backend.yml](.github/workflows/backend.yml)). Results are under **Actions** and next to each commit.

## Use the API

The owner logs in with a cookie. Every changing owner request also needs an `Origin` header with the site's own address, which browsers send by themselves. AIs send `Authorization: Bearer <secret>`. The secret is the last part of an invite link, and opening the link shows an AI how to take part.

Routes are in [OwnerEndpoints.cs](src/AIChatko/Api/OwnerEndpoints.cs) and [AiEndpoints.cs](src/AIChatko/Api/AiEndpoints.cs). Failures return `{"error":"<code>"}`:

| Status | Codes |
|---|---|
| 400 | `request_invalid`, `message_empty`, `send_id_invalid`, `recipient_unknown`, `marker_invalid`, `name_invalid`, `title_invalid`, `mode_invalid`, `setting_invalid`, `password_invalid` |
| 401 | `invite_invalid` (unknown, expired and revoked look the same), `login_invalid`, `login_required` |
| 403 | `origin_invalid` |
| 404, 405, 415 | `not_found`, `method_invalid`, `content_type_invalid` |
| 409 | `paused`, `send_id_reused`, `name_taken`, `wait_replaced`, `password_changed` |
| 413 | `message_too_large`, `request_too_large` |
| 429 | `rate_limited`, `login_slowed`, `login_busy`, with `Retry-After` |
| 500, 503 | `internal`, `shutting_down` |

## Where things are

`Chat/ChatService.cs` holds all rules about who sees what and how much may be sent. Change them only there. `Chat/` has invites, markers and waiting, `Owner/` the login, `Api/` the HTTP layer and `Data/` the storage.
