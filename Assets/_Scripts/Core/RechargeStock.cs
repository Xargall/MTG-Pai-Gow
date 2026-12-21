using System;

namespace MtgPaiGow.Core
{
    /// <summary>
    /// A stock of up to <see cref="Capacity"/> points that regains one point every <see cref="Period"/>.
    /// Never reads the clock: the caller passes <c>now</c>, so tests use fixed times and the saved values stay plain numbers.
    /// Usage: <c>var stock = new PackStock(4, savedSince); if (stock.TrySpend(DateTime.UtcNow)) ...</c>
    /// </summary>
    public abstract class RechargeStock
    {
        private int _stored;
        private DateTime _since; // when the current point started to charge; unused while full
        private readonly bool _clockSafe;

        /// <param name="clockSafe">false: a clock set back restarts the timer at "now" (Energy). true: the timer never moves earlier, so
        /// setting the clock back and forward again cannot grant points; the wait just gets longer by the set-back time.</param>
        protected RechargeStock(int capacity, TimeSpan period, bool clockSafe, int stored, DateTime since)
        {
            Capacity = capacity;
            Period = period;
            _clockSafe = clockSafe;
            _stored = Math.Max(0, Math.Min(capacity, stored));
            _since = since;
        }

        /// <summary>The most points the stock holds.</summary>
        public int Capacity { get; }

        /// <summary>Time to regain one point.</summary>
        public TimeSpan Period { get; }

        /// <summary>The stored value as of the last update, for saving (no regeneration applied).</summary>
        public int StoredRaw => _stored;

        /// <summary>The timestamp to save together with <see cref="StoredRaw"/>.</summary>
        public DateTime Since => _since;

        /// <summary>Points available at <paramref name="now"/>.</summary>
        public int Current(DateTime now)
        {
            Update(now);
            return _stored;
        }

        /// <summary>Time until the next point; zero while full.</summary>
        public TimeSpan UntilNext(DateTime now)
        {
            Update(now);
            return _stored >= Capacity ? TimeSpan.Zero : _since + Period - now;
        }

        /// <summary>Takes one point; false (and nothing changes) at zero.</summary>
        public bool TrySpend(DateTime now)
        {
            Update(now);
            if (_stored == 0) return false;
            _stored--; // while full, Update already set _since to now: the timer starts with this spend
            return true;
        }

        private void Update(DateTime now)
        {
            if (_stored >= Capacity)
            {
                // shortcut: the "never earlier" mark lives in the saved timestamp only, so a clock set back before a restart while
                // full and then spending can still gain points; add a saved "last seen" time if that ever matters.
                _since = _clockSafe && _since > now ? _since : now;
                return;
            }
            if (now < _since) // clock set back
            {
                if (!_clockSafe) _since = now; // do not wait longer than one period
                return;
            }
            long gained = (now - _since).Ticks / Period.Ticks;
            if (gained == 0) return;
            _stored = (int)Math.Min(Capacity, _stored + gained);
            _since += TimeSpan.FromTicks(gained * Period.Ticks);
            if (_stored >= Capacity) _since = now;
        }
    }
}
