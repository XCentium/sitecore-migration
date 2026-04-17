using CsvHelper;
using Sitecore.Data.Fields;
using Sitecore.Data.Items;
using Sitecore.Data.Managers;
using Sitecore.StringExtensions;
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
    internal class LegacyContentReportTask
    {
        public static async Task Run()
        {
            Console.WriteLine("Generating Content Report...");

            var webDb = Factory.GetDatabase("web_legacy");
            var outputPath = $"Content-{DateTime.UtcNow.ToString("yyyyMMddhhmmss")}.csv";
            var langs = LanguageManager.GetLanguages(webDb).ToDictionary(l => l.Name);
            var stack = new Stack<Item>();
            stack.Push(webDb.GetItem("/sitecore/content/myTCW"));
            stack.Push(webDb.GetItem("/sitecore/content/TCW Dotcom"));

            using (var writer = new StreamWriter(outputPath))
            using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
            {
                csv.WriteField("ID");
                csv.WriteField("Name");
                csv.WriteField("Path");
                csv.WriteField("Template ID");
                csv.WriteField("Template Path");
                csv.WriteField("en-US");
                csv.WriteField("jp-JP");
                csv.WriteField("fr-FR");
                csv.WriteField("it-IT");
                csv.WriteField("Has Layout");
                csv.NextRecord();
                while (stack.Count > 0)
                {
                    var item = stack.Pop();
                    if (item.TemplateID != Sitecore.TemplateIDs.Folder)
                    {
                        Console.WriteLine($"{item.Paths.FullPath}");
                        csv.WriteField(item.ID.ToString());
                        csv.WriteField(item.Name);
                        csv.WriteField(item.Paths.FullPath);
                        csv.WriteField(item.TemplateID.ToString());
                        csv.WriteField(item.Template.FullName);
                        csv.WriteField(webDb.GetItem(item.ID, langs["en"], Version.Latest).Versions.Count > 0 ? "TRUE" : "FALSE");
                        csv.WriteField(webDb.GetItem(item.ID, langs["ja-JP"], Version.Latest).Versions.Count > 0 ? "TRUE" : "FALSE");
                        csv.WriteField(webDb.GetItem(item.ID, langs["fr"], Version.Latest).Versions.Count > 0 ? "TRUE" : "FALSE");
                        csv.WriteField(webDb.GetItem(item.ID, langs["it"], Version.Latest).Versions.Count > 0 ? "TRUE" : "FALSE");
                        var langItem = webDb.GetItem(item.ID, langs["en"], Version.Latest);
                        LayoutField sharedlayoutField = langItem.Fields[Sitecore.FieldIDs.LayoutField];
                        LayoutField finalLayoutField = langItem.Fields[Sitecore.FieldIDs.FinalLayoutField];
                        csv.WriteField(sharedlayoutField.Value.IsNullOrEmpty() && finalLayoutField.Value.IsNullOrEmpty() ? "FALSE" : "TRUE");
                        csv.NextRecord();
                    }
                    foreach (Item child in item.GetChildren())
                        stack.Push(child);
                }
            }
        }
    }
}
