namespace Nevnet.Sitecore.Migration.Source
{
    public interface IIndexableSourceRepository : ISourceRepository
    {
        string SaveIndex(string indexFilePath);
    }
}
