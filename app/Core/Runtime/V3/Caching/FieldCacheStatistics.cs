using System.Threading;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Caching
{
    public sealed class FieldCacheStatistics
    {
        internal FieldCacheStatistics(long? configuredLimitBytes = null)
        {
            ConfiguredLimitBytes = configuredLimitBytes;
        }

        private long hits;
        private long misses;
        private long sharedLoads;
        private long providerLoads;
        private long evictions;
        private long oversizedValues;
        private long retainedBytes;
        private long peakRetainedBytes;

        public long Hits => Interlocked.Read(ref hits);
        public long Misses => Interlocked.Read(ref misses);
        public long SharedLoads => Interlocked.Read(ref sharedLoads);
        public long ProviderLoads => Interlocked.Read(ref providerLoads);
        public long Evictions => Interlocked.Read(ref evictions);
        public long OversizedValues => Interlocked.Read(ref oversizedValues);
        public long RetainedBytes => Interlocked.Read(ref retainedBytes);
        public long PeakRetainedBytes => Interlocked.Read(ref peakRetainedBytes);
        public long? ConfiguredLimitBytes { get; }

        internal void RecordHit() => Interlocked.Increment(ref hits);
        internal void RecordMiss() => Interlocked.Increment(ref misses);
        internal void RecordSharedLoad() => Interlocked.Increment(ref sharedLoads);
        internal void RecordProviderLoad() => Interlocked.Increment(ref providerLoads);
        internal void RecordEviction() => Interlocked.Increment(ref evictions);
        internal void RecordOversizedValue() => Interlocked.Increment(ref oversizedValues);

        internal void SetRetainedBytes(long value)
        {
            Interlocked.Exchange(ref retainedBytes, value);
            while (true)
            {
                var peak = Interlocked.Read(ref peakRetainedBytes);
                if (value <= peak || Interlocked.CompareExchange(ref peakRetainedBytes, value, peak) == peak)
                    return;
            }
        }
    }
}
