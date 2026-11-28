# Trades, step 3, part 2: the interface and the figures for the second age's trades (progress)

Branch `wt/n7-trades2-game` (worktree `build/wt/n7-trades2-game`), made from the names commit `a5f0660`; `claude/prototype-1` merged (the headwear, the icons, the board); `wt/n7-trades2` merged at `c924c80` (the rules). Brief: `trades2-build-sheet.md` "The interface", the game's side of "The figures and icons", "Tests and pictures".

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
| `LayoutFixture.Apply` | every fixture label and its parent made visible | the Trades card's labels get their texts but keep their visibility | a closed trade's line or a compact cell's name must not be forced on screen; the worst case is shown by `ShowEveryTrade` instead |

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
