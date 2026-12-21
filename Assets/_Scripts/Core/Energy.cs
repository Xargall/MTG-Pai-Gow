using System;

namespace MtgPaiGow.Core
{
    // Wonder Pick energy: up to Max points, one new point every Interval. The class never reads the clock;
    // the caller passes `now`, so tests can use fixed times and the saved values stay plain numbers.
    public class Energy
    {
        public const int Max = 5;
        public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

        private int _stored;
        private DateTime _since; // when the current point started to charge; unused while full

        public Energy(int stored, DateTime since)
        {
            _stored = Math.Max(0, Math.Min(Max, stored));
            _since = since;
        }

        public int StoredRaw => _stored;
        public DateTime Since => _since;

        public int Current(DateTime now)
        {
            Update(now);
            return _stored;
        }

        // Time until the next point; zero while full.
        public TimeSpan UntilNext(DateTime now)
        {
            Update(now);
            return _stored >= Max ? TimeSpan.Zero : _since + Interval - now;
        }

        public bool TrySpend(DateTime now)
        {
            Update(now);
            if (_stored == 0) return false;
            if (_stored == Max) _since = now; // the timer only runs while below the maximum
            _stored--;
            return true;
        }

        private void Update(DateTime now)
        {
            if (_stored >= Max) { _since = now; return; }
            if (now < _since) { _since = now; return; } // clock set back: do not wait longer than one interval
            long gained = (now - _since).Ticks / Interval.Ticks;
            if (gained == 0) return;
            _stored = (int)Math.Min(Max, _stored + gained);
            _since += TimeSpan.FromTicks(gained * Interval.Ticks);
            if (_stored >= Max) _since = now;
        }
    }
}
