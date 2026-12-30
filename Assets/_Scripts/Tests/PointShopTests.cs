using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class PointShopTests
    {
        private static Card Make(string id, Rarity rarity) =>
            new Card(id, id, "fra", "Reality Fracture", rarity, "Creature", "", 1, 1);

        [Test]
        public void TryBuy_SpendsPointsFromDuplicates_OnMissingCardsOnly()
        {
            var rare = Make("r", Rarity.Rare);
            var common = Make("c", Rarity.Common);
            var set = new[] { rare, common };
            var collection = new Collection();
            collection.Add(new[] { rare, rare, rare }); // two duplicates: 10 points

            Assert.AreEqual(10, PointShop.Balance(collection, "fra", set));
            Assert.IsFalse(PointShop.TryBuy(collection, "fra", set, rare, false), "already owned");
            Assert.IsFalse(PointShop.TryBuy(collection, "fra", set, common, true), "a special common costs 20");
            Assert.IsTrue(PointShop.TryBuy(collection, "fra", set, common, false));
            Assert.AreEqual((1, 5), (collection.CountOf("c"), PointShop.Balance(collection, "fra", set)));
        }

        [Test]
        public void SpentPoints_SurviveSaving()
        {
            var collection = new Collection();
            collection.Spend("fra", 7);
            collection.Spend("fra", 3);

            var loaded = Collection.FromSnapshot(collection.ToSnapshot());

            Assert.AreEqual(10, loaded.SpentOn("fra"));
            Assert.AreEqual(0, loaded.SpentOn("fin"));
        }
    }
}
