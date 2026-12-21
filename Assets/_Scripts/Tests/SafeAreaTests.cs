using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class SafeAreaTests
    {
        [Test]
        public void Anchors_ConvertPixelInsetToFractions()
        {
            var a = SafeArea.Anchors(0, 100, 1080, 2200, 1080, 2400); // 100 px bottom inset, 100 px top notch
            Assert.AreEqual(0f, a.minX);
            Assert.AreEqual(100f / 2400f, a.minY, 1e-6f);
            Assert.AreEqual(1f, a.maxX);
            Assert.AreEqual(2300f / 2400f, a.maxY, 1e-6f);
        }

        [Test]
        public void Anchors_ZeroScreen_GivesFullScreen()
        {
            Assert.AreEqual((0f, 0f, 1f, 1f), SafeArea.Anchors(0, 0, 0, 0, 0, 0));
        }
    }
}
