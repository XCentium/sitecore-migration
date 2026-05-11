namespace Nevnet.Sitecore.Migration.Hosting
{
    public sealed class MigrationBatchOptions
    {
        public string SourcePath { get; set; }
        public string SourceIndexPath { get; set; }
        public string SourceIndexOutputPath { get; set; }
        public string TargetPath { get; set; }
        public string TargetIndexPath { get; set; }
        public string TargetIndexOutputPath { get; set; }
        public string ProviderName { get; set; } = "yaml";
        public string TargetProviderName { get; set; }
        public string OutputFolder { get; set; }
    }
}
