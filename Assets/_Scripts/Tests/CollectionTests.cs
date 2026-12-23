using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using MtgPaiGow.Client;
using MtgPaiGow.Core;

namespace MtgPaiGow.Core.Tests
{
    public class CollectionTests
    {
        private static Card MakeCard(string id) => new Card(id, id, "fra", "Reality Fracture", Rarity.Common, "Creature", "", null, null);

        [Test]
        public void Add_CountsDuplicates()
        {
            var collection = new Collection();
            collection.Add(new List<Card> { MakeCard("a"), MakeCard("b"), MakeCard("a") });

            Assert.AreEqual(2, collection.CountOf("a"));
            Assert.AreEqual(1, collection.CountOf("b"));
            Assert.AreEqual(0, collection.CountOf("zzz"));
            Assert.AreEqual(2, collection.UniqueCount);
            Assert.AreEqual(3, collection.TotalCount);
        }

        [Test]
        public void CountByRarity_CountsCopiesOnce()
        {
            var rare = new Card("r", "r", "fra", "Reality Fracture", Rarity.Rare, "Creature", "", null, null);
            var collection = new Collection();
            collection.Add(new List<Card> { MakeCard("a"), MakeCard("a"), MakeCard("a") });

            var (owned, total) = collection.CountByRarity(new List<Card> { MakeCard("a"), MakeCard("b"), rare });

            CollectionAssert.AreEqual(new[] { 1, 0, 0, 0 }, owned);
            CollectionAssert.AreEqual(new[] { 2, 0, 1, 0 }, total);
        }

        [Test]
        public void Snapshot_RoundTrips()
        {
            var collection = new Collection();
            collection.Add(new List<Card> { MakeCard("a"), MakeCard("a"), MakeCard("b") });

            var restored = Collection.FromSnapshot(collection.ToSnapshot());

            Assert.AreEqual(2, restored.CountOf("a"));
            Assert.AreEqual(1, restored.CountOf("b"));
        }

        [Test]
        public void FromSnapshot_SkipsDamagedEntries()
        {
            var snapshot = new CollectionSnapshot();
            snapshot.entries.Add(new CollectionEntry { cardId = "", count = 3 });
            snapshot.entries.Add(new CollectionEntry { cardId = "neg", count = -1 });
            snapshot.entries.Add(null);
            snapshot.entries.Add(new CollectionEntry { cardId = "ok", count = 2 });

            var collection = Collection.FromSnapshot(snapshot);

            Assert.AreEqual(1, collection.UniqueCount);
            Assert.AreEqual(2, collection.CountOf("ok"));
            Assert.AreEqual(0, Collection.FromSnapshot(null).UniqueCount);
        }

        [Test]
        public void Store_SavesAndLoads_AndSurvivesCorruptFile()
        {
            var dir = Path.Combine(Path.GetTempPath(), "mtgpaigow-test-" + System.Guid.NewGuid());
            try
            {
                var store = new CollectionStore(dir);
                Assert.AreEqual(0, store.Load().UniqueCount); // no file yet

                var collection = new Collection();
                collection.Add(new List<Card> { MakeCard("a"), MakeCard("a") });
                store.Save(collection);
                Assert.AreEqual(2, store.Load().CountOf("a"));

                File.WriteAllText(Path.Combine(dir, "collection.json"), "{ not json");
                UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Exception, new System.Text.RegularExpressions.Regex(".*"));
                Assert.AreEqual(0, store.Load().UniqueCount);
                Assert.IsTrue(File.Exists(Path.Combine(dir, "collection.json.corrupt")));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
