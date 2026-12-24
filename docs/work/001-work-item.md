# Work item 001 · Chat service, login and AI interface

| Field | Record |
|---|---|
| Owner, contributors, roles | Owner: Tilen. Author: Claude (planning, code, tests). Reviewer: a separate AI agent, described in [review 001](../reviews/001-review.md) |
| Authorized scope | Build step 1 of [the brief](../brief.md): chat service, storage, owner login, visibility rules, limits, HTTPS API and the product setting on invites. Added by Tilen on 2026-12-24: a record per login so logout ends exactly one, required checks on GitHub named by module and business area, and a note on missing AEIV rules. Work happens on branch `work/001-chat-service` |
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

Added on 2026-12-24 for the external review and the logout decision. Their failing tests are in commit e3dcdc5, before the fixes in a515cf4. Exception: the test for the last row was written together with its fix, because it needed the new code to compile.

| Case | Input or condition | Expected result |
|---|---|---|
| Normal | Owner logs out on one of two devices | That login ends, including copies of its cookie. The other stays |
| Boundary | Invite expires during a wait, with or without hidden messages | Refused at the moment of expiry in both cases |
| Boundary | A newer wait starts while the older one has already read a page | Only the newer one delivers it |
| Invalid | Owner addresses a message to "Owner" | Refused, no AI sees it |
| Invalid | Code inside the app passes a wrong chat or mode for an AI | Ignored, the database decides |
| Invalid | Password changes between the check and the update or login | Refused with `password_changed` |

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
| Each login has a record in the new table `owner_session` | A copied cookie must end with logout (F5, E2) |
| New error code `password_changed` | External review E5: a stale request could overwrite a newer password |
| Column `history_after_seq` instead of `visible_from_seq`, new column `to_owner` | Clearer name, and AIs in shared chats can address the owner |
| More error codes than listed | Every failure has a code. Full list in the [README](../../README.md) |
| Test package Microsoft.Extensions.TimeProvider.Testing 10.11.1 | Provides the controllable clock the plan requires. Not part of the app |
| Tasks 2 to 5 share one code commit, as do tasks 6 and 7 | Their tests share one harness. Tests were committed before the code |

## Candidate and checks

Checks ran on commit `a515cf4`. Later commits on the branch change only records, the README, tests and the GitHub checks, not the app in `src/` · displayed version 1 · compatibility: first version, no earlier data · recovery: delete the branch. No users or data are affected.

| Check | Status | Candidate | Evidence, exclusions and gaps |
|---|---|---|---|
| Build, full suite, package scan, secret scan on GitHub | passed | 198b189 | [Run 51599742970](https://github.com/trihta/AIChatko/actions/runs/51599742970): 110 of 110 tests, no vulnerable packages, no leaks in files or any commit. Every later push has its own run under [Actions](https://github.com/trihta/AIChatko/actions). The run for the exact merge candidate counts |
| Full suite on GitHub | failed | c0e5242 | [Run 51599958663](https://github.com/trihta/AIChatko/actions/runs/51599958663): 109 of 110. A fault in the tests, not in the app: when one test ended, its cleanup closed the databases of all running tests. Reproduced on purpose and fixed |
| Full suite and scans on GitHub, after the fix | passed | ebbc079 | [Run 51602181645](https://github.com/trihta/AIChatko/actions/runs/51602181645): 111 of 111 tests in named areas, no vulnerable packages, no leaks |
| Full suite in the author's workspace | passed | a515cf4 | 110 of 110, three runs in a row. No stored output |
| Tests notice broken rules | passed | before 0164ff6, and a515cf4 | 28 rules, then 13 more, were broken on purpose one at a time. Each made at least one test fail. The reviewer found one more safeguard without a test, the second protection for E1. It has one now. No stored output |
| Real server | passed | 7994daa, floods at the commit before 0164ff6 | Login, invite, waiting, oversized input, shutdown in 0.1 s with one waiting AI. No secret in the log. Not repeated after the login change in a515cf4. No stored output |
| Independent review | passed | ebbc079 | Security and project organization passed, for step 1 with nothing deployed. All passes are in [review 001](../reviews/001-review.md) |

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
- Behind an HTTPS proxy the app would build `http://` links and refuse the owner's changes (E6). Step 4 must set the public address, limit accepted hosts and trust forwarded headers only from the proxy.
- Join instructions have not been tried with a real AI session.

## Decision and handover

- Outstanding: 0 unreviewed merges and 0 unreviewed lines. [Independent review](../reviews/001-review.md) completed for step 1
- Specialist approval: not required
- Decided by Tilen on 2026-12-24:
  - F5, built: logging out must not end logins on other devices. Each login has its own record, so logging out ends exactly that one, including copies of its cookie. AIs are not affected by the owner's login
  - GitHub runs the required checks on every push, so reviewers can see them and a history is kept
  - F11, for step 2: an expired or revoked invite can be renewed with a new link, keeping the AI's name and history
- Tilen approved merging exactly [75bdf144fd1314190c43ec8d264fb94aabe1d672](https://github.com/trihta/AIChatko/commit/75bdf144fd1314190c43ec8d264fb94aabe1d672) on 2026-12-24 at 15:20 Europe/Ljubljana. [GitHub run 51603211915](https://github.com/trihta/AIChatko/actions/runs/51603211915). Merged into main as [3b31416](https://github.com/trihta/AIChatko/commit/3b3141666faa82f558a804ebd7cea4ce7cdb0bc3).
- Q1 resolved in that merge decision. Tilen accepted recovery rehearsal in step 4 before any real data exists (rule 13).
- E6 (HTTPS proxy) and N2 (login flood) block going online. R1 (deleted text) also remains for step 4.
- Next safe action is to plan step 2, including F11, with synthetic data only.


## Comparison with the AEIV rules

Made on 2026-12-24 at Tilen's request, against core pin db082a5.

| Rule | Met | Note |
|---|---|---|
| 1 Start, 2 Authority, 5 Profile, 7 Unknown, 8 Protect, 11 Status | Yes | |
| 3 Scope | Corrected | GitHub checks were added before this scope was extended |
| 4 Risk | Yes | Trigger "stored-data deletion" was added after the reviewer noticed it |
| 6 Expect | Corrected, one exception | Examples for the review fixes were added late. One test was written together with its fix |
| 9 Identity | Not yet due | No build has been handed over |
| 10 Test | Corrected | Results had no links until the checks ran on GitHub |
| 12 Review | Corrected | Line counts and contributors were missing in the review record |
| 13 Decide | Yes | Approval and merge recorded above. See G8 in the [AEIV note](../aeiv-feedback.md) |
| 14 Recover | Not yet due | No users or data. Backup and a rehearsed restore belong to step 4 |
| 15 Handover | Corrected | This record was out of date at the first review |
