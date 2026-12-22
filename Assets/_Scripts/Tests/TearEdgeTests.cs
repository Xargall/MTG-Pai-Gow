using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class TearEdgeTests
    {
        [Test]
        public void Jag_SameSeedAndPosition_GivesSameValue()
        {
            Assert.AreEqual(TearEdge.Jag(0.37f, 5), TearEdge.Jag(0.37f, 5));
        }

        [Test]
        public void Jag_StaysWithinMinusOneAndOne()
        {
            for (int seed = 0; seed < 20; seed++)
                for (float u = 0f; u <= 1f; u += 0.001f)
                {
                    float j = TearEdge.Jag(u, seed);
                    Assert.That(j, Is.InRange(-1f, 1f));
                }
        }

        [Test]
        public void Jag_DifferentSeeds_GiveDifferentEdges()
        {
            int different = 0;
            for (float u = 0f; u < 1f; u += 0.01f)
                if (TearEdge.Jag(u, 1) != TearEdge.Jag(u, 2)) different++;
            Assert.Greater(different, 90); // nearly every sample differs
        }

        [Test]
        public void Jag_HasTeeth_NotAFlatLine()
        {
            float min = 1f, max = -1f;
            for (float u = 0f; u < 1f; u += 0.002f)
            {
                float j = TearEdge.Jag(u, 3);
                if (j < min) min = j;
                if (j > max) max = j;
            }
            Assert.Greater(max - min, 0.8f); // swings across most of the range
        }
    }
}
