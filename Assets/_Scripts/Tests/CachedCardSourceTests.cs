using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using MtgPaiGow.Client;

namespace MtgPaiGow.Core.Tests
{
    public class CachedCardSourceTests
    {
        private string _dir;

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "mtgpaigow-test-" + Guid.NewGuid());

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        // Stands in for Scryfall: counts calls and can be switched offline.
        private class FakeSource : ICardSource
        {
            public int Calls;
            public bool Offline;

            public Task<IReadOnlyList<Card>> GetSetCardsAsync(string setCode)
            {
                Calls++;
                if (Offline) return Task.FromException<IReadOnlyList<Card>>(new Exception("offline"));
                IReadOnlyList<Card> cards = new List<Card>
                {
                    new Card("1", "Campus Crier", "fra", "Reality Fracture", Rarity.Rare, "Creature — Human", "http://x/1.jpg", 3, 1, "W", "", "When this enters, gain 1 life.", 2, tokenIds: "t1,t2"),
                    new Card("2", "Forest", "fra", "Reality Fracture", Rarity.Common, "Basic Land — Forest", "http://x/2.jpg")
                };
                return Task.FromResult(cards);
            }
        }

        private static IReadOnlyList<Card> Load(CachedCardSource source, string set = "fra") =>
            source.GetSetCardsAsync(set).GetAwaiter().GetResult();

        [Test]
        public void FreshCache_IsUsed_WithoutAskingScryfallAgain_AndKeepsAllFields()
        {
            var fake = new FakeSource();
            var source = new CachedCardSource(fake, _dir, TimeSpan.FromDays(1));

            Load(source);
            var second = Load(source);

            Assert.AreEqual(1, fake.Calls);
            Assert.AreEqual(2, second.Count);
            Assert.AreEqual(Rarity.Rare, second[0].Rarity);
            Assert.AreEqual(3, second[0].Power);
            Assert.AreEqual(1, second[0].Toughness);
            Assert.IsNull(second[1].Power);
            Assert.IsTrue(second[1].IsLand);
            Assert.AreEqual("http://x/1.jpg", second[0].ImageUrl);
            Assert.AreEqual("When this enters, gain 1 life.", second[0].OracleText);
            Assert.AreEqual(2, second[0].ManaValue);
            Assert.AreEqual("t1,t2", second[0].TokenIds);
        }

        [Test]
        public void OldCacheFile_IsRefreshed_AndItsTextIsUnknownWhenOffline()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "cards_fra.json"), "{\"version\":2,\"savedUtcTicks\":" + DateTime.UtcNow.Ticks +
                ",\"cards\":[{\"id\":\"1\",\"name\":\"Campus Crier\",\"rarity\":\"Rare\",\"typeLine\":\"Creature\"}]}");
            var fake = new FakeSource { Offline = true };
            var source = new CachedCardSource(fake, _dir, TimeSpan.FromDays(1));

            LogAssert.Expect(LogType.Warning, new Regex("using the cached copy"));
            Assert.IsNull(Load(source)[0].OracleText);
            fake.Offline = false;
            Assert.IsNotNull(Load(source)[0].OracleText);
        }

        [Test]
        public void ExpiredCache_AsksScryfallAgain()
        {
            var fake = new FakeSource();
            var source = new CachedCardSource(fake, _dir, TimeSpan.Zero);

            Load(source);
            Load(source);

            Assert.AreEqual(2, fake.Calls);
        }

        [Test]
        public void ScryfallOffline_ExpiredCacheIsBetterThanNothing()
        {
            var fake = new FakeSource();
            var source = new CachedCardSource(fake, _dir, TimeSpan.Zero);
            Load(source);
            fake.Offline = true;

            var cards = Load(source);

            Assert.AreEqual(2, cards.Count);
        }

        [Test]
        public void ScryfallOffline_WithoutCache_Throws()
        {
            var source = new CachedCardSource(new FakeSource { Offline = true }, _dir, TimeSpan.FromDays(1));

            Assert.Throws<Exception>(() => Load(source));
        }

        [Test]
        public void CorruptCacheFile_IsIgnored_AndRefetched()
        {
            var fake = new FakeSource();
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "cards_fra.json"), "{ this is not json");
            var source = new CachedCardSource(fake, _dir, TimeSpan.FromDays(1));

            var cards = Load(source);

            Assert.AreEqual(1, fake.Calls);
            Assert.AreEqual(2, cards.Count);
        }

        [TestCase("../evil")]
        [TestCase("FRA")]
        [TestCase("")]
        public void InvalidSetCode_IsRejected(string setCode)
        {
            var source = new CachedCardSource(new FakeSource(), _dir, TimeSpan.FromDays(1));

            Assert.Throws<ArgumentException>(() => Load(source, setCode));
        }
    }
}
