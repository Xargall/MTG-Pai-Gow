# Pai Gow Magic: the sources against our battle (2026-12-28)

There is no official rulebook; the format is casual and unsanctioned. Compared here:
[A] ultimateguard.com (Gaby Spartz, after Frank Karsten), [B] draftsim.com/pai-gow-mtg, [C] cardgames.social
(infinite mana), [D] mtgrocks.com/mtg-pai-gow. mtg.wiki, mtg.fandom.com and Cube Cobra refused the request.

| Point | Sources | Our battle now | Same? |
|---|---|---|---|
| Pack | one booster each | one pack of the same set each | yes |
| Piles | 5x3 with 15 cards [A]; 4 piles, rest discarded [C, D]; 2x3 + 2x4 [B, C] | 4x3, two cards stay out | yes (4-pile variant) |
| Life, mana | 5, unlimited [all] | 5, unlimited | yes |
| Hand | the whole pile, no library [all] | all three cards lie on the table | yes |
| Who starts | alternates [A, B]; loser of the last game [C] | player starts, then alternates | yes [A, B] |
| Which pile plays | random order [A, B, D]; opponent chooses [C] | player chooses after seeing one card; Kai random | own rule |
| A round | a real game of Magic with turns | turns with attack and block, played automatically | simplified |
| Blocking | normal Magic: the defender chooses | the creature opposite always blocks | own rule (lanes) |
| Card text | counts; activated abilities once per turn [A, C], optional [B, D] | only keywords and power/toughness count | **no** |
| Non-creature cards | do what they say | each gives own creatures +1 attack | **no** |
| Stalemate | draw [all] | draw | yes |
| Match | most games won [B]; first to two [C, D] | most of 4 rounds | yes [B] |
| 2-2 | draw, everybody keeps the own pack [B] | the same | yes, **changed**: remaining life used to decide |
| Stakes | winner takes both packs, by agreement [B, D] | winner takes both | yes |

## Combat
Checked against XMage (MIT), `CombatGroup.java` and `PermanentImpl.getLethalDamage`: separate first strike step,
double strike hits in both, trample assigns only lethal damage to the blocker, with deathtouch 1 is lethal, a blocked
creature stays blocked when its blocker falls. Lifelink gains the damage dealt, without an upper limit.
Not played: haste, vigilance, menace, summoning sickness, choosing blockers, vehicles needing a crew.

A creature attacks when it hurts the opponent or fells its blocker, otherwise it guards its lane.

## Numbers (5000 random matches per set, the real code, both sides random)
| | fin | fra |
|---|---|---|
| rounds that end in a draw | 6% | 6% |
| decided rounds won by the side that starts | 60% | 59% |
| matches that end in a draw | 32% | 34% |
| mini-decks without a creature | 13% | 10% |

# Existing digital versions
- Ruari-McEwan/PaiGowMTG (GitHub, JavaScript, March 2026, no licence, so no code may be copied): opens boosters and
  builds 3-card decks. Matchmaking is a stub ("Not wired yet") and there is no battle.
- Not on MTGO or Arena [B]. No finished game found in web and GitHub searches; that does not prove there is none.

# Graphics on itch.io (pages read by a sub-agent, nothing downloaded)
| Pack | Useful for | Licence on the page | May the files go into our repo? |
|---|---|---|---|
| neurovectoring.itch.io/modular-card-pack-builder-kit | 6 tabletop textures, 35 frames, icons | CC0, AI-assisted code | yes |
| squibbls.itch.io/card-backs | card backs, frames, gems; no AI | commercial use yes, no redistribution | no |
| squibbls.itch.io/fantasy-ui-pack (paid, free sample) | hearts, mana, HUD | not on the page | unknown |
| tinker-tavern.itch.io/fantasy-ui-kit-free | panels, health bar | free use, no redistribution, AI-assisted | no |
| assetsmithy.itch.io (sampler) | frames, one card back | no sharing of the files, AI-generated | no |
| harning.itch.io/dark-parchment-playing-cards | 4 playmats, wood | pixel art, does not fit; no redistribution | no |
No page listed a dedicated life counter.

## Card texts: existing templates (2026-12-28, postponed)

The user decided to leave card texts out for now. For later, there are templates for almost every card we use:

| Source | Covers fra (280) | Covers fin (306) | Form | Licence |
|---|---|---|---|---|
| Forge (`forge-gui/res/cardsfolder/`) | 280 | 304 | one small text script per card | GPL-3.0 |
| XMage (`Mage.Sets/src/mage/cards/`) | 276 | 306 | one Java class per card | MIT |

Matched by file name, basic lands left out. The 584 Forge scripts use 67 different effects. With 16 common ones (damage, destroy,
draw, pump, counters, tokens, gain/lose life, move between zones, ...) 200 cards need nothing else; 167 cards have static or
replacement effects. This counts effect names only: costs, targets, triggers and conditions are extra work.

The templates describe what a card does; the engine that carries it out would still be ours. Forge is GPL: copying its scripts into the game
would put the game under the GPL terms when it is passed on, so read there, and take code only from XMage (with its MIT notice).
