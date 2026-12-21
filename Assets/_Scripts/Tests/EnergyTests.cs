using System;
using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class EnergyTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Spend_ReducesAndFailsAtZero()
        {
            var energy = new Energy(1, T0);
            Assert.IsTrue(energy.TrySpend(T0));
            Assert.IsFalse(energy.TrySpend(T0));
            Assert.AreEqual(0, energy.Current(T0));
        }

        [Test]
        public void ChargesOnePointPerInterval_AndKeepsTheRemainder()
        {
            var energy = new Energy(0, T0);
            Assert.AreEqual(0, energy.Current(T0.AddHours(5.9)));
            Assert.AreEqual(1, energy.Current(T0.AddHours(6)));
            Assert.AreEqual(2, energy.Current(T0.AddHours(13))); // 13 h = 2 points, 1 h already towards the third
            Assert.AreEqual(TimeSpan.FromHours(5), energy.UntilNext(T0.AddHours(13)));
        }

        [Test]
        public void StopsAtMax_AndTimerStartsOnlyWhenSpending()
        {
            var energy = new Energy(0, T0);
            Assert.AreEqual(Energy.Max, energy.Current(T0.AddDays(30)));
            Assert.AreEqual(TimeSpan.Zero, energy.UntilNext(T0.AddDays(30)));

            var later = T0.AddDays(30);
            energy.TrySpend(later);
            Assert.AreEqual(Energy.Max - 1, energy.Current(later.AddHours(5)));
            Assert.AreEqual(Energy.Max, energy.Current(later.AddHours(6)));
        }

        [Test]
        public void ClockSetBack_DoesNotBlockCharging()
        {
            var energy = new Energy(0, T0);
            Assert.AreEqual(0, energy.Current(T0.AddDays(-5)));
            Assert.AreEqual(1, energy.Current(T0.AddDays(-5).AddHours(6)));
        }
    }
}
