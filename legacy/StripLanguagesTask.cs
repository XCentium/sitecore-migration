using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Data
{
    public static class LegacyStripLanguagesTask
    {
        public static async Task Run()
        {
            var rootFolder = @"D:\ser\tcwlocal";
            var ymlFiles = Directory.GetFiles(rootFolder, "*.yml", SearchOption.AllDirectories);

            foreach (var file in ymlFiles)
            {
                Console.WriteLine($"Stripping languages from: {file}");

                var lines = File.ReadAllLines(file).ToList();
                int lineId = lines.FindIndex(line => line.TrimStart().StartsWith("Path:"));

                if (lineId >= 0)
                {
                    // Keep lines up to and including Path
                    var newLines = lines.Take(lineId + 1).ToArray();
                    File.WriteAllLines(file, newLines);
                }
            }
        }
    }
}
