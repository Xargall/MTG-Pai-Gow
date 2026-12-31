using System.IO;
using MtgPaiGow.Core;
using NUnit.Framework;

namespace MtgPaiGow.Tests
{
    public class CardNotesTests
    {
        private static CardNotes Notes() => new CardNotes(File.ReadAllText("Assets/Data/card-words.txt"));

        [TestCase("fra")]
        [TestCase("fin")]
        [TestCase("hob")]
        [TestCase("sos")]
        [TestCase("war")]
        [TestCase("tdm")]
        [TestCase("one")]
        [TestCase("fdn")]
        [TestCase("isd")]
        [TestCase("otj")]
        [TestCase("trk")]
        [TestCase("msh")]
        [TestCase("tmt")]
        [TestCase("ecl")]
        [TestCase("tla")]
        [TestCase("spm")]
        [TestCase("eoe")]
        [TestCase("dft")]
        [TestCase("inr")]
        [TestCase("j25")]
        [TestCase("dsk")]
        [TestCase("mb2")]
        [TestCase("blb")]
        [TestCase("acr")]
        [TestCase("mh3")]
        [TestCase("clu")]
        [TestCase("mkm")]
        [TestCase("rvr")]
        [TestCase("lci")]
        [TestCase("cmr")]
        [TestCase("cmm")]
        [TestCase("clb")]
        [TestCase("9ed")]
        [TestCase("bbd")]
        [TestCase("ema")]
        [TestCase("mm2")]
        [TestCase("tor")]
        [TestCase("jou")]
        [TestCase("ogw")]
        [TestCase("kld")]
        [TestCase("woe")]
        [TestCase("ltr")]
        [TestCase("mom")]
        [TestCase("dmr")]
        [TestCase("j22")]
        [TestCase("bro")]
        [TestCase("dmu")]
        [TestCase("2x2")]
        [TestCase("snc")]
        [TestCase("neo")]
        [TestCase("vow")]
        [TestCase("mid")]
        public void Check_PilotFile_HasNoErrors(string set)
        {
            var errors = Notes().Check(File.ReadAllText($"Assets/Data/card-notes/{set}.txt"));

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [TestCase("etb: explode 3 @any")]
        [TestCase("etb: damage 3")]
        [TestCase("etb: damage 3 @dragon")]
        [TestCase("etb: damage 3 @creature.shiny")]
        [TestCase("sometimes: draw 1 @you")]
        [TestCase("kw: banding")]
        [TestCase("mode: draw 1 @you")]
        [TestCase("on gain @you: token 1 2/2 W Cat {etb: explode @self}")]
        [TestCase("static: if(count(@creature)>=two) gain 1 @you")]
        public void Check_WrongLine_IsReportedWithItsNumber(string line)
        {
            var errors = Notes().Check("[fra] Test\n" + line);

            Assert.AreEqual(1, errors.Count);
            StringAssert.StartsWith("line 2:", errors[0]);
        }

        [Test]
        public void Hash_KnownText_IsFnv1a() => Assert.AreEqual("e40c292c", CardNotes.Hash("a"));
    }
}
