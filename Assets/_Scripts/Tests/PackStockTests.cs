using System;
using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class PackStockTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Spend_ReducesAndFailsAtZero()
        {
            var stock = new PackStock(1, T0);
            Assert.IsTrue(stock.TrySpend(T0));
            Assert.IsFalse(stock.TrySpend(T0));
            Assert.AreEqual(0, stock.Current(T0));
        }

        [Test]
        public void ChargesOnePackPerSixHours_AndKeepsTheRemainder()
        {
            var stock = new PackStock(0, T0);
            Assert.AreEqual(0, stock.Current(T0.AddHours(5.9)));
            Assert.AreEqual(1, stock.Current(T0.AddHours(6)));
            Assert.AreEqual(2, stock.Current(T0.AddHours(13)));
            Assert.AreEqual(TimeSpan.FromHours(5), stock.UntilNext(T0.AddHours(13)));
        }

        [Test]
        public void FullStock_StopsAtFourAndTimerStartsOnSpend()
        {
            var stock = new PackStock(0, T0);
            var later = T0.AddDays(30);
            Assert.AreEqual(PackStock.Max, stock.Current(later));
            Assert.AreEqual(TimeSpan.Zero, stock.UntilNext(later));

            stock.TrySpend(later);
            Assert.AreEqual(PackStock.Max - 1, stock.Current(later.AddHours(5)));
            Assert.AreEqual(PackStock.Max, stock.Current(later.AddHours(6)));
        }

        [Test]
        public void ClockSetBack_NeverGrantsOrRemovesPacks()
        {
            var stock = new PackStock(2, T0.AddHours(-3)); // 3 h towards the next pack
            Assert.AreEqual(2, stock.Current(T0.AddDays(-5)));
            Assert.AreEqual(2, stock.Current(T0.AddDays(-5).AddHours(12)));
            Assert.AreEqual(2, stock.Current(T0)); // clock back to normal: still no pack gained from the detour
        }

        [Test]
        public void ClockSetBackWhileEmpty_DoesNotGrantPacksWhenTheClockReturns()
        {
            var stock = new PackStock(0, T0);
            Assert.AreEqual(0, stock.Current(T0.AddDays(-1)));
            Assert.AreEqual(0, stock.Current(T0.AddHours(5)));
            Assert.AreEqual(1, stock.Current(T0.AddHours(6)));
        }

        [Test]
        public void ClockSetBackWhileFull_SpendThenReturnDoesNotRefill()
        {
            var stock = new PackStock(PackStock.Max, T0);
            stock.Current(T0); // the app has seen T0
            Assert.IsTrue(stock.TrySpend(T0.AddDays(-1)));
            Assert.AreEqual(PackStock.Max - 1, stock.Current(T0.AddHours(5)));
        }

        [Test]
        public void RestoredFromSavedValues_ContinuesTheCountdown()
        {
            var before = new PackStock(1, T0);
            var restored = new PackStock(before.StoredRaw, before.Since);
            Assert.AreEqual(1, restored.Current(T0.AddHours(1)));
            Assert.AreEqual(TimeSpan.FromHours(5), restored.UntilNext(T0.AddHours(1)));
            Assert.AreEqual(2, restored.Current(T0.AddHours(6)));
        }
    }
}
