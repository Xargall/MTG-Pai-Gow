using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class BattleTests
    {
        private static Card Creature(int power, int toughness, string id = "c") =>
            new Card(id, id, "fra", "Reality Fracture", Rarity.Common, "Creature", "", power, toughness);

        private static Card Other(string type, string id = "o") =>
            new Card(id, id, "fra", "Reality Fracture", Rarity.Common, type, "");

        private static Card With(string keywords, int power, int toughness) =>
            new Card(keywords, keywords, "fra", "Reality Fracture", Rarity.Common, "Creature", "", power, toughness, "", keywords);

        private static Card[] Deck(params Card[] cards) => cards;
        private static readonly Card Land = Other("Basic Land");

        [Test]
        public void OnlyTheFrontFaceDecidesWhetherACardFights()
        {
            Assert.IsFalse(Battle.Fights(new Card("q", "q", "fin", "Final Fantasy", Rarity.Rare, "Enchantment // Creature — Bird", "")));
            Assert.IsTrue(Battle.Fights(new Card("w", "w", "fin", "Final Fantasy", Rarity.Rare, "Creature — Bird // Land", "")));
        }

        [Test]
        public void Fight_AnEmptyLaneLetsTheAttackerThrough()
        {
            var round = Battle.Fight(Deck(Creature(3, 3)), Deck(Land), true);

            Assert.AreEqual(Outcome.Win, round.Outcome);
            CollectionAssert.AreEqual(new[] { 2, 0 }, round.Steps.Select(s => s.AiLife));
        }

        [Test]
        public void Fight_TheOneWhoStartsWinsARace()
        {
            // both hit an empty lane for 3: whoever attacks first is first at 0
            Card[] left = Deck(Creature(3, 3), Land), right = Deck(Land, Creature(3, 3));

            Assert.AreEqual(Outcome.Win, Battle.Fight(left, right, true).Outcome);
            Assert.AreEqual(Outcome.Loss, Battle.Fight(left, right, false).Outcome);
        }

        [Test]
        public void Fight_AFelledBlockerOpensTheLane()
        {
            var round = Battle.Fight(Deck(Creature(5, 5)), Deck(Creature(1, 1)), true);

            CollectionAssert.AreEqual(new[] { (false, 0) }, round.Steps[0].Fallen);
            Assert.AreEqual(Battle.Life, round.Steps[0].AiLife);
            Assert.AreEqual(Outcome.Win, round.Outcome);
        }

        [Test]
        public void Fight_IsADraw_WhenNobodyCanAchieveAnything()
        {
            var round = Battle.Fight(Deck(Creature(1, 5)), Deck(Creature(1, 5)), true);

            Assert.AreEqual(Outcome.Draw, round.Outcome);
            Assert.IsEmpty(round.Steps);
            Assert.AreEqual(Outcome.Draw, Battle.Fight(Deck(Land), Deck(Land), true).Outcome);
        }

        [Test]
        public void Attack_EverySpellGivesOne_LandsNothing()
        {
            var creature = Creature(2, 3);

            Assert.AreEqual(4, Battle.Attack(creature, Deck(creature, Other("Instant"), Other("Artifact"))));
            Assert.AreEqual(2, Battle.Attack(creature, Deck(creature, Land)));
        }

        [Test]
        public void Fight_FlyingPassesTheBlocker_UnlessReachOrFlying()
        {
            var flyer = Deck(With("Flying", 2, 2));

            Assert.AreEqual(Outcome.Win, Battle.Fight(flyer, Deck(Creature(1, 5)), true).Outcome);
            Assert.AreEqual(Outcome.Draw, Battle.Fight(flyer, Deck(With("Reach", 1, 5)), true).Outcome);
            Assert.AreEqual(Outcome.Draw, Battle.Fight(flyer, Deck(With("Flying", 1, 5)), true).Outcome);
        }

        [Test]
        public void Fight_FirstStrikeFellsBeforeTheOtherHitsBack()
        {
            var step = Battle.Fight(Deck(With("First strike", 3, 1)), Deck(Creature(9, 3)), true).Steps[0];

            CollectionAssert.AreEqual(new[] { (false, 0) }, step.Fallen);
            Assert.AreEqual(1, step.Hits.Count);
        }

        [Test]
        public void Fight_DoubleStrikeHitsInBothSteps()
        {
            var round = Battle.Fight(Deck(With("Double strike", 3, 3)), Deck(Land), true);

            CollectionAssert.AreEqual(new[] { 2, 0 }, round.Steps.Select(s => s.AiLife));
            Assert.IsTrue(round.Steps.All(s => s.PlayerAttacks));
        }

        [Test]
        public void Fight_DoubleStrikeDoesNotPassABlockerItJustFelled()
        {
            var round = Battle.Fight(Deck(With("Double strike", 3, 3)), Deck(Creature(1, 1)), true);

            Assert.AreEqual(Battle.Life, round.Steps[0].AiLife);
            Assert.AreEqual(2, round.Steps[1].AiLife); // the next turn, the lane is empty now
        }

        [Test]
        public void Fight_TrampleSendsTheRestThrough_WithDeathtouchAllButOne()
        {
            Assert.AreEqual(3, Battle.Fight(Deck(With("Trample", 4, 9)), Deck(Creature(1, 2)), true).Steps[0].AiLife);
            Assert.AreEqual(2, Battle.Fight(Deck(With("Trample,Deathtouch", 4, 9)), Deck(Creature(1, 8)), true).Steps[0].AiLife);
        }

        [Test]
        public void Fight_DeathtouchFellsTheBiggerCreature()
        {
            var step = Battle.Fight(Deck(With("Deathtouch", 1, 1)), Deck(Creature(9, 9)), true).Steps[0];

            CollectionAssert.AreEquivalent(new[] { (true, 0), (false, 0) }, step.Fallen);
        }

        [Test]
        public void Fight_MenaceCanOnlyBeBlocked_WithASecondBlockerBesideIt()
        {
            var menace = With("Menace", 2, 2);

            var alone = Battle.Fight(Deck(menace), Deck(Creature(0, 5)), true);
            Assert.AreEqual(Battle.Life - 2, alone.Steps[0].AiLife);

            var helped = Battle.Fight(Deck(menace, Land), Deck(Creature(0, 5), Creature(0, 5)), true);
            Assert.AreEqual(Outcome.Draw, helped.Outcome);
            Assert.AreEqual(0, helped.Steps.Count);

            // a ground creature is no help against a flying menace
            var flying = Battle.Fight(Deck(With("Flying,Menace", 2, 2), Land), Deck(With("Reach", 0, 5), Creature(0, 5)), true);
            Assert.AreEqual(Battle.Life - 2, flying.Steps[0].AiLife);
        }

        [Test]
        public void Fight_LifelinkGainsTheDamage_AndAnEndlessFightIsADraw()
        {
            var healer = With("Lifelink", 1, 1);
            Assert.AreEqual(Battle.Life + 1, Battle.Fight(Deck(healer), Deck(Land), true).Steps[0].PlayerLife);

            var round = Battle.Fight(Deck(healer, Land), Deck(Land, healer), true);
            Assert.AreEqual(Outcome.Draw, round.Outcome);
            Assert.AreEqual(Battle.MaxTurns, round.Steps.Count);
        }

        [Test]
        public void Fight_ADefenderNeverAttacks()
        {
            Assert.AreEqual(Outcome.Draw, Battle.Fight(Deck(With("Defender", 5, 5)), Deck(Land), true).Outcome);
        }

        // Safety net for rebuilding Fight: every hit, death and life total of many mixed rounds. A rule change
        // changes the number on purpose; a pure rebuild must not.
        [Test]
        public void Fight_ManyMixedRounds_KeepTheirExactCourse()
        {
            var random = new Random(1);
            var log = new System.Text.StringBuilder();
            Card Any()
            {
                if (random.Next(6) == 0) return random.Next(2) == 0 ? Land : Other("Instant");
                var keywords = string.Join(",", Battle.Abilities.Where(_ => random.Next(6) == 0));
                return With(keywords, random.Next(0, 6), random.Next(0, 6));
            }
            for (int n = 0; n < 5000; n++)
            {
                var round = Battle.Fight(Deck(Any(), Any(), Any()), Deck(Any(), Any(), Any()), n % 2 == 0);
                log.Append(round.Outcome).Append(round.PlayerLife).Append(round.AiLife);
                foreach (var step in round.Steps)
                {
                    log.Append('|').Append(step.PlayerAttacks).Append(step.PlayerLife).Append(step.AiLife);
                    foreach (var h in step.Hits) log.Append($" {h.Lane}{h.ByPlayer}{h.ToCreature},{h.ToLife}");
                    foreach (var f in step.Fallen) log.Append($" x{f.mine}{f.lane}");
                }
            }

            Assert.AreEqual("5484f529", CardNotes.Hash(log.ToString()));
        }

        [Test]
        public void Judge_CountsRoundWins()
        {
            Round win = new Round { Outcome = Outcome.Win }, loss = new Round { Outcome = Outcome.Loss }, draw = new Round { Outcome = Outcome.Draw };

            Assert.AreEqual(Outcome.Win, Battle.Judge(new[] { win, win, loss, draw }));
            Assert.AreEqual(Outcome.Loss, Battle.Judge(new[] { loss, draw, draw, draw }));
            Assert.AreEqual(Outcome.Draw, Battle.Judge(new[] { win, loss, win, loss }));
        }

        [Test]
        public void AiDecks_AreValid_AndInvalidDecksAreRejected()
        {
            var pack = Enumerable.Range(0, 14).Select(i => Creature(1, 1, "card" + i)).ToList();

            var decks = Battle.AiDecks(pack, new Random(3));
            Assert.IsTrue(Battle.AreValid(decks, pack));

            decks[1][0] = decks[0][0]; // the same card twice
            Assert.IsFalse(Battle.AreValid(decks, pack));
        }

        [Test]
        public void Reward_WinnerTakesBoth_DrawKeepsOwn()
        {
            var own = new List<Card> { Creature(1, 1, "mine") };
            var ai = new List<Card> { Creature(1, 1, "his") };

            Assert.AreEqual(2, Battle.Reward(Outcome.Win, own, ai).Count);
            CollectionAssert.AreEqual(own, Battle.Reward(Outcome.Draw, own, ai));
            Assert.IsEmpty(Battle.Reward(Outcome.Loss, own, ai));
        }
    }
}
