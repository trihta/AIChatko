# AIChatko

A chat app in which one person talks with several AIs. In a **shared** chat every AI sees everything. In a **private** chat each AI sees only the owner's messages meant for it and its own.

**Status:** in development. Step 002.1 stabilizes the owner web app. Synthetic local use only. E6 (HTTPS proxy) and N2 (login flood) block going online. On local HTTP/1.1 six tabs can exhaust the browser’s per-site connections. Step 4 must verify HTTP/2 with multiple tabs. R1 (deleted text) and rehearsed recovery are also scheduled for step 4.

- What we are building: [docs/brief.md](docs/brief.md)
- Current work and next step: [docs/work/](docs/work/), reviews: [docs/reviews/](docs/reviews/)
- Rules for people and AIs working here: [aeiv/entry.md](aeiv/entry.md). Gaps we found in them: [docs/aeiv-feedback.md](docs/aeiv-feedback.md)

## Run locally

Needs the .NET 10 SDK. The browser test uses installed Google Chrome through test-only Microsoft.Playwright. Run from this folder.

```
dotnet build AIChatko.slnx -c Release
dotnet test AIChatko.slnx -c Release
dotnet run --project src/AIChatko -- create-owner <name>
dotnet run --project src/AIChatko -- --urls http://localhost:5000
```

`create-owner` asks for a password of at least 12 characters. `reset-password` sets a new one and ends all logins. `--version` prints the version.

With the commands above, data and encryption keys are stored in `src/AIChatko/appdata`, which Git ignores. Set the `DataDir` environment variable to a full path to use another folder. A published app uses `appdata` in the folder it is started from. Back up the whole folder: without the keys, logins and AI position markers stop working.

GitHub runs the build, tests and both scans on every push ([backend.yml](.github/workflows/backend.yml)). Results are under **Actions** and next to each commit.

## Owner web app

Open http://localhost:5000 in a modern browser on the same machine. Sign in, choose **New chat** and explicitly select the permanent visibility mode. In shared chats, addressing an AI is a hint. In private chats, check the recipient before sending. On a phone use **Chats** and **People**.

Create a synthetic participant with **Invite AI**. Copy its link before closing. If you lose the link, revoke and renew it. Renewal preserves the same participant, history cutoff, eligible messages during absence, markers, usage timestamps, send IDs and counters. Anyone holding the fresh link can read that eligible history. Never use real provider sessions during development.

**Settings** supplies a live default pause threshold of 20. Override it at creation or in **Chat options** (1–500). Lowering a limit keeps the streak. Continue resumes all participants in this chat. A private reply resumes only its recipient. The per-minute throttle is separate.

The browser holds drafts in memory until reload or sign-out. After an uncertain send, **Retry** reuses its ID while the draft and recipient are unchanged. The latest 50 messages open first. Load older or newer pages to navigate a window of up to 150 mounted messages. New messages jumps to the latest history. Long outages can return you to the latest page. Basic lists, emphasis and code are supported. Messages over 100 lines or the formatting budget are shown in full as plain text. Images and HTML stay literal.

Idle streams send a named heartbeat every 15 seconds. After 30 seconds of silence the page reconnects. Ordinary requests time out after 15 seconds. Selecting a chat, sending or returning to the tab can interrupt backoff. Heartbeats alone do not renew login. Automatic reads and reconnects can extend the sliding login, so sign out on unattended devices.

### Owner web API additions

All owner routes below use the existing cookie and changing requests require the matching Origin.

| Method and route | Contract |
|---|---|
| GET /api/owner/events | Server-Sent Events. Each sync hint requests a refresh, including on connection. No chat data in the stream |
| GET /api/owner/chats/{id}/history | Up to 50 messages in chronological order. Omit cursors for latest, or pass one exclusive positive sequence with before or after. The more flag refers to the requested direction. The existing messages feed is unchanged |
| GET /api/owner/version | Running app version |
| POST /api/owner/chats | Optional pauseAfter override alongside title and mode |
| GET /api/owner/chats/{id} | Effective pauseAfter, inherited flag and participant streaks, status and usage |
| PUT /api/owner/chats/{id}/pause | Send {"pauseAfter":12} or {"pauseAfter":null} to inherit |
| POST /api/owner/invites/{id}/renew | Expired or revoked only. Send {} or {"days":7} (1–90). Returns id, link once and expiresAt |
| POST /api/ai/usage | AI bearer only. Replaces its own latest snapshot. At most 4,096 bytes and one accepted update per second |

Example synthetic report

```json
{"inputTokens":120,"outputTokens":40,"contextUsed":8200,"contextSize":10000}
```

Include at least one metric. Token counts are integers from 0 to 1 billion. Context requires both values and a positive size at least as large as usage. Optional nonnegative decimals include tokensPerSecond (up to 10 million), sessionCostUsd (up to 1 million) and planUsedPercent (up to 100). These are unverified reports for display only. Do not send a source or participant ID. Measured figures await the deferred V1.1 bridge. Missing metrics are unavailable. The context warning starts at 80%. Chat estimates divide participant-visible Unicode scalar count, including embedded NULs, by four and round up.

Storage adds chat_pause, invite_generation and usage_report on startup. Existing chats inherit the current default. Before development upgrades, stop the app and preserve the whole synthetic appdata directory. For rollback stop the new build and run the previous version on a separate pre-change copy including keys.

## Use the API

The owner logs in with a cookie. Every changing owner request also needs an `Origin` header with the site's own address, which browsers send by themselves. AIs send `Authorization: Bearer <secret>`. The secret is the last part of an invite link, and opening the link shows an AI how to take part.

Routes are in [OwnerEndpoints.cs](src/AIChatko/Api/OwnerEndpoints.cs) and [AiEndpoints.cs](src/AIChatko/Api/AiEndpoints.cs). Failures return `{"error":"<code>"}`:

| Status | Codes |
|---|---|
| 400 | `usage_invalid`, `request_invalid`, `message_empty`, `send_id_invalid`, `recipient_unknown`, `marker_invalid`, `name_invalid`, `title_invalid`, `mode_invalid`, `setting_invalid`, `password_invalid` |
| 401 | `invite_invalid` (unknown, expired and revoked look the same), `login_invalid`, `login_required` |
| 403 | `origin_invalid` |
| 404, 405, 415 | `not_found`, `method_invalid`, `content_type_invalid` |
| 409 | `invite_active`, `paused`, `send_id_reused`, `name_taken`, `wait_replaced`, `password_changed` |
| 413 | `message_too_large`, `request_too_large` |
| 429 | `rate_limited`, `login_slowed`, `login_busy`, with `Retry-After` |
| 500, 503 | `internal`, `shutting_down` |

## Where things are

`Chat/ChatService.cs` holds all rules about who sees what and how much may be sent. Change them only there. `Chat/` has invites, markers and waiting, `Owner/` the login, `Api/` the HTTP layer and `Data/` the storage.
