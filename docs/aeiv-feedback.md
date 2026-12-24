# Missing AEIV rules, found while building AIChatko

For the session that maintains the framework in `trihta/AEIV`. Written on 2026-12-24 against core pin `db082a5` (blob `ccc24eb`). These are proposals. Only a human changes the core or the profile, and AIChatko keeps following its pinned core until Tilen changes the pin.

G1 and G9 were requested by Tilen. G2 to G8 and G10 are suggested by the author session from what happened in work item 001.

| ID | Affects | Gap | What happened here | Proposed rule text |
|---|---|---|---|---|
| G1 | Rule 10 TEST | Checks must run and results must be linked, but nothing says where they run or what a link must show | The author ran everything in its own workspace and wrote results without links, so it did not fully follow the rule either. Tilen and the reviewers had to trust the report | "Run the required checks automatically on the shared repository for every push, with read-only access and fixed tool versions. Link the run for the exact candidate. Without a passed run there, the check is pending." |
| G2 | Rule 12 REVIEW, review form | "Independent" means only that the reviewer did not contribute | Three passes by a reviewer from the same AI provider missed a leak between private chats. An AI chosen by Tilen found it by reading | "Before High changes are first used with real data or reachable from the internet, a second reviewer from another provider, or a human, also reviews them. Record the provider of each reviewer." |
| G3 | Rule 10 TEST | A passed suite counts even if the tests cannot fail | The first reviewer broke ten behaviors without any test noticing | "For High changes, break each protected rule on purpose and record that a test fails." |
| G4 | Rule 11 STATUS | No rule for a check that fails once and then passes | One test failed once and passed about 100 times after that. The cause was never proven. Another test failed only on GitHub, on its third run, and turned out to be a real fault in the tests | "A check that fails without a code change stays failed until its cause is found, or the owner accepts it as a recorded risk. Keep the output of every failure." |
| G5 | Rules 10, 12, 13 | Recording a result in the repository creates a new commit, which is then no longer the exact candidate that was checked | Each review record moved the branch past the reviewed commit | "Commits that change only records after the checked revision keep its review valid. List the changed paths. Automatic checks still run on the final commit." |
| G6 | Rule 12 REVIEW, work item form | No rule for findings that are postponed to a later step | Login floods and HTTPS proxy handling were postponed to deployment. Only a text note keeps them from being forgotten | "A postponed finding names the action it blocks, such as deployment. The owner accepts it, and that action stays held until it is closed." |
| G7 | Rule 1 START, entry | The first baseline of a new project is not described, and the core shows no version number | The profile belonged to another project, and a wrong profile version was committed at first. The core can only be named by its hash | "For a new project, the owner commits entry, core, profile and brief as the first revision. An agent may draft them and must compare the commit with what was approved." Also add a visible version to the core |
| G8 | Rules 13, 14 | Rehearsed recovery is required for High changes to stored data, but not when, if no real data exists yet | Step 1 can delete chats. The author read the rule as due before first real use | "Before any real data exists, record that recovery is not yet due and which step rehearses it. It blocks first real use." |
| G9 | Rule 10 TEST | Names of automatic checks are not covered | A group called "Checks" said nothing about what it covers | "Name automatic checks by technical module and business area." |
| G10 | Rule 10, 13 | Nothing requires the repository to enforce the checks | GitHub reports `main` as unprotected, so a failed check does not stop a merge | "Where the platform supports it, protect main so that a change without passed checks cannot be merged." |

## Until the framework changes

AIChatko already follows G1 through [backend.yml](../.github/workflows/backend.yml). To make it binding for this project, Tilen can add this row to the settings table in `aeiv/profile.md`:

```
| Automatic checks | `.github/workflows/backend.yml` on every push. The run for the exact commit must pass before merging into main and is linked in the work item |
```

After the framework is updated: Tilen changes the core pin and `aeiv/core.md` here in one commit, and open work is checked against the new rules.
