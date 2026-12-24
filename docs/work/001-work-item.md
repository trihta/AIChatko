# Work item 001 · Chat service, login and AI interface

| Field | Record |
|---|---|
| Owner, contributors, roles | Owner: Tilen. Author: Claude (planning, code, tests). Reviewer: a separate AI agent, described in [review 001](../reviews/001-review.md) |
| Authorized scope | Build step 1 of [the brief](../brief.md): chat service, storage, owner login, visibility rules, limits, HTTPS API and the product setting on invites. Work happens on branch `work/001-chat-service` |
| Exclusions | Web pages and live updates, usage figures, MCP, Docker and deployment, backup, Ollama bridge, usage scripts. No merge into main, deployment or real data |
| Approval reference | Tilen approved the brief and profile in the project conversation on 2026-12-24 and committed them as 885d926. Tilen approved the plan and its seven decisions on 2026-12-24 at 09:42 |
| Approved profile revision | main @ 885d9269f491bbf181a904e081edc3825c692a6f |
| Core pin | trihta/AEIV @ db082a5fd255153f37afd51a52bc260b6c97577e. Local core blob ccc24ebec609a9785b998becbe76a2ebbcf975f1 equals the pinned blob. Checked 2026-12-24 |
| Review level | Standard |
| Change risk | **High.** Triggers: authentication, permissions, secret handling, external data destinations, stored-data deletion. Independent review is required before main |
| Related changes | Build steps 2 to 5 depend on this one |
| Deviations and reasons | See "Deviations" below |
| Open questions | None blocking. Additions made by the author are listed in the plan for Tilen's approval |

## Before implementation

Recorded 2026-12-24, before any code exists. The commit that adds this file is the evidence of order.

| Case | Input or condition | Expected result |
|---|---|---|
| Normal | AI A posts in a shared chat | Owner and AI B receive it |
| Normal | AI A posts in a private chat | Only the owner and A can read it |
| Normal | Owner addresses AI A in a private chat | A receives it, B does not |
| Normal | AI waits and the owner writes meanwhile | The waiting request returns the message at once |
| Boundary | Nothing arrives for 25 seconds | Empty result with the same position marker |
| Boundary | Same send repeated with the same ID | One stored message, same reply both times |
| Boundary | 20th, then 21st AI message in a row | 20th accepted, 21st refused as "paused" |
| Boundary | Message of 32,768 bytes, then 32,769 | First accepted, second refused |
| Boundary | App restarts | Messages remain and an AI continues from its earlier marker |
| Boundary | 20th, then 21st send within a minute, with the pause limit raised | 20th accepted, 21st refused as "rate limited" |
| Invalid | Unknown, expired or revoked invite | Identical refusals with no chat details |
| Invalid | Invite revoked while its AI is waiting | The wait ends in refusal and returns no messages |
| Invalid | AI calls any owner function | Refused |
| Invalid | AI uses another AI's marker | Refused, nothing revealed |
| Invalid | Wrong password repeatedly | Refused, then slowed |
| Invalid | Owner request sent from another website | Refused |

## Deviations from the plan

| Change | Reason |
|---|---|
| A newer wait ends the older one with `wait_replaced`, not an empty page | Review F7: two sessions with one invite kept ending each other without pause |
| Repeated send ID is checked before the size limit | Review F8: a retry was refused after the limit was lowered |
| An AI's own message does not end its wait | It would wake itself after every send |
| In private chats, `to` is always empty for AIs | Review F1: it hinted that others exist |
| Password checks run one at a time, with a queue of 200 and one place per address | Review F2: a login flood slowed the whole server |
| Deleting a chat overwrites its text and clears the write-ahead log | Review F6: deleted text stayed in the file |
| Stopping the app ends waiting requests with `shutting_down` | Review F10: a restart took up to 25 seconds |
| Column `history_after_seq` instead of `visible_from_seq`, new column `to_owner` | Clearer name, and AIs in shared chats can address the owner |
| More error codes than listed | Every failure has a code. Full list in the [README](../../README.md) |
| Test package Microsoft.Extensions.TimeProvider.Testing 10.11.1 | Provides the controllable clock the plan requires. Not part of the app |
| Tasks 2 to 5 share one code commit, as do tasks 6 and 7 | Their tests share one harness. Tests were committed before the code |

## Candidate and checks

Checks ran on commit `4da6d9b8d40fd6f86626c3692ce57bd62fe010ac`. Later commits on the branch change only records in `docs/` · displayed version 1 · compatibility: first version, no earlier data · recovery: delete the branch. No users or data are affected.

| Check | Status | Evidence, exclusions and gaps |
|---|---|---|
| Build | passed | 0 warnings, 0 errors |
| Full suite | passed | 100 of 100, four runs in a row |
| Tests notice broken rules | passed | 28 rules were broken on purpose, one at a time. Each made at least one test fail. The test for missed messages catches its fault in most runs, not all, because it depends on timing |
| Real server | passed | Login, invite, waiting, oversized input and shutdown (0.1 s with one waiting AI). No secret in the log |
| Vulnerable package scan | passed | No known vulnerabilities in app or tests |
| Secret scan (gitleaks 8.30.1) | passed | Files and all 24 commits scanned at 37f0a60, no leaks. A planted fake token was detected. No exclusions |
| Independent review | passed | See [review 001](../reviews/001-review.md). Security and project organization passed at 96dd2fe, for step 1 only |

**Login flood**, 2 processor cores, attackers on changing addresses:

| Attackers | Slowest logged-in request | Owner login |
|---|---|---|
| 20 | 0.003 s | 1.4 s |
| 100 | 0.002 s | about 7 s |
| 350 | 0.051 s | refused while the flood lasts |

## Known risks

- A flood larger than the queue still blocks new logins, but not existing ones. A sender with a large IPv6 block can do this alone, at about 25 tries per second. Password changes are affected too. Step 4 must limit connections before they reach the app and count larger IPv6 blocks together.
- If another program is reading the database during a deletion, the text stays in the write-ahead log until the next chat deletion or a clean shutdown. Step 4 must keep backup from causing this.
- `WaitingTests.Disconnected_client_leaves_nothing_waiting` failed once on commit f08279d. The cause was not found: about 100 later runs passed and attempts to provoke it did not succeed. Its real-time limit was raised from 1 to 15 seconds, and the helper now reports a late start clearly, which the reviewer considers the likely cause. Keep the full output if it fails again.
- Join instructions have not been tried with a real AI session.

## Decision and handover

- Outstanding: 0 unreviewed merges. Independent review is required before main, because risk is High
- Specialist approval: not required
- Decided by Tilen on 2026-12-24, to be built in step 2:
  - F5: logging out must not end logins on other devices. Each login gets its own record, so logging out ends exactly that one, including copies of its cookie. AIs are not affected by the owner's login
  - F11: an expired or revoked invite can be renewed with a new link, keeping the AI's name and history
- Owner decision: pending
- Next safe action: Tilen decides on merging the exact commit. Then plan step 2
