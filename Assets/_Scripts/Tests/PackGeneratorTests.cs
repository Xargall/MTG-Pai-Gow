using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class PackGeneratorTests
    {
        // A small fake set, big enough to fill every slot without running out of cards.
        private static List<Card> FakeSet()
        {
            var set = new List<Card>();
            void Add(int n, Rarity r, string type)
            {
                for (int i = 0; i < n; i++)
                    set.Add(new Card($"{r}-{type}-{i}", $"{r} {type} {i}", "fra", "Reality Fracture", r, type, "http://x/img", 2, 2));
            }
            Add(30, Rarity.Common, "Creature");
            Add(15, Rarity.Uncommon, "Creature");
            Add(10, Rarity.Rare, "Creature");
            Add(3, Rarity.Mythic, "Creature");
            Add(5, Rarity.Common, "Basic Land");
            return set;
        }

        [Test]
        public void Open_LeavesOutCardsThatNoBoosterHolds()
        {
            var set = new System.Collections.Generic.List<Card>();
            foreach (Rarity rarity in new[] { Rarity.Common, Rarity.Uncommon, Rarity.Rare })
                for (int i = 0; i < 12; i++)
                    set.Add(new Card(rarity + "-" + i, "c", "fdn", "Foundations", rarity, "Creature", "", 1, 1,
                                     outsideBoosters: i >= 8));
            var generator = new PackGenerator("fdn", set, new System.Random(1));

            for (int n = 0; n < 200; n++)
                foreach (var card in generator.Open().Cards) Assert.IsFalse(card.OutsideBoosters);
        }

        private static Card Token(string id, string name) =>
            new Card(id, name, "tfra", "Tokens", Rarity.Common, "Token Creature", "", 1, 1);

        [Test]
        public void Open_AddsEveryTokenItsCardsCreateOnce_OnTopOfTheCards()
        {
            var set = FakeSet().Select(c => new Card(c.Id, c.Name, c.SetCode, c.SetName, c.Rarity, c.TypeLine, "", 2, 2, tokenIds: "s,s2")).ToList();
            var tokens = new[] { Token("s", "Soldier"), Token("s2", "Soldier"), Token("x", "Beast") };

            var pack = new PackGenerator("fra", set, new Random(1), tokens).Open();

            Assert.AreEqual(14, pack.Cards.Count);
            CollectionAssert.AreEqual(new[] { "s" }, pack.Tokens.Select(t => t.Id)); // two pictures, one token
        }

        [Test]
        public void Open_WithoutATokenCreator_AddsOneRandomToken_AndNoneWhenTheSetHasNoTokens()
        {
            var tokens = new[] { Token("s", "Soldier"), Token("x", "Beast") };

            Assert.AreEqual(1, new PackGenerator("fra", FakeSet(), new Random(1), tokens).Open().Tokens.Count);
            Assert.AreEqual(0, new PackGenerator("fra", FakeSet(), new Random(1)).Open().Tokens.Count);
        }

        [Test]
        public void Pack_HasFourteenDistinctCards_WithSlotMinimums()
        {
            var generator = new PackGenerator("fra", FakeSet(), new Random(42));

            for (int i = 0; i < 500; i++)
            {
                var cards = generator.Open().Cards;

                Assert.AreEqual(14, cards.Count);
                Assert.AreEqual(14, cards.Select(c => c.Id).Distinct().Count(), "duplicate card in pack");
                // Wildcards can add more of any kind, so these are lower bounds.
                Assert.GreaterOrEqual(cards.Count(c => !c.IsLand && c.Rarity == Rarity.Common), 7);
                Assert.GreaterOrEqual(cards.Count(c => !c.IsLand && c.Rarity == Rarity.Uncommon), 3);
                Assert.GreaterOrEqual(cards.Count(c => !c.IsLand && (c.Rarity == Rarity.Rare || c.Rarity == Rarity.Mythic)), 1);
                Assert.GreaterOrEqual(cards.Count(c => c.IsLand), 1);
            }
        }

        [Test]
        public void OldSet_WithoutMythicsAndLands_StillFillsAPack()
        {
            var old = FakeSet().Where(c => c.Rarity != Rarity.Mythic && !c.IsLand).ToList();
            var generator = new PackGenerator("lea", old, new Random(3));

            Assert.IsFalse(generator.HasMythics);
            for (int i = 0; i < 500; i++)
            {
                var cards = generator.Open().Cards;
                Assert.AreEqual(14, cards.Select(c => c.Id).Distinct().Count());
                Assert.GreaterOrEqual(cards.Count(c => c.Rarity == Rarity.Common), 8);
                Assert.GreaterOrEqual(cards.Count(c => c.Rarity == Rarity.Rare), 1);
            }
        }

        [Test]
        public void MythicChance_MatchesOpenedPacks()
        {
            var generator = new PackGenerator("fra", FakeSet(), new Random(7));
            const int packs = 20000;
            int withMythic = 0;
            for (int i = 0; i < packs; i++)
                if (generator.Open().Cards.Any(c => c.Rarity == Rarity.Mythic)) withMythic++;

            Assert.AreEqual(PackGenerator.MythicChance(), withMythic / (double)packs, 0.01);
        }

        [Test]
        public void Wildcards_FavorCommonsOverRaresAndMythics()
        {
            // 20 cards per rarity: a uniform wildcard would add ~0.65 commons per pack, a weighted one ~1.1.
            var set = new List<Card>();
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
                for (int i = 0; i < 20; i++)
                    set.Add(new Card($"{r}-{i}", $"{r} {i}", "fra", "Reality Fracture", r, "Creature", "http://x/img", 2, 2));
            set.Add(new Card("land-1", "Forest", "fra", "Reality Fracture", Rarity.Common, "Basic Land", "http://x/img"));
            set.Add(new Card("land-2", "Island", "fra", "Reality Fracture", Rarity.Common, "Basic Land", "http://x/img"));

            var generator = new PackGenerator("fra", set, new Random(3));
            int packs = 3000, commons = 0;
            for (int i = 0; i < packs; i++)
                commons += generator.Open().Cards.Count(c => !c.IsLand && c.Rarity == Rarity.Common);

            Assert.Greater(commons / (double)packs, 7.9);
        }

        [Test]
        public void SameSeed_GivesSamePack()
        {
            var a = new PackGenerator("fra", FakeSet(), new Random(7)).Open();
            var b = new PackGenerator("fra", FakeSet(), new Random(7)).Open();

            CollectionAssert.AreEqual(a.Cards.Select(c => c.Id), b.Cards.Select(c => c.Id));
        }

        [Test]
        public void WonderPick_HasFiveDistinctCards()
        {
            var generator = new PackGenerator("fra", FakeSet(), new Random(5));
            for (int i = 0; i < 50; i++)
            {
                var ids = generator.OpenWonderPick().Cards.Select(c => c.Id).ToList();
                Assert.AreEqual(5, ids.Count);
                Assert.AreEqual(5, ids.Distinct().Count());
            }
        }

        [Test]
        public void TooSmallSet_Throws()
        {
            var tiny = FakeSet().Take(5).ToList();
            var generator = new PackGenerator("fra", tiny, new Random(1));

            Assert.Throws<InvalidOperationException>(() => generator.Open());
        }
    }
}
