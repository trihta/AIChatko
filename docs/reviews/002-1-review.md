# Independent review 002.1

**Reviewed commit** `c679aa291a1cbc6b540fd4aa14c91b92199f376d` on `work/002-1-stabilization`, against `main` @ `a72a5a2650153846d7af6c40900d477b19a486e2`. The change that adds this file changes only this file.

**Result: no finding blocks the merge.** All seven addressed findings are repaired in the running app. W1 and W2 have not come back. Two test problems, W13 and W14, should be fixed first if possible, because one makes the required suite fail at random. W18 needs Tilen's decision now, although 002.1 did not cause it. This record does not authorize a merge or delivery.

Profile blob `f7fa7d2385a47b4d92a364425f560e81653394a6`, unchanged by the candidate · core pin `db082a5`, blob `ccc24ebec609a9785b998becbe76a2ebbcf975f1`, matched with `git hash-object` · level Standard · trigger: High-risk change before main · prior covered baseline: `a72a5a2`, per [review 002](002-review.md)

| Merge or proposed candidate | Work ID | Risk | Added | Deleted | Excluded paths and reason | Coverage status |
|---|---|---|---:|---:|---|---|
| `c679aa2`, 18 commits, not merged | [002.1](../work/002-1-work-item.md) | High | 875 | 77 | None | Reviewed, passed |

Outstanding in main: 0 merges and 0 lines. Proposed: 952 lines, below the single-change limit of 1,000. Version 1 is not delivered to anyone.

## Independence and coverage

- **Contributors:** Codex wrote the plan, code and tests, per the work item. Tilen owns decisions. Git cannot confirm who wrote what.
- **Reviewer:** Claude (Opus 5.6), a new session started by Tilen on 2026-12-24. It wrote no part of 002.1. Claude wrote work items 001 and 003 and review 002, so the reviewer shares a provider with those authors.
- **Order:** rules, brief, plan, review 002, code and tests came first, then most dynamic tests, then the author's work item. Commit titles and GitHub results were visible earlier.
- **Scope:** the complete difference, including README, brief and tests.
- **Method:** throwaway copies of the exact commit, SDK 10.0.405, real Chrome 159, temporary databases, synthetic data. No implementation code was changed in the project. No other branch was changed.

| Conclusion | Status | Findings and reproducible evidence | Fix and retest |
|---|---|---|---|
| Security | passed | Local use with synthetic data only. Not a clearance for going online | W18 is a separate owner decision |
| Functional correctness | passed | All seven repairs work. W15, W16 and W17 are open and do not block | See each finding |
| Project organization | passed | W13 and W14 are open and do not block | Fix the tests, no product change needed |
| AEIV compliance | passed | Scope, order, evidence and risk level hold for 002.1. W18 concerns the whole project | Owner decision |
| Compatibility with 003 | passed | Trial merge only, not a review of 003 | 003 needs its own review after integration |
| Overall merge readiness | passed | No blocking finding | Tilen's decision on the exact commit |

## The seven addressed findings

| ID | Status | Evidence at c679aa2 |
|---|---|---|
| W3 | Fixed, weak test (W13) | With the server process frozen, **Live** became **Reconnecting…** after 18 s. The baseline still said **Live** after 60 s. **Live** returned at once after thawing. While idle for 40 s there were no reads, no reconnects and no login extension |
| W4 | Fixed | Three of three full runs passed with port 5000 occupied. Two full suites at the same time had no port conflict |
| W6 | Fixed | Seven texts with NUL at the start, middle and end, and with accents and emoji, were counted and returned exactly. 20,000 messages of 4 KB with five AIs took 0.4 s, with or without NUL |
| W7 | Fixed | 150 messages, most of them heavily formatted, gave 21,340 elements. The chat opened in 1.0 s and older pages loaded in under 0.4 s |
| W9 | Fixed | All five faults from review 002 are now caught, each by a test meant for it |
| W10 | Fixed | The tests for the empty phone menu, pause notice and **New messages** button were read and passed. The last two fail when the repair is removed. See W17 for a new case |
| W12 | Mostly fixed | After a 55 s outage a selected chat appeared in 0.25 s, against 3.3 s at the baseline. Two cases remain, W15 and W16 |

### W1 and W2

| ID | Status | Evidence |
|---|---|---|
| W1 | Still fixed | The focus tests pass. Rebuilding the recipient list while it has focus makes them fail |
| W2 | Still fixed | Server stopped for 35 s: 4 chat requests. Ten clicks while offline added exactly 10 and started no second chain. The next 20 s added none. The retry times were 0, 2, 6, 14 and 30 s |

## New findings

| ID | Severity | Blocks merge | Finding |
|---|---|---|---|
| W13 | Medium | No, fix before 003 is integrated | The tests for silent connection loss pass without the repair |
| W14 | Medium | No, fix before 003 is integrated | One required test fails at random |
| W15 | Low | No | One stuck request can delay the page by about 18 seconds |
| W16 | Low | No | A new chat stays blank while a retry is waiting |
| W17 | Low | No | Three smaller interface faults |
| W18 | Owner decision | No, not caused by 002.1 | The repository is public, but the profile approves a private one |

### W13 · The tests for silent connection loss pass without the repair

- **Where:** `tests/AIChatko.Tests/LiveBrowserTests.cs`, `Silent_open_stream_expires_without_a_native_error` and `Silent_connect_attempt_is_closed_after_two_missed_beats`. The repair is at `chat.js:339`
- **Impact:** the main part of the W3 repair can be removed without a failing test. W3 is a condition for going online. The plan asks for tests of a frozen open stream and a stalled opening stream.
- **Evidence:** with the 30-second watchdog emptied, the only failure in the full suite was the random one in W14. Both named tests passed three of three more times. The running app then stayed **Live** for 60 s with a frozen server, as at the baseline.
- **Probable cause:** `connect()` now shows **Reconnecting…** straight away, and the first test never waits for **Live** before moving the clock. In both, the 15-second request limit can also fire first and close the stream.
- **Correction:** wait for **Live**, let all reads finish, then advance past 30 seconds and expect **Reconnecting…** and a closed stream. Confirm that the tests fail without the watchdog.

### W14 · One required test fails at random

- **Where:** `LiveBrowserTests.cs:177`, `Visibility_interrupts_capped_backoff_without_replaying_writes`
- **Impact:** a correct commit can fail the check that is required before every merge, and a real failure can be dismissed as chance.
- **Evidence:** 3 of 6 full runs failed here, each time only on this test, with 4 attempts instead of 5. Run alone it failed 13 of 15 times. It passed on GitHub on the exact candidate.
- **Cause:** the test counts before the last retry has settled. With a pause of 150 ms after each clock step it passed three of three times, and the retry times were right. The app is correct.
- **Correction:** wait until the expected count is reached instead of reading it once.

### W15 · One stuck request can delay the page by about 18 seconds

- **Where:** `src/AIChatko/wwwroot/chat.js:306-325` and `:42-53`
- **Impact:** only one refresh runs at a time, and a new connection or a click does not cancel a stuck one. The plan says that selecting a chat reconciles immediately.
- **Evidence:** one background read was made to hang while everything after it worked. The chat selected next appeared after 18.4 s, and the label still said **Live** just after the click. At the baseline such a read had no time limit at all, so this is still an improvement.
- **Correction:** cancel the running read when the owner selects a chat or a new connection starts. Do not cancel sends.

### W16 · A new chat stays blank while a retry is waiting

- **Where:** `chat.js:434-440`. Other completed owner actions also call `refresh()`, which does nothing during a wait
- **Impact:** the rest of W12. The server has accepted the new chat, but the page shows nothing until the next retry, at most 30 seconds later.
- **Evidence:** with the connection back during an 8-second wait, creation succeeded at once and the chat appeared after 7.5 s.
- **Correction:** call `recover()` after a successful owner action.

### W17 · Three smaller interface faults

- **New messages notice** (`chat.js:205-209`): loading older messages hides it, although an unread reply is still below.
- **Own message** (`chat.js:237-238`): when sent while reading old pages, the box empties but the message is not shown. The owner may send it again. **New messages** is visible and leads to it.
- **Timeout text** (`chat.js:44`): after 15 seconds the owner reads "signal is aborted without reason". **Retry** works.

### W18 · The repository is public, but the profile approves a private one

- **Where:** `aeiv/profile.md`, row "Development destinations": "The private repository trihta/AIChatko"
- **Impact:** open security findings, session transcripts and the design are readable by anyone. AEIV rule 8 allows project data only at approved destinations.
- **Evidence:** on 2026-12-24 GitHub reported the repository as public, and it could be cloned without signing in. The secret scans found nothing in the files or history. The transcripts were not read for personal data.
- **Correction:** Tilen either makes the repository private or changes the profile. `main` is also still unprotected (Q2 in review 001).

## Verified without findings

| Area | Result |
|---|---|
| Older-messages route | Without login 401, with an AI secret 401. Ten invalid page positions gave 400. Missing or deleted chat 404. All 173 messages were found in both directions, with another chat's messages in between |
| Page navigation | 150 random steps mixing live messages, paging, scrolling and quick chat switches, checked 30 times: no gap, duplicate, wrong chat or more than 150 messages |
| Untrusted text | Script, image, link and SVG attempts stayed as text. Nothing ran |
| Uncertain send | The answer was withheld for over 15 seconds. **Retry** used the same ID and one message was stored |
| Send IDs with NUL | The same text returned the first message. A change after the NUL was refused |
| Upgrade and return | Data from the baseline opened with login and marker kept. The database structure did not change, and the baseline could read the data again |
| Older data | The baseline stored a message starting with NUL as empty. That text is lost, as the author states |
| Fault tests | 23 faults were added one at a time. 19 were caught by a stable test and one only by the test in W14. Missed: the watchdog (W13), keeping the scroll position, which works in Chrome, and the reconnect before sending, which the one after sending makes up for |

## Compatibility with 003

Trial merge with `7907d51098d430cec630f8c06b64acba6b9dc683` in a throwaway copy:

- No text conflicts, build without warnings, 183 of 183 tests passed (148 here and 35 from 003).
- An extra test sent text with NUL through the connector and repeated it over HTTPS. One message was stored, a changed text was refused, and the other AI in the private chat saw nothing.
- 003 must still change the Settings line "unavailable until step 3", which its handover already lists.

## Checks on the exact candidate

| Check | Status | Evidence |
|---|---|---|
| Build, 148 tests, JavaScript syntax | passed | [Run 51664322585](https://github.com/trihta/AIChatko/actions/runs/51664322585): 48, 31, 28, 4 and 37 tests, none skipped |
| Package and secret scans | passed | Same run. Repeated by the reviewer: no vulnerable packages, no leaks in the files or in 97 commits |
| Full suite repeated by the reviewer | failed | 3 of 6 runs passed. The other 3 failed only on the test in W14, which is a test fault |
| Tests before repairs | passed, with W13 | [Run 51662568461](https://github.com/trihta/AIChatko/actions/runs/51662568461) failed for W3, W6, W7, W10 and W12 before their repairs, and [run 51662141359](https://github.com/trihta/AIChatko/actions/runs/51662141359) for W4. The author lists every failed run |
| Running version | passed | 1 |

Plan approval is recorded by the author from a conversation. Tilen should confirm it with the merge decision.

## Not tested

Screen readers, real phones, Safari and Firefox, an HTTPS proxy, real network loss, long-running use and real AI products. A frozen or stopped server stood in for a lost network.

## Decision and next action

- Cleared for main, once Tilen approves the exact commit: W3, W4, W6, W7, W9, W10 and W12, with the remainders in W13, W15, W16 and W17.
- Open: W13 to W18. W8 stays for step 4. The delivery hold stays.
- Before going online: E6, N2, W8 and W13. R1 and the recovery rehearsal remain in step 4.
- Next: Tilen decides on W18, on fixing W13 and W14 before or after the merge, and on merging the exact commit. If code or tests change, the new commit needs its own checks and a recheck of the change.
- Review tokens and cost: unknown.

## Follow-up, 2026-12-24

The sections above describe the first pass on `c679aa2` and stay as written.

- **Tilen's decisions:** W18 is accepted. The repository stays public because a private one runs out of GitHub build resources. W13 and W14 are to be fixed before the merge. He confirmed that he approved the 002.1 plan.
- **Merge:** he approved merging `ee2eb25`. The test fixes came after that, so the new commit needs its own approval.

| ID | Status | Evidence at `96a4ff6148657bc56d6e3495c5269f613020b17e` |
|---|---|---|
| W13 | Repaired, recheck pending | Both tests now wait until all reads finish, check that the stream is still open after 20 seconds, then expect it closed after 31. Both fail when the watchdog is emptied |
| W14 | Repaired, recheck pending | The test waits for each attempt before moving the clock. The exact count is still checked. It passed 15 of 15 times alone, against 2 of 15 before. It still fails when recovery on return is removed |
| W18 | Closed | Accepted by Tilen. The profile still says "private". Only he may change it |

- **Independence:** this reviewer wrote the two repairs in `tests/AIChatko.Tests/LiveBrowserTests.cs`, 43 lines added and 7 deleted, and cannot clear them. Someone else must recheck that commit. No product code changed, so the conclusions on the app stand.
- **Checks:** 148 tests and both scans passed, [Run 51680283383](https://github.com/trihta/AIChatko/actions/runs/51680283383). The full suite also passed five of five times in the reviewer's workspace.
- **Next:** independent recheck of `96a4ff6`, then Tilen approves the exact final commit. No merge or deployment has been made.

## Independent recheck of W13 and W14 · 2026-12-25

**Cleared for owner decision.** Codex authored the original 002.1 implementation. Claude authored the test repair. Codex did not contribute to that repair and independently rechecked only that delta. The earlier product review stands.

- Repair `96a4ff6148657bc56d6e3495c5269f613020b17e` changed only `tests/AIChatko.Tests/LiveBrowserTests.cs` (+43 −7). The [comparison from the reviewed product to the requested head](https://github.com/trihta/AIChatko/compare/c679aa291a1cbc6b540fd4aa14c91b92199f376d...8933e5b920c0a0b261fd5af187c6fa9013fdf594) contains only that test file and two records. The entire `src/` tree is identical. The change after the repair through the requested head is documentation only.
- Head `8933e5b920c0a0b261fd5af187c6fa9013fdf594` passed [run 51680519343](https://github.com/trihta/AIChatko/actions/runs/51680519343). Release build, JS syntax, all 148 tests (48 chat, 31 AI access, 28 owner, 4 storage, 37 web, zero skipped), package scan and Gitleaks directory and history scans passed.
- [Independent run 51734153404](https://github.com/trihta/AIChatko/actions/runs/51734153404) passed the same suite plus [one temporary verification harness](https://github.com/trihta/AIChatko/blob/0166ce417e207cc6133d22aa254bcdaf382cd9f0/tests/AIChatko.Tests/IndependentRecheck.cs). It exported a disposable archive, removed itself before building and checked the repair's Git blobs for the tests (`827c1885ef29f2e76eebd7d86a751ea7751b9f0b`) and chat.js (`f5cecfb812de2ccad403b67699fb220f755eb5f9`). Only that archive received the fault. The harness is removed in the commit appending this record.

| Finding | Result | Independent evidence |
|---|---|---|
| W13 | Passed | Both Silent tests passed individually with the original code. Emptying only the 30-second watchdog callback in connect() caused both to fail individually. The connecting stream stayed at readyState 0 instead of 2. The open stream stayed Live instead of showing Reconnecting. The original blob was restored and reverified. |
| W14 | Passed | 15 of 15 separate filtered dotnet test invocations passed with exactly one test selected each time. The waits precede the exact five-attempt assertion. Recovery still requires Live and zero writes. |

**Assertion scope.** No required state or count was dropped. Both silent cases check the original stream before and after the deadline, advancing 20 then 11 seconds. The open case now proves Live before the timeout. One timing tolerance is looser. Its final label check switched from an explicit 1,200 ms wait to Playwright's default assertion wait. It therefore does not certify the old 1,200 ms UI response bound. The mutation checks establish watchdog sensitivity.

**Security and organization.** Passed for the test repair. No product, permission, dependency or workflow changes. No scan exclusions. The proposed branch relative to a72a5a2 at 8933e5b totals +1,082 −77, above the 1,000-line trigger and already subject to High review. Prior coverage plus this recheck covers the product and test changes. W15–W17 remain open and nonblocking. Existing owner decisions and delivery holds stand. Tilen's exact final approval and green checks on the final revision are required before merge. No merge or deployment authorized here.
