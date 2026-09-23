namespace Nevnet.Sitecore.Migration.Runtime.V3.Caching
{
    public enum FieldCacheEvictionPolicy
    {
        LeastRecentlyUsed
    }

    public sealed class FieldCacheOptions
    {
        public static FieldCacheOptions Default => new FieldCacheOptions();
        public static FieldCacheOptions Disabled => new FieldCacheOptions { Enabled = false };

        public bool Enabled { get; set; } = true;
        public long? MemoryLimitBytes { get; set; }
        public FieldCacheEvictionPolicy EvictionPolicy { get; set; } = FieldCacheEvictionPolicy.LeastRecentlyUsed;

        internal FieldCacheOptions CloneAndValidate()
        {
            if (MemoryLimitBytes.HasValue && MemoryLimitBytes.Value < 0)
                throw new System.ArgumentOutOfRangeException(nameof(MemoryLimitBytes), "The field-cache memory limit cannot be negative.");

            return new FieldCacheOptions
            {
                Enabled = Enabled,
                MemoryLimitBytes = MemoryLimitBytes,
                EvictionPolicy = EvictionPolicy
            };
        }
    }
}
