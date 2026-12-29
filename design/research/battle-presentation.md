# Research: making the battle feel bigger (2026-12-23)

Notes, not a decision. Web claims come from search summaries; the pages were not opened.

## Visuals (proposal)
- Biggest effect first: cards lunge at each other; hit-stop (35-90 ms), shake, flash; damage numbers;
  life as 5 stones that break; skip / 2x speed.
- Then: board with two platforms (code only, current dark blue), round and match banners, card fly-in,
  sparks and rings, sounds and music.
- Later: particles per card colour (needs colour data from Scryfall), painted boards.
- ParticleSystem does not draw on a Screen Space Overlay canvas: use UI images, as `RevealFx` already does
  (it also has shake, ReduceMotion, ReduceFlashing).
- Do the hit-stop inside the coroutine, not with `Time.timeScale`.

## Audio
- Needed: hit dealt, hit taken, final hit, block, round and match stingers. Do not reuse rare/mythic.
- `Assets/Audio/music-ambient-loop.ogg` exists but nothing plays it.
- CC0 candidates (check the licence on the page before downloading):
  kenney.nl/assets/impact-sounds, kenney.nl/assets/music-jingles, kenney.nl/assets/rpg-audio,
  kenney.nl/assets/particle-pack (textures), opengameart.org/content/boss-battle-music.

## Rules
- Pai Gow Magic is an existing casual format (piles of three from a booster, 5 life): mtg.fandom.com/wiki/Pai_Gow_Magic
- Every blow in a round is identical, so the outcome is known after the first one.
- Small: The AI shows a card (or the deck) before the player chooses.
- Medium: keywords from Scryfall `keywords` (flying, first strike, lifelink, deathtouch, trample).
- Large: spell effects from `oracle_text` (pump, damage, removal, life gain, tokens). A rough pattern count
  matches 67 of 100 noncreature spells in fra and 56 of 116 in fin.
- Creature-set keyword counts (fra / fin): flying 28/30, reach 6/9, trample 10/12, deathtouch 5/5,
  first strike 2/1, lifelink 4/12.

## Tools
- Forge (GPL-3, Java) and XMage (MIT, Java) are rules engines; nothing drops into C#.
- MTGGoldfish: prices and metagame decks; no public API or playtester found in the search.
- Scryfall already gives what is needed (`keywords`, `oracle_text`, `colors`).
- WotC Fan Content Policy: free, unofficial; official page not read yet.

---

# Research: a board that feels like a TCG (2026-12-28)

Notes, not a decision. "Read" = page opened; "search" = search summary only; "own view" = judgement from our screenshots.

## What is missing on our board (own view, `battle-board/01-choice.png` and `06-skip.png`)
- Two floating panels instead of one table; the middle and the lower quarter stay empty.
- Cards are 200 px wide on a 1080 px screen: the rules text is unreadable, and the value chip covers the art.
- Attack and defense are sentences between the rows, not numbers on the cards.
- The AI has no face or place. The remaining decks and the fought ones are not visible as piles.
- All three cards lunge as one block, so no card has an opponent of its own.

## Board proposal, biggest effect first
1. One table: a shared surface with a centre line, three marked places per side facing each other.
2. Bigger cards in battle (about 300 px), art crop plus name, with attack and defense as badges in the lower corners;
   long press shows the full card.
3. The AI with portrait, name and life at the top edge, the player mirrored at the bottom.
4. Remaining mini-decks as face-down piles at the side, fought ones on a discard pile.
5. The chosen deck is dragged onto the table instead of tapped.
6. The table takes the colour of the set or of the leading deck.

## Sources on boards
- Hearthstone (search): physical, box-like UI; cards tilt when moved, a click on the board raises dust; the board holds
  at most 7 minions because more would have to be scaled down.
- UI for an online CCG (read, gamedeveloper.com, 2015): dark backdrop so the art stands out; bright buttons at the top
  centre pull the eye off the board. Our gold 1x button is such a case.
- Marvel Snap (read, developer.apple.com, 2023): one card type, three locations, six turns; characters have own animations.

## Rules
- Pai Gow Magic (read, draftsim.com/pai-gow-mtg): 5 life, infinite mana, whole pile in the opening hand, play/draw
  alternates, stalemate is a draw, winner may keep both packs. Full comparison: `pai-gow-rules.md`.
- Pack Wars (read, draftsim.com): variant "Type 4": infinite mana, but one spell per turn.
- Idea "three lanes": card 1 fights card 1 and so on; an empty lane hits the player; spells give +1/+1 to own creatures.
- Rough simulation (5000 random matches per set, Python copy of the rules, no player choice; lane rules are a sketch):

| | round draws fin / fra | rounds without damage fin / fra | match draws fin / fra |
|---|---|---|---|
| today | 10% / 11% | 4% / 6% | 12% / 11% |
| three lanes | 20% / 21% | 2% / 2% | 4% / 4% |

  So lanes do not fix a broken rule. They give each card an opponent and make card order a choice, but need a tie-break.

## Reusable code (licence read from the GitHub API)
- pipeworks-studios/CardHouse: CC0, C#/Unity. Slots, piles, drag and drop, phases. Source of ideas or single parts.
- ycarowr/UiCard: MIT, C#/Unity. Curved hand, hover, drag, drop zones. Copied code must keep the licence text.
- magefree/mage (XMage): MIT, Java. Reference for keywords; can be translated to C# with the licence text.
- Card-Forge/forge (GPL-3.0, Java), benprew/mage-go (GPL-2.0, Go): read only, do not copy code.
- Compared in code on 2026-12-28: UiCard drags through the EventSystem, like our uGUI; CardHouse uses `OnMouseDown` and
  world positions, which miss UI objects. `CardDrag.cs` adapts UiCard; grab offset and swelling follow CardHouse.

## Graphics (search only, check the licence before downloading)
- kenney.nl Fantasy UI Borders and Boardgame Pack, listed as CC0. No ready CC0 wood or stone playmat found.

## Licence note
- WotC Fan Content Policy (read by a sub-agent, not legal advice): it excludes using Wizards IP "in other games", even
  free ones, and names logos and mana symbols as not allowed. So do not assume the app is covered by it.
