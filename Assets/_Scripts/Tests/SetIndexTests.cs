using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class SetIndexTests
    {
        [Test]
        public void Write_ThenParse_KeepsNameCoverIdsAndRarities()
        {
            var cover = new Card("c", "Cover", "fra", "Reality Fracture", Rarity.Mythic, "Creature", "https://x/c.jpg", 1, 1);
            var special = new Card("s", "Promo", "pfra", "Promos", Rarity.Rare, "Creature", "", 1, 1);
            var index = new SetIndex("Reality Fracture", cover, new[] { cover }, new[] { special }, new[] { special });

            var back = SetIndex.Parse("fra", index.Write());

            Assert.AreEqual(("Reality Fracture", "Cover", "https://x/c.jpg"), (back.Name, back.Cover.Name, back.Cover.ImageUrl));
            Assert.AreEqual(("c", Rarity.Mythic), (back.Booster[0].Id, back.Booster[0].Rarity));
            Assert.AreEqual(("s", Rarity.Rare, "pfra"), (back.Special[0].Id, back.Special[0].Rarity, back.Special[0].SetCode));
            Assert.AreEqual("s", back.Tokens[0].Id);
        }

        [Test]
        public void Parse_ABrokenFile_GivesNull()
        {
            Assert.IsNull(SetIndex.Parse("fra", ""));
            Assert.IsNull(SetIndex.Parse("fra", "a\nb\nc\nB\tid\tx"));
        }
    }
}
