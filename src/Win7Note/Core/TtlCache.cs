using System;

namespace Win7Note
{
    // A tiny time-to-live flag for "recompute at most every N seconds" caches.
    // Replaces the DateTime.MinValue sentinel plus duplicated TTL comparisons
    // that were scattered across the window partials: a cache is fresh only
    // after Store(), and Invalidate() is the single way to go stale — so a
    // cache can never be read before it holds a value, and every refresh path
    // reads as IsFresh/Store/Invalidate instead of hand-rolled arithmetic.
    public sealed class TtlCache
    {
        readonly double ttlSeconds;
        DateTime storedAt = DateTime.MinValue;

        public TtlCache(double ttlSeconds)
        {
            this.ttlSeconds = ttlSeconds;
        }

        public bool IsFresh
        {
            get
            {
                if (storedAt == DateTime.MinValue) return false;
                return (DateTime.Now - storedAt).TotalSeconds < ttlSeconds;
            }
        }

        public bool IsStale { get { return !IsFresh; } }

        public void Store() { storedAt = DateTime.Now; }

        public void Invalidate() { storedAt = DateTime.MinValue; }
    }
}