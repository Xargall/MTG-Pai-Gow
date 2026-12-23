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
- Small: Kai shows a card (or the deck) before the player chooses.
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
