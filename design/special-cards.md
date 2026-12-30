# Special cards: promos, Secret Lair, bonus sheets

**Status:** Approved 2026-12-30; all four steps built.

## Overview

Cards that no booster pack holds become their own collection category, earned three ways: a promo offer in Wonder Pick,
a small promo pack for every third battle won, and a points shop.

## Rules (decided by the author)

- **Which cards:** promos, Secret Lair and bonus sheets. No tokens, art cards, Commander decks or online-only cards.
- **Time window:** each main set owns its own promo and bonus sheets, plus the Secret Lair cards released from its
  release date up to the next main set.
- **Own category** in the collection, separate from the set's booster cards.
- **Every set on Scryfall** should be usable in the end: nothing may be tied to a fixed list of sets.
- **Wonder Pick:** about 1 in 5 offers is a promo pack holding only special cards.
- **Battle reward:** every 3 battles won give a pack of 3 random special cards.
- **Points:** one currency per set, earned from duplicates, spent on special cards of the same window.

## Defaults (accepted)

- Every printing is its own card (a promo with new art is a different card from the booster one).
- Cards of a main set that are in no booster (`OutsideBoosters`) count as special cards of that set.
- The 3 wins count in total, not in a row.
- The promo Wonder Pick works like a normal one: 5 cards, pick one, 1 energy. It uses the special cards of the selected set,
  each of the 4 rows rolls for itself, and the rows stay until one is picked (in this app session).
- The shop does not sell cards you already own.
- Special cards are collect-only at first; using them in battle is a later step.

## Formulas

Points are derived, so only what was spent has to be saved, and duplicates you already own count:

`points(set) = Σ (copies - 1) × value(rarity) over owned cards of the set's window − spent(set)`

| Rarity | Value of a duplicate | Price, booster card | Price, special card |
|---|---|---|---|
| common | 1 | 5 | 20 |
| uncommon | 2 | 10 | 20 |
| rare | 5 | 50 | 50 |
| mythic | 10 | 100 | 100 |

The shop sells every missing card of a set, booster cards included (author, 2026-12-30). It is laid out like Pocket's
point exchange and opens from a set's pack screen (bottom right); the collection only shows.

## Edge cases

- A window without special cards (a set that is very new): no promo offer, no shop for it.
- Battle reward: draws from the windows of every set in Assets/Data/sets.txt (a set the player lacked joins their sets); owned cards can come again and give points.
- Offline with nothing cached: normal Wonder Pick instead of the promo one.

## Dependencies and known obstacles

- `ScryfallCardSource` loads one card per name (`unique=cards`); special cards need every printing (`unique=prints`).
- `ScryfallMapper` drops the rarities `special` and `bonus`; they need a place (proposal: treat as mythic).
- Secret Lair (`sld`) has about 2950 cards, so load only the date window of a set, never the whole set.

## Tuning knobs

Promo offer chance (1/5), wins per reward (3), cards per reward (3), duplicate values, shop prices.

## Build order and acceptance

1. Load a set's special cards and show them as their own category: `fdn` shows its promos, unowned ones greyed out.
2. Promo pack every 3 wins: the win counter survives a restart; 3 cards arrive in the collection.
3. Promo offer in Wonder Pick: only special cards in that row.
4. Points shop: balance matches the formula; buying adds the card and lowers the balance.

## Collection categories (2026-12-30)

- The collection lists the player's sets with their booster cards, then the owned special cards of all sets under
  Promos, Secret Lair, Bonus sheets and Extras (a set's own cards that no booster holds). Categories show no missing
  cards and no total; missing ones are still in the points shop.
- A set that only a promo pack brought gets no booster, no set section and no shop page until the player chooses it.
