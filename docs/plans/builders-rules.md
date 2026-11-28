# Rules for every builder working in this repository at the same time (27 November)

Several builders work at once, each in its own git worktree under `build/wt/`, on a machine with 4 cores.

1. **Your checkout only.** Work only in the worktree you were given. Never touch `/home/user/tide-toll` itself or another worktree. Never push, never open a pull request. Commit on your branch with messages starting "Snapshot: " and the attribution lines your own session's rules give you. If a commit is refused by the permission check, do not work around it: go on and say so in your report.
2. **Never use `git stash`.** The stash is shared between all worktrees: a `git stash pop` in one checkout can apply another builder's work there (it happened on 27 November). To set work aside, commit it on your branch or copy files to a folder under your worktree's `build/`.
2a. **A fresh checkout** needs `tools/sync-assets.sh` and `godot --headless --path game --import` before the first build.
3. **The heavy-run lock.** Tests that measure time fail when the machine is busy, and picture runs slow everyone down. Before any of these, take the lock; give it back the moment the run ends:
   - timing checks: `game-perf`, `game-motion`, `game-work`, `game-playthrough`, `game-river`, `game-layout`, and any check of your own that samples frames;
   - any Godot picture run longer than two minutes; `./check` as a whole.
   - **Take it only through the helper** (since 28 November, after scripts of three builders ran on when their `mkdir` failed and then removed someone else's lock): `/home/user/tide-toll/tools/with-heavy-lock.sh <command> [args...]` waits until the lock is free, runs the command and gives the lock back however the command ends; it never removes a lock it did not take. Several commands in one take: `... with-heavy-lock.sh bash -c 'a && b'`. Do not `mkdir` or `rmdir` the lock yourself.
   - If you cannot get it, do other work and try again; wait with `python3 -c "import time; time.sleep(30)"`. Never a busy loop; foreground `sleep` is blocked.
   - **Never hold the lock more than 15 minutes in one take:** split a long run (pictures, layout at several sizes) into takes and give the lock back between them.
   - If the folder is more than **45 minutes** old (`stat -c %Y`), its holder has probably died: say so in your report, `rmdir` it and take it. (It was 25 minutes until 27 November 18:25, when a live holder's lock was taken as stale at 18:01 and two heavy runs overlapped.)
   - **Since 28 November, 15:15: the simulation's tests and every run over many seeds also go through the helper** (`dotnet test` of any kind, `bands`, `people --mix`, the proof over thousands of maps, exports). A whole check under the lock failed two timing steps while two builders' unlocked test and proof runs held the machine at a load of 7 to 9. Only building (`dotnet build`) and reading need no lock. A run that takes longer than 15 minutes (the whole simulation tests can) is the one more exception beside the whole check: say so in your report.
   - (Before that: building, the simulation's tests and short picture runs did not need the lock.) A timing failure may still be someone's load: run a failed timing check once more under the lock before you call it a failure, and report both runs.
4. **Display numbers** for xvfb are given per builder; use only yours.
5. **Never weaken a test.** A test that only fits the old look or the old rule may be replaced by the equal test for the new one; write each down (old assertion, new assertion, why). Report failures plainly, with the output.
6. **No allocation per frame** in drawing code that runs every frame; nothing changes in one frame (0.15 s or longer), at 30, 60 and 120 frames a second.
7. **Assets** are made in code by generators under `assets/src/`, each with a ledger row; `python3 tools/check-ledger.py` must pass. Nothing is fetched from the network. The style sheet is `docs/plans/n3/style-sheet.md`.
8. **Files stay under about 400 lines, one system per file** (AGENTS.md).
9. **Clock:** check it with `date -u`. Your brief gives a time to be finished by; if you see you will not make it, do the most visible things first and say plainly what is left.
