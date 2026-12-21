using System;

namespace MtgPaiGow.Core
{
    // Wonder Pick energy: up to Max points, one new point every Interval. The behaviour lives in RechargeStock.
    public class Energy : RechargeStock
    {
        public const int Max = 5;
        public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

        public Energy(int stored, DateTime since) : base(Max, Interval, false, stored, since) { }
    }
}
