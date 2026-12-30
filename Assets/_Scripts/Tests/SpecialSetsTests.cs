using MtgPaiGow.Core.Scryfall;
using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class SpecialSetsTests
    {
        private static ScryfallSetDto Set(string code, string type, string date, string parent = null) =>
            new ScryfallSetDto { code = code, set_type = type, released_at = date, parent_set_code = parent };

        private static readonly ScryfallSetDto[] Sets =
        {
            Set("aaa", "expansion", "2024-01-01"), Set("paaa", "promo", "2024-01-01", "aaa"),
            Set("taaa", "token", "2024-01-01", "aaa"), Set("judge", "promo", "2024-02-01"),
            Set("late", "promo", "2024-05-01"), Set("bbb", "core", "2024-04-01"), Set("mmm", "masters", "2024-02-01"),
        };

        [Test]
        public void Kind_IsToldByTheCodeTheCardWasPrintedUnder()
        {
            Assert.AreEqual(SpecialKind.Extra, SpecialSets.Kind("pcy", "pcy"));
            Assert.AreEqual(SpecialKind.SecretLair, SpecialSets.Kind("fdn", "sld"));
            Assert.AreEqual(SpecialKind.Promo, SpecialSets.Kind("fdn", "pfdn"));
            Assert.AreEqual(SpecialKind.Bonus, SpecialSets.Kind("kld", "mps"));
        }

        [Test]
        public void PromoPack_HasThreeDifferentCards()
        {
            var pool = new System.Collections.Generic.List<Card>();
            for (int i = 0; i < 5; i++)
                pool.Add(new Card("id" + i, "c" + i, "sld", "Secret Lair", Rarity.Rare, "Creature", "", 1, 1));

            CollectionAssert.AllItemsAreUnique(SpecialSets.PromoPack(pool, new System.Random(1)));
            Assert.AreEqual(3, SpecialSets.PromoPack(pool, new System.Random(1)).Count);
        }

        [Test]
        public void PromoOffer_ComesAboutOneTimeInFive_AndNeedsFiveCards()
        {
            var pool = new System.Collections.Generic.List<Card>();
            for (int i = 0; i < 5; i++)
                pool.Add(new Card("id" + i, "c" + i, "sld", "Secret Lair", Rarity.Rare, "Creature", "", 1, 1));
            var random = new System.Random(1);

            int offers = 0;
            for (int i = 0; i < 1000; i++)
                if (SpecialSets.PromoOffer("fra", pool, random) is Pack offer)
                {
                    offers++;
                    Assert.IsTrue(offer.IsPromo);
                    Assert.AreEqual(5, offer.Cards.Count);
                }

            Assert.That(offers, Is.InRange(150, 250));
            pool.RemoveAt(0);
            for (int i = 0; i < 50; i++) Assert.IsNull(SpecialSets.PromoOffer("fra", pool, random));
        }

        [Test]
        public void Query_TakesOwnPromos_AndTheTimeWindowUpToTheNextMainSet() =>
            Assert.AreEqual("(e:paaa or ((e:sld or e:slu or e:slp or e:judge) date>=2024-01-01 date<2024-04-01)) game:paper -t:token",
                            SpecialSets.Query("aaa", Sets));

        [Test]
        public void Query_ForTheNewestMainSet_HasNoEnd() =>
            StringAssert.EndsWith("date>=2024-04-01)) game:paper -t:token", SpecialSets.Query("bbb", Sets));

        [Test]
        public void Query_ForASideSetWithoutPromos_IsNull()
        {
            Assert.IsNull(SpecialSets.Query("mmm", Sets));
            Assert.IsNull(SpecialSets.Query("nope", Sets));
        }
    }
}
