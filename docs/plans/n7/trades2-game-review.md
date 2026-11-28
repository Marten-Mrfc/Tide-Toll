# Review of the second age's trades in the game (n7 step 3, game part)

Reviewer: did not build it. Judged from the 48 real frames in `docs/plans/n7/after2/` (all kinds looked at; the whole frames and the street frames at all three sizes, the small ones cut and enlarged), against `trades2-build-sheet.md`, the layout and style sheets and `trades-game-review.md`. The builder's notes were not read. "1080", "720", "150" = 1920x1080, 1280x720, 1280x720 at interface 150 percent. Worst first. Things a still cannot show are listed at the end.

## Findings

### 1. The ledger's last line is cut off by its row, at every size (should fix; not this step's code, but the owner will see it in every frame)
Where: top-left ledger in every `-whole` frame (`t2-card-whole-*`, `t2-hover-whole-*`). The line "Pays 54 a unit, more when filled" under the request bar. At 1080 the descenders and the comma are shaved by the rule under it: it reads "Pavs 54 a unit. more when filled" (cut crop of `t2-hover-whole-1920x1080`). At 720 and 150 the line is cut in half horizontally (lower half of the letters missing). Below it the ledger has four empty ruled rows, so there is room.
Fix: give that row the full line height (same as "Loaded 0 of 369..."), or drop the empty ruled rows and let the card grow. Must not be left: it reads as a typo on the first screen.

### 2. The map tags sit on top of the things they name, and two stack on the barge (should fix)
Where: `t2-card-whole-1920x1080`, around x 1300 to 1500, y 450 to 620: "Wool 0 of 74" over the rowboat, "Flour 0 of 21, waiting" over the second boat, "Wool 0 of 99, waiting" over the barge's deck, the last two touching. At 150 (`t2-card-whole-1280x720-150`) four tags ("The ferry, at level 22", "Wool 0 of 74", "Flour 0 of 21, waiting", "Ulric, miller") are stacked on a map the size of a hand and cover the landing and the crowd at the mill; the tags are larger than the buildings. Not this step's tags, but the second age is where they pile up.
Fix: put a tag above its boat (not on the deck); when two tags would touch, drop the one farther from the pointer or the older one; at 150 show at most two at once.

### 3. The hover rings are pale straw on grass and road, hard to find, and they are the same colour for every trade (should fix)
Where: `t2-hover-whole-1920x1080`, hovering Weavers: rings round the weavers at the end of the lane (x 790, y 705), under the cart (x 905, y 640), at the mill (x 1025, y 785) and on the ford (x 1375, y 898). They are thin straw-coloured circles about 1.5 px wide; on the path and the field they nearly vanish; the weaver ring is the reaper's ring colour. At 150 (`t2-hover-whole-1280x720-150`) they are 1 px and I cannot find them without the enlarged crop. The hover is the only way to see "who are the weavers", and the figures are 3 px wide there.
Fix: ink the ring on the outside (a 1 px Ink line round the straw one), or draw it in the trade's own hat colour with an ink edge; widen it with the zoom (the same fix as asked in the first-age review, finding 11, not done).

### 4. Carrier and shepherd are the closest pair on the map; the kerchief also vanishes under a reaper's hat in a queue (should fix)
Where: `t2-street-a-pair-1920x1080` (carrier at x 570, y 85; shepherd's slate hat at x 380, y 655), `t2-street-b-pair-1920x1080` (right edge, carrier at x 780, y 80 half under a straw brim; shepherd at x 180, y 530), `t2-street-a-after-close-1920x1080` (shepherd at x 80, y 305).
True size: the shepherd's slate hat is a blue-grey disc with ink rim; the carrier's kerchief is a light-blue cap. Alone, on the road, they are told apart by size (the hat is wider) and shade (slate darker). In a queue, in shadow, or at 720 they are both "a bluish head" and I would mistake one for the other (`t2-street-a-pair-1280x720`: the hat at x 410, y 478 is a blue-grey blob, the carrier at x 555, y 95 a smaller light-blue one). The straw hat and the slate hat are the same shape (round brim), only the colour differs. In the street-b pair the carrier's head is covered by the reaper's brim in front of it: a carrier in a queue behind a reaper is invisible.
Fix: give the slate hat a visible crown (a darker, smaller inner disc, or a Brick/Thatch band like the straw hat's but in Soot brick) so it is "a hat with a crown" not "a disc"; or make the brim 10 to 15 percent narrower than the straw hat's. Check the pair again at 720.

### 5. The weaver's green cap on a green tunic loses its head; the pointed tip saves it, but only from above (may)
Where: `t2-street-b-after-close-1920x1080` (the two left weavers, x 255 and 330, y 200 to 250: green cap, Cast-iron green tunic); also `t2-street-b-pair-1920x1080` (x 790, y 150). The cap is the style sheet's green and so is one of the five tunic colours: on that tunic the head and the shoulders are one green mass. The long tip, hanging to the side, and the ink rim still give a pointed shape no other trade has, so the weaver is the most readable new trade at true size (`t2-street-b-after-1920x1080`: the queue of weavers at the bridge reads at once as weavers). On a Cast-iron green tunic the cap is only told by the point.
Fix: not needed for merge. If cheap: use the Leaf-light end of the green for the cap (lighter than the tunic) or give the cap a Limewash bobble (the icon already has one).

### 6. A miller's white cap against white loads (flour, wool) (may)
Where: `t2-street-b-pair-1920x1080` (left: wool bales behind a straw hat; right: wool bales beside the weaver), `t2-street-a-after-close-1920x1080` (miller at x 565, y 370 with a white sack at its side and the sail). The white cap is the same Limewash as flour and wool, so a miller carrying flour or standing by a wool cart loses the cap. The cap's red band, drawn on the icon, I could not make out at true size on the map. Under the sacks of the carriers (grain, straw colour) the caps read well.
Fix: may; ask for the Brick band to be raised so it shows from above, as the previous review asked.

### 7. The villager's card has a 60 to 70 px empty paper under the caps (may)
Where: `t2-villager-1920x1080` (card 244 high, content ends at y 265 of 330), `t2-villager-1280x720-150` (about 30 px empty). The empty paper is the result of sharing the full Trades card's height (the build sheet asked for it, so the card never moves anything); it reads as unfinished, not as wrong.
Fix: either leave it (the sheet's choice) or set the line spacing wider and centre the caps row vertically; do not fill it with more text. May.

### 8. The cap tooltips are one bare word (should fix, small)
Where: `t2-cap-tip-1920x1080`, `t2-cap-tip-1280x720-150`: the hovered cap says only "Weaver" in a box much wider than the word at 150. The Trades-line tooltip ("Weavers make the cloth. Members 6. ...") is good, so the cap is the poorer cousin; the previous review asked for a one-line sentence on the Helper cap and the cap sentence for each trade. The card cannot say what the hat does.
Fix: "Weaver: makes the cloth." and so on with the same sentences as the line tooltips; the Helper cap "Helper: works where it pays most".

### 9. The current cap and the hovered cap look alike at 150 (may)
Where: `t2-cap-tip-1280x720-150`: the current (Reaper) cap has the dark border and grey paper, the hovered (Weaver) cap has a heavy ink border too; the two read as two selected caps. At 1080 (`t2-villager-1920x1080`) the current cap (Miller, grey paper, ink border) is clear, and the liked cap's ink corner fold is visible (a 10-unit triangle on the Carrier cap) but at 720 it is a speck (`t2-villager-1280x720`).
Fix: the hover border one step lighter than the current one (Packed earth, not Ink); keep the fold.

### 10. The Trades tooltip at 150 is drawn over the hint line and the hint shows through it (should fix, small)
Where: `t2-tip-1280x720-150`, bottom right of the tooltip: the line "Bonus: work +16%, goods +9%" has the words "the ford for low" of the bottom hint printed through it. The tooltip box is not opaque or the hint is drawn above it. I cannot see the box's bottom edge in the frame (the picture is cut there), so I cannot say whether the tooltip is also clipped by the screen edge.
Fix: tooltips draw above the hint bar and are opaque; check the bottom edge at 150 with the weaver line.

### 11. Tooltip content: six members for two places, "away 4" (may, a design point)
Where: `t2-tip-1920x1080`: "Members 6, Work places 2 (the others are on the road), Waiting now 2, Away now 4 (at another trade's work)". It is honest and the form is the shop's. But the player learns that two thirds of the weavers are not weaving. The street (below) shows the same: there are many more people in a trade than the trade has places.
Fix: may; if the town fill is retuned this goes away. If not, one more sentence: "The others carry what they can."

### 12. Trades card, full form: fine; two small things
Where: `t2-card-1920x1080`, `t2-card-1280x720`. Six lines of 28 and the Helpers; heading in the serif, the switch right; icons at one x, names at one x, the steppers' right edge aligned with the switch's; the counts right-aligned in one column ("1", "10", "11" on one edge); disabled "−" on Carriers 1 and Shepherds 1 are the lighter pills (clearly disabled, same as the shop); the Helpers' line has no stepper (good); the card's foot has 6 to 8 px of paper under "Helpers" at 1080 (good, equal to the head). Two small things: (a) at 720 the "Town fills trades" caption and the muted counts are light grey, as in the first-age review, and still readable; (b) all counts are the same weight and grey (nothing bold), so the "bold = you set it" rule can not be checked from these frames, and I cannot tell whether the "+" on every line being enabled with 0 Helpers is right (what does "+" take from?). Say in the notes which.

### 13. Trades card, compact form (150): works; a name-free reader is helped by the colours, not the shapes (may)
Where: `t2-card-1280x720-150`. Two columns of three cells, icon, minus, count, plus; reading order across (carrier, reaper / miller, shepherd / weaver, helper) is the full card's order, so it is easy to learn; the Helpers' cell is last and has no pills; same hit sizes (the pills are 28 px round, readable). The card is 183 high with 40 px of empty paper at the foot, so it could have a slightly larger gap between rows. Without names: the icons differ by hat colour (blue / straw / white-red / slate / green / grey) and, enlarged, by hat shape; at 24 px in the card the carrier and the miller icons are both "a cap with a side peak" (blue vs white-red), and the carrier and the shepherd are both blue (cap vs round hat). The icons work as a pair with the tooltip, not alone. Nothing is cut or overlapping.

### 14. Trade icons (answer to question 2) 
Where: `icons1080.png` (cut and enlarged from `t2-card-whole-1920x1080`), the caps in `t2-villager-1920x1080`. At the size drawn (24 px) the six are told apart; closest pairs: carrier and miller (both a cap with a side peak, the carrier's turned backwards), reaper and shepherd (both a round brim, straw and wide vs slate and narrow; the shepherd's brim is about 70 percent of the reaper's), carrier and shepherd (blue family). The weaver's cap with the bobble and the Helper's grey hood are the clearest. The Helper's grey hair is also the only grey icon: good. These are small and the card's names carry them; fine to merge.

### 15. Figures at true size (answer to question 1)
Where: `t2-street-a-after-1920x1080`, `t2-street-b-after-1920x1080`, the pair frames.
- Straw hat (reaper): read at once, alone, in a queue, under a load; the biggest brim.
- White cap (miller): reads as "a white dot" at the play view; fine against the Helper's hair and the green and straw hats; lost against white loads (6).
- Green cap (weaver): the best of the new ones, because of the point; weaker on a green tunic (5).
- Slate hat (shepherd): reads as a hat, not as a straw hat; confusable with the carrier in a queue (4).
- Blue kerchief (carrier): small; readable alone, hidden behind a reaper in front (4).
- Helper (bare hair): only seen in the `before` frames (the five weavers at the bridge in `t2-street-b-before-1920x1080` have dark brown heads); all five are clear against the green weavers in `after`. No Helper in any `after` frame (Helpers 0).
Against the style sheet: the weaver's green is the sheet's Cast-iron green and the slate is Slate roof, both on the palette; the sheet says a hat's colour must not be a tunic's, and Cast-iron green is a tunic colour (5). A hat is "part of the figure's silhouette" and shapes are chunky: the new hats keep the weight of the old (no inner lines). I see no off-palette colour. The ledger row and ink-group check I cannot judge from pictures.

### 16. The streets as a whole (answer to question 7)
Where: `t2-street-a-after-1920x1080` against `-before-`, `t2-street-b-after` against `-before-`.
Street b (the bridge queue, wool and cloth) now reads as people with trades: the weavers' queue is plain, and it is a clear improvement on five brown heads. Street a (the crossing at the mill) is almost the same picture before and after: a queue of white caps and straw hats, with one weaver and one shepherd in it. The mix on the card is carriers 1, reapers 10, millers 11, shepherds 1, weavers 6 (29 villagers): 21 of 29 are reapers or millers, and a town that has been asked for 369 wool has one shepherd. So the second age still reads as "reapers and millers" at the mill, and the new trades only show at the ford. This is the town fill, not the drawing: the new hats are right, the numbers are not yet. Also: loads on the road look right for each trade (wool bales, sheaves, sacks).
Fix: not a drawing fix; ask the sim builder to show the mix per age in the notes (the 40 percent ceiling is met, 11 of 29 is 38 percent, only just), and say how many shepherds the pasture really needs.

### 17. Things on screen not built in this step (answer to question 6)
- Ledger line cut: finding 1.
- Tags on boats: finding 2.
- The shop at 150 says "3 more below" with the Flour price row and the Cloth rows hidden; shop and its rows are aligned and none is cut at 1080 and 720 (`t2-card-whole-1920x1080`: "Later: Flour price at level 22 . +1 more" is the foot). Fine.
- Banner at the top: "The charter" at 1080 and 720 is one line and centred; at 150 it wraps to two lines and fits its box with a little air (`t2-card-whole-1280x720-150`): fine.
- A small orange two-bar marker (x 430, y 418 at 1080; x 323, y 285 at 720) left of the first cottage, and a round brown thing at the right edge of the pasture (x 1573, y 487 at 1080): I cannot say what they are from the picture; they look like plot or fence markers. Flagging only.
- The book's binding (brown stitching) shows between the left cards at 150 (x 70 to 160, y 410 to 720 in `t2-card-whole-1280x720-150`): by design, I take it; the cards overlap the binding at the left edge, which looks tight but intended.
- Nothing else overlaps, is cut or misaligned: the ledger, Trades card, bell and tide cards stack with equal 10-unit gaps at all three sizes.

## What is good and should not be touched
- The Trades card in both forms: grid, stepper, icons and the order of the compact cells (reading across gives the same order as the full card and the caps).
- The weaver's cap: the point makes it the clearest new hat; the weaver queue at the bridge (`t2-street-b-after-*`) is the best picture of the step.
- The villager's card: title "Name . Miller", the six caps in one order with the card, the current cap's dark paper, the liked cap's fold.
- The line tooltip: a sentence, then the facts, beside the card at all sizes (except finding 10's overlap at 150).
- The six icons' family and the Helper's grey: told apart at 24 px.
- The card's foot and height: the villager's card takes the Trades card's rectangle and nothing moves.

## Must fix before merge
None of the above blocks the merge by itself: no frame shows a feature wrong, a cut word inside this step's own card, or an overlap between this step's pieces. Findings 1, 4, 8 and 10 are the ones to do first (the ledger line, the slate hat's crown, the cap sentences, the tooltip over the hint).

## What a still cannot show (to watch in play)
- Hat changes per minute and whether a villager pops into another hat while its card is open (the 0.3 s head swap); the switch between full and compact (the sheet says only when the canvas or the number of open trades changes).
- Whether "+" with 0 Helpers is really enabled and what it takes.
- The compact form at 150 when a 7th line opens (only six trades are open in these frames).
- The tooltip's bottom edge at 150 (finding 10).
- Whether a carrier's kerchief stays hidden behind the reaper in front of it in a real queue (finding 4: a single frame).
