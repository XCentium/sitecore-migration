using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationGenerationOptions
    {
        public string SourcePath { get; set; }
        public string OutputPath { get; set; }
        public string IndexPath { get; set; }
        public IItemRepository SourceRepository { get; set; }
        public string TargetPath { get; set; }
        public string TargetIndexPath { get; set; }
        public IItemRepository TargetRepository { get; set; }
        public string ProviderName { get; set; } = "yaml";
        public string TargetProviderName { get; set; }
        public FieldNormalizationSettings NormalizationSettings { get; set; } = FieldNormalizationSettings.Empty;
    }
}
