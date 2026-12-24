# Independent review 001

Profile main @ 885d926 · core pin db082a5 · level Standard · trigger: High-risk change before main

| Proposed candidate | Work ID | Risk | Coverage status |
|---|---|---|---|
| Branch `work/001-chat-service`, whole branch against main | [001](../work/001-work-item.md) | High | First pass at 7994daa: failed. Second pass: pending |

No merges are outstanding. No files were excluded.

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
