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
    internal class LegacyGenerateReportTask
    {
        public static async Task Run()
        {
            Console.WriteLine("Generating Migration Report...");

            var templateLookup = new Dictionary<ID, (string Name, string Path, int TcwCount, int MyTcwCount)>();
            var webDb = Factory.GetDatabase("web_legacy");
            var outputPath = $"TemplateUsage-{DateTime.UtcNow.ToString("yyyyMMddhhmmss")}.csv";

            var templatesPath = "/sitecore/templates";
            var tcwContentPath = "/sitecore/content/TCW Dotcom";
            var mytcwContentPath = "/sitecore/content/myTCW";
            var stack = new Stack<Item>();

            // Populate template lookup
            Console.WriteLine("Populating template lookup...");
            var templateRootItem = webDb.GetItem(templatesPath, Language.Parse("en"), Version.Latest);
            stack.Push(templateRootItem);
            while (stack.Count > 0)
            {
                var item = stack.Pop();
                if (item.TemplateID == Sitecore.TemplateIDs.Template)
                    templateLookup[item.ID] = (item.Name, item.Paths.FullPath, 0, 0);
                foreach (Item child in item.GetChildren())
                    stack.Push(child);
            }

            // Enumerate content and count template usage
            var contentRootItem = webDb.GetItem(tcwContentPath, Language.Parse("en"), Version.Latest);
            stack = new Stack<Item>();
            stack.Push(contentRootItem);
            while (stack.Count > 0)
            {
                var item = stack.Pop();
                if (item.TemplateID != Sitecore.TemplateIDs.Folder)
                {
                    var templateItem = templateLookup[item.TemplateID];
                    templateItem.TcwCount++;
                    templateLookup[item.TemplateID] = templateItem;
                }
                foreach (Item child in item.GetChildren())
                    stack.Push(child);
            }
            contentRootItem = webDb.GetItem(mytcwContentPath, Language.Parse("en"), Version.Latest);
            stack = new Stack<Item>();
            stack.Push(contentRootItem);
            while (stack.Count > 0)
            {
                var item = stack.Pop();
                if (item.TemplateID != Sitecore.TemplateIDs.Folder)
                {
                    var templateItem = templateLookup[item.TemplateID];
                    templateItem.MyTcwCount++;
                    templateLookup[item.TemplateID] = templateItem;
                }
                foreach (Item child in item.GetChildren())
                    stack.Push(child);
            }

            // Write Output
            var sortedOutput = templateLookup.OrderBy(t => t.Value.Path);
            using (var writer = new StreamWriter(outputPath))
            using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
            {
                csv.WriteField("TemplateId");
                csv.WriteField("Name");
                csv.WriteField("Path");
                csv.WriteField("TCW Count");
                csv.WriteField("MyTCW Count");
                csv.NextRecord();
                foreach (var kvp in sortedOutput)
                {
                    csv.WriteField(kvp.Key.ToString());
                    csv.WriteField(kvp.Value.Name);
                    csv.WriteField(kvp.Value.Path);
                    csv.WriteField(kvp.Value.TcwCount);
                    csv.WriteField(kvp.Value.MyTcwCount);
                    csv.NextRecord();
                }
            }
        }
    }
}
