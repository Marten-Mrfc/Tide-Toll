# Trades, step 3, part 2: the interface and the figures for the second age's trades (progress)

Branch `wt/n7-trades2-game` (worktree `build/wt/n7-trades2-game`), made from the names commit `a5f0660`; `claude/prototype-1` merged (the headwear, the icons, the board); `wt/n7-trades2` merged at `c924c80` (the rules). Brief: `trades2-build-sheet.md` "The interface", the game's side of "The figures and icons", "Tests and pictures".

## The porters (the lead's decision, 10:45)

The porters never open (`TownRules.TradePorters = false`): the second age has five trades, the full card at most six lines, the villager's card at most six caps (40 units each: they fit after the word "Trade" on neither rail, so the word goes; at 1280 x 720 at 150 they narrow to 37). The porter's head, icon, names and tooltip stay wired. game-layout's fixture keeps seven lines and seven caps.

## Names missed or wrong in the simulation (for the lead)

- None missing. Everything is built on `TradeOpen`, `TradeInfo`, `SetTradeCount`, `SetVillagerTrade`, `GiveVillagerBackToTown`, `CanRaiseTrade` / `CanLowerTrade`, `VillagerView.Trade` / `.Likes`, `Town.TradeCount`, `Town.FirstAgeTrades`.
- `TradeInfo(Trade.Boat).Places` is 0 (the landing has no work places): the line's tooltip said "Work places 0 (the others are on the road)"; it now says "No work places: they carry to the landing" for a trade with no places.
- The lead's word (10:05): the porters may never open (decision about 10:45). Nothing in the game counts seven: the card, the caps, the forms and the tests all read the trades that are open; the porter's head, icon, names and tooltip stay wired. game-layout's fixture proves the worst case (seven lines, seven caps) through a test-only switch `TownHud.ShowEveryTrade`.

## Built, file by file

**The figures**

- `TownVillagers.Heads.cs`: nine head MultiMeshes: the Helpers' three hairs, the kerchief, the straw hat, the cap, and the second age's `villager-head-felthat` (shepherd, Slate felt hat), `villager-head-stocking` (weaver, Meadow stocking cap), `villager-head-fantail` (porter, Deep water fantail hood); all soft-ink copies (`SoftInk`), never the tunic's dye. `HeadOf(i, trade)` gives every trade its own head (the names commit's Helper hair for the new trades is gone). The change of head (shrink into the neck, grow out, 0.3 s; turned round half way; a fast-forward snaps) is the same code for all.
- `game-ink` (`AssetAudit.InkCheck.cs`): a new subject `villagers-six-trades` in the list with the villagers' ceiling 0.42: the game's own `TownVillagers.Figure` in the six headwears (carrier, reaper, miller with apron, shepherd, weaver, porter; the places, turns and loads of `villagers-group`).

**The Trades card** (`TownHud.Trades.cs`, `TownHud.TradesForm.cs` new, `TownHud.TradesParts.cs`, `HudZones.cs`)

- Seven lines in `TradeOrder` (carriers, reapers, millers, shepherds, weavers, porters, Helpers last); only the open trades have a line.
- `HudZones`: `TradesFullUnits(n)` = 40 + 28 n + 4 (never under 156), `TradesCompactUnits(n)` = 40 + 28 rows + 4 (two cells a row, never under 156), `PersonRoomPx` (from the zone's top to a gap of 8 above the bell and the tide: 648 units at 1080, 491 at 720, 183 at 720 with 150 percent), `TradesCompact(n)`, `TradesCard(n)`. The sheet's "244" for seven lines is 240 here (the 4 below the last line kept from step 2's 156).
- **Full form:** as step 2, the card as tall as its lines; a trade that opens fades in, the lines below slide down and the card grows downward, each over 0.2 s (eased).
- **Compact form:** two columns of cells, row by row, the Helpers' cell last; a cell is the icon, the count (right-aligned in 24) and the two pills (drawn 32 x 24, hit areas 40 x 28 inside the cell, apart from every other); no name (the tooltip starts with it). Same states, bold and muted counts, disabled pills and tooltips; the hovered cell has the band and rings its members.
- **The switch:** chosen when the card is built (a canvas or interface size change rebuilds the interface) and when the number of open trades changes; while the pointer is on the card it waits (`TradesFormWaiting`) until the pointer leaves. A change of form fades the lines out and in over 0.2 s, rearranged at the middle; the height eases over the same 0.2 s.
- The villager's card always takes the Trades card's height (`SetTradesHeights`).
- In the forms as measured: 1280 x 720 at 150 percent goes compact from five lines (the second age's landing or pasture); every other canvas keeps the full card with all seven.

**The villager's card** (`TownHud.PeopleTrade.cs`)

- A cap per open trade (up to seven). After the word "Trade" when they fit at 40; else the word goes and the caps start at the padding; else they narrow to share the line, never under 32 units (seven caps: 38 units on the 320 rail, 32 on the 272 rail). The fold, the icon and the face follow the cap's width.
- "Likes keeping sheep", "Likes weaving" for the new leanings (a like with no words falls back to the home).
- Tags ("Wenna, shepherd"), cap tooltips ("Shepherd: likes this work, +5%"), the hand-back by a click on your own cap, the hover rings: unchanged code, now with the new trades.

## Tests

- `game-trades`: `TradesTest.Age2.cs` (new) after step 2's part: a charter town, the interface at 1280 x 720 at 150 percent, the second age rung in, the pointer resting on the card while the bot plays to a fifth line: the form waits; the pointer gone, it changes over frames. Then the bot to the pasture and the weaver's cottage; at 1920 x 1080 a line per open trade in the full form and the card as tall as its lines; no line for a closed trade; hit areas; the shepherds' rings and tooltip; the porters' tooltip (only if open); plus and minus on the weavers (bold count, a villager in the stocking cap); every villager in its open trade's head, each new trade's headwear drawn, a change into a new head over frames; the villager's card at the Trades card's height with a cap per open trade (inside, apart, at least 32 units; the word "Trade" exactly when they fit after it); a click on a new trade's cap sets it, again hands it back. At the small canvas: the compact card fits its room, every cell inside with its count, hit areas 40 x 28 inside their cells and apart, a cell's tooltip names it, a cell's plus adds a shepherd; the caps narrowed. Step 2's checks (no Helper in headwear in any sampled frame, nothing in one frame, bytes per frame) run through all of it.
- `game-layout`: `LayoutRules.Trades.cs` (new): on every state and canvas the card is in the form its room asks for, ends inside its room, the villager's card has its height, lines or cells inside the card and apart, hit areas inside their line and apart; the caps inside the card, in a row, at least 32 units. The fixture runs with every trade shown (`ShowEveryTrade`: seven lines, seven caps) and fails if it has fewer than seven.
- `game-ink`: `villagers-six-trades` (above).

### Tests replaced (old assertion, new assertion, why)

| Test | Old | New | Why |
| --- | --- | --- | --- |
| `LayoutRules.Expected` "Trades" | `z.Person` (156 high) | `TradesZone`: the Person zone's top and width, the height of the card's form for the lines open | the card is as tall as its lines, compact where it does not fit |
| `LayoutRules.Expected` "Person" | the card hugging its lines inside the zone of 156 | `TradesZone` (as the Trades card) | the sheet: the villager's card takes the Trades card's height |
| `LayoutFixture` "Person/Trade" | " · Carrier" | " · Shepherd" | the longest trade on the title now |
| `LayoutFixture.Apply` | every fixture label and its parent made visible | the Trades card's labels and the word "Trade" before the caps get their texts but keep their visibility | a closed trade's line, a compact cell's name or the word the caps have taken the line from must not be forced on screen (the first run with seven caps failed "the word Trade under a cap" on all eight canvases for that reason alone); the worst case is shown by `ShowEveryTrade` instead |
| `TownVillagers.MaxHeadStep` (read by game-trades' "a head changes over several frames, never in one") | the largest change of any head's scale in a frame, every figure | the same, figures drawn on from the frame before only; a figure placed afresh after a fast-forward (`_seen` cleared, when every figure is placed anew and its head snaps by design) is left out | the second-age part fast-forwards the town (`RunBot`) while the town is changing hats; at 120 fps two heads mid-change at that moment snapped 0.13 -> 1.00 (`fresh=True` in a diagnostic print) and failed the check (0.87); a step-2 run only passed because no head happened to be mid-change at a fast-forward. Ordinary changes are still measured every frame (headstep 0.17 / 0.32 / 0.08 at 60 / 30 / 120) |

## Results, round 1 (10:20-10:25 UTC, `wt/n7-trades2` merged at `c924c80`, each timing check under the heavy-run lock, one take each)

- game build: `Build succeeded. 0 Warning(s) 0 Error(s)`
- game-trades: 60 `TRADES PASS hintframe=2264B bytes=479 caps=7x38u caps-small=7x32u tags=3 tagstarts=0.05/0.53/1.05 fps=60 villagers=28 headstep=0.17 alphastep=0.17 frames=2341`; 30 `bytes=672 caps=7x38u caps-small=7x32u ... headstep=0.32 alphastep=0.33 frames=1166`; 120 `bytes=383 ... headstep=0.08 alphastep=0.08 frames=4694`
- game-layout (before the rules merge, 09:44; to be rerun): `LAYOUT PASS ... states=36 canvases=8 checks=100093 failures=0 loud<=2 quiet<=3 made=42 notmade=6 level=28`; forms: `1920x1080@80:7f 1920x1080@100:7f 1920x1080@150:7f 1280x720@80:7f 1280x720@100:7f 1280x720@150:7c 1366x768@100:7f 2560x1440@100:7f`
- game-ink: `ASSET AUDIT PASS ... villagers-group=0.349 villagers-six-trades=0.360`
- game-river: `RIVER PASS ... boats=790 cargo=485 ... level=28 villagers=35`
- game-work-places: three `WORK PLACES PASS` (60 `sails=0.250/0.800/1.305 frames=327/60/15`)
- game-town: `TOWN PASS ... level=6 bought=50 ... staged-millers=26 ... hand=A fourth hand at the field drive=met`
- game-playthrough: `PLAY PASS charter=34.5min buys=201 paves=24 extends=14 bells=78 clicks=200 keys=107`
- game-perf: `PERF PASS` (largest frame 8200 B at 1x and 8x)
- game-motion: run 1 (10:22, load 12-17 from other builders' unlocked test runs) failed CPU gates: 60 `FAIL: enter-on-lettering: frame 87 took 6.80 ms of CPU (gate 6)`, 30 `FAIL: note-clicked: frame 146 took 7.94 ms of CPU (gate 6)`, 120 `MOTION PASS`; run 2 under the lock (10:23): `MOTION PASS ... alloc-max=5904B cpu-max=5.04ms` (60), `4.94ms` (30), `5.27ms` (120), `MOTION RATES PASS`. No allocation failure.
- game-people: `PEOPLE RATES PASS` (60 `picked=21/21 passpairs=15165 sidefails=0 flicker=0 bytes=555`)
- game-work: `WORK RATES PASS` (60 `pairs=371 ... reapers=26156 bytes=433`)
- game-save: `SAVE PASS autosave-clock=0.67/0.67s background save 10009 bytes, identical`
- game-settings: `SETTINGS PASS ... fits(2 sizes x 3 interface sizes x 4 sections)`
- game-readout: `READOUT PASS ... cost at 60 fps 27.3 us/frame (gate 50), 21 B/frame (gate 300)`

## Results, round 2 (11:22-11:40 UTC, the final simulation merged: `claude/prototype-1` at `a24225b` = `wt/n7-trades2` at `77f5224`, no porters; timing checks in two takes through `tools/with-heavy-lock.sh`)

- game build: `0 Warning(s) 0 Error(s)`
- game-trades: 60 `TRADES PASS hintframe=2264B bytes=479 caps=6x40u caps-small=6x37u tags=3 tagstarts=0.05/0.53/1.05 fps=60 villagers=28 headstep=0.17 alphastep=0.17 frames=2281`; 30 `bytes=672 ... headstep=0.32 alphastep=0.33 frames=1136`; 120 `bytes=383 ... headstep=0.08 alphastep=0.08 frames=4574`
- game-layout: `LAYOUT PASS ... states=36 canvases=8 checks=98602 failures=0 loud<=2 quiet<=3 made=42 notmade=6 level=28`; worst-case forms `1920x1080@80:7f 1920x1080@100:7f 1920x1080@150:7f 1280x720@80:7f 1280x720@100:7f 1280x720@150:7c 1366x768@100:7f 2560x1440@100:7f`. (A run at 10:38 on the porters' variant made 33 states: u32, u34, u35 not made because "the seal came first"; with the final simulation all 36 again.)
- game-river: `RIVER PASS ... fordcrossings=133 checks=350 waiting=68 boats=722 cargo=389 ... level=28 villagers=35`
- game-work-places: `WORK PLACES PASS` at 60, 30, 120 (60: `sails=0.250/0.800/1.305 frames=327/60/15`)
- game-town: `TOWN PASS ... level=6 bought=50 ...`
- game-playthrough: `PLAY PASS charter=34.5min buys=201 paves=24 extends=14 bells=78 clicks=200 keys=107`
- game-perf: `PERF PASS` (largest frame 8200 B at 1x and 8x)
- game-motion: `MOTION PASS ... alloc-max=5904B cpu-max=3.75ms` (60), `1.97ms` (30), `2.96ms` (120); `MOTION RATES PASS`
- game-people: `PEOPLE RATES PASS`; game-work: `WORK RATES PASS`
- game-save: `SAVE PASS autosave-clock=0.64/0.64s background save 10009 bytes, identical`
- game-settings: `SETTINGS PASS ... fits(2 sizes x 3 interface sizes x 4 sections)`
- game-readout: `READOUT PASS ... cost at 60 fps 25.0 us/frame (gate 50), 22 B/frame (gate 300)`
- game-ink: `ASSET AUDIT PASS ... villagers-group=0.349 villagers-six-trades=0.360` (ceiling 0.42)

The full form's count cell is 32 units (was 28) since 11:17: with the second age's two-figure counts ("10", "11") the figures stood against the minus pill (seen in the first pictures). The compact cell's count is 28 units (was 24) since 11:45, its icon at the cell's left edge so the minus's hit area starts where the icon ends (the 150 percent pictures showed "-11+" run together). After that change, under the lock (11:52-11:57): game-trades 60 `TRADES PASS ... bytes=485 caps=6x40u caps-small=6x37u ... headstep=0.17 alphastep=0.17 frames=2281`, 30 `bytes=672 ... headstep=0.32 alphastep=0.33`, 120 `bytes=383 ... headstep=0.08 alphastep=0.08`; game-layout `LAYOUT PASS ... states=36 canvases=8 checks=99860 failures=0`; the 150 percent pictures taken again (12:02). The other checks above ran before it; the change touches only the compact cells' layout, which game-trades and game-layout cover.

## Pictures (`docs/plans/n7/after2/`, JPEG quality 88, real frames)

`tools/trades-shots.sh` with `TRADES_SHOTS_ARGS=--age2=4,9` (`TradesShots.Age2.cs`; xvfb, Mobile renderer, 60 fixed fps): a charter town (seed 1, the payback bot), rung in by its key, the age's page closed by a click, the bot until the pasture and the weaver's cottage are given, the town's own mix (no count set by hand; every first hint marked seen). Each name ends `-1920x1080`, `-1280x720` or `-1280x720-150` (interface 150 percent): `t2-card` (the left column: the full card with five trades and the Helpers, the compact card at 150), `t2-card-whole`, `t2-hover-whole` (the weavers' line hovered, its members ringed), `t2-tip` (the weavers' tooltip, 2 x), `t2-villager` (the villager's card with six caps), `t2-cap-tip` (the weaver's cap's tooltip, 2 x), and the street at two moments of the second age (`a`: level 21, minute 34 of the town; `b`: level 23, minute 39): `t2-street-{a,b}-before` (the shepherds and weavers in a Helper's hair, as the names commit drew them), `-after`, `-before-close` / `-after-close` (2 x), and `t2-street-{a,b}-pair`: one frame with the carrier and the shepherd in it (the town run on until the two stood within 9 cells).

The town's own mix in the frames: moment a carriers 1, reapers 10, millers 11, shepherds 1, weavers 6, Helpers 0; moment b 1, 10, 10, 1, 8, 0.

What I saw:
- The full card at 1920 x 1080 and 1280 x 720: six lines, nothing cut, the counts right-aligned, the carriers' and shepherds' minus disabled at one member (muted pill); the card ends well above the bell. At 1280 x 720 at 150: the compact card, three rows of two cells and the Helpers' cell, inside its room above the bell; two-figure counts ("10", "11") clear of both pills since the count cells were widened (first pictures: run together with the minus pill).
- The villager's card takes the Trades card's height: with six lines at 1080 and 720 it has about 60 to 70 units of empty paper below the caps (the sheet asks for the same height; it reads as a card with room, not as a fault, but a reviewer may want a note there). Six caps without the word "Trade", the current cap dark, the liked cap's fold; the cap's tooltip "Weaver" beside the card.
- The weavers' tooltip: "Weavers make the cloth. / Members 6 / Work places 2 (the others are on the road) / ..." beside the card.
- The hover rings on the whole window: as in step 2, thin and hard to find at the whole-town view (left from step 2's review, item 11).
- The streets: straw hats, white caps and green stocking caps; the green cap reads at once at true size, also under wool and cloth. "Before" and "after" differ exactly in the weavers' and shepherds' heads (dark hair against green caps and the grey felt hat).
- The carrier and the shepherd (`t2-street-a-pair`, `-b-pair`): the carrier's light blue kerchief with its pale hem and the shepherd's slate felt hat with its narrow brim can be told apart in the 2 x frames; at true size in a crowd the felt hat is a small grey-blue disc among straw hats, found by its colour, a second look rather than a first.
- **Carrier and porter** (from the run of 10:24, before the porters were dropped; not kept): at true size on a real street I could **not** reliably tell them apart. Both are blue heads of about one size; the porter's fan shows when he is turned side-on (pushing a cart at the ferry it read), but from behind or in a queue a porter and a carrier were the same blue head. Moot now that there are no porters; if they come back, the asset builder's next step (a pale hem on the fan) is needed.
- Not mine but seen: in the whole-window frames the charter's banner still shows in the second age. It is an artefact of how the pictures are made (the charter town is adopted and rung in within frames, the banner queued at the charter shows after); in play the banner shows at the charter itself.

## Review fixes (12:10-13:25 UTC; the picture review `trades2-game-review.md` and the code review)

**Part A**

- **The ledger's last line** (review 1): the cut "Pays 54 a unit, more when filled" was the skipper's request card standing 8 units low: the town's request card slides 8 down as it fades out (`_req.Position`), and a skipper's request that took the goal section while it was down kept that offset (`TownHud.River.cs` never set the position back), so its last line stood under the section's foot, which clips. Now the skipper's card puts the content back at 0. **Why game-layout did not see it:** rule 3-text measured a label's text against the label's own box (with 2 px to spare) and never asked what clips the label; the request content's offset moves the whole box, so the label still "fitted". **New rule 3-clip** (`LayoutRules.Clip.cs`): on every state and canvas, the block of text a label draws (its lines' height placed by its alignment, its width up to its box) must lie inside its own box when it clips, and inside every ancestor that clips its children, to within half a pixel. **What it found** (first run, 843 failures): `Ledger/Purse/Next` at 1280x720@80/100/150 and 1366x768 (27 states each: Godot grows a label to its minimum height, downward, past the purse's foot), and `Shop/Body/Row*/Line2` at the same canvases (10-251 states each, the same cause at a row's foot). Both fixed: the label stands as tall as its text needs and that much higher (`TownHud.Ledger.cs`, `ShopRow.PlaceKey`). With them: `failures=0`. The skipper's card was not caught in this tour (its states u32/u35 show a skipper's request only when the town's card has just faded); the rule would catch it there.
- **The tooltip at 150** (review 10): the tooltip's paper is opaque (the card's 96 percent let the hint's words through) and it is drawn above every other part of the interface (`ZIndex` 100). game-trades asserts it on the weavers' cell at 1280x720@150: whole on the screen, the top layer.
- **Cap tooltips** (review 8): "Weaver: makes the cloth. Click to make Rohese a weaver."; the liked one adds "Rohese likes this work, +5%."; the current one "Rohese's trade, chosen by the town." or "... chosen by you. Click to give Rohese back to the town."; the Helper's "Helper: works where it pays most." game-trades asserts the sentence and the click's words.
- **The hover rings** (review 3): a straw band with a 1 px Ink line outside it, the straw at least 2.5 canvas pixels wide at every zoom and canvas and wider when close (its 0.18 model units, once that is wider on screen), set per frame through the ring's shader (no mesh rebuilt, no allocation). game-trades asserts at least 2 px with an ink line (1080: 2.7 + 1.0 px). Pictures: `t2-rings-before-*` (before) and `t2-hover-whole-*` (after), 1920x1080 and 1280x720@150.
- **Hovered cap** (review 9): its border Packed earth; the current keeps Ink and its darker paper (asserted: the hovered cap's look is "hovered", the current one's "current").
- **The orange frame** (review 6): see the report (probed in the picture run).
- **Code review 1** (the card past its room while the switch waits): the card now shows a committed set of lines. A trade that opens joins at once when the form stays; when the form must change, nothing changes while the pointer is on the card (lines, height); the new line arrives with the change; the height goes to the new form's from the change's first frame. game-trades asserts at 30, 60 and 120: while waiting the card keeps its four lines and its height in every frame, and it stays inside its room in every frame, waiting and changing (`roomend=403/425` at 60). The layout rule now counts the open trades from the town (T-lines) and checks the form against the room except while a change runs or waits.
- **Code review 2** (the charter's banner): its own kind (`KindCharter`), stale once the next age is rung in, dropped from the waiting list at the ring; a stale banner taken from the zone is not put back to wait. game-river rings in while one charter banner shows and another waits: the waiting one is gone at once, the showing one leaves eased (largest opacity step per frame within the message bound), none shows in the 20 s after the age's page.
- **Code review 3**: the fixture's Trades pass fails unless the card shows with all seven lines on screen; the villager's pass unless the card shows with seven caps.
- **Code review 4**: `MaxHeadStep` is again over every figure. `TownVillagers.PlacedAfresh` counts figures drawn before that a frame placed afresh (a fast-forward); game-trades leaves out a frame only within 6 frames after its own fast-forwards (`FastForwarded()` after each `RunBot`, `Advance`, `Adopt`) and fails if figures are placed afresh at any other time.
- **Code review 5**: the lines are rearranged in the frame their opacity reaches 0 exactly (asserted `TradesRearrangeAlpha == 0` at all three rates); every clock of the card steps at most `BookMotion.MaxStep` (1/20 s) a frame, so a slow frame delays the change and never jumps it. (`MessageQueue.Clock`'s cap is 0.5 s, which would still let a 0.2 s change happen in one frame.)
- **Code review 6**: the pills do nothing while the form changes.
- **Code review 7**: the fixture's counts are bold and two figures wide in every line and cell; rule T-count: the count's figures stand at least 3 units clear of both pills. The word "Trade" before the caps is checked where it shows: every first-age tour state with the villager's card open (four caps fit after it on both rails), e.g. u01 and u44, by rules 3-text, 3-clip and T-caps (the word never under a cap).
- **Code review 8**: `ShowEveryTrade` is internal and read-only; tests set it only through `TownHud.WithEveryTrade(...)`, which puts it back in a `finally`. The "No work places" line only for the porters. Comments corrected (`HudZones.PersonH`, `TownHud.People.cs`). One pair of numbers: `TownHud.TradeLineTop/TradeLineH` are `HudZones.TradesTop/TradesRowH`; `HudZones.TimersFromBottom` (64) for the bell, the tide and the room; the test reads `HudZones.TradesFullUnits(n)`.

### Tests replaced (correction)

The table above said `MaxHeadStep` leaves out figures placed afresh. That was a weakening and is withdrawn (code review 4): `MaxHeadStep` is over every figure as before; the test leaves out only the frames right after its own fast-forwards and fails on figures placed afresh at any other time.

**Part B: the shepherd's hat** (review 4)

- Candidates in `assets/src/models/villager-trades2.py` (`head_felthat_candidate`, palette colours only, none a tunic's; the palette has no "Timber dark" and no shade swatches, so (a) uses Wet mudflat, its darkest grey-brown that is neither a tunic's, Mud, nor Ink): (a) `villager-head-felthat-dark`: Wet mudflat with a Limewash band at the crown's foot; (b) `-limecrown`: today's Slate brim with a taller Limewash crown; (c) `-tall`: brim 0.48 with a taller Slate crown; (d, mine) `-concrete`: today's shape in Concrete, a light warm grey. Ledger rows for all four (the three not chosen marked dropped, kept for the board), `check-ledger.py` passes.
- Board `docs/plans/n7/mockup/hats-shepherd.png` (real frames, `game/tests/AssetAudit.Shepherd.cs`, `asset-audit.tscn -- --shepherd --shepherd-window=WxH --no-town`; composed by `tools/mockup/hats_shepherd.py`): today's hat and the four, at true size in 1920x1080 and 1280x720 windows on every tunic colour; beside a carrier, behind a reaper in a queue, beside a Helper's dark hair; and the 1920 frames at 2 x.
- **Chosen: (d) the Concrete felt hat.** At 1280 x 720 true size it is the only disc that is neither blue-grey (today's and (c) read as a second kerchief beside the carrier) nor dark brown ((a) reads as a Helper's hair; its band is two pixels there), and (b)'s white crown is the miller's colour. It keeps today's shape and brim, so the shepherd still differs from the reaper by size and colour, and from the miller by its brim and the missing red ring (the miller was not on the board: watch it in play).
- In the game: `TownVillagers.HeadModels` takes `villager-head-felthat-concrete`; the icon `trade-wool` is redrawn in the same light grey (`icons-trades2.py`, "stone" = Concrete) so card and figure agree.
- Checks after the change: game build `0 Error(s)`; game-ink `ASSET AUDIT PASS ... villagers-group=0.349 villagers-six-trades=0.359` (ceiling 0.42); game-trades 60 `TRADES PASS ... headstep=0.17 alphastep=0.17 frames=2521`, 30 `headstep=0.32 alphastep=0.33 frames=1256`, 120 `headstep=0.08 alphastep=0.08 frames=5054`. `t2-street-a-pair` and `-b-pair` retaken at the three sizes (the other pictures show today's hat until retaken).
