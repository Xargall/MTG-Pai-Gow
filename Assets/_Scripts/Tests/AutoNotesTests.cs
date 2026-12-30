using NUnit.Framework;
using System.IO;

namespace MtgPaiGow.Core.Tests
{
    public class AutoNotesTests
    {
        private static string Text(string type, string oracle) =>
            string.Join("|", AutoNotes.Lines(new Card("x", "Test Card", "xyz", "Test", Rarity.Common, type, "", oracleText: oracle)));

        [TestCase("Instant", "Test Card deals 3 damage to any target.", "spell: damage 3 @any")]
        [TestCase("Creature — Goblin", "When this creature enters, you gain 3 life.", "etb: gain 3 @you")]
        [TestCase("Creature — Goblin", "Other Goblins you control get +1/+1.", "static: pt +1/+1 @creature.you.other.type=Goblin#all")]
        [TestCase("Enchantment — Aura", "Enchant creature\nEnchanted creature gets +2/+2 and has flying.",
                  "static: pt +2/+2 @attached ; grant flying @attached")]
        [TestCase("Instant", "Target creature you control gets +1/+1 until end of turn. It gains hexproof until end of turn.",
                  "spell: pt +1/+1 @creature.you eot ; grant hexproof @it eot")]
        public void Lines_TranslatesCommonSentences(string type, string oracle, string expected)
        {
            Assert.AreEqual(expected, Text(type, oracle));
        }

        [TestCase("Creature — Beast", "Exalted", "on attacks @creature.you: if(count(@creature.you.attacking)=1) pt +1/+1 @creature.you.attacking#all eot")]
        [TestCase("Artifact — Equipment", "Living weapon", "etb: token 1 0/0 B Phyrexian,Germ ; attach @self @it")]
        public void Lines_SpellsOutKeywordMechanics(string type, string oracle, string expected)
        {
            Assert.AreEqual(expected, Text(type, oracle));
        }

        [TestCase("Sorcery", "As an additional cost to cast this spell, sacrifice a creature.\nDraw two cards.")]
        [TestCase("Creature — Goblin", "When this creature enters, you gain 3 life if you control an Island.")]
        [TestCase("Instant", "Destroy target creature, then do something nobody has heard of.")]
        public void Lines_LeavesOutWhatItDoesNotFullyUnderstand(string type, string oracle)
        {
            Assert.AreEqual("", Text(type, oracle));
        }

        [Test]
        public void File_IsAcceptedByTheNotesParser()
        {
            var parser = new CardNotes(File.ReadAllText("Assets/Data/card-words.txt"));
            var card = new Card("x", "Test Card", "xyz", "Test", Rarity.Common, "Creature — Bird", "",
                                oracleText: "Flying\nWhen this creature enters, create two 1/1 white Bird creature tokens with flying.");

            Assert.IsEmpty(parser.Check(AutoNotes.File(card)));
        }
    }
}
