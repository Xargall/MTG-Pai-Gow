using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class BattleEffectsTests
    {
        private static Card Creature(int power, int toughness, string name = "c") =>
            new Card(name, name, "fra", "Reality Fracture", Rarity.Common, "Creature", "", power, toughness);

        private static Card Spell(string name) => new Card(name, name, "fra", "Reality Fracture", Rarity.Common, "Instant", "");

        private static readonly Card Land = new Card("l", "l", "fra", "Reality Fracture", Rarity.Common, "Basic Land", "");

        // notes for cards whose name is given, written in the card notation
        private static System.Func<Card, IReadOnlyList<Ability>> Notes(params (string name, string line)[] cards)
        {
            var file = string.Join("\n", cards.Select(c => $"[fra] {c.name}\n{c.line}"));
            var parsed = new CardNotes(File.ReadAllText("Assets/Data/card-words.txt")).Parse(file);
            return card => parsed.TryGetValue(card.SetCode + "|" + card.Name, out var a) ? a : null;
        }

        private static Card Legend(int power, int toughness, string name) =>
            new Card(name, name, "fra", "Reality Fracture", Rarity.Common, "Legendary Creature", "", power, toughness);

        private static Card[] Lands => new[] { Land, Land, Land };

        private static Card Printed(string name, string type, string text) =>
            new Card(name, name, "fra", "Reality Fracture", Rarity.Common, type, "", type == "Creature" ? 1 : (int?)null, type == "Creature" ? 1 : (int?)null, oracleText: text);

        private static int[] AiLifeAfterEachHit(Round round) => round.Steps.Where(s => s.Effect == null).Select(s => s.AiLife).ToArray();

        [Test]
        public void Fight_AGivenAbilityWorksForTheCreatureThatGotIt()
        {
            var notes = Notes(("Pact", "spell: grant {dies: damage 3 @opp} @creature.you eot"), ("Bolt", "spell: destroy @creature.opp"));

            var round = Battle.Fight(new[] { Creature(1, 1), Spell("Pact"), Land }, new[] { Spell("Bolt"), Land, Land }, true, notes);

            Assert.AreEqual(Battle.Life - 3, round.Steps.Last().AiLife);
        }

        [Test]
        public void Fight_AUselessKeywordDoesNotSwallowTheUsefulOne_AndACopyJoins()
        {
            var notes = Notes(("Banner", "static: grant haste,flying @creature.you#all"), ("Twin", "spell: copy @creature.you"));

            var round = Battle.Fight(new[] { Creature(2, 2), Spell("Banner"), Spell("Twin") }, new[] { Creature(0, 9, "wall"), Land, Land }, true, notes);

            Assert.IsNotNull(round.Steps.Single(s => s.Token != null).Token);
            Assert.AreEqual(Outcome.Win, round.Outcome); // flies past the wall
        }

        [Test]
        public void Fight_ABlinkedCreatureEntersAgain()
        {
            var notes = Notes(("Healer", "etb: gain 2 @you"), ("Flicker", "spell: blink @creature.you"));

            var round = Battle.Fight(new[] { Creature(1, 1, "Healer"), Spell("Flicker"), Land }, Lands, true, notes);

            Assert.AreEqual(2, round.Steps.Count(s => s.Effect?.Step.Verb == "gain"));
        }

        [Test]
        public void Fight_ASmallBlockerCannotStopWhatEvadesIt()
        {
            var notes = Notes(("Brute", "static: forbid blocked-by-weak @self"));

            var round = Battle.Fight(new[] { Creature(3, 3, "Brute"), Land, Land }, new[] { Creature(2, 9, "wall"), Land, Land }, true, notes);

            Assert.AreEqual(Outcome.Win, round.Outcome);
        }

        [Test]
        public void Fight_OilCountersMakeAndPayAbilities()
        {
            var notes = Notes(("Golem", "etb: put oil 2 @self\nstatic: pt +1/+0 @self each(counters(oil,@self))\nact(remove(oil,1)): damage 1 @opp"));

            var round = Battle.Fight(new[] { Creature(1, 1, "Golem"), Land, Land }, Lands, true, notes);

            var paid = round.Steps.First(s => s.Effect?.Step.Verb == "damage");
            Assert.AreEqual((2, 1), paid.Mine[0]); // one oil spent, one left
            Assert.AreEqual(Battle.Life - 1, paid.AiLife);
        }

        [Test]
        public void Fight_ABonusDuringYourTurnEndsWithIt()
        {
            var notes = Notes(("Duelist", "static: if(your-turn) pt +2/+0 @self"), ("Banner", "static: if(count(@land.you)>=2) pt +0/+5 @self"));

            var round = Battle.Fight(new[] { Creature(1, 1, "Duelist"), Land, Land }, Lands, true, notes);
            var held = Battle.Fight(new[] { Creature(1, 1, "Banner"), Land, Land }, Lands, true, notes);

            Assert.AreEqual((3, 1), round.Steps.First().Mine[0]);
            Assert.AreEqual((1, 6), held.Steps.First().Mine[0]);
        }

        [Test]
        public void Fight_ABonusForEachCountsWhatIsOnTheTable()
        {
            var notes = Notes(("Ranger", "static: pt +1/+1 @self each(@land.you)"));

            var round = Battle.Fight(new[] { Creature(0, 1, "Ranger"), Land, Land }, Lands, true, notes);

            Assert.AreEqual((2, 3), round.Steps.First().Mine[0]);
        }

        [Test]
        public void Fight_ADestroyedCreatureComesBackToItsLane_OnlyOnce()
        {
            var notes = Notes(("Phoenix", "dies: raise @self"), ("Bolt", "spell: destroy @creature.opp#all"));
            var phoenix = Creature(2, 2, "Phoenix");

            var round = Battle.Fight(new[] { phoenix, Land, Land }, new[] { Spell("Bolt"), Land, Land }, true, notes);

            Assert.AreEqual(phoenix, round.Steps.SelectMany(s => s.Raised).Single().card);
            Assert.AreEqual(Outcome.Win, round.Outcome);
        }

        [Test]
        public void Fight_ADestroyedArtifactStopsWorking()
        {
            var notes = Notes(("Banner", "static: pt +3/+3 @creature.you#all"), ("Smash", "spell: destroy @artifact.opp"));
            var banner = new Card("b", "Banner", "fra", "Reality Fracture", Rarity.Common, "Artifact", "", null, null);

            var round = Battle.Fight(new[] { Creature(1, 1), Spell("Smash"), Land }, new[] { Creature(0, 9, "wall"), banner, Land }, false, notes);

            var smashed = round.Steps.First(s => s.Effect?.Step.Verb == "destroy");
            Assert.AreEqual((0, 9), smashed.Ai[0]);
        }

        [Test]
        public void Fight_ASagaReadsOneChapterATurn_ThenLeaves()
        {
            var notes = Notes(("Tale", "chapter 1: damage 1 @opp\nchapter 2,3: gain 1 @you"));
            var saga = new Card("s", "Tale", "fra", "Reality Fracture", Rarity.Common, "Enchantment Creature — Saga", "", 0, 4);

            var round = Battle.Fight(new[] { saga, Land, Land }, Lands, true, notes);

            CollectionAssert.AreEqual(new[] { "damage", "gain", "gain", "sacrifice" }, round.Steps.Select(s => s.Effect.Verb));
            Assert.IsNull(round.Steps.Last().Mine[0]);
        }

        [Test]
        public void Fight_UptoTargetsHitOnlyTheOtherSide()
        {
            var notes = Notes(("Bolts", "spell: destroy @creature#upto2"));

            var round = Battle.Fight(new[] { Creature(0, 1, "own"), Spell("Bolts"), Land },
                                     new[] { Creature(0, 1, "a"), Creature(0, 1, "b"), Creature(0, 1, "c") }, true, notes);

            var last = round.Steps.Last();
            Assert.IsNotNull(last.Mine[0]);
            Assert.AreEqual(1, last.Ai.Count(c => c != null));
        }

        [Test]
        public void Fight_ATappedCreatureCannotBlock_AndOneThatCannotBeBlockedGetsThrough()
        {
            var tap = Notes(("Net", "spell: tap @creature.opp"));
            var slip = Notes(("Sneak", "spell: forbid be-blocked @creature.you"));
            var wall = new[] { Creature(0, 9, "wall"), Land, Land };

            var tapped = Battle.Fight(new[] { Creature(2, 2), Spell("Net"), Land }, wall, true, tap);
            var unblockable = Battle.Fight(new[] { Creature(2, 2), Spell("Sneak"), Land }, wall, true, slip);

            Assert.AreEqual(Battle.Life - 2, tapped.Steps.First(s => s.Effect == null).AiLife); // only until the turn ends
            Assert.AreEqual(Outcome.Win, unblockable.Outcome);
        }

        [Test]
        public void Fight_AnActivatedAbilityIsUsedOnceARound_UnlessItCostsFiveOrMore()
        {
            var notes = Notes(("Pump", "act(mana): pt +1/+0 @self eot"));

            var cheap = Battle.Fight(new[] { Printed("Pump", "Creature", "{1}: +1/+0"), Land, Land }, Lands, true, notes);
            var dear = Battle.Fight(new[] { Printed("Pump", "Creature", "{4}{R}: +1/+0"), Land, Land }, Lands, true, notes);

            CollectionAssert.AreEqual(new[] { 3, 2, 1, 0 }, AiLifeAfterEachHit(cheap));
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 1, 0 }, AiLifeAfterEachHit(dear));
        }

        [Test]
        public void Fight_ActivatedAbilities_PayLife_AndOnlyANonCreatureSpendsItself()
        {
            var notes = Notes(("Zealot", "act(life(1),sac(@self)): damage 1 @opp"), ("Bomb", "act(sac(@self)): damage 1 @opp"),
                              ("Altar", "act(tap,life(1)): damage 1 @opp"));

            var creature = Battle.Fight(new[] { Printed("Zealot", "Creature", ""), Land, Land }, Lands, true, notes);
            var artifacts = Battle.Fight(new[] { Printed("Bomb", "Artifact", ""), Printed("Altar", "Artifact", ""), Land }, Lands, true, notes);

            Assert.AreEqual(Battle.Life, creature.PlayerLife);
            Assert.AreEqual((Battle.Life - 1, Battle.Life - 2), (artifacts.PlayerLife, artifacts.AiLife));
        }

        [Test]
        public void Fight_ALandThatEntersTriggers()
        {
            var notes = Notes(("Scout", "on enters @land.you: damage 1 @opp"));

            var round = Battle.Fight(new[] { Creature(0, 1, "Scout"), Land, Land }, Lands, true, notes);

            Assert.AreEqual(Battle.Life - 2, round.AiLife); // its own two lands, not the opponent's three
        }

        [Test]
        public void Fight_OtherCreaturesEnteringAndDyingTrigger()
        {
            var notes = Notes(("Warden", "on enters @creature.you.other: gain 1 @you"), ("Mourner", "on dies @creature.opp: gain 1 @you"),
                              ("Call", "spell: recruit"), ("Kill", "spell: destroy @creature.opp"));

            var entered = Battle.Fight(new[] { Creature(0, 1, "Warden"), Spell("Call"), Land }, Lands, true, notes);
            var died = Battle.Fight(new[] { Creature(0, 1, "Mourner"), Spell("Kill"), Land }, new[] { Creature(0, 1), Land, Land }, true, notes);

            Assert.AreEqual(Battle.Life + 1, entered.PlayerLife); // the token, not the Warden itself
            Assert.AreEqual(Battle.Life + 1, died.PlayerLife);
        }

        [Test]
        public void Fight_AGainTriggerThatGainsAgain_StopsAfterThreeTimes()
        {
            var notes = Notes(("Loop", "on gain @you: gain 1 @you"), ("Heal", "spell: gain 1 @you"));

            var round = Battle.Fight(new[] { Creature(0, 1, "Loop"), Spell("Heal"), Land }, Lands, true, notes);

            Assert.AreEqual(Battle.Life + 4, round.PlayerLife);
        }

        [Test]
        public void Fight_EquipmentSeesItsCreatureAttack_AndKnowsItAsIt()
        {
            var notes = Notes(("Sword", "on attacks @attached: put +1/+1 1 @it"));
            var sword = new Card("s", "Sword", "fra", "Reality Fracture", Rarity.Common, "Artifact — Equipment", "");

            var round = Battle.Fight(new[] { Creature(1, 1), sword, Land }, Lands, true, notes);

            CollectionAssert.AreEqual(new[] { 3, 0 }, round.Steps.Where(s => s.Effect == null).Select(s => s.AiLife));
        }

        [Test]
        public void Fight_UpkeepTextsComeEveryTurn_AndKeepTheRoundAlive()
        {
            var notes = Notes(("Pinger", "upkeep: damage 1 @opp"), ("Arena", "upkeep: draw 1 @you ; lose 1 @you"));

            var round = Battle.Fight(new[] { Creature(0, 1, "Pinger"), Creature(0, 1, "Arena"), Land }, Lands, true, notes);

            Assert.AreEqual(Outcome.Win, round.Outcome); // nobody attacks, the text alone takes all five life
            Assert.AreEqual(Battle.Life, round.PlayerLife); // a price without its draw is not paid
        }

        [Test]
        public void Fight_HittingThePlayerTriggers()
        {
            var notes = Notes(("Leech", "hits: gain 1 @you"));

            var round = Battle.Fight(new[] { Creature(2, 5, "Leech"), Land, Land }, Lands, true, notes);

            // three hits of 2 take the opponent's five life; after the last one the round is over
            Assert.AreEqual(Battle.Life + 2, round.PlayerLife);
        }

        [Test]
        public void Fight_UntilEndOfTurnEndsAfterEveryTurn_NotOnlyAfterTheFirst()
        {
            var notes = Notes(("Grower", "attacks: pt +1/+0 @self eot"));

            var round = Battle.Fight(new[] { Creature(1, 1, "Grower"), Land, Land }, Lands, true, notes);

            CollectionAssert.AreEqual(new[] { 3, 1, 0 }, round.Steps.Where(s => s.Effect == null).Select(s => s.AiLife));
        }

        [Test]
        public void Fight_APermanentBonusCountsWithoutACondition()
        {
            var notes = Notes(("Anthem", "static: pt +1/+1 @creature.you#all"));
            var anthem = new Card("a", "Anthem", "fra", "Reality Fracture", Rarity.Common, "Enchantment", "");

            var round = Battle.Fight(new[] { anthem, Creature(1, 1), Land }, Lands, true, notes);

            Assert.AreEqual(Battle.Life - 2, round.Steps[0].AiLife);
        }

        [Test]
        public void Fight_RecruitPutsASoldierIntoAFreeLane_OrACounterWhenFull()
        {
            var notes = Notes(("Call", "etb: recruit"), ("Cry", "spell: recruit"));

            var free = Battle.Fight(new[] { Creature(2, 2, "Call"), Land, Land }, Lands, true, notes);
            Assert.AreEqual((true, 1), (free.Steps[0].Token.Value.mine, free.Steps[0].Token.Value.lane));
            Assert.AreEqual((1, 1), free.Steps[0].Mine[1]);

            var full = Battle.Fight(new[] { Creature(2, 2, "Call"), Creature(1, 1), Creature(5, 5) }, Lands, true, notes);
            Assert.IsNull(full.Steps[0].Token);
            Assert.AreEqual((6, 6), full.Steps[0].Mine[2]);
        }

        [Test]
        public void Fight_AmassGrowsOneArmy()
        {
            var notes = Notes(("Two", "spell: amass Goblins 2"), ("Three", "spell: amass Goblins 3"));

            var round = Battle.Fight(new[] { Spell("Two"), Spell("Three"), Land }, Lands, true, notes);

            Assert.AreEqual((2, 2), round.Steps[0].Mine[0]);
            Assert.AreEqual((5, 5), round.Steps[1].Mine[0]);
            Assert.IsNull(round.Steps[1].Token);
        }

        [Test]
        public void Fight_ADyingCreatureTriggers_WithThePowerItHad_ButNotWhenExiled()
        {
            var notes = Notes(("Pair", "dies: amass Goblins power(@self)"), ("Kill", "spell: destroy @creature.opp"), ("Banish", "spell: exile @creature.opp"));
            var mine = new[] { Creature(3, 1, "Pair"), Land, Land };

            var killed = Battle.Fight(mine, new[] { Spell("Kill"), Land, Land }, false, notes);
            Assert.AreEqual("amass", killed.Steps[1].Effect.Verb);
            Assert.AreEqual((3, 3), killed.Steps[1].Mine[0]);

            var exiled = Battle.Fight(mine, new[] { Spell("Banish"), Land, Land }, false, notes);
            Assert.AreEqual(1, exiled.Steps.Count);
        }

        [Test]
        public void Fight_AttackTriggersComeBeforeTheDamage()
        {
            var notes = Notes(("Raider", "on attacks @creature.you once: amass Goblins 2"), ("Lancer", "attacks: damage 1 @opp"));

            var round = Battle.Fight(new[] { Creature(1, 1, "Raider"), Creature(1, 1, "Lancer"), Land }, Lands, true, notes);

            CollectionAssert.AreEqual(new[] { "amass", "damage" }, round.Steps.Take(2).Select(s => s.Effect.Verb));
            Assert.AreEqual(2, round.Steps[2].AiLife); // 5 - 1 from the trigger - 2 from the attack; the Army waits
        }

        [Test]
        public void Fight_StoriedNeedsTwoInTheDeck_AndEndsWithItsSource()
        {
            var notes = Notes(("Lord", "static: if(story) pt +1/+1 @creature.you#all"), ("Kill", "spell: destroy @creature.power>=2"));
            var lord = Legend(1, 1, "Lord");

            var alone = Battle.Fight(new[] { lord, Creature(1, 1), Land }, Lands, true, notes);
            Assert.AreEqual(3, alone.Steps[0].AiLife);

            var told = Battle.Fight(new[] { lord, Legend(1, 1, "Friend"), Land }, Lands, true, notes);
            Assert.AreEqual(1, told.Steps[0].AiLife);

            var ended = Battle.Fight(new[] { lord, Legend(0, 1, "Friend"), Land }, new[] { Spell("Kill"), Land, Land }, false, notes);
            Assert.AreEqual((0, 1), ended.Steps[0].Mine[1]);
        }

        [Test]
        public void Fight_CastingASpellTriggers_BeforeItsEffect_ForTheRightSpellsOnly()
        {
            var notes = Notes(("Mage", "on cast @spell.you.!creature: damage 1 @opp"), ("Heal", "spell: gain 2 @you"));

            var round = Battle.Fight(new[] { Creature(0, 1, "Mage"), Spell("Heal"), Creature(0, 1) }, Lands, true, notes);

            CollectionAssert.AreEqual(new[] { "damage", "gain" }, round.Steps.Select(s => s.Effect.Verb));
            Assert.AreEqual(4, round.Steps[1].AiLife);
        }

        [Test]
        public void Fight_AnOpponentsSpellTriggers_OnceOnly_AndNeverTheCardItself()
        {
            var notes = Notes(("Queen", "on cast @spell.opp.!creature once: recruit"), ("Echo", "on cast @spell.you: gain 1 @you"));

            var round = Battle.Fight(new[] { Creature(0, 1, "Queen"), Creature(0, 1, "Echo"), Land },
                                     new[] { Spell("a"), Spell("b"), Land }, true, notes);

            // Echo hears the Queen being cast, but not itself; the Queen recruits for the first of two spells
            CollectionAssert.AreEqual(new[] { "gain", "recruit" }, round.Steps.Where(s => s.Effect != null).Select(s => s.Effect.Verb));
        }

        [Test]
        public void Fight_TokensFillTheFreeLanes_TheRestBecomesCounters()
        {
            var notes = Notes(("Host", "spell: token 3 2/2 W Knight with=flying"));

            var round = Battle.Fight(new[] { Spell("Host"), Creature(1, 1), Land }, Lands, true, notes);

            Assert.AreEqual("Knight", round.Steps[0].Token.Value.card.Name);
            Assert.IsTrue(round.Steps[0].Token.Value.card.Has("Flying"));
            Assert.AreEqual((2, 2), round.Steps[1].Mine[2]);
            // no lane left: the third one strengthens the last token
            Assert.IsNull(round.Steps[2].Token);
            Assert.AreEqual((3, 3), round.Steps[2].Mine[2]);
        }

        [Test]
        public void Fight_ATokenBringsItsAbility()
        {
            var notes = Notes(("School", "spell: token 1 0/1 B Wizard {on cast @spell.you.!creature: damage 1 @opp}"), ("Heal", "spell: gain 1 @you"));

            var round = Battle.Fight(new[] { Spell("School"), Spell("Heal"), Land }, Lands, true, notes);

            CollectionAssert.AreEqual(new[] { "token", "damage", "gain" }, round.Steps.Select(s => s.Effect.Verb));
        }

        private static Card Spell(string name, int manaValue, string text = "") =>
            new Card(name, name, "fra", "Reality Fracture", Rarity.Common, "Sorcery", "", oracleText: text, manaValue: manaValue);

        [Test]
        public void Fight_ACastTriggerKnowsTheSpentMana_AndWhetherACreatureWasAimedAt()
        {
            var notes = Notes(("Opus", "on cast @spell.you.instant-or-sorcery: damage 1 @opp ; if(spent>=5) instead damage 2 @opp"),
                              ("Rep", "on cast @spell.you.instant-or-sorcery.at-creature: gain 1 @you"));

            var round = Battle.Fight(new[] { Creature(0, 1, "Opus"), Creature(0, 1, "Rep"), Spell("Big", 5, "Destroy target creature.") },
                                     Lands, true, notes);
            CollectionAssert.AreEqual(new[] { "damage", "gain" }, round.Steps.Where(s => s.Effect != null).Select(s => s.Effect.Verb));
            Assert.AreEqual(2, round.Steps[0].Effect.Amount);

            var small = Battle.Fight(new[] { Creature(0, 1, "Opus"), Creature(0, 1, "Rep"), Spell("Small", 1, "Draw a card.") }, Lands, true, notes);
            Assert.AreEqual(1, small.Steps.Single(s => s.Effect != null).Effect.Amount);
        }

        [Test]
        public void Fight_IncrementAndInfusion()
        {
            var notes = Notes(("Frac", "on cast @spell.you: if(increment) put +1/+1 1 @self"),
                              ("Heal", "spell: gain 1 @you"), ("Infuse", "spell: if(life-gained>=1) damage 2 @opp"));

            var round = Battle.Fight(new[] { Creature(1, 1, "Frac"), Spell("Heal", 2), Spell("Infuse", 1) }, Lands, true, notes);

            // the 2 mana spell is bigger than the 1/1, the 1 mana one is not bigger than the 2/2 it has become
            CollectionAssert.AreEqual(new[] { "put", "gain", "damage" }, round.Steps.Where(s => s.Effect != null).Select(s => s.Effect.Verb));
        }

        [Test]
        public void Fight_APreparedCardCastsItsBackFaceOnce()
        {
            var notes = Notes(("Twin", "etb: prepare @self\nattacks: prepare @self\n//\nspell: damage 1 @opp"));

            var round = Battle.Fight(new[] { Creature(1, 1, "Twin"), Land, Land }, Lands, true, notes);

            Assert.AreEqual(1, round.Steps.Count(s => s.Effect != null));
            Assert.AreEqual(3, round.Steps.First(s => s.Effect == null).AiLife);
        }

        [Test]
        public void Fight_ProliferateAddsToOwnCounters_AndTheArmyIsNamedAfterItsKind()
        {
            var notes = Notes(("Raise", "spell: amass Zombies 2"), ("Spread", "spell: proliferate"));

            var round = Battle.Fight(new[] { Spell("Raise"), Spell("Spread"), Creature(1, 1) }, Lands, true, notes);

            Assert.AreEqual("Zombie Army", round.Steps[0].Token.Value.card.Name);
            Assert.AreEqual((3, 3), round.Steps[1].Mine[0]);
            Assert.AreEqual((1, 1), round.Steps[1].Mine[2]); // no counter, nothing to add to
        }

        [Test]
        public void Fight_MobilizeHitsDirectly_AndFlurryWaitsForTheSecondCard()
        {
            var notes = Notes(("Horde", "attacks: mobilize 2"), ("Monk", "on cast @spell.you.second: gain 2 @you"));

            var rush = Battle.Fight(new[] { Creature(1, 1, "Horde"), Land, Land }, Lands, true, notes);
            Assert.AreEqual(3, rush.Steps[0].AiLife);
            Assert.AreEqual(2, rush.Steps[1].AiLife);

            var flurry = Battle.Fight(new[] { Creature(0, 1, "Monk"), Spell("one"), Spell("two") }, Lands, true, notes);
            var gain = flurry.Steps.Single(s => s.Effect != null);
            Assert.AreEqual(7, gain.PlayerLife);
        }

        [Test]
        public void Fight_ThreePoisonLosesTheRound()
        {
            var notes = Notes(("Snake", "kw: toxic(1)"), ("Drop", "spell: put poison 1 @opp ; proliferate"));

            var round = Battle.Fight(new[] { Creature(1, 1, "Snake"), Spell("Drop"), Land }, Lands, true, notes);

            // 1 from the spell, 1 from proliferate, 1 from the first hit
            Assert.AreEqual(3, round.AiPoison);
            Assert.AreEqual(Outcome.Win, round.Outcome);
            Assert.Greater(round.AiLife, 0);
        }

        [Test]
        public void Fight_ACorruptedSpellChecksThePoisonWhenItResolves()
        {
            var notes = Notes(("Drop", "spell: put poison 1 @opp"), ("Feed", "spell: if(corrupted) lose 3 @opp"));

            var round = Battle.Fight(new[] { Spell("Drop"), Spell("Feed"), Land }, Lands, true, notes);

            Assert.AreEqual(2, round.Steps[1].AiLife);
        }

        [Test]
        public void Fight_CorruptedAndEquipment()
        {
            var notes = Notes(("Hunter", "static: if(corrupted) grant flying @self"), ("Blade", "static: pt +2/+1 @attached"),
                              ("Drop", "spell: put poison 1 @opp"));
            var blade = new Card("Blade", "Blade", "fra", "Reality Fracture", Rarity.Common, "Artifact — Equipment", "");
            var wall = new[] { Creature(0, 9), Creature(0, 9), Creature(0, 9) };

            var round = Battle.Fight(new[] { Creature(1, 1, "Hunter"), blade, Spell("Drop") }, wall, true, notes);

            // poisoned, so the hunter flies over the wall, with the blade's +2/+1
            Assert.AreEqual(2, round.Steps.First(s => s.Effect == null).AiLife);
        }

        [Test]
        public void Fight_ForMirrodinEquipsItsOwnToken()
        {
            var notes = Notes(("Saw", "etb: token 1 2/2 R Rebel ; attach @self @it\nstatic: pt +3/+0 @attached"));
            var saw = new Card("Saw", "Saw", "fra", "Reality Fracture", Rarity.Common, "Artifact — Equipment", "");

            var round = Battle.Fight(new[] { saw, Creature(4, 4), Land }, Lands, true, notes);

            Assert.AreEqual("attach", round.Steps[1].Effect.Verb);
            Assert.AreEqual((5, 2), round.Steps[1].Mine[0]);
            Assert.AreEqual((4, 4), round.Steps[1].Mine[1]);
        }

        private static Card Aura(string name, string text) =>
            new Card(name, name, "fra", "Reality Fracture", Rarity.Common, "Enchantment — Aura", "", oracleText: text);

        [Test]
        public void Fight_AGoodAuraStrengthensTheOwnSide_AHarmfulOneLocksTheOpponent()
        {
            var notes = Notes(("Wings", "static: pt +2/+2 @attached"), ("Chains", "static: forbid attack @attached\nstatic: forbid block @attached"));

            var good = Battle.Fight(new[] { Creature(1, 1), Aura("Wings", "Enchant creature"), Land }, Lands, true, notes);
            Assert.AreEqual((3, 3), good.Steps[0].Mine[0]);

            var bad = Battle.Fight(new[] { Creature(2, 2), Aura("Chains", "Enchant creature"), Land }, new[] { Creature(9, 9), Land, Land }, true, notes);
            Assert.AreEqual((false, 0), (bad.Steps[0].Effect.Targets[0].Mine, bad.Steps[0].Effect.Targets[0].Lane));
            Assert.AreEqual(Outcome.Win, bad.Outcome); // the 9/9 neither blocks nor hits back
        }

        [Test]
        public void Fight_FlashbackCastsASecondTime_AndProwessGrows()
        {
            var notes = Notes(("Twice", "spell: gain 1 @you"));
            var twice = new Card("Twice", "Twice", "fra", "Reality Fracture", Rarity.Common, "Sorcery", "", keywords: "Flashback");

            var round = Battle.Fight(new[] { With("Prowess", 1, 1), twice, Land }, Lands, true, notes);

            Assert.AreEqual(2, round.Steps.Count(s => s.Effect != null));
            Assert.AreEqual((2, 2), round.Steps[0].Mine[0]);
        }

        private static Card With(string keywords, int power, int toughness) =>
            new Card(keywords, keywords, "fra", "Reality Fracture", Rarity.Common, "Creature", "", power, toughness, keywords: keywords);

        [Test]
        public void Fight_ASpellRemovesTheMostValuableEnemy_AndGivesNoBonus()
        {
            var notes = Notes(("Kill", "spell: destroy @creature"));
            var deck = new[] { Creature(1, 1), Spell("Kill"), Land };

            var round = Battle.Fight(deck, new[] { Creature(1, 1), Creature(4, 4), Land }, true, notes);

            Assert.AreEqual("destroy", round.Steps[0].Effect.Verb);
            Assert.AreEqual(1, round.Steps[0].Effect.Targets[0].Lane);
            CollectionAssert.AreEqual(new[] { (false, 1) }, round.Steps[0].Fallen);
            Assert.IsNull(round.Steps[0].Ai[1]);
            Assert.AreEqual(1, Battle.Attack(deck[0], deck, notes));
        }

        [Test]
        public void Fight_StopsAndAsks_UntilThePlayerHasChosen()
        {
            var notes = Notes(("Zap", "spell: damage 2 @any"));
            Card[] mine = { Spell("Zap"), Land, Land }, his = { Creature(1, 1), Creature(1, 2), Land };

            var waiting = Battle.Fight(mine, his, true, notes, _ => (int?)null);
            Assert.AreEqual(3, waiting.Pending.Options.Count(t => !t.Mine));
            Assert.IsEmpty(waiting.Steps);

            var done = Battle.Fight(mine, his, true, notes, c => c.Options.FindIndex(t => !t.Mine && t.Lane < 0));
            Assert.IsNull(done.Pending);
            Assert.AreEqual(3, done.Steps[0].AiLife);
        }

        [Test]
        public void Fight_UntilEndOfTurn_EndsAfterBothFirstTurns()
        {
            // 1/1 becomes 3/3 for two turns: it hits for 3 once, then for 1
            var notes = Notes(("Grow", "spell: pt +2/+2 @creature.you eot"));

            var round = Battle.Fight(new[] { Creature(1, 1), Spell("Grow"), Land }, new[] { Land, Land, Land }, true, notes);

            CollectionAssert.AreEqual(new[] { 5, 2, 1, 0 }, round.Steps.Select(s => s.AiLife));
        }

        [Test]
        public void Fight_ASpellWithoutTarget_WaitsAndAnEnterEffectCanWin()
        {
            var notes = Notes(("Kill", "spell: destroy @creature.opp"), ("Bolt", "etb: damage 5 @opp"));

            var idle = Battle.Fight(new[] { Spell("Kill"), Land, Land }, new[] { Land, Land, Land }, true, notes);
            Assert.IsEmpty(idle.Steps);

            var won = Battle.Fight(new[] { Creature(1, 1, "Bolt"), Land, Land }, new[] { Land, Land, Land }, false, notes);
            Assert.AreEqual(Outcome.Win, won.Outcome);
        }

        [Test]
        public void Fight_AStepItCannotPlayYet_LeavesTheSpellItsBonus()
        {
            var notes = Notes(("Look", "spell: draw 2 @you"));
            var deck = new[] { Creature(2, 2), Spell("Look"), Land };

            Assert.AreEqual(3, Battle.Attack(deck[0], deck, notes));
        }

        [Test]
        public void Fight_AModalSpell_AsksForTheModeThenTheTarget()
        {
            var notes = Notes(("Charm", "spell: choose 1\nmode: damage 3 @any\nmode: gain 2 @you"));
            Card[] mine = { Spell("Charm"), Land, Land }, his = { Creature(1, 3), Land, Land };

            var first = Battle.Fight(mine, his, true, notes, _ => (int?)null);
            Assert.AreEqual(2, first.Pending.Modes.Count);

            var answers = new Queue<int>(new[] { 1 });
            var healed = Battle.Fight(mine, his, true, notes, _ => answers.Count > 0 ? answers.Dequeue() : (int?)null);
            Assert.AreEqual(7, healed.Steps[0].PlayerLife);
        }

        [TestCase("etb: if(count(@creature.opp)>=2) damage 2 @opp", 5)]
        [TestCase("etb: if(count(@creature.opp)>=1) damage 2 @opp", 3)]
        [TestCase("etb: damage 1 @opp ; if(kicked) instead damage 4 @opp", 1)]
        [TestCase("etb: damage 1 @opp ; if(life(@you)<=2) instead damage 4 @opp", 4)]
        [TestCase("etb: draw 1 @you > damage 2 @opp", 5)]
        [TestCase("etb: damage count(@creature.you) @opp", 4)]
        [TestCase("cost: discard(1)\netb: damage 2 @opp", 5)]
        [TestCase("etb: draw 1 @player ; lose 2 @it", 5)]
        [TestCase("etb: exile @creature.opp ; raise @it ; damage 2 @opp", 5)]
        public void Fight_ConditionsCostsAndCounts(string lines, int aiLifeAfterOpening)
        {
            var notes = Notes(("Test", lines));

            // the AI starts and cannot attack, so the first recorded life is the one after the opening
            var round = Battle.Fight(new[] { Creature(1, 1, "Test"), Land, Land }, new[] { Creature(0, 9), Land, Land }, true, notes);

            Assert.AreEqual(aiLifeAfterOpening, round.Steps.FirstOrDefault(s => s.Effect != null)?.AiLife ?? Battle.Life);
        }

        [Test]
        public void Fight_TwoCreaturesFight()
        {
            var notes = Notes(("Duel", "spell: fight @creature.you @creature.opp"));

            var round = Battle.Fight(new[] { Creature(3, 4), Spell("Duel"), Land }, new[] { Creature(2, 3), Land, Land }, true, notes);

            CollectionAssert.AreEqual(new[] { (false, 0) }, round.Steps[0].Fallen);
        }

        [Test]
        public void Fight_ACreatureEnteringWithCounters_SurvivesAsZeroZero()
        {
            var notes = Notes(("Hydra", "etb: put +1/+1 X @self"));

            var round = Battle.Fight(new[] { Creature(0, 0, "Hydra"), Land, Land }, new[] { Land, Land, Land }, true, notes);

            Assert.AreEqual((3, 3), round.Steps[0].Mine[0]);
        }

        [Test]
        public void Fight_ATappedCreature_IsReportedAsLocked()
        {
            var notes = Notes(("Frost", "spell: tap @creature.opp"));

            var round = Battle.Fight(new[] { Creature(1, 1), Spell("Frost"), Land }, new[] { Creature(1, 5), Land, Land }, true, notes);

            Assert.AreEqual(Lock.Tapped | Lock.NoAttack | Lock.NoBlock, round.Steps[0].AiLocks[0]);
            Assert.AreEqual(Lock.None, round.Steps[0].MineLocks[0]);
        }

        [Test]
        public void Fight_AFoodToken_IsEatenForThreeLife()
        {
            var notes = Notes(("Feast", "spell: token 2 Food"));

            var round = Battle.Fight(new[] { Creature(1, 1), Spell("Feast"), Land }, new[] { Creature(1, 5), Land, Land }, true, notes);

            Assert.AreEqual(Battle.Life + 6, round.Steps[0].PlayerLife);
        }

        [Test]
        public void PictureFor_TakesTheSameName_AndPrefersTheSameSize()
        {
            var pictures = new[] { Creature(1, 1, "Soldier"), Creature(2, 2, "Cadet"), Creature(3, 3, "soldier") };

            Assert.AreSame(pictures[2], Battle.PictureFor(Creature(3, 3, "Soldier"), pictures));
            Assert.IsNull(Battle.PictureFor(Creature(1, 1, "Hero"), pictures));
        }

        [Test]
        public void ChoosePicture_ReplacesTheChoiceForThatTokenOnly()
        {
            Card Picture(string id, string name) => new Card(id, name, "tfra", "Tokens", Rarity.Common, "Token Creature", "", 1, 1);
            var pictures = new[] { Picture("a", "Soldier"), Picture("b", "Soldier"), Picture("c", "Beast") };

            CollectionAssert.AreEqual(new[] { "c", "b" }, Battle.ChoosePicture(new[] { "a", "c" }, pictures[1], pictures));
        }

        // every translated entry in one fight must neither throw nor loop
        [Test]
        public void Fight_EveryTranslatedCard_PlaysThrough()
        {
            var words = new CardNotes(File.ReadAllText("Assets/Data/card-words.txt"));
            var random = new System.Random(1);
            var all = new[] { "fra", "fin", "hob", "sos", "war", "tdm", "one", "fdn", "isd", "otj", "kld", "ogw", "jou", "tor", "mm2", "ema", "bbd", "9ed", "clb", "cmm", "cmr", "trk", "msh", "tmt", "ecl", "tla", "spm", "eoe", "dft", "inr", "j25", "dsk", "mb2", "blb", "acr", "mh3", "clu", "mkm", "rvr", "lci", "woe", "ltr", "mom", "dmr", "j22", "bro", "dmu", "2x2", "snc", "neo", "vow", "mid" }.SelectMany(s => words.Parse(File.ReadAllText($"Assets/Data/card-notes/{s}.txt"))).ToList();
            Assert.AreEqual(13912, all.Count); // every distinct card of the 52 translated sets
            var notes = all.ToDictionary(p => p.Key, p => p.Value);
            Card Any()
            {
                var key = all[random.Next(all.Count)].Key.Split('|');
                bool creature = random.Next(2) == 0;
                return new Card(key[1], key[1], key[0], key[0], Rarity.Common, creature ? "Creature" : "Instant", "",
                                creature ? random.Next(1, 6) : (int?)null, creature ? random.Next(1, 6) : (int?)null);
            }
            for (int n = 0; n < 2000; n++)
                Battle.Fight(new[] { Any(), Any(), Any() }, new[] { Any(), Any(), Any() }, n % 2 == 0,
                             c => notes.TryGetValue(c.SetCode + "|" + c.Name, out var a) ? a : null);
        }
    }
}
