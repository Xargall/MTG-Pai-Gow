using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class LocalizerTests
    {
        private const string De = "home.open = Packs öffnen\nonly.de = Nur deutsch\nreveal.cardOf = Karte {0}/{1}\n";
        private const string En = "home.open = Open packs\nonly.en = Only English\nreveal.cardOf = Card {0}/{1}\n";

        private static Localizer Make(Language language)
        {
            var loc = new Localizer(De, En);
            loc.SetLanguage(language);
            return loc;
        }

        [Test]
        public void Get_KeyFoundInCurrentLanguage_ReturnsThatText()
        {
            Assert.AreEqual("Packs öffnen", Make(Language.German).Get("home.open"));
            Assert.AreEqual("Open packs", Make(Language.English).Get("home.open"));
        }

        [Test]
        public void Get_KeyMissingInLanguage_FallsBackToEnglish()
        {
            Assert.AreEqual("Only English", Make(Language.German).Get("only.en"));
        }

        [Test]
        public void Get_KeyMissingEverywhere_ReturnsTheKey()
        {
            Assert.AreEqual("no.such.key", Make(Language.German).Get("no.such.key"));
        }

        [Test]
        public void Get_WithArguments_FillsPlaceholders()
        {
            Assert.AreEqual("Karte 3/14", Make(Language.German).Get("reveal.cardOf", 3, 14));
            Assert.AreEqual("Card 3/14", Make(Language.English).Get("reveal.cardOf", 3, 14));
        }

        [Test]
        public void Get_WithArgumentsButBrokenPlaceholder_DoesNotThrow()
        {
            var loc = new Localizer("bad = Wert {", "");
            loc.SetLanguage(Language.German);
            Assert.AreEqual("Wert {", loc.Get("bad", 1));
        }

        [Test]
        public void Parse_IgnoresCommentsAndBlankLines_SplitsAtFirstEqualsAndTrims()
        {
            var table = Localizer.Parse("# comment\n\r\n  a.b =  x = y  \r\nnoequals\n=novalue\n");
            Assert.AreEqual(1, table.Count);
            Assert.AreEqual("x = y", table["a.b"]);
        }

        [Test]
        public void Constructor_NullSources_GivesKeys()
        {
            Assert.AreEqual("k", new Localizer(null, null).Get("k"));
        }

        [Test]
        public void SetLanguage_ToOtherLanguage_RaisesEventOnce()
        {
            var loc = new Localizer(De, En);
            int raised = 0;
            loc.LanguageChanged += () => raised++;
            loc.SetLanguage(Language.German);
            loc.SetLanguage(Language.German);
            Assert.AreEqual(1, raised);
        }
    }
}
