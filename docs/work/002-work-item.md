# Work item 002 · Owner web app, live updates and usage

| Field | Record |
|---|---|
| Owner, contributors, roles | Tilen owns decisions. Codex authors the plan and proposed implementation. Independent reviewer pending |
| Authority | Tilen's 2026-12-24 request on `work/002-web-app`. First correct [001](001-work-item.md) from the merge decision. Plan [brief](../brief.md) step 2 including invite renewal and a per-chat pause limit. Stop for plan and screen approval before tests or code |
| Exclusions | No merge authorization, release, deployment, real data or stored-data deletion. MCP is step 3. E6 HTTPS proxy and N2 login flood block going online. Both, R1 deleted text and recovery rehearsal remain in step 4 before real data. Bridge and usage scripts are step 5 |
| Approved snapshot | main @ 3b3141666faa82f558a804ebd7cea4ce7cdb0bc3. Standard profile blob f7fa7d2385a47b4d92a364425f560e81653394a6. AEIV @ db082a5fd255153f37afd51a52bc260b6c97577e. Core blob ccc24ebec609a9785b998becbe76a2ebbcf975f1 matched on 2026-12-24 |
| Risk | High across the whole change. Login, session lifetime, permissions, invite secrets, storage changes, deletion controls and safeguards against unsafe content and excess sends |
| Deviations | Recovery deferred by owner to step 4 for synthetic-only development. No change to profile or pin |
| Open choices | See [plan and screens](002-plan.md). Tilen to approve default inheritance, renewed history, usage scope, warning and UI before implementation |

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

Planning only. No build handed over. Target version 1. Preserve existing synthetic databases, identity, markers and HTTP clients. Recovery procedure in the plan. No rehearsal claimed.

| Check | Status | Candidate | Evidence, exclusions and gaps |
|---|---|---|---|
| Full suite | pending | Future implementation | Record each failing test commit and its GitHub run before the corresponding fix and run |
| Required scans | pending | Exact candidate | Release build, full suite, package and both secret scans. No exclusions. Link each result |
| Independent review | pending | Whole branch | Fresh non-contributor to record separate security and organization conclusions in docs/reviews/002-review.md |

## Decision and handover

- 2026-12-24. First branch change [001 correction](https://github.com/trihta/AIChatko/commit/0a9098e8365088baf199fe2757bb294294e83452) · [run 51605319638](https://github.com/trihta/AIChatko/actions/runs/51605319638).
- Baseline outstanding in main per review 001 is 0 merges and 0 lines. Count all additions and deletions at review. Standard triggers are 10 merges, 1,000 lines, version completion or outside delivery, whichever comes first. High requires review before main regardless of count.
- No specialist in scope. Display supplied usage only, no money calculations.
- Await Tilen's planning decision. No code or tests yet. After approval start with failing tests. No merge until independent review, passing checks and Tilen's dated approval of the exact SHA for merge. Reopen on any change.

## Implementation log

2026-12-24 · Tilen approved the screens, six decisions and implementation plan at 7d5b496 in the project conversation (“I do darlin”). Implementation authorized on the work branch only. Earlier planning hold lifted. No merge authorization.
