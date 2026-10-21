<!-- Source of truth: hive_planner bug-hunt (src/hive_planner/bug_hunt.py). Refresh with: py -3.11 -m hive_planner bug-hunt -->

---
description: Continuous bug hunt — find, fix, self-review, commit locally, repeat.
---

Execute a continuous 50-iteration bug-hunting and wiring verification loop. Deep-dive into code logic and functional issues. For each real bug, apply a minimal fix, perform your own internal agent review of the patch, commit locally when that review passes, then continue the next iteration without waiting for the user. Repeat until 50 reviewed fixes are committed, or until two consecutive search areas yield no real bug.

You do not have to stop after one bug. Pause only for that internal review, then continue. That is the intent of this script.

## Each iteration

1. Find one real functional or wiring bug: wrong result, a throw on a path the user can hit, a skipped link (UI or event never reaches the handler, or success is reported when a required step was skipped), or a dead setting. Skip style nits, drive-by refactors, and speculative guards that do not match a failure.
2. Apply the smallest fix that closes that failure. Follow this repo's theme, connectivity, and validation rules when the change touches them.
3. Self-review the patch before committing. Stop on this step. Do not commit the first draft. Simulate the user-visible behavior this code already had, including behavior the patch was not meant to change. Walk the call chain from the action that used to work through every function the patch edits, using the same inputs that used to succeed. Example: creating extra command-strip tabs must still show the overflow slider; a follow-up layout pass must not hide it. The review fails if the patch removes, skips, caches off, or permanently replaces that behavior. The review passes only when all of these hold:
   - The change matches the failure you named.
   - The simulation shows the previous behavior still happens on the path that used to perform it.
   - A test or contract covers the fix when this repo has a harness for that layer, and covers the behavior you had to keep.
   - Wiring audit: the chain from the user-visible action to the handler and the persisted or rendered result is actually called.
   - Only files for this fix are staged.
4. Commit locally with a message that says why. Do not push, open a pull request, or upload to a remote.
5. Start the next iteration immediately.

## Stop

Stop after 50 committed fixes, or after two consecutive areas with no real bug. Report the commits, what each one fixed, and any area you searched that had no bug. Do not invent work to fill the budget.
