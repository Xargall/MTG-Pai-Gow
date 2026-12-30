using NUnit.Framework;
using System.IO;

namespace MtgPaiGow.Core.Tests
{
    public class NoteBookTests
    {
        private const string Text = "When this creature enters, you gain 3 life.";

        private static Card Printing(string set, string oracle) =>
            new Card("x", "Healer", set, set, Rarity.Common, "Creature — Cleric", "", oracleText: oracle);

        [Test]
        public void For_AReprintWithTheSameTextUsesTheHandWrittenEntry_AChangedTextDoesNot()
        {
            var words = new CardNotes(File.ReadAllText("Assets/Data/card-words.txt"));
            var book = new NoteBook(words, new[] { $"[aaa] Healer\nhash: {CardNotes.Hash(Text)}\netb: gain 9 @you\n" });

            Assert.AreEqual("9", book.For(Printing("aaa", Text))[0].Steps[0].Args[0]);
            Assert.AreEqual("9", book.For(Printing("bbb", Text))[0].Steps[0].Args[0]);
            Assert.AreEqual("3", book.For(Printing("ccc", Text + "\nFlying"))[0].Steps[0].Args[0]);
        }
    }
}
