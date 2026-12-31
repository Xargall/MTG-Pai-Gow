# Card notation

> **Status:** draft for proofreading, 2026-12-29. Step 2 (design half) of `design/card-text-plan.md`.
> Words and stages come from `design/research/mechanics-catalogue.md`. The two open questions of plan section 8 are **not** decided here.

## 1. Grammar

### 1.1 Lines

The file is read line by line. Every line is exactly one of these:

```
line     = "" | comment | title | hash | "//" | "vanilla" | kwline | costline | ability | mode
comment  = "#" text
title    = "[" setcode "] " cardname
hash     = "hash: " ( 8 lowercase hex digits | "?" )
kwline   = "kw: " keyword { ", " keyword }
costline = "cost: " cost { "|" cost }              ; additional cost of the spell
ability  = head ": " steps
mode     = "mode" [ "(" costs ")" ] ": " steps     ; belongs to the last "choose" above it
head     = basehead { " " modifier }
basehead = "spell" | "etb" | "dies" | "etb+dies" | "attacks" | "deals" | "hits" | "upkeep" | "combat"
         | "endstep" | "static" | "act(" costs ")" | "loyalty " ("+"|"-") amount
         | "chapter " number {"," number} | "on " event " " selector
steps    = step { (" ; " | " > ") step }
step     = [ "if(" condition ") " ] [ "instead " ] [ "may " ] verb { " " argument } [ " " duration ]
costs    = cost { "," cost }
```

- `;` means "and then". `>` means "only if the step before really happened" ("If you do", "When you do").
- `instead` replaces the step before it (used together with `if(...)`).
- `//` separates the faces, as in the card text. Lines below it belong to the back face.
- Tokens of a step are separated by one space. **No spaces inside** `( )` or a selector. `"..."` and `{ ... }` count as one token.
- `{ ability }` is an ability given to a token, permanent or emblem. It holds one `ability` and is never nested.
- Split on `;` and `>` only when they have a space on both sides and are outside `{ }` and `" "` (so `>=` is safe).
- Reminder text in parentheses and ability words ("Landfall", "Diamond Dust") are not translated.

### 1.2 Markers: built, not built yet, no effect here

The markers are **not written into the entries**. The checker derives them from the Status column below, so building a stage changes no entry.

| Status in the table | Marker |
|---|---|
| `built` | built |
| `S1`, `S2`, `S3` (planned stage) | not built yet |
| `none` | no effect here |

A step gets the marker `none` if its verb or its head is `none`, or one of its costs cannot be paid (`discard`).
Otherwise it is `built` only if all its words are `built`, else `not built yet` (highest stage counts). `enters-tapped` on a land is `none`.

Two words are written by hand for text the notation cannot say:

| Word | Use | Marker |
|---|---|---|
| `todo "original text"` | means something in our battle, but has no words yet | not built yet |
| `none "original text"` | means nothing in our battle | none |

An unknown word, a wrong argument count or a `mode` without `choose` is an error with a line number.

### 1.3 Heads

| Head | Meaning | Status |
|---|---|---|
| `kw` | keyword list | per keyword |
| `cost` | additional cost of the spell | per cost |
| `spell` | instant, sorcery, spell face resolves | S1 |
| `etb` | this permanent enters | S1 |
| `dies` | this dies | S2 |
| `etb+dies` | enters or dies | S2 |
| `attacks` | this attacks | S2 |
| `deals` | this deals damage | S2 |
| `hits` | this deals combat damage to a player | S2 |
| `upkeep` | at the beginning of your upkeep | S2 |
| `combat` | at the beginning of combat on your turn | S2 |
| `endstep` | at the beginning of your end step | S2 |
| `static` | always, while this is on the table | S2 |
| `act(...)` | activated ability, costs in parentheses | S3 |
| `loyalty` | planeswalker ability | none |
| `chapter` | saga chapter | S3 |
| `on` | "whenever ...", followed by event and selector | S2 |
| `mode` | one choice of a `choose` | S1 |

| Modifier | Meaning | Status |
|---|---|---|
| `once` | triggers or activates only once each turn | S2 |
| `each` | every player's turn, not only yours | S2 |
| `each(S)` | after `pt`: the bonus once for every S | built |
| `sorcery` | activate only as a sorcery | S3 |

| Event (after `on`) | Meaning | Status |
|---|---|---|
| `enters` | something enters | S2 |
| `leaves` | something leaves the battlefield | S2 |
| `dies` | something dies | S2 |
| `attacks` | something attacks | S2 |
| `damaged` | something is dealt damage | S2 |
| `combat-damage` | is dealt combat damage | S2 |
| `noncombat-damage` | is dealt noncombat damage | S2 |
| `gain` | a player gains life | S2 |
| `lose-life` | a player loses life | S2 |
| `cast` | a spell is cast | S2 |
| `activate` | an ability is activated | S3 |
| `drawstep` | a player's draw step | none |
| `scry`, `surveil`, `discard` | a player does this | none |

### 1.4 Verbs

`N` = amount, `S` = selector.

| Verb and arguments | Meaning | Status |
|---|---|---|
| `choose N`, `choose N+` | pick N modes (`+`: N or more) | S1 |
| `damage N S` | deal damage | S1 |
| `destroy S` | destroy | S1 |
| `exile S` | exile | S1 |
| `sacrifice S` | the controller sacrifices | S1 |
| `gain N S` / `lose N S` | life | S1 |
| `pt ±N/±N S` | power/toughness bonus | S1 |
| `put KIND N S` / `remove KIND N S` | counters; KIND = `+1/+1`, `-1/-1`, `loyalty`, `stun`, `lore`, `charge` | S1 (`stun` S2, `lore` S3, `loyalty` none) |
| `grant kw,kw S` or `grant {ability} S` | give keywords or an ability | S1 (ability: S2) |
| `fight S S` | two creatures damage each other | S1 |
| `bounce S` | return to the owner's hand | S2 |
| `tuck S` | put into the library (like exile) | S2 |
| `raise S` | from graveyard or exile to the battlefield | none |
| `regrow S` | from graveyard to hand | none |
| `recruit` | 1/1 Human Soldier token (no hand here, so nothing is drawn or discarded) | built |
| `enchant(...)`, `static: ... @attached`, `forbid attack/block @attached` | good auras on the own side, harmful ones on the opponent's; fall with their creature | built |
| `flashback(...)`, `prowess` | a flashback spell casts again at its owner's first turn; prowess +1/+1 per noncreature spell | built |
| `kw: toxic(N)`, `put poison N`, `if(corrupted)` | 3 poison loses the round; corrupted = the opponent has 1 or more | built |
| `static: ... @attached`, `attach @self @it` | equipment sits on the best own creature and moves on when it falls | built |
| `mobilize N` | N damage straight to the opponent when the creature attacks (house rule) | built |
| `on cast @spell.you.second` | flurry: the second card a side casts in the opening | built |
| `proliferate` | one more counter on own creatures with +1/+1 and on opposing ones with -1/-1 | built |
| `amass TYPE N` | N +1/+1 counters on the Army, a new Army token first if there is none | built |
| `token N P/T COLOR Types ["Name"] [with=kw,kw] [{ability}]` | creature token; COLOR = letters `WUBRG` or `colorless`; the `{ability}` works for the token | built (`tapped` is ignored) |
| `token N Food` | its owner gains 3 life per Food as soon as it is made | built |
| `token N Treasure` / `Heartwood` | the predefined artifact tokens | none |
| `copy S` | token that is a copy | S3 |
| `tap S` / `untap S` | tap, untap | S2 |
| `enters-tapped` | this enters tapped | S2 |
| `attach S S` | attach the first to the second | S2 |
| `base N/N S` | set base power/toughness | S2 |
| `mult N power\|pt S` | double (2), triple (3) | S2 |
| `add-type Type S` | gets an additional creature type | S2 |
| `forbid WHAT S` | WHAT = `untap`, `attack`, `block`, `be-blocked`, `activate`, `be-countered` | S2 (`activate`, `be-countered` S3) |
| `lose-abilities S` | loses all abilities | S2 |
| `emblem {ability}` | you get an emblem | S3 |
| `control S` | gain control | S3 |
| `cancel S [unless(cost)]` | counter a spell or ability | none |
| `prevent damage S` | prevent damage | S3 |
| `transform S` | turn a double-faced card | S3 |
| `prepare S` | creature becomes prepared | S2 (proposal, see section 5) |
| `draw N S` / `discard N S` / `mill N S` | cards | none |
| `scry N` / `surveil N` | look at cards | none |
| `search "what"` | search the library, reveal or look at its top cards | none |
| `empower N` | Empower Jace | none |
| `mana SYMBOLS` | add mana; `C`, `R\|W`, `any` | none |
| `cheaper S` | costs less or more to cast or activate | none |
| `todo "..."` | see 1.2 | not built yet |
| `none "..."` | see 1.2 | none |

### 1.5 Selectors (targets)

```
selector = "@" noun { "+" noun } { "." [ "!" ] filter } [ "#" count ]
```

`+` means "or" (`@creature+planeswalker`). `!` means "not" (`.!land` = nonland). Without `#` it is exactly one. The notation says **what may be chosen**, not who chooses.

| Noun | Meaning | Status |
|---|---|---|
| `any` | any target | S1 |
| `you`, `opp` | you, opponent | S1 |
| `player` | a player | S1 |
| `self` | this card | S1 |
| `it` | what the step before (or the trigger) was about | S1 |
| `controller` | controller or owner of `it` | S1 |
| `attached` | the creature this aura or equipment is on | S2 |
| `creature` | creature | S1 |
| `planeswalker` | planeswalker | none |
| `artifact`, `enchantment`, `permanent` | as written | S2 |
| `land` | land | S2 |
| `card` | a card in a zone (needs `gy`, `hand` or `exile`) | S2 |
| `spell`, `ability` | on the stack | S3 |

| Filter | Meaning | Status |
|---|---|---|
| `you`, `opp` | controlled or owned by | S1 |
| `other` | not this one | S1 |
| `attacking`, `blocking`, `damaged` | in that state | S1 |
| `tapped` | tapped | S2 |
| `legendary`, `token` | has that property | S1 |
| `creature`, `planeswalker`, `artifact`, `land`, `equipment` | has that type (`planeswalker`: none) | S1 |
| `type=Word` | subtype, capitalised (`type=Angel`) | S1 |
| `color=WUBRG` | one of these colors, `\|` separated (`color=G\|B`) | S1 |
| `has=keyword` | has the keyword | S1 |
| `power>=N`, `toughness>=N`, `mv<=N` (also `<=`, `>=`, `=`) | compare | S1 |
| `gy`, `exile` | in your graveyard or exile | S2 |
| `hand` | in your hand | none |

| Count | Meaning |
|---|---|
| `#all` | every one, no choosing |
| `#upto2` | zero to two |
| `#1-2` | one or two |
| `#2` | exactly two |

### 1.6 Amounts, conditions, costs, durations

| Amount | Meaning | Status |
|---|---|---|
| number | `0`, `3`, `9999` | S1 |
| `X` | the X of the mana cost (battle: 3) | S1 |
| `count(S)` | how many | S1 |
| `power(S)`, `toughness(S)`, `mv(S)` | that value | S1 |
| `counters(KIND,S)` | counters on it | S1 |
| `life(S)` | life total | S1 |
| `half-start` | half the starting life, rounded down | S1 |
| `life-gained` | life you gained this turn | S2 |
| `damage-dealt` | "that much damage" | S2 |

| Condition | Meaning | Status |
|---|---|---|
| `amount>=amount`, `<=`, `=` | compare two amounts | S1 |
| `your-turn` | during your turn | S2 |
| `kicked` | kicker was paid | S1 |
| `from-gy` | cast from the graveyard | S2 |
| `was-cast` | "if you cast it" | S1 |
| `!` in front | not | S1 |

| Cost | Meaning | Status |
|---|---|---|
| `mana`, `mana(X)` | any mana cost, also `{0}`; always counts as paid | built |
| `tap` or `tap(S)` | tap this or those | S3 |
| `sac(S)` | sacrifice | S1 |
| `life(N)` | pay life | S1 |
| `exile(S)` | exile | S3 |
| `return(S)` | return to hand | S2 |
| `remove(KIND,N)` | remove counters | S3 |
| `discard(N)` | discard cards, cannot be paid | none |

`|` between costs means "or".

| Duration | Meaning | Status |
|---|---|---|
| (nothing) | stays | built |
| `eot` | until end of turn | S1 |
| `next-turn` | until your next turn | S2 |
| `while-source` | until this leaves the battlefield | S2 |

| Extra argument | Meaning | Status |
|---|---|---|
| `tapped` | after `raise` or `token`: comes in tapped | S2 |
| `transformed` | after `raise`: back face up | S3 |

### 1.7 Keywords

Catalogue names in lowercase, spaces become `-`. A new set adds its keywords to this table.

| Keyword | Status |
|---|---|
| `flying`, `reach`, `first-strike`, `double-strike`, `deathtouch`, `lifelink`, `trample`, `defender`, `crew(N)` | built |
| `storied` (condition `story`) | two or more artifacts, legendaries or Sagas in the deck; static `pt` bonuses only | built |
| `on cast @spell...` | filters `you`, `opp`, `creature`, `artifact`, `legendary`, `!`, `mv<=N`; cast = the card's turn in the opening | built |
| `.instant-or-sorcery`, `.at-creature`, `spent`, `if(increment)`, `life-gained`, `prepare @self` | repartee, opus, increment, infusion, prepared | built |
| `menace`, `hexproof`, `indestructible`, `kicker(cost)`, `tiered` | S1 |
| `prowess`, `equip(cost)`, `enchant(what)`, `flashback(cost)`, `job-select` | S2 |
| `vigilance`, `exhaust`, `saga(N)` (N = last chapter) | S3 |
| `haste`, `flash`, `ward(cost)`, `cycling(cost)`, `typecycling(what,cost)`, `affinity(what)`, `convoke`, `hideaway(N)` | none |

`what` is one word: `creature`, `artifact+creature`, `Forest`, `basic-land`, `Birds`.

## 2. Storage format

One UTF-8 text file per set, proposed `Assets/Data/card-notes/<set>.txt`. An entry runs from its title line to the next title line.

```
[fra] Last Gasp
hash: ?
spell: pt -3/-3 @creature eot
```

- **Key:** set code and full card name (with ` // ` for double-faced cards), so reprints in a set share one entry.
- **Hash:** FNV-1a 32 bit over the UTF-8 bytes of `OracleText` exactly as the app stores it (faces joined by `\n//\n`), 8 hex digits. A few lines of C#, no library.
- **`hash: ?`** means "not confirmed yet": the entry counts as unchecked. All pilot entries have `?`, because no code was run to compute hashes; the checker should offer to stamp them after proofreading.
- If the stored hash differs from the current text, the entry counts as unchecked.

The pilot data is every `cards` block of section 3, copied one after another, unchanged. The blocks under `text` are only for comparing.

## 3. Pilot: 30 cards

The German sentence describes the card **once its stage is built**. "Stufe" is the highest stage it needs. `(*)` = depends on an open question of plan section 8; written with the recommendation (targets are chosen automatically; "draw" does nothing and a pure draw spell keeps +1 attack).

### 1. Yargle, Glutton of Urborg (fra), vanilla

```text
(no text)
```
```cards
[fra] Yargle, Glutton of Urborg
hash: ?
vanilla
```
> Kämpft nur mit seinen Werten. *(Stufe: heute)*

### 2. Iron Giant (fin), keywords

```text
Reach, vigilance, trample
```
```cards
[fin] Iron Giant
hash: ?
kw: reach, vigilance, trample
```
> Reichweite und Trampelschaden gelten wie heute, Wachsamkeit erst später. *(Stufe 3)*

### 3. Apex Witchstalker (fra)

```text
Menace (This creature can't be blocked except by two or more creatures.)
When this creature enters or dies, you gain 2 life.
Basic landcycling {2} ({2}, Discard this card: Search your library for a basic land card, reveal it, put it into your hand, then shuffle.)
```
```cards
[fra] Apex Witchstalker
hash: ?
kw: menace
etb+dies: gain 2 @you
kw: typecycling(basic-land,mana)
```
> Du bekommst 2 Leben, wenn die Kreatur ins Spiel kommt und noch einmal, wenn sie stirbt. *(Stufe 2)*

### 4. Balamb T-Rexaur (fin)

```text
Trample
When this creature enters, you gain 3 life.
Forestcycling {2} ({2}, Discard this card: Search your library for a Forest card, reveal it, put it into your hand, then shuffle.)
```
```cards
[fin] Balamb T-Rexaur
hash: ?
kw: trample
etb: gain 3 @you
kw: typecycling(Forest,mana)
```
> Beim Auslegen bekommst du 3 Leben, und sie verursacht Trampelschaden. *(Stufe 1)*

### 5. Rampart Hunter (fra)

```text
Deathtouch
When this creature enters, target creature gets +2/+2 and gains deathtouch until end of turn.
```
```cards
[fra] Rampart Hunter
hash: ?
kw: deathtouch
etb: pt +2/+2 @creature eot ; grant deathtouch @it eot
```
> Beim Auslegen bekommt deine stärkste angriffsfähige Kreatur für die erste Runde +2/+2 und Todesberührung (*). *(Stufe 1)*

### 6. Sephiroth, Planet's Heir (fin)

```text
Vigilance (Attacking doesn't cause this creature to tap.)
When Sephiroth enters, creatures your opponents control get -2/-2 until end of turn.
Whenever a creature an opponent controls dies, put a +1/+1 counter on Sephiroth.
```
```cards
[fin] Sephiroth, Planet's Heir
hash: ?
kw: vigilance
etb: pt -2/-2 @creature.opp#all eot
on dies @creature.opp: put +1/+1 1 @self
```
> Beim Auslegen bekommen alle gegnerischen Kreaturen für die erste Runde -2/-2, und für jede sterbende gegnerische Kreatur wächst er um +1/+1. *(Stufe 3)*

### 7. Last Gasp (fra), instant

```text
Target creature gets -3/-3 until end of turn.
```
```cards
[fra] Last Gasp
hash: ?
spell: pt -3/-3 @creature eot
```
> Die wertvollste gegnerische Kreatur, die daran stirbt, bekommt -3/-3 (*). *(Stufe 1)*

### 8. Extended Absence (fra), instant

```text
Exile target creature or planeswalker. Extended Absence deals 1 damage to each opponent and you gain 1 life.
```
```cards
[fra] Extended Absence
hash: ?
spell: exile @creature+planeswalker ; damage 1 @opp ; gain 1 @you
```
> Die wertvollste gegnerische Kreatur wird ins Exil geschickt, der Gegner verliert 1 Leben und du bekommst 1 (*). *(Stufe 1)*

### 9. Unsummon (fra), instant

```text
Return target creature to its owner's hand.
```
```cards
[fra] Unsummon
hash: ?
spell: bounce @creature
```
> Die wertvollste gegnerische Kreatur fehlt zwei Züge lang und kommt dann mit ihrem Ins-Spiel-Effekt zurück (*). *(Stufe 2)*

### 10. Syncopate (fin), counterspell with X

```text
Counter target spell unless its controller pays {X}. If that spell is countered this way, exile it instead of putting it into its owner's graveyard.
```
```cards
[fin] Syncopate
hash: ?
spell: cancel @spell unless(mana(X)) > exile @it
```
> Keine Wirkung (es gibt keinen Stapel), die Karte gibt wie heute +1 Angriff. *(Stufe: nichts zu bauen)*

### 11. Awaken the Inferno (fra), sorcery

```text
Awaken the Inferno deals 6 damage to target creature or planeswalker an opponent controls. Put a +1/+1 counter on up to one target creature you control.
Basic landcycling {2} ({2}, Discard this card: Search your library for a basic land card, reveal it, put it into your hand, then shuffle.)
```
```cards
[fra] Awaken the Inferno
hash: ?
spell: damage 6 @creature+planeswalker.opp ; put +1/+1 1 @creature.you#upto1
kw: typecycling(basic-land,mana)
```
> 6 Schaden an der wertvollsten gegnerischen Kreatur, die daran stirbt, und eine eigene Kreatur bekommt dauerhaft +1/+1 (*). *(Stufe 1)*

### 12. The Crystal's Chosen (fin), sorcery

```text
Create four 1/1 colorless Hero creature tokens. Then put a +1/+1 counter on each creature you control.
```
```cards
[fin] The Crystal's Chosen
hash: ?
spell: token 4 1/1 colorless Hero ; put +1/+1 1 @creature.you#all
```
> Freie Reihen bekommen 1/1-Helden (ist keine frei, gibt es +1/+1-Marken), danach bekommt jede eigene Kreatur +1/+1. *(Stufe 2)*

### 13. Cast Away Doubt (fra), sorcery

```text
Draw two cards. Cast Away Doubt deals 2 damage to each player.
```
```cards
[fra] Cast Away Doubt
hash: ?
spell: draw 2 @you ; damage 2 @player#all
```
> Beide Spieler bekommen 2 Schaden, das Ziehen zählt nicht (*). *(Stufe 1)*

### 14. Predictive Preparations (fra), sorcery with flashback

```text
Put a +1/+1 counter on each of one or two target creatures.
Flashback {3}{W} (You may cast this card from your graveyard for its flashback cost. Then exile it.)
```
```cards
[fra] Predictive Preparations
hash: ?
spell: put +1/+1 1 @creature#1-2
kw: flashback(mana)
```
> Deine zwei wertvollsten Kreaturen bekommen +1/+1, und mit Rückblende später noch einmal (*). *(Stufe 2)*

### 15. Surgical Precision (fra), modal

```text
Choose one —
• Destroy target creature with toughness 4 or greater. You gain 1 life.
• You draw a card and gain 2 life.
```
```cards
[fra] Surgical Precision
hash: ?
spell: choose 1
mode: destroy @creature.toughness>=4 ; gain 1 @you
mode: draw 1 @you ; gain 2 @you
```
> Zerstört eine gegnerische Kreatur mit Widerstandskraft 4 oder mehr und gibt 1 Leben; gibt es keine, bekommst du 2 Leben (*). *(Stufe 1)*

### 16. Thunder Magic (fin), modal with tiers

```text
Tiered (Choose one additional cost.)
• Thunder — {0} — Thunder Magic deals 2 damage to target creature.
• Thundara — {3} — Thunder Magic deals 4 damage to target creature.
• Thundaga — {5}{R} — Thunder Magic deals 8 damage to target creature.
```
```cards
[fin] Thunder Magic
hash: ?
kw: tiered
spell: choose 1
mode(mana): damage 2 @creature
mode(mana): damage 4 @creature
mode(mana): damage 8 @creature
```
> 8 Schaden an der wertvollsten gegnerischen Kreatur, die daran stirbt (*). *(Stufe 1)*

### 17. Stingerquill Charm (fra), modal

```text
Choose one —
• Stingerquill Charm deals 3 damage to any target.
• Target creature gains first strike and deathtouch until end of turn.
• Create a 2/2 colorless Wizard Soldier creature token named Cadet. It gains haste until end of turn.
```
```cards
[fra] Stingerquill Charm
hash: ?
spell: choose 1
mode: damage 3 @any
mode: grant first-strike,deathtouch @creature eot
mode: token 1 2/2 colorless Wizard,Soldier "Cadet" ; grant haste @it eot
```
> 3 Schaden: an den Spieler, wenn das tödlich ist, sonst an die wertvollste Kreatur, die daran stirbt, sonst an den Spieler (*). *(Stufe 2, wegen der Spielsteine im dritten Modus)*

### 18. Ajani's Anguish (fra), enchantment with X

```text
When this enchantment enters, it deals X damage to any target.
Creatures you control have trample.
```
```cards
[fra] Ajani's Anguish
hash: ?
etb: damage X @any
static: grant trample @creature.you#all
```
> Beim Auslegen 3 Schaden (X = 3), danach verursachen deine Kreaturen Trampelschaden (*). *(Stufe 2)*

### 19. Ferocity of the Hunt (fra), aura

```text
Flash
Enchant creature
Enchanted creature gets +1/+0 and has deathtouch.
When enchanted creature dies, return that card to the battlefield tapped under its owner's control.
```
```cards
[fra] Ferocity of the Hunt
hash: ?
kw: flash, enchant(creature)
static: pt +1/+0 @attached
static: grant deathtouch @attached
on dies @attached: raise @it tapped
```
> Deine wertvollste Kreatur bekommt +1/+0 und Todesberührung (*); zurück kommt sie nach ihrem Tod nicht. *(Stufe 2)*

### 20. Sleep Magic (fin), aura

```text
Enchant creature
When this Aura enters, tap enchanted creature.
Enchanted creature doesn't untap during its controller's untap step.
When enchanted creature is dealt damage, sacrifice this Aura.
```
```cards
[fin] Sleep Magic
hash: ?
kw: enchant(creature)
etb: tap @attached
static: forbid untap @attached
on damaged @attached: sacrifice @self
```
> Die wertvollste gegnerische Kreatur bleibt getappt, bis sie Schaden bekommt (*). *(Stufe 2)*

### 21. Warrior's Blades (fra), equipment

```text
When this Equipment enters, it deals 3 damage to any target and you gain 3 life.
Equipped creature gets +2/+1.
Equip {3}. This ability costs {1} less to activate for each +1/+1 counter on the creature it targets.
```
```cards
[fra] Warrior's Blades
hash: ?
etb: damage 3 @any ; gain 3 @you
static: pt +2/+1 @attached
kw: equip(mana)
static: cheaper @self
```
> Beim Auslegen 3 Schaden und 3 Leben, danach gibt es deiner besten Kreatur +2/+1 (*). *(Stufe 2)*

### 22. Dragoon's Lance (fin), equipment

```text
Job select (When this Equipment enters, create a 1/1 colorless Hero creature token, then attach this to it.)
Equipped creature gets +1/+0 and is a Knight in addition to its other types.
During your turn, equipped creature has flying.
Gae Bolg — Equip {4}
```
```cards
[fin] Dragoon's Lance
hash: ?
kw: job-select
static: pt +1/+0 @attached
static: add-type Knight @attached
static: if(your-turn) grant flying @attached
kw: equip(mana)
```
> Ein 1/1-Held erscheint und trägt die Lanze: +1/+0, und in deinem Zug fliegt er. *(Stufe 2)*

### 23. Adventurer's Inn (fin), land

```text
When this land enters, you gain 2 life.
{T}: Add {C}.
```
```cards
[fin] Adventurer's Inn
hash: ?
etb: gain 2 @you
act(tap): mana C
```
> Beim Auslegen bekommst du 2 Leben, das Mana zählt nicht. *(Stufe 1)*

### 24. Dedicated Commons (fra), land

```text
This land enters tapped unless you control a planeswalker.
{T}: Add {R} or {W}.
```
```cards
[fra] Dedicated Commons
hash: ?
static: if(count(@planeswalker.you)=0) enters-tapped
act(tap): mana R|W
```
> Der Text hat im Kampf keine Wirkung, das Land bleibt leer. *(Stufe: nichts zu bauen)*

### 25. Ajani Resolute (fra), planeswalker

```text
Whenever you gain life, put a loyalty counter on Ajani.
0: You gain 1 life.
−4: Create a 2/2 white Cat Soldier creature token named Ajani's Pridemate with "Whenever you gain life, put a +1/+1 counter on this token."
−10: You get an emblem with "Creatures you control get +2/+2."
```
```cards
[fra] Ajani Resolute
hash: ?
on gain @you: put loyalty 1 @self
loyalty +0: gain 1 @you
loyalty -4: token 1 2/2 W Cat,Soldier "Ajani's Pridemate" {on gain @you: put +1/+1 1 @self}
loyalty -10: emblem {static: pt +2/+2 @creature.you#all}
```
> Keine Wirkung: Ajani zählt wie ein Zauber (+1 Angriff für deine Kreaturen). *(Stufe: nichts zu bauen)*

### 26. The Theorist, Jace Beleren (fra), planeswalker

```text
At the beginning of each opponent's draw step, you draw a card.
+1: Create a 1/1 blue Illusion creature token.
−2: For each opponent, return up to one target artifact or creature that player controls to its owner's hand.
−6: Draw three cards. Then put X +1/+1 counters on each creature you control, where X is the number of cards in your hand.
```
```cards
[fra] The Theorist, Jace Beleren
hash: ?
on drawstep @opp: draw 1 @you
loyalty +1: token 1 1/1 U Illusion
loyalty -2: bounce @artifact+creature.opp#upto1
loyalty -6: draw 3 @you ; put +1/+1 count(@card.hand.you) @creature.you#all
```
> Keine Wirkung: Jace zählt wie ein Zauber (+1 Angriff für deine Kreaturen). *(Stufe: nichts zu bauen)*

### 27. Summon: Shiva (fin), saga

```text
(As this Saga enters and after your draw step, add a lore counter. Sacrifice after III.)
I, II — Heavenly Strike — Tap target creature an opponent controls. Put a stun counter on it. (If a permanent with a stun counter would become untapped, remove one from it instead.)
III — Diamond Dust — Draw a card for each tapped creature your opponents control.
```
```cards
[fin] Summon: Shiva
hash: ?
kw: saga(3)
chapter 1,2: tap @creature.opp ; put stun 1 @it
chapter 3: draw count(@creature.opp.tapped) @you
```
> In den ersten zwei Kapiteln setzt je eine gegnerische Kreatur Angriff und Block aus, dann verlässt Shiva das Spiel (*). *(Stufe 3)*

### 28. Crystal Fragments // Summon: Alexander (fin), double-faced

```text
Equipped creature gets +1/+1.
{5}{W}{W}: Exile this Equipment, then return it to the battlefield transformed under its owner's control. Activate only as a sorcery.
Equip {1}
//
(As this Saga enters and after your draw step, add a lore counter. Sacrifice after III.)
I, II — Prevent all damage that would be dealt to creatures you control this turn.
III — Tap all creatures your opponents control.
Flying
```
```cards
[fin] Crystal Fragments // Summon: Alexander
hash: ?
static: pt +1/+1 @attached
act(mana) sorcery: transform @self
kw: equip(mana)
//
kw: saga(3), flying
chapter 1,2: prevent damage @creature.you#all eot
chapter 3: tap @creature.opp#all
```
> Gibt deiner besten Kreatur +1/+1 und kann sich später in Alexander verwandeln, der deine Kreaturen schützt und dann alle gegnerischen tappt. *(Stufe 3)*

### 29. Blossom-Blessed Angel // Seed Suture (fra), two-faced

```text
Flying, vigilance
This creature enters prepared. (While it's prepared, you may cast a copy of its spell. Doing so unprepares it.)
//
Put a +1/+1 counter on target creature. You gain 1 life.
```
```cards
[fra] Blossom-Blessed Angel // Seed Suture
hash: ?
kw: flying, vigilance
etb: prepare @self
//
spell: put +1/+1 1 @creature ; gain 1 @you
```
> Sie fliegt, und beim Auslegen wirkt ihr Zauber einmal: eine eigene Kreatur +1/+1 und 1 Leben (*). *(Stufe 3)*

### 30. Cecil, Dark Knight // Cecil, Redeemed Paladin (fin), double-faced

```text
Deathtouch
Darkness — Whenever Cecil deals damage, you lose that much life. Then if your life total is less than or equal to half your starting life total, untap Cecil and transform it.
//
Lifelink
Protect — Whenever Cecil attacks, other attacking creatures gain indestructible until end of turn.
```
```cards
[fin] Cecil, Dark Knight // Cecil, Redeemed Paladin
hash: ?
kw: deathtouch
deals: lose damage-dealt @you ; if(life(@you)<=half-start) untap @self ; if(life(@you)<=half-start) transform @self
//
kw: lifelink
attacks: grant indestructible @creature.attacking.other#all eot
```
> Sein Schaden kostet dich ebenso viel Leben; hast du danach höchstens 2, wird er zum Paladin mit Lebensverknüpfung. *(Stufe 3)*

## 4. What could not be expressed

### 4.1 No words for it (would be written as `todo` or `none`)

Only cards with visible text were judged; about ten long double-faced texts were not read.

| Card (example) | Problem |
|---|---|
| Yoshimaru, The Earth Crystal, Quina, Draconic Visitor | replacement effects ("that many plus one ... instead") |
| Cloud (Midgar Mercenary), Traveling Chocobo | "that ability triggers an additional time" |
| Kindred Judgment | "choose a creature type" and remember it |
| Zenos yae Galvus | remember a chosen creature and react to it later |
| Ghalta the Immovable | deals combat damage with toughness |
| Vindictive Triumph, The Fire Crystal | delayed "at the next end step, exile or sacrifice it" |
| Memories Returning, Extrapolate the Impossible | the opponent chooses among cards (harmless: `none`) |
| Flickering Hound | exile and return at once: possible as `exile` then `raise`, but the "enters" effect is only implied |

### 4.2 Holes in the catalogue or the plan (author to decide)

1. **Planeswalkers** (decided 2026-12-29): no text effect, they count like a spell as today. Starting loyalty is not needed.
2. **Prepare** (decided 2026-12-29): the spell face resolves once, automatically (S2).
3. **Tiered** (decided 2026-12-29): always the highest tier.
4. **Graveyard** (decided 2026-12-29): no effect; `raise` and `regrow` are `none`. Fights of three against three are too short for it.
5. **Return to hand** is stage 1 in the catalogue (ChangeZone) and stage 2 in the plan. This document uses stage 2.
6. **Counterspells** (decided 2026-12-29): no effect, the card keeps +1 attack.
7. **Haste** (decided 2026-12-29): no effect, there is no summoning sickness.
8. Stages for `forbid`, `add-type`, `prepare`, `life-gained` and some filters are my assignment, the catalogue has no entry of that exact kind.
