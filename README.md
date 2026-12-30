# MTG Pack Battler

Booster öffnen, Karten sammeln, gegen die KI antreten: eine Sammel-App im Stil von *Pokémon TCG Pocket* mit
Magic-Karten. Ein privates Lernprojekt mit Unity, kein offizielles Produkt.

<p align="center">
  <img src="production/qa/evidence/home-pocket.png" width="30%" alt="Home mit drei Boostern, Wunderwahl und Shop">
  <img src="production/qa/evidence/collection-categories.png" width="30%" alt="Sammlung mit der Rubrik Promos">
  <img src="production/qa/evidence/shop-set-arrows.png" width="30%" alt="Punktetausch mit fehlenden Karten">
</p>

## Was drin ist

- **Booster öffnen** mit Aufreiß-Animation, aus 170 Magic-Sets. Die Kartendaten kommen live von
  [Scryfall](https://scryfall.com).
- **Sammlung** mit Fortschritt je Set und Seltenheit, dazu Rubriken für Promos, Secret Lair, Bonusbögen und Extras.
- **Wunderwahl:** eine Karte aus einem fremden Pack ziehen, manchmal ist es ein Angebot mit Sonderkarten.
- **Punktetausch:** Doppelte Karten bringen Punkte, mit denen du fehlende Karten kaufst.
- **Kampf** gegen eine KI: vier Mini-Decks mit je drei Karten, vier Runden. Alle drei Siege gibt es ein Promo-Pack.
- **Deutsch und Englisch** in der Oberfläche. Die Karten selbst sind meist englisch.

Die Kartentexte wirken im Kampf bisher in acht Sets (`fra`, `fin`, `hob`, `sos`, `war`, `tdm`, `one`, `fdn`),
und das vereinfacht und noch nicht Korrektur gelesen.

## Selbst starten

Du brauchst **Unity 6000.3.27f1** (6.3 LTS), **Git LFS** und beim Spielen eine Internetverbindung.

```bash
git lfs install
git clone <Adresse dieses Repositorys>
```

Den Ordner in Unity Hub öffnen, die Szene unter `Assets/Scenes/` laden und Play drücken. Im Editor und in
Entwickler-Builds sind Packs und Energie unbegrenzt. Im fertigen Spiel gibt es alle 6 Stunden ein Pack.

## Aufbau

| Ordner | Inhalt |
|---|---|
| `Assets/_Scripts/Core/` | Reine Spiellogik ohne Unity, dadurch einfach testbar |
| `Assets/_Scripts/Unity/` | Oberfläche und Animationen, im Code aufgebaut |
| `Assets/_Scripts/Tests/` | EditMode-Tests (NUnit), in Unity über den Test Runner |
| `Assets/Data/` | Set-Liste, Übersetzungen, Kartenregeln |
| `design/` | Entwurfsdokumente |

## Stand

In Arbeit. Gedacht für den PC, eine Android-Version (APK) ist geplant.

## Rechtliches

MTG Pack Battler is unofficial Fan Content permitted under the
[Fan Content Policy](https://company.wizards.com/en/legal/fancontentpolicy). Not approved/endorsed by Wizards.
Portions of the materials used are property of Wizards of the Coast. ©Wizards of the Coast LLC.

Kartendaten und -bilder kommen von Scryfall, das nicht mit diesem Projekt verbunden ist.

**Verwendete freie Inhalte:** [Phosphor Icons](Assets/Art/Phosphor/) (MIT), Material Design Icons von Pictogrammers,
UI-Rahmen und Sounds von [Kenney](https://kenney.nl) (CC0), Tischtextur von NeuroVectoring (CC0), Schrift Cinzel
(SIL OFL). Alle Sounds und ihre Urheber stehen in [Assets/Audio/README.md](Assets/Audio/README.md).
