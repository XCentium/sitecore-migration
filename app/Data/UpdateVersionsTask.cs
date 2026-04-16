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
using Version = Sitecore.Data.Version;

namespace Nevnet.Sitecore.Migration.Data
{
    internal class LegacyUpdateVersionsTask
    {
        public static async Task Run()
        {
            Console.WriteLine("Updating versions and fields...");

            var endpoint = ConfigurationManager.AppSettings.Get("authoringApiEndpoint");
            var token = ConfigurationManager.AppSettings.Get("authoringApiToken");
            var sourceDb = Factory.GetDatabase("master");
            var stack = new Stack<Item>();
            var versionOne = Version.Parse(1);
            var pathMap = new Dictionary<string, (string operation, bool includeChildren, bool includeRoot)>
            {
                { "/sitecore/content/Legacy/TCW Dotcom/Insights/2025/2025-05-20 Road to True Artificial Intelligence", ("update", false, true) },
            };
            var httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var graphQLClient = new GraphQLHttpClient(endpoint, new SystemTextJsonSerializer(), httpClient);

            foreach (var sourcePath in pathMap.Keys)
            {
                //Get the source item
                var (operation, includeChildren, includeRoot) = pathMap[sourcePath];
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
                    Console.WriteLine($"{operation}: {sourceItem.Paths.FullPath}");

                    if (operation == "update")
                    {
                        foreach (var lang in sourceItem.Languages)
                        {
                            var sourceLangItem = sourceDb.GetItem(sourceItem.ID, lang, Version.Latest);
                            if (sourceLangItem.Versions.Count == 0)
                                continue;

                            var fields = new List<object>();
                            foreach (Field field in sourceItem.Fields)
                            {
                                if(!field.ContainsStandardValue && !field.ContainsFallbackValue)
                                    fields.Add(new { name = field.Name, value = field.Value });
                                //if (field.HasValue && !field.ContainsFallbackValue && !field.ContainsStandardValue)
                                //{
                                //    targetItem.Fields[field.ID].Value = field.Value;
                                //}
                            }

                            //var result = await graphQLClient.UpdateItemByIdAsync(sourceItem.ID, lang, versionOne, fields);
                        }
                    }

                    if (includeChildren)
                        foreach (Item childItem in sourceItem.GetChildren())
                            stack.Push(childItem);
                }
            }
        }
    }
}
