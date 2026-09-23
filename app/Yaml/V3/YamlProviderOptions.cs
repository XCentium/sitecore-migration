using System;

namespace Nevnet.Sitecore.Migration.Yaml.V3
{
    public sealed class YamlProviderOptions
    {
        public YamlRepositoryOptions Repository { get; set; } = new YamlRepositoryOptions();

        public int MaxConcurrentReads { get; set; } = Math.Max(1, Math.Min(Environment.ProcessorCount, 8));

        internal FieldNormalizationSettings GetNormalizationSettings()
        {
            return Repository?.ToFieldNormalizationSettings() ?? FieldNormalizationSettings.Empty;
        }

        internal int GetMaxConcurrentReads()
        {
            if (MaxConcurrentReads <= 0)
                throw new ArgumentOutOfRangeException(nameof(MaxConcurrentReads), "MaxConcurrentReads must be greater than zero.");

            return MaxConcurrentReads;
        }
    }
}
