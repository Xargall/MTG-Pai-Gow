using NUnit.Framework;
using UnityEngine;
using MtgPaiGow.Core.Scryfall;

namespace MtgPaiGow.Core.Tests
{
    public class ScryfallMapperTests
    {
        // Single quotes keep the JSON readable inside C# strings; no card text here contains one.
        private static ScryfallCardDto Parse(string json) =>
            JsonUtility.FromJson<ScryfallCardDto>(json.Replace('\'', '"'));

        // Trimmed copies of real fra cards (fetched from Scryfall).
        private const string AdventureCard =
            "{'id':'5e77fbf0','name':'Blossom-Blessed Angel // Seed Suture','set':'fra','set_name':'Reality Fracture'," +
            "'rarity':'common','type_line':'Creature — Angel Cleric // Sorcery','power':'2','toughness':'4'," +
            "'image_uris':{'small':'s.jpg','normal':'n.jpg'}," +
            "'card_faces':[{'name':'Blossom-Blessed Angel','type_line':'Creature — Angel Cleric','power':'2','toughness':'4'}," +
            "{'name':'Seed Suture','type_line':'Sorcery'}]}";

        private const string BasicLand =
            "{'id':'613bc075','name':'Forest','set':'fra','set_name':'Reality Fracture','rarity':'common'," +
            "'type_line':'Basic Land — Forest','image_uris':{'small':'s.jpg','normal':'n.jpg'}}";

        [Test]
        public void AdventureCard_IsOneCard_WithTopLevelValues()
        {
            Assert.IsTrue(ScryfallMapper.TryToCard(Parse(AdventureCard), out var card));

            Assert.AreEqual("Blossom-Blessed Angel // Seed Suture", card.Name);
            Assert.AreEqual("n.jpg", card.ImageUrl);
            Assert.AreEqual(2, card.Power);
            Assert.AreEqual(4, card.Toughness);
            Assert.AreEqual(Rarity.Common, card.Rarity);
            Assert.IsFalse(card.IsLand);
        }

        [Test]
        public void BasicLand_HasNoStats_AndIsLand()
        {
            Assert.IsTrue(ScryfallMapper.TryToCard(Parse(BasicLand), out var card));

            Assert.IsTrue(card.IsLand);
            Assert.IsNull(card.Power);
            Assert.IsNull(card.Toughness);
        }

        // Synthetic (fra has no real two-image card): everything lives on the front face.
        [Test]
        public void TwoImageCard_FallsBackToFrontFace()
        {
            var json = "{'id':'x','name':'Front // Back','set':'fra','set_name':'Reality Fracture','rarity':'rare'," +
                       "'card_faces':[{'name':'Front','type_line':'Creature — Human','power':'3','toughness':'3'," +
                       "'image_uris':{'normal':'front.jpg'}},{'name':'Back','type_line':'Creature — Werewolf'," +
                       "'power':'4','toughness':'4','image_uris':{'normal':'back.jpg'}}]}";

            Assert.IsTrue(ScryfallMapper.TryToCard(Parse(json), out var card));

            Assert.AreEqual("front.jpg", card.ImageUrl);
            Assert.AreEqual(3, card.Power);
            Assert.AreEqual("Creature — Human", card.TypeLine);
        }

        [Test]
        public void OracleTextAndManaValue_AreKept_ForOneAndForTwoFaces()
        {
            var one = "{'id':'a','rarity':'common','type_line':'Instant','oracle_text':'Draw a card.','cmc':2.0}";
            var two = "{'id':'b','rarity':'common','type_line':'Enchantment // Land','cmc':3.0," +
                      "'card_faces':[{'oracle_text':'Front text.'},{'oracle_text':'Back text.'}]}";

            Assert.IsTrue(ScryfallMapper.TryToCard(Parse(one), out var single));
            Assert.IsTrue(ScryfallMapper.TryToCard(Parse(two), out var faces));

            Assert.AreEqual("Draw a card.", single.OracleText);
            Assert.AreEqual(2, single.ManaValue);
            Assert.AreEqual("Front text.\n//\nBack text.", faces.OracleText);
            Assert.IsFalse(faces.IsLand, "only the front face counts");
        }

        [Test]
        public void StarPower_BecomesNull()
        {
            var json = "{'id':'y','name':'Tarmogoyf','set':'fra','set_name':'Reality Fracture','rarity':'mythic'," +
                       "'type_line':'Creature','power':'*','toughness':'1+*','image_uris':{'normal':'n.jpg'}}";

            Assert.IsTrue(ScryfallMapper.TryToCard(Parse(json), out var card));

            Assert.IsNull(card.Power);
            Assert.IsNull(card.Toughness);
        }

        [Test]
        public void UnknownRarity_IsSkipped()
        {
            var json = "{'id':'z','name':'Odd','set':'fra','set_name':'Reality Fracture','rarity':'special','type_line':'Card'}";

            Assert.IsFalse(ScryfallMapper.TryToCard(Parse(json), out var card));
            Assert.IsNull(card);
        }

        [Test]
        public void AsASpecialCard_AnOddRarityCountsAsMythic_AndIsInNoBooster()
        {
            var json = "{'id':'z','name':'Odd','set':'sld','set_name':'Secret Lair','rarity':'bonus','type_line':'Card','booster':true}";

            Assert.IsTrue(ScryfallMapper.TryToCard(Parse(json), out var card, special: true));
            Assert.AreEqual((Rarity.Mythic, true), (card.Rarity, card.OutsideBoosters));
        }

        [Test]
        public void TryToCard_KeepsTheTokensACardCreates_ButNoCopyAndNoOtherParts()
        {
            var dto = Parse("{'rarity':'common','all_parts':[{'id':'a','component':'token','name':'Soldier'}," +
                            "{'id':'b','component':'token','name':'Copy'},{'id':'c','component':'combo_piece','name':'x'}," +
                            "{'id':'d','component':'token','name':'Food'}]}");

            Assert.IsTrue(ScryfallMapper.TryToCard(dto, out var card));
            Assert.AreEqual("a,d", card.TokenIds);
        }

        [Test]
        public void TryToCard_JoinsColoursAndKeywords()
        {
            var dto = new ScryfallCardDto { rarity = "common", colors = new[] { "W", "U" }, keywords = new[] { "Flying", "First strike" } };

            Assert.IsTrue(ScryfallMapper.TryToCard(dto, out var card));
            Assert.AreEqual("WU", card.Colors);
            Assert.IsTrue(card.Has("First strike"));
            Assert.IsFalse(card.Has("First"));
        }
    }
}
