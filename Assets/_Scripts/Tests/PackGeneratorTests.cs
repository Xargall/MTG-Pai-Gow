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
        public void SameSeed_GivesSamePack()
        {
            var a = new PackGenerator("fra", FakeSet(), new Random(7)).Open();
            var b = new PackGenerator("fra", FakeSet(), new Random(7)).Open();

            CollectionAssert.AreEqual(a.Cards.Select(c => c.Id), b.Cards.Select(c => c.Id));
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
