using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationSessionOptions
    {
        public string SourcePath { get; set; }
        public string TargetPath { get; set; }
        public string ProviderName { get; set; } = "yaml";
        public string TargetProviderName { get; set; }
        public FieldNormalizationSettings NormalizationSettings { get; set; } = FieldNormalizationSettings.Empty;
    }
}
