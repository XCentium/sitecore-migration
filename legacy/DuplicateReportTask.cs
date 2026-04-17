using CsvHelper;
using Sitecore.Data;
using Sitecore.Data.Items;
using Sitecore.Globalization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Factory = Sitecore.Configuration.Factory;
using Version = Sitecore.Data.Version;

namespace Nevnet.Sitecore.Migration.Reporting
{
    internal class LegacyDuplicateReportTask
    {
        public static async Task Run()
        {
            Console.WriteLine("Generating Duplicate Report...");

            var webDb = Factory.GetDatabase("web_legacy");
            var outputPath = $"Duplicates-{DateTime.UtcNow.ToString("yyyyMMddhhmmss")}.csv";
            var stack = new Stack<Item>();
            var map = new Dictionary<ID, string>();
            stack.Push(webDb.GetItem("/sitecore", Language.Invariant, Version.Latest));

            while (stack.Count > 0)
            {
                var item = stack.Pop();

                map.Add(item.ID, item.Paths.FullPath);

                foreach (Item child in item.GetChildren())
                    stack.Push(child);
            }

            var duplicates = map
                .GroupBy(x => x.Value)
                .Where(g => g.Count() > 1)
                .Select(g => new
                {
                    Path = g.Key,
                    Count = g.Count(),
                    IDs = string.Join("|", g.Select(x => x.Key.ToString()))
                });

            using var writer = new StreamWriter(outputPath);
            using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
            csv.WriteField("Path");
            csv.WriteField("Count");
            csv.WriteField("IDs");
            await csv.NextRecordAsync();

            foreach (var dupe in duplicates)
            {
                Console.WriteLine($"{dupe.Path} - {dupe.Count} duplicates found: {dupe.IDs}");
                csv.WriteField(dupe.Path);
                csv.WriteField(dupe.Count.ToString());
                csv.WriteField(dupe.IDs);
                await csv.NextRecordAsync();
            }
        }
    }
}
