using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Yaml
{
    public sealed class YamlSourceRepositoryFactory : ISourceRepositoryFactory
    {
        public ISourceRepository Create(string rootPath, string databaseName = "web_legacy")
        {
            return new YamlSourceRepository(rootPath, databaseName);
        }

        public ISourceRepository CreateFromIndex(string indexFilePath)
        {
            return YamlSourceRepository.FromIndex(indexFilePath);
        }
    }
}
