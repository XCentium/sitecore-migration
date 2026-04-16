using GraphQL.Client.Http;
using GraphQL.Client.Serializer.SystemTextJson;
using Sitecore.Configuration;
using Sitecore.Data.Fields;
using Sitecore.Data.Items;
using Sitecore.Globalization;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.GraphQL;
using Version = Sitecore.Data.Version;

namespace Nevnet.Sitecore.Migration.Data
{
    internal class LegacyMigrateContentTask
    {
        public static async Task Run()
        {
            Console.WriteLine("Migrating Content...");


            var map = new Dictionary<string, object>();
            map.Add("article", new
            {
                Fields = new dynamic[]
                {
                    new { Source = "Meta Description", Target = "Meta Description" },
                    new { Source = "Meta Keywords" },
                    new { Source = "Meta Keywords", Transform = new Func<string, string>(v => DateTime.Parse(v).ToString("MMMM dd, yyyy"))}
                }  
            });

            var endpoint = ConfigurationManager.AppSettings.Get("authoringApiEndpoint");
            var token = ConfigurationManager.AppSettings.Get("authoringApiToken");
            var sourceDb = Factory.GetDatabase("master");
            var stack = new Stack<Item>();
            var versionOne = Version.Parse(1);
            var pathMap = new Dictionary<string, (bool includeChildren, bool includeRoot)>
            {
                { "/sitecore/content/Legacy/TCW Dotcom/Insights/2025/2025-01-16 Emerging Markets Update", (false, true) },
            };

            var httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var graphQLClient = new GraphQLHttpClient(endpoint, new SystemTextJsonSerializer(), httpClient);

            // Enumerate mapped paths on local
            // Enumerate languages on local
            // Get remote item matching language and version
            // If remote item/language/version doesn't exist, write row "MISSING" to CSV
            // Update item with matching fields

            foreach (var sourcePath in pathMap.Keys)
            {
                //Get the source item
                var (includeChildren, includeRoot) = pathMap[sourcePath];
                var mapSourceItem = sourceDb.GetItem(sourcePath, Language.Invariant, Version.Latest);

                if (includeRoot)
                    stack.Push(mapSourceItem);
                else
                    if (includeChildren)
                    foreach (Item childItem in mapSourceItem.GetChildren())
                        stack.Push(childItem);

                while (stack.Count > 0)
                {
                    var sourceItem = stack.Pop();
                    Console.WriteLine($"{sourceItem.Paths.FullPath}");

                    foreach (var lang in sourceItem.Languages)
                    {
                        var sourceLangItem = sourceDb.GetItem(sourceItem.ID, lang, Version.Latest);
                        if (sourceLangItem.Versions.Count == 0)
                            continue;

                        var fields = new List<(string name, string value)>();
                        foreach (Field field in sourceLangItem.Fields)
                        {
                            if (field.ContainsFallbackValue || field.ContainsStandardValue)
                                continue; // Skip standard and fallback values

                            if (field.Name == "__Renderings" || field.Name == "__Final Renderings")
                                continue; // Skip rendering fields

                            fields.Add(new (field.Name, field.Value));
                        }

                        var request = graphQLClient.GetUpdateRequest(sourceLangItem, fields);
                        var response = await graphQLClient.SendMutationAsync<dynamic>(request);
                        Console.WriteLine(response);

                        //var request = graphQLClient.GetRequest(sourceLangItem);
                        //var response = await graphQLClient.SendQueryAsync<dynamic>(request);
                        //var fields = ((IEnumerable<dynamic>)response.Data.item.fields.nodes).ToDictionary(n => (string)n.name, n => (string)n.value);
                    }

                    if (includeChildren)
                        foreach (Item childItem in sourceItem.GetChildren())
                            stack.Push(childItem);
                }
            }

            /*
             * Different item types have different fields that need updating
             * Some item types require related items to be updated e.g. If page design = 1, do this, if 2, do that
             * 
             */
        }
    }
}
