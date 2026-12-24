# Work item 001 · Chat service, login and AI interface

| Field | Record |
|---|---|
| Owner, contributors, roles | Owner: Tilen. Author: Claude (planning, code, tests). Reviewer: a fresh AI session that did not contribute, to be named in the review record |
| Authorized scope | Build step 1 of [the brief](../brief.md): chat service, storage, owner login, visibility rules, limits, HTTPS API and the product setting on invites. Work happens on branch `work/001-chat-service` |
| Exclusions | Web pages and live updates, usage figures, MCP, Docker and deployment, backup, Ollama bridge, usage scripts. No merge into main, deployment or real data |
| Approval reference | Tilen approved the brief and profile in the project conversation on 2026-12-24 and committed them as 885d926. Tilen approved the plan and its seven decisions on 2026-12-24 at 09:42 |
| Approved profile revision | main @ 885d9269f491bbf181a904e081edc3825c692a6f |
| Core pin | trihta/AEIV @ db082a5fd255153f37afd51a52bc260b6c97577e. Local core blob ccc24ebec609a9785b998becbe76a2ebbcf975f1 equals the pinned blob. Checked 2026-12-24 |
| Review level | Standard |
| Change risk | **High.** Triggers: authentication, permissions, secret handling, external data destinations. Independent review is required before main |
| Related changes | Build steps 2 to 5 depend on this one |
| Deviations and reasons | None |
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

## Candidate and checks

Revision: none yet · displayed version: 1 · compatibility: first version, no earlier data · recovery: delete the branch. No users or data are affected.

| Check | Status | Candidate | Evidence, exclusions and gaps |
|---|---|---|---|
| Full suite | pending | | |
| Vulnerable package scan | pending | | |
| Secret scan (gitleaks) | blocked | | Scanner cannot be installed in the author's workspace until `proxy.golang.org` is allowed |
| Independent review | pending | | |

## Decision and handover

- Outstanding: 0 unreviewed merges. Next trigger: independent review before main, because risk is High
- Specialist approval: not required
- Owner decision: pending
- Current state: plan approved, implementation in progress
- Next safe action: continue [the plan](001-plan.md) at the first unchecked task
