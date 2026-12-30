# Plan: card texts in the Pai Gow battle

> **Status:** proposal, 2026-12-28. Decided by the author: Claude translates the cards; every mechanic must be known. Section 8 is decided.
> **Made with:** systems-designer (rules), lead-programmer (technique), ux-designer (screen). Catalogue: `design/research/mechanics-catalogue.md`.

## 1. Goal

A card does in the battle what its text says, as far as that makes sense with three cards, no library and no hand.
We **know** every mechanic of Magic from the start, **build** them by frequency, and the game **shows** honestly what does not count yet.

## 2. From text to effect

Every card gets one hand-checkable entry in our own short notation, written by Claude from Scryfall's Oracle text:

```
etb: damage 3 @any
spell: destroy @creature.opp ; gain 2 @you
attacks if life<=2: draw 1 @you
static: pt +1/+1 @creature.you.other
```

Why not a program that reads the text? Measured with throwaway patterns: a strict one understood 8 to 29 of 584 cards completely; a loose one
112, of which 100 were wrong or incomplete (it read "{6}{G}{G}: +4/+4" as a free bonus). XMage's classes (MIT) need XMage's whole engine.

- The **whole** text is translated, also parts that are not built yet, so a card is translated once.
- A checker refuses every word that is not in the catalogue. Each part is `built`, `not built yet` or `no effect here`.
- An entry is tied to a hash of the text; if Scryfall changes the text, the entry counts as unchecked.
- A checker finds unknown words, not wrong meanings. Against those: a second look at every card with a removal or damage effect, random samples,
  and a comparison with Forge's list of effect types per card (reading only, nothing copied: Forge is GPL).

## 3. A round

1. **Reveal.** All permanents enter at once, no summoning sickness.
2. **Opening.** The starting side resolves its lanes 1, 2, 3, then the other side: "enters" effects, instants, sorceries.
   "Until end of turn" lasts through the first turn of both sides.
3. **Turns as today:** "beginning of" triggers, (stage 3: activated abilities), attack, combat, deaths, end-step triggers.

No stack, no responses. Triggers wait in a queue and resolve one by one. A spell without a sensible target waits for the owner's next turn with one.
Each ability triggers at most 3 times per turn, and a hard limit ends any loop.

| Text | Ruling |
|---|---|
| Mana, costs, untap lands | nothing: mana is unlimited, mana costs always count as paid |
| Draw, scry, surveil, mill, search, discard, Empower Jace | nothing: no library, no hand |
| Token | first lane without an own creature; no lane free: +1/+1 counter on the last token made, otherwise the best own creature |
| Return to hand | gone for the next two turns, then back with its "enters" effect |
| Put into the library | like exile |
| Tap, stun | misses the next block, stun also the next attack |
| Equipment | on the best own creature, moves on when that falls; auras fall with it |
| X | 3 |
| Prepared | the spell face resolves once |
| Tiered | the highest tier |
| Return from the graveyard, counterspells, haste | nothing (author, 2026-12-29); a counterspell keeps +1 attack |
| Other costs | life only if 3 or more remain; sacrifice only tokens or the source; discard cannot be paid |
| Kicker, modes | paid; first mode that removes an enemy, makes a token, strengthens, gives life |
| "May" | yes, unless it only harms the own side |
| Text without any effect here | spell keeps today's +1 attack, creature fights with its values, land may stay blank |

As soon as part of a spell's text works, its +1 attack goes, otherwise removal would count twice.

**Targets.** The player chooses their own (section 8); this is the AI's rule. `Value = attack + defense left + 2 x keywords` (flying, menace, trample, first/double strike, deathtouch,
lifelink, indestructible). Example: 6/4 with menace = 12.
Damage: the player if lethal, otherwise the most valuable enemy it fells, otherwise the player. Removal: the most valuable enemy.
Help: the most valuable own creature that can attack. Ties: same lane, then left. Hexproof and similar are respected.

## 4. Stages

| Stage | Content | Our 584 cards fully handled | All of Magic |
|---|---|---|---|
| today | eight combat keywords, vehicles | 1% | 2% |
| **1 Opening** | "enters" effects, instants, sorceries; damage, removal, life, bonuses, counters; hexproof, menace, indestructible ... | 19% | 20% |
| **2 Living table** | tokens, equipment, auras, permanent bonuses, attack/dies/turn triggers, return to hand, tapping, flashback | 65% | 60% |
| **3 Specials** | activated abilities, sagas, copies, control, prevention | 97% | 94% |

"Fully handled" = every part is built or ruled as "no effect here". Computed from effect types per card (front faces), so conditions and special targets
are not in it: an upper estimate. In a hand-read sample of 97 cards, 22% had no text that means anything here, and 37 / 73 / 78% had at
least one working part after stage 1 / 2 / 3.

**Planeswalkers** (author, 2026-12-29): fights should stay quick, so their text does nothing and they count like a spell (+1 attack), as today.
Later idea: a special rule, one ability resolves once when the card enters. The coverage numbers above still count planeswalkers as buildable.

**Never:** stack and responses, library and hand, extra turns, winning by text, voting, dungeons, monarch, the Ring, day/night, planes, attractions, stickers.

## 5. Screen

- **Reading a card:** hold it 0.4 s, also while building decks (today impossible). Below the large card a panel "Im Kampf" says what it does here:
  "Beim Auslegen: 2 Schaden an der stärksten Kreatur." / "Der übrige Kartentext zählt hier nicht."
- **On the small card** one icon only when text is lost: "≈" simplified, crossed-out lines = does not count.
- **During the fight** one effect at a time: source outlined, arrow to the target, the number changes; caption between the rows.
  1.4 s, at 2x 0.7 s. A tap still skips the round. Reduce Motion: no moving arrow.
- Attack and defense on the tile change live; tokens are tiles without art.

## 6. Work steps

Each step is one commit with tests; the game stays playable after each.

1. **Done (2026-12-28).** Load Oracle text and mana value from Scryfall (card, front and back; new cache version, the collection is not touched). Also fixes today's bug: five fin cards
   count as a creature or land because of their back face.
2. Notation, catalogue as data file, checker. Claude translates 30 mixed cards; the author reads them. Then the notation is fixed.
3. **Done (2026-12-29).** `Battle.Fight` works on one table state with one `Settle` step; a fingerprint test over 5,000 rounds keeps the results.
   The event queue and temporary bonuses come with step 4, where the first effects use them.
4. Stage 1 effects; the player picks their targets, shown in the fight. **4a, rules (2026-12-29), first part done:** damage, destroy, exile, life,
   bonuses, counters, granted keywords, hexproof, indestructible. Modes, conditions, costs, counts, fight and
   entering counters followed (2026-12-29). Menace built (2026-12-30): the creature opposite may block only if a second one on its side could block too. Open: "choose one or more", the `token` verb and the rest of stage 2.
   Recruit, amass, storied and the "attacks" / "dies" triggers built (2026-12-30). Author's rulings: recruit always makes
   its 1/1 token (we have no hand); storied needs only 2 artifacts, legendaries or Sagas in the three-card deck.
   Cast triggers built (2026-12-30): every card but a land is cast once, in the opening, before its own effect.
   Creature tokens built (2026-12-30), with the ability they come with; Treasure, Food and Heartwood stay without effect.
   Phyrexia rules (author, 2026-12-30): own poison count, 3 loses the round; corrupted from 1 poison on.
   Foundations (author, 2026-12-30): cards outside boosters stay in the data but not in packs; a separate system for
   them (Secret Lair, promos) is still to be designed.
   Strixhaven rules (author, 2026-12-30): "mana spent" is the mana value; repartee counts when the spell's text can
   target a creature; infusion counts life gained since the round began; a prepared card casts its back face once.
   **4b done (2026-12-29):** the fight stops at each target, gold frames, one sentence per effect. Screenshots: production/qa/evidence/card-texts/.
5. The "Im Kampf" panel and the icons.
   Timing triggers built (2026-12-30): upkeep, beginning of combat, end step ("each" also on the other side's turn) and
   "hits". Permanent bonuses without a condition count. "Until end of turn" ends after every turn from the second on.
   A turn without an attack still counts for the round if a text changed life, poison or a creature. Where "draw a card"
   comes with a price and nothing else, the price is not paid either. "on" events built (2026-12-30): something enters (lands too, at their lane's turn in the opening; tokens), a creature
   dies, the equipped creature attacks, somebody gains life. At most 3 times each per turn. Not built: scry, surveil,
   damaged, leaves, lose-life. Activated abilities built (2026-12-30), rule approved by the author: every card on the table uses one ability once
   per ROUND, free, on its owner's turn before the attack; 5 mana or more drops out. Life costs are paid (3 must remain);
   only a non-creature may sacrifice itself; other costs (discard, sacrificing others) cannot be paid. Mana and draw
   abilities do nothing.
   Sagas built (2026-12-30) as printed: chapter I as the card enters, one more at the start of each of its owner's turns,
   sacrificed after the last one. Also built: more target filters, "up to N targets" (never an own creature for harm),
   tap (no attack or block until the turn ends), can't attack / block / be blocked, return to hand (opponent's creatures
   only, gone for the round), sacrifice (the opponent's weakest, or the card itself). Return from the graveyard built (2026-12-30): only own creatures destroyed this round, each back to its own lane if free,
   the strongest first, once a round each, "tapped" ignored. Artifacts, enchantments and permanents can be destroyed or
   exiled: the opponent's ones whose text works here, then creatures of that kind, nobody is asked.
   "+1/+1 for each ..." built as `each(S)`: counts creatures, lands, artifacts and enchantments on the table and destroyed
   creatures (14 cards moved from todo; a "*" toughness stays 1, so "power and toughness equal to" gives one toughness more).
   Conditional static bonuses work for every supported condition. Oil counters built for creatures (put, remove as an
   activation cost, enters with, counted by conditions and each()); artifacts and lands with oil stay todo, and the count is
   not shown on the tile. Also built (2026-12-30): blink (leaves and enters again, once a round), "can't be blocked by" weak, strong, flying or
   token creatures, "a creature died this turn", creatures with +1/+1 counters, base power and toughness, doubling,
   token copies, stun (like tap), "exile until this leaves" is for good, and haste, vigilance or ward no longer drop
   the keywords granted with them. Cards that give a creature a dies, combat-damage or attack ability work. Next: playtest, then the remaining todo lines (mostly one of a kind).
6. **Translated (2026-12-29):** all 597 distinct cards of fra and fin, unproofread (`hash: ?`); 153 entries contain a `todo`. Coverage report open.
   Known gap: a 0/0 creature that enters with counters is removed before its "enters" effect.
7. Simulation and playtest. Then decide on stage 2, later on stage 3.

**All sets (author, 2026-12-28):** 170 sets with 49,648 cards (reprints counted per set) can already be opened; their texts are loaded with them. Translate set by set,
fra and fin first. **New set later:** add a line to `Assets/Data/sets.txt`, run the report (unknown words, new keywords), extend the catalogue, translate, check samples.
An untranslated card stays playable as today and is marked.

## 7. Tests and risks

- One test per effect and trigger; 10,000 random rounds without crash or endless loop; report over all real cards.
- **Balance:** one removal spell takes a third of a deck; damage on cards is meant for 20 life, we have 5; the starter already wins about 60% of
  decided rounds. Simulate 5,000 matches per set: opening order, X = 2/3/4, a cap on damage to the player. Goals (guesses): starter at most 55%,
  draws at most 10% of rounds, under 10% of rounds decided in the opening.
- **Wrong translations** are the largest risk, see section 2.
- **Permanent effects that change each other** (rules section 613) grow complicated in stage 2; keep one simple order.

## 8. Decisions by the author (2026-12-29)

1. **Targets:** the player chooses the targets of their own effects after the reveal, to learn and understand the effects. The AI chooses automatically
   (rule in section 3). The fight therefore pauses and needs a target screen (steps 4 and 5).
2. **"Draw a card":** nothing, a pure draw spell keeps +1 attack.

## Sets without hand-written notes (2026-12-30)

`Core/AutoNotes.cs` translates the printed text of every other card into the same notation while the battle runs: common
sentences, triggers, activated abilities and keyword mechanics (fabricate, support, afterlife, annihilator, persist,
undying, living weapon, battle cry, exalted, riot, shroud). A paragraph counts only when all of it is understood.
Hand-written notes win where they exist. Measured on the 13 other sets cached on the dev machine (4244 cards with text):
907 have at least one effect that is played; 3900 test fights without errors. Full coverage of all sets is not reachable
with patterns alone: most remaining lines occur once.
`isd` is translated by hand like the first eight sets (254 cards, 2026-12-30, two agents, unproofread): 165 cards have
steps, against 58 from the automatic translator.
`otj` followed the same way (269 cards not covered by reuse, 2026-12-30, unproofread).
`kld`, `ogw` and `jou` as well (583 cards, unproofread).
`tor`, `mm2`, `ema` and `bbd` as well (809 cards, unproofread).
`9ed`, `clb`, `cmm` and `cmr` as well (1772 cards, unproofread): every set cached on 2026-12-30 is translated.
A hand-written entry is reused for every printing with the same name and text (`Core/NoteBook.cs`); across the other
cached sets that covers between 0 and 80 cards per set.

