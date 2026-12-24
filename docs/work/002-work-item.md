# Work item 002 · Owner web app, live updates and usage

| Field | Record |
|---|---|
| Owner, contributors, roles | Tilen owns decisions. Codex authored the plan, code and tests. Tilen will arrange an independent reviewer |
| Authority | Tilen's 2026-12-24 request on `work/002-web-app`. First correct [001](001-work-item.md) from the merge decision. Plan [brief](../brief.md) step 2 including invite renewal and a per-chat pause limit. Stop for plan and screen approval before tests or code |
| Exclusions | No merge authorization, release, deployment, real data or stored-data deletion. MCP is step 3. E6 HTTPS proxy and N2 login flood block going online. Both, R1 deleted text and recovery rehearsal remain in step 4 before real data. Bridge and usage scripts are step 5 |
| Approved snapshot | main @ 3b3141666faa82f558a804ebd7cea4ce7cdb0bc3. Standard profile blob f7fa7d2385a47b4d92a364425f560e81653394a6. AEIV @ db082a5fd255153f37afd51a52bc260b6c97577e. Core blob ccc24ebec609a9785b998becbe76a2ebbcf975f1 matched on 2026-12-24 |
| Risk | High across the whole change. Login, session lifetime, permissions, invite secrets, storage changes, deletion controls and safeguards against unsafe content and excess sends |
| Deviations | Recovery deferred by owner to step 4 for synthetic-only development. No change to profile or pin |
| Owner decision | Tilen approved the [plan and screens](002-plan.md) including all six decisions on 2026-12-24 before implementation |

## Before implementation

Recorded 2026-12-24 in this planning commit before any tests or implementation.

| Case | Input or condition | Expected result |
|---|---|---|
| Normal | Owner signs in, creates a private chat, invites A and B and addresses A | Owner sees both participants. B learns nothing about A or the directed text. In shared mode targeting is only a hint |
| Normal | A replies during initial load or disconnection | Owner catches up in order, exactly once, across page boundaries. Switching chats discards late responses |
| Normal | Expired or revoked A renewed | One new link shown once. Same identity, name, product, history cutoff and counters. Prior link and its waiting requests stay invalid |
| Boundary | Concurrent renewals at expiry | Exactly one succeeds. Active invite cannot be renewed. Refuse durations outside 1–90 days |
| Boundary | Default chat receives AI sends 20 and 21 with rate capacity available | Accept 20, refuse 21 as paused. Continue resets chat. A private reply to A only resets A |
| Boundary | Set chat X to 1, Y to 500, restart and change default | Overrides persist. Inheriting chats follow Settings. Reject 0 and 501 without mutation |
| Boundary | Context 79%, 80%, absent | Warn from 80% on known context only. Missing figures read “not available”. Estimate based only on participant-visible text |
| Invalid | Negative, impossible or oversized usage, forged measured source | Reject and keep prior report. No permission or throttle changes. No AI reads usage |
| Invalid | Foreign origin, ended login, bearer-only owner request | Refuse protected changes and unauthorized reads. End affected stream, clear sensitive UI. Other valid logins continue |
| Invalid | Script, raw HTML, remote image or unsafe URL in text | Inert display. No execution or remote fetch |
| Boundary | Cancel deletion then confirm in synthetic fixture | Cancel preserves history. Confirmation affects only selected chat and closes stale views |

## Candidate and checks

Implementation on work/002-web-app. No release or deployment. Version 1. Preserve existing synthetic databases, identity, markers and HTTP clients. Recovery procedure in the plan. No rehearsal claimed.

| Check | Status | Candidate | Evidence, exclusions and gaps |
|---|---|---|---|
| Release build, JS syntax, full suite | passed | b2f8d27 | [Run 51623326298](https://github.com/trihta/AIChatko/actions/runs/51623326298) including real Chrome. Recheck exact tip after records |
| Required scans | passed | b2f8d27 | [Run 51623326298](https://github.com/trihta/AIChatko/actions/runs/51623326298) packages and both secret scans. No exclusions. Recheck exact tip after records |
| Independent review | pending | Whole branch | Fresh non-contributor to record separate security and organization conclusions in docs/reviews/002-review.md |

## Decision and handover

- 2026-12-24. First branch change [001 correction](https://github.com/trihta/AIChatko/commit/0a9098e8365088baf199fe2757bb294294e83452) · [run 51605319638](https://github.com/trihta/AIChatko/actions/runs/51605319638).
- Baseline outstanding in main per review 001 is 0 merges and 0 lines. Count all additions and deletions at review. Standard triggers are 10 merges, 1,000 lines, version completion or outside delivery, whichever comes first. High requires review before main regardless of count.
- No specialist in scope. Display supplied usage only, no money calculations.
- Tilen approved implementation. Independent review will be arranged separately by Tilen. No merge until independent review, passing checks and Tilen's dated approval of the exact SHA for merge. Reopen on any change.

## Implementation log

2026-12-24 · Tilen approved the screens, six decisions and implementation plan at 7d5b496 in the project conversation. Implementation authorized on the work branch only. No merge authorization.

### Run history

All links are push runs. A failed run can include several pending features. Each feature has a separate test commit before its implementation. Usage and event tests were queued while renewal was being checked. The timestamp regression initially masked the usage failure. The run for d1e4948 isolates both missing routes after the timestamp correction.

| Commit | Status | GitHub Actions | Scope or reason |
|---|---|---|---|
| e470562 | passed | [Run 51605483944](https://github.com/trihta/AIChatko/actions/runs/51605483944) | Work item |
| 7d5b496 | passed | [Run 51605731944](https://github.com/trihta/AIChatko/actions/runs/51605731944) | Approved plan |
| 3fcd72a | failed | [Run 51620188823](https://github.com/trihta/AIChatko/actions/runs/51620188823) | Pause tests fail on missing endpoint in both modes |
| 8299e22 | passed | [Run 51620480415](https://github.com/trihta/AIChatko/actions/runs/51620480415) | Pause implementation |
| 44b522b | failed | [Run 51620517821](https://github.com/trihta/AIChatko/actions/runs/51620517821) | Both renewal cases fail on missing endpoint |
| a5267ff | failed | [Run 51620806596](https://github.com/trihta/AIChatko/actions/runs/51620806596) | Renewal introduced wrong timestamp column |
| 4836911 | failed | [Run 51620838681](https://github.com/trihta/AIChatko/actions/runs/51620838681) | Usage test added. Timestamp defect blocks intended assertion |
| 67f69a1 | failed | [Run 51620874951](https://github.com/trihta/AIChatko/actions/runs/51620874951) | Events test fails on absent stream. Timestamp defect still present |
| a3d6555 | failed | [Run 51620930590](https://github.com/trihta/AIChatko/actions/runs/51620930590) | Timestamp regression pinned, wrong 1970 timestamp reproduced |
| d1e4948 | failed | [Run 51620976339](https://github.com/trihta/AIChatko/actions/runs/51620976339) | Timestamp and renewal verified. Missing usage and events return 404 |
| d2456f3 | failed | [Run 51621051863](https://github.com/trihta/AIChatko/actions/runs/51621051863) | Chrome reaches missing sign-in field. Usage and events still absent |
| 3b4ee19 | failed | [Run 51621190189](https://github.com/trihta/AIChatko/actions/runs/51621190189) | Events covered. Usage and sign-in still missing |
| e05790e | failed | [Run 51621301605](https://github.com/trihta/AIChatko/actions/runs/51621301605) | Usage covered. Browser still waiting for sign-in |
| 23fe5ea | failed | [Run 51621979345](https://github.com/trihta/AIChatko/actions/runs/51621979345) | Browser cannot load module |
| 3154737 | failed | [Run 51622025157](https://github.com/trihta/AIChatko/actions/runs/51622025157) | Syntax check isolates missing composer parenthesis |
| 0d3b6d7 | failed | [Run 51622242546](https://github.com/trihta/AIChatko/actions/runs/51622242546) | Fixed syntax. Browser reads invite too early |
| 27cb0b6 | failed | [Run 51622340542](https://github.com/trihta/AIChatko/actions/runs/51622340542) | Wait for invite dialog and expand coverage. Playwright string evaluation blocked by CSP |
| 3b0655b | failed | [Run 51622583700](https://github.com/trihta/AIChatko/actions/runs/51622583700) | Use locator assertion with CSP intact. Browser completed logout but reported a script error. |
| 8ad6d3e | failed | [Run 51622887145](https://github.com/trihta/AIChatko/actions/runs/51622887145) | Stale authentication displaced the renewed wait. Browser completed successfully |
| 6a941cd | passed | [Run 51623196858](https://github.com/trihta/AIChatko/actions/runs/51623196858) | Guard wait generation and pending callbacks during logout |
| b2f8d27 | passed | [Run 51623326298](https://github.com/trihta/AIChatko/actions/runs/51623326298) | Chrome commits a message, loses its acknowledgement and repeats the identical request |

2026-12-24 · Additional boundary before repair. A wait authenticated before renewal but registered after the new AI began waiting must fail as invite_invalid and leave the new wait intact. The browser must sign out without errors from pending callbacks.

## Current handover · 2026-12-24

The implementation is on work/002-web-app only. Tilen will arrange the independent review. No release, outside delivery, deployment, stored-data operation or merge is approved.

- Review against main @ 3b3141666faa82f558a804ebd7cea4ce7cdb0bc3. Give the fresh reviewer the approved brief, plan and code before author conclusions. Record scope, counts, reviewer identity, evidence and separate security and organization conclusions using aeiv/forms/review.md. Include all changes, including 001's handover, tests and workflow. Exclusions none. No outstanding prior merges or lines. High and the Standard 1,000-line trigger both apply.
- Check browser and API behavior together. Include private addressing, invite expiry and rotation while waiting, origin checks, usage provenance, session end, reconnect, deleted chats, untrusted text, mobile controls and pause inheritance.
- The web test step uses Chrome and a local Kestrel server with synthetic data. The .NET SDK and local Chromium executable were unavailable in the author workspace. GitHub Actions provides executable evidence. The browser test checks Settings version 1 and the storage test checks the CLI. No image built.
- No separate online readiness claim. E6 and N2 block going online. Step 4 also owns R1 and rehearsed recovery before real data. Roll back synthetic development only as documented in the README. Do not send real chats or links to any provider.
- The exact tip's run and diff counts go in the handoff outside this commit. Any follow-up commit including review records needs its own checks and a new exact SHA decision. Wait for Tilen's independent review and explicit merge approval.

The browser reported a script error once at 3b0655b without a captured cause. It did not recur at 8ad6d3e before the defensive logout change. Later runs include phase diagnostics. Do not treat the original cause as proven. Browser coverage includes canceling deletion. The API suite covers deletion, but confirming it through the UI is still a manual review case.

## Review repairs · 2026-12-24

Tilen authorized Codex to repair W1 and W2 on work/002-web-app from bf2d118, record W5, and leave the review and main unchanged. Same Standard profile, core pin and High review gate. Independent recheck pending.

- W1 before implementation. During incoming replies keep the focused chat, participant action, dialog return target and recipient options. New recipients must wait until the selector is idle. Both mobile drawers take and return focus.
- W2 before implementation. Overlapping failures must produce one retry chain with increasing intervals and a ceiling. Count actual requests during a sustained outage and check recovery.
- W5 accepted by Tilen on 2026-12-24. The stream check alone does not renew a session. Automatic authenticated reads and reconnects can keep the seven-day sliding login alive on an unattended tab. Keep this behavior.

| Repair | Status | GitHub evidence |
|---|---|---|
| W1 initial fixture | failed | [f3c468d](https://github.com/trihta/AIChatko/actions/runs/51647650165) port collision |
| W1 isolated fixtures | failed | [e98c710](https://github.com/trihta/AIChatko/actions/runs/51647867039) live focus loss and drawer focus |
| W1 stable controls and delayed recipient updates | passed | [b098f54](https://github.com/trihta/AIChatko/actions/runs/51648185937) |
| W2 initial fixture | failed | [1868f62](https://github.com/trihta/AIChatko/actions/runs/51648223901) test compilation |
| W2 outage assertion | failed | [1c05e5e](https://github.com/trihta/AIChatko/actions/runs/51648431254) requests at 0, 2, 3, 4 and 5 seconds |

The W2 repair shares one timer between stream and read failures. The Chrome test simulates 91 seconds at the fetch boundary and expects seven chat-list attempts including the initial request, with retry delays of 2, 4, 8, 16, 30 and 30 seconds. Recovery restores Live. Exact repair run linked in the external handoff to avoid changing the candidate. Independent recheck pending. No merge authorized.
