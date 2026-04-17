namespace Nevnet.Sitecore.Migration.Source
{
    public interface ISourceRepositoryFactory
    {
        ISourceRepository Create(string rootPath, string databaseName = "web_legacy");
        ISourceRepository CreateFromIndex(string indexFilePath);
    }
}
