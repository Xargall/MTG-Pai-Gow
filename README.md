# MTG Pack Battler

Open boosters, collect cards, battle the AI: a collection game in the style of *Pokémon TCG Pocket* with
Magic: The Gathering cards. A private learning project made with Unity, not an official product.

<p align="center">
  <img src="production/qa/evidence/home-pocket.png" width="30%" alt="Home screen with three boosters, Wonder Pick and shop">
  <img src="production/qa/evidence/collection-categories.png" width="30%" alt="Collection showing the Promos category">
  <img src="production/qa/evidence/shop-set-arrows.png" width="30%" alt="Points shop with missing cards">
</p>

## Features

- **Booster opening** with a tear animation, from 170 Magic sets. Card data is loaded live from
  [Scryfall](https://scryfall.com).
- **Collection** with progress per set and rarity, plus categories for Promos, Secret Lair, Bonus sheets and Extras.
- **Wonder Pick:** draw one card out of someone else's pack; sometimes the offer holds special cards.
- **Points shop:** duplicates earn points that buy the cards you are missing.
- **Battle** against an AI: four mini decks of three cards each, four rounds. Every third win earns a promo pack.
- **English and German** user interface. The cards themselves are mostly English.

So far card texts take effect in battle for eight sets (`fra`, `fin`, `hob`, `sos`, `war`, `tdm`, `one`, `fdn`),
in a simplified form that has not been proofread yet.

## Running it

You need **Unity 6000.3.27f1** (6.3 LTS), **Git LFS** and an internet connection while playing.

```bash
git lfs install
git clone <address of this repository>
```

Open the folder in Unity Hub, load `Assets/Scenes/SampleScene.unity` and press Play. In the editor and in development
builds, packs and energy are unlimited. In the finished game you get one pack every 6 hours.

## Layout

| Folder | Contents |
|---|---|
| `Assets/_Scripts/Core/` | Pure game logic without Unity, which keeps it easy to test |
| `Assets/_Scripts/Unity/` | User interface and animations, built in code |
| `Assets/_Scripts/Tests/` | EditMode tests (NUnit), run with Unity's Test Runner |
| `Assets/Data/` | Set list, translations, card rules |
| `design/` | Design documents |

## Status

Work in progress. Made for PC; an Android version (APK) is planned.

## Legal

MTG Pack Battler is unofficial Fan Content permitted under the
[Fan Content Policy](https://company.wizards.com/en/legal/fancontentpolicy). Not approved/endorsed by Wizards.
Portions of the materials used are property of Wizards of the Coast. ©Wizards of the Coast LLC.

Card data and images come from Scryfall, which is not affiliated with this project.

**Free assets used:** [Phosphor Icons](Assets/Art/Phosphor/) (MIT), Material Design Icons by Pictogrammers,
UI borders and sounds by [Kenney](https://kenney.nl) (CC0), table texture by NeuroVectoring (CC0), Cinzel font
(SIL OFL). All sounds and their authors are listed in [Assets/Audio/README.md](Assets/Audio/README.md).
