using System;

namespace MtgPaiGow.Core
{
    /// <summary>
    /// The release pacing: opening a pack costs one from this stock (max 4), which regains one every 6 hours.
    /// A clock set back never grants or removes packs. Usage: <c>if (stock.TrySpend(DateTime.UtcNow)) OpenPack();</c>
    /// </summary>
    public class PackStock : RechargeStock
    {
        public const int Max = 4;
        public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

        public PackStock(int stored, DateTime since) : base(Max, Interval, true, stored, since) { }
    }
}
