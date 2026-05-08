using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationIndexOptions
    {
        public string SourcePath { get; set; }
        public string IndexPath { get; set; }
        public string OutputPath { get; set; }
        public string ProviderName { get; set; } = "yaml";
        public FieldNormalizationSettings NormalizationSettings { get; set; } = FieldNormalizationSettings.Empty;
    }
}
