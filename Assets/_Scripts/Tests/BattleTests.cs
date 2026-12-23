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

        [Test]
        public void Strength_SpellsAddAttack_LandsAddNothing()
        {
            var (attack, defense) = Battle.Strength(new[] { Creature(2, 3), Other("Instant"), Other("Basic Land") });

            Assert.AreEqual(3, attack);
            Assert.AreEqual(3, defense);
        }

        [Test]
        public void Fight_RepeatsBlowsUntilOneSideFalls()
        {
            // 2 damage against 1 damage: Kai falls on the third blow, the player still has 2 life
            var round = Battle.Fight(new[] { Creature(4, 2) }, new[] { Creature(3, 2) });

            Assert.AreEqual(Outcome.Win, round.Outcome);
            Assert.AreEqual(2, round.PlayerLife);
            Assert.AreEqual(0, round.KaiLife);
        }

        [Test]
        public void Blows_ListsTheLifeAfterEveryExchange()
        {
            var blows = Battle.Blows(new[] { Creature(4, 2) }, new[] { Creature(3, 2) });

            CollectionAssert.AreEqual(new[] { (4, 3), (3, 1), (2, 0) }, blows);
            Assert.IsEmpty(Battle.Blows(new[] { Creature(1, 5) }, new[] { Creature(1, 5) }));
        }

        [Test]
        public void Fight_IsADraw_WhenNobodyGetsThroughOrBothFallTogether()
        {
            var wall = Battle.Fight(new[] { Creature(1, 5) }, new[] { Creature(1, 5) });
            var trade = Battle.Fight(new[] { Creature(6, 1) }, new[] { Creature(6, 1) });

            Assert.AreEqual(Outcome.Draw, wall.Outcome);
            Assert.AreEqual(Battle.Life, wall.PlayerLife);
            Assert.AreEqual(Outcome.Draw, trade.Outcome);
            Assert.AreEqual(0, trade.PlayerLife);
        }

        private static Card With(string keywords, int power, int toughness) =>
            new Card(keywords, keywords, "fra", "Reality Fracture", Rarity.Common, "Creature", "", power, toughness, "", keywords);

        [Test]
        public void Damage_FlyingPassesTheWall_UnlessReachOrFlying()
        {
            var flyer = new[] { With("Flying", 2, 2) };

            Assert.AreEqual(2, Battle.Damage(flyer, new[] { Creature(1, 5) }));
            Assert.AreEqual(0, Battle.Damage(flyer, new[] { With("Reach", 1, 5) }));
            Assert.AreEqual(0, Battle.Damage(flyer, new[] { With("Flying", 1, 5) }));
        }

        [Test]
        public void Damage_DeathtouchAlwaysGetsOneThrough()
        {
            Assert.AreEqual(1, Battle.Damage(new[] { With("Deathtouch", 1, 1) }, new[] { Creature(1, 9) }));
        }

        [Test]
        public void Fight_FirstStrikeFellsBeforeTheOtherHitsBack()
        {
            var round = Battle.Fight(new[] { With("First strike", 5, 0) }, new[] { Creature(9, 0) });

            Assert.AreEqual(Outcome.Win, round.Outcome);
            Assert.AreEqual(Battle.Life, round.PlayerLife);
        }

        [Test]
        public void Blows_LifelinkHeals_AndAnEndlessFightStopsAtTheCap()
        {
            var healer = new[] { With("Lifelink", 1, 0) };
            var blows = Battle.Blows(healer, new[] { With("Lifelink", 1, 0) });

            Assert.AreEqual(Battle.MaxBlows, blows.Count);
            Assert.AreEqual((5, 5), blows[blows.Count - 1]);
        }

        [Test]
        public void Judge_CountsRoundWins_ThenRemainingLife()
        {
            var bigWin = new Round(Outcome.Win, 5, 0);
            var smallWin = new Round(Outcome.Win, 1, 0);
            var smallLoss = new Round(Outcome.Loss, 0, 1);
            var draw = new Round(Outcome.Draw, 5, 5);

            Assert.AreEqual(Outcome.Win, Battle.Judge(new[] { smallWin, smallWin, smallLoss, draw }));
            Assert.AreEqual(Outcome.Win, Battle.Judge(new[] { bigWin, smallLoss, draw, draw }));
            Assert.AreEqual(Outcome.Draw, Battle.Judge(new[] { smallWin, smallLoss, draw, draw }));
        }

        [Test]
        public void KaiDecks_AreValid_AndInvalidDecksAreRejected()
        {
            var pack = Enumerable.Range(0, 14).Select(i => Creature(1, 1, "card" + i)).ToList();

            var decks = Battle.KaiDecks(pack, new Random(3));
            Assert.IsTrue(Battle.AreValid(decks, pack));

            decks[1][0] = decks[0][0]; // the same card twice
            Assert.IsFalse(Battle.AreValid(decks, pack));
        }

        [Test]
        public void Reward_WinnerTakesBoth_DrawKeepsOwn()
        {
            var own = new List<Card> { Creature(1, 1, "mine") };
            var kai = new List<Card> { Creature(1, 1, "his") };

            Assert.AreEqual(2, Battle.Reward(Outcome.Win, own, kai).Count);
            CollectionAssert.AreEqual(own, Battle.Reward(Outcome.Draw, own, kai));
            Assert.IsEmpty(Battle.Reward(Outcome.Loss, own, kai));
        }
    }
}
