using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class SetListTests
    {
        [Test]
        public void Parse_ReadsSets_AndSkipsCommentsAndBrokenLines()
        {
            var sets = SetList.Parse("# code|year|name\r\nfra|2026|Reality Fracture\r\n\r\nbroken line\nlea|1993|Limited Edition Alpha");

            Assert.AreEqual(2, sets.Count);
            Assert.AreEqual(("fra", "2026", "Reality Fracture"), sets[0]);
            Assert.AreEqual("lea", sets[1].code);
        }
    }
}
