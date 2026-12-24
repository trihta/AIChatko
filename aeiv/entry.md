# AEIV pilot entry

This branch is a review candidate. Reading it does not authorize implementation, a pilot session or data transfer.

In a configured project, resolve the owner-approved main revision or local snapshot independently of candidate edits. Load [profile.md](profile.md) and [core.md](core.md) from that baseline automatically. Apply the same rules to every tool. A tool without automatic file loading needs the operator to provide this entry and the approved files at session start.

Check the local core against the approved profile pin. For an offline copy, compare its Git blob ID against the independently approved inventory. The pilot core blob is `ccc24ebec609a9785b998becbe76a2ebbcf975f1`. In a Git checkout compare `git hash-object aeiv/core.md` with `git rev-parse <approved-pin>:aeiv/core.md`. A proposed change cannot supply its own trusted reference. If inputs are missing, unapproved or inconsistent, identify the gap and pause governed changes.

For changes, copy [work item](forms/work-item.md) into the profile’s work directory. Use [review](forms/review.md) in the review directory for independent verification. Record the approved snapshot and core pin. Keep evidence references safe and scoped. Never grant permissions through a profile.

For orientation-only questions no work record is needed. A fresh reviewer receives the approved requirements and candidate before seeing author conclusions.
