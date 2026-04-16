using System;
using System.IO;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Source
{
    internal static class BuildIndexTask
    {
        public static Task Run(string sourceYamlRootPath, string indexFilePath)
        {
            var repository = new YamlSourceRepository(sourceYamlRootPath);
            var resolvedIndexPath = string.IsNullOrWhiteSpace(indexFilePath)
                ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "source-index.pb")
                : indexFilePath;

            var writtenPath = repository.SaveIndex(resolvedIndexPath);
            Console.WriteLine($"Built protobuf index at {writtenPath} from {repository.ItemCount} YAML source items.");
            return Task.CompletedTask;
        }
    }
}
