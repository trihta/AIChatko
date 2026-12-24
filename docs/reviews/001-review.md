# Independent review 001

Profile main @ 885d926 · core pin db082a5 · level Standard · trigger: High-risk change before main

| Proposed candidate | Work ID | Risk | Coverage status |
|---|---|---|---|
| Branch `work/001-chat-service`, whole branch against main | [001](../work/001-work-item.md) | High | First pass at 7994daa: failed. Second pass at 0164ff6: security passed, organization failed. Recheck at 96dd2fe: both passed. External review at 8dbe85a: ten findings. Recheck at 198b189: security passed, organization failed. Last recheck at ebbc079: both passed |

No merges are outstanding. No files were excluded.

Unreviewed merges into main: 0, unreviewed lines in main: 0. Trigger: a High-risk change, and more than 1,000 lines in one change. The app has not been handed to anyone.

**Contributor:** Claude, the author session. **Reviewer:** a separate AI agent with a fresh context, started by the author session on 2026-12-24. It received the brief, plan and code, not the author's conclusions, and wrote none of the code. It uses the same AI provider as the author, so it may share blind spots.

## First pass, commit 7994daa

| Conclusion | Status | Reason |
|---|---|---|
| Security | failed | F1, F2 |
| Project organization | failed | F3, F4 |

| ID | Severity | Finding | Author's response |
|---|---|---|---|
| F1 | Important | `to` let a private-chat AI infer that others exist | Fixed, tested |
| F2 | Important | Logins from many addresses slowed the whole server | Fixed, tested. Larger floods: see known risks in the work item |
| F3 | Important | Records out of date, no run instructions | Fixed: README, work item, plan |
| F4 | Important | `.gitignore` could hide new files in `Data/` | Fixed |
| F5 | Minor | A copied login cookie still works after logout | Open, question for Tilen |
| F6 | Minor | Deleted text stayed in the database file | Fixed, tested |
| F7 | Minor | Two sessions on one invite kept ending each other | Fixed, tested |
| F8 | Minor | Retry refused after the size limit was lowered | Fixed, tested |
| F9 | Minor | Join instructions lacked content type and chat mode | Fixed, tested |
| F10 | Minor | Shutdown waited for waiting AIs | Fixed, tested |
| F11 | Minor | Name of a revoked AI cannot be used again | Separate code `name_taken`. Renewal is a question for Tilen |
| F12 | Minor | Invisible characters allowed in names | Fixed for names. Titles refuse line breaks only |
| F13 | Minor | Ten behaviors could break unnoticed | Tests added for all ten |

## Second pass, commit 0164ff6

| Conclusion | Status | Reason |
|---|---|---|
| Security | passed | For this step, with nothing deployed. N2 and N3 must be handled before deployment |
| Project organization | failed | N1 |

F1 to F4 and F6 to F13 were confirmed as fixed, except for the remainders below. The reviewer had no objection to leaving F5 and F11 open for this step, and asks for a decision on F5 before deployment.

| ID | Severity | Finding | Author's response |
|---|---|---|---|
| N1 | Important | Data went to an undocumented folder and Git offered its key for commit | Fixed. README steps repeated in a fresh copy, Git stays clean |
| N2 | Important before deployment | A flood of about 25 tries per second from changing addresses blocks many new logins | Open for step 4, in known risks |
| N3 | Minor | Deletion could stall for 5 seconds or leave text behind while another program reads the file | Stall fixed. The rest is open for step 4, in known risks |
| N4 | Minor | Test for missed messages depends on timing. Early check for blocked addresses was untested | Test added for the second. The first is noted in the work item |
| N5 | Minor | Some invisible characters still passed in names | Fixed, tested |
| N6 | Minor | Work item details missing | Fixed |
| N7 | Minor | Queued logins could hold large bodies in memory | Fixed, tested |
| N8 | Minor | `wait_replaced` could mislead a single AI | Wording changed |

## Final recheck, commit 96dd2fe

Limited to the changes since 0164ff6. Conclusions are for the whole branch.

| Conclusion | Status | Reason |
|---|---|---|
| Security | passed | For step 1, with nothing deployed. Not a clearance for deployment |
| Project organization | passed | N1 fixed, records are enough to continue |

| ID | Severity | Finding still open |
|---|---|---|
| N2 | Important before deployment | Login flood, for step 4 |
| R1, rest of N3 | Minor | After a deletion while another program reads the database, the text stays in the write-ahead log until the next chat deletion or a clean shutdown, and nothing reports it. For step 4: check the result, log a warning without content and retry |
| N4 | Minor | Test for missed messages depends on timing |
| F5, F11 | Minor | Decided by Tilen, to be built in step 2. See the work item |

The reviewer sees no need for another code review if only records in `docs/` change after 96dd2fe.

## External review, commit 8dbe85a

[Findings](001-independent-findings.md) recorded by Tilen on 2026-12-24 from another AI, with the [transcript of that session](001-session-transcript.md). That AI wrote no code here. Its provider is not recorded. Numbers follow the order of that table. The author tried to reproduce each finding before changing code.

| ID | Severity given | Reproduced | Response |
|---|---|---|---|
| E1 | High | Yes | Fixed. A private message addressed to "Owner" was readable by every AI. Now refused, and the visibility rule excludes it as well |
| E2 | High | Yes | Fixed. Each login has its own record, ended by logout |
| E3 | High | Yes, but only by code inside the app, not over HTTP | Fixed before MCP uses the same service. Chat, mode and product are always loaded from the database |
| E4 | Medium | Yes | Fixed. Expiry is noticed at the moment it happens, so hidden messages no longer change it. Hidden messages still cause an internal recheck that the AI cannot see |
| E5 | Medium | By a test on the new code | Fixed. A password change or login is refused if the password changed after it was checked |
| E6 | Medium | By reading | Open for step 4, which adds the HTTPS proxy. In known risks |
| E7 | Medium | Yes | Fixed. Only one of two overlapping waits can deliver a page |
| E8 | Medium | Partly | No change to the code. A page read just before a revocation can still arrive, as if it had been sent a moment earlier. A message written after the revocation is never delivered, and a new test proves it. Checking again would only shorten this moment, not remove it |
| E9 | Low | Yes, by reading | Fixed. The test compares every row and column |
| E10 | Low | Yes | Fixed. The test forces the exact moment and caught the fault in three of three runs |

## Recheck, commit 198b189

| Conclusion | Status | Reason |
|---|---|---|
| Security | passed | For step 1, with nothing deployed. E1 to E10 confirmed as described above. 60 combinations of sender, recipient and mode showed no further leak. Declining E8 is sound, and E6 may wait for step 4 but must block deployment |
| Project organization | failed | P1 |

| ID | Severity | Finding | Author's response |
|---|---|---|---|
| P1 | Important | An unreliable test made the required check fail at random | Fixed. Found at the same time through the failed GitHub run |
| P2 | Minor | The second protection for E1 had no test | Test added |
| P3 | Minor | A run that finds no tests passed | Fixed. Each area must contain tests |
| P4 | Minor | Work item wording about later commits | Fixed |

The reviewer also noted that `main` is not protected on GitHub, so a failed check does not stop a merge by itself.

## Last recheck, commit ebbc079

Security passed, project organization passed, for step 1 with nothing deployed. The app code is unchanged since 198b189. P1 to P4 are confirmed as fixed.

| ID | Severity | Still open |
|---|---|---|
| Q1 | Owner decision | Accept that recovery is rehearsed in step 4, or ask for it before merging |
| Q2 | Minor | `main` is not protected on GitHub, so check the run of the exact commit by hand |
| E6, N2 | Must be closed before deployment | HTTPS proxy, login flood |
| R1, F11 | Minor | Steps 4 and 2 |

If only records in `docs/` change after ebbc079, no further review is needed, but the GitHub run must pass.
