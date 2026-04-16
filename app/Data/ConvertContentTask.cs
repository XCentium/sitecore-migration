using Sitecore.Configuration;
using Sitecore.Data;
using Sitecore.Data.Fields;
using Sitecore.Data.Items;
using Sitecore.Data.Managers;
using Sitecore.Globalization;
using Sitecore.SecurityModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Version = Sitecore.Data.Version;

namespace Nevnet.Sitecore.Migration.Data
{
    internal class LegacyConvertContentTask
    {
        public static async Task Run()
        {
            Console.WriteLine("Converting Content...");

            var sourceDb = Factory.GetDatabase("web_legacy");
            var targetDb = Factory.GetDatabase("master");
            var versionOne = Version.Parse(1);
            var stack = new Stack<(Item sourceItem, Item targetParent)>();
            var itemLookup = new Dictionary<ID, (string name, string path, ID templateId)>();
            var pathMap = new Dictionary<string, (string targetParentPath, bool includeChildren, bool includeRoot)>
            {
                // Languages
                { "/sitecore/system/Languages", ("/sitecore/system/Languages", true, false) },
                // Workflow
                { "/sitecore/system/Workflows/Dotcom Workflow", ("/sitecore/system/Workflows", true, true) },
                // Templates
                { "/sitecore/templates/User Defined", ("/sitecore/templates/Legacy", true, false) },
                // Renderings
                { "/sitecore/layout/Renderings/TCW", ("/sitecore/layout/Renderings/Legacy", true, true) },
                { "/sitecore/layout/Renderings/TCW8", ("/sitecore/layout/Renderings/Legacy", true, true) },
                // Layouts
                { "/sitecore/layout/Layouts/TCW", ("/sitecore/layout/Layouts/Legacy", true, true) },
                { "/sitecore/layout/Layouts/TCW8", ("/sitecore/layout/Layouts/Legacy", true, true) },
                // Sublayouts
                { "/sitecore/layout/Sublayouts/TCW8", ("/sitecore/layout/Sublayouts/Legacy", true, true) },
                // TCW.com pages
                { "/sitecore/content/TCW Dotcom", ("/sitecore/content/Legacy", true, true) },
                // MyTCW pages
                { "/sitecore/content/myTCW", ("/sitecore/content/Legacy", true, true) },
                // Media Library
                { "/sitecore/media library/Assets", ("/sitecore/media library/Legacy", true, true) },
                { "/sitecore/media library/Downloads", ("/sitecore/media library/Legacy", true, true) },
            };

            // Create root folders
            var parent = targetDb.GetItem("/sitecore/templates", Language.Invariant, Version.Latest);
            ItemManager.CreateItem("Legacy", parent, Sitecore.TemplateIDs.TemplateFolder, new ID("CD038ED0-E8D4-4688-9918-580B74DF405C"), SecurityCheck.Disable);
            parent = targetDb.GetItem("/sitecore/layout/Renderings", Language.Invariant, Version.Latest);
            ItemManager.CreateItem("Legacy", parent, new ID("7EE0975B-0698-493E-B3A2-0B2EF33D0522"), new ID("8A38673D-8673-400E-917A-1D4979914D40"), SecurityCheck.Disable);
            parent = targetDb.GetItem("/sitecore/layout/Sublayouts", Language.Invariant, Version.Latest);
            ItemManager.CreateItem("Legacy", parent, new ID("3BAA73E5-6BA9-4462-BF72-C106F8801B11"), new ID("C567857E-B6DA-401F-9805-9F22BC315971"), SecurityCheck.Disable);
            parent = targetDb.GetItem("/sitecore/layout/Layouts", Language.Invariant, Version.Latest);
            ItemManager.CreateItem("Legacy", parent, new ID("93227C5D-4FEF-474D-94C0-F252EC8E8219"), new ID("F517EF9A-24BF-4F94-804A-E9274873EA4E"), SecurityCheck.Disable);
            parent = targetDb.GetItem("/sitecore/content", Language.Invariant, Version.Latest);
            ItemManager.CreateItem("Legacy", parent, Sitecore.TemplateIDs.Folder, new ID("FC5A965D-8955-48A6-8B96-7EAA9240537C"), SecurityCheck.Disable);
            parent = targetDb.GetItem("/sitecore/media library", Language.Invariant, Version.Latest);
            ItemManager.CreateItem("Legacy", parent, Sitecore.TemplateIDs.MediaFolder, new ID("E25DF65A-6740-4876-9C92-94A6ABD4C429"), SecurityCheck.Disable);

            // Copy Items
            foreach (var sourcePath in pathMap.Keys)
            {
                //Get the source item and the target parent item
                var (targetParentPath, includeChildren, includeRoot) = pathMap[sourcePath];
                var mapSourceItem = sourceDb.GetItem(sourcePath, Language.Invariant, Version.Latest);
                var mapTargetParentItem = targetDb.GetItem(targetParentPath, Language.Invariant, Version.Latest);
                Console.WriteLine($"Found source: {sourcePath} and target parent: {targetParentPath}");

                if (includeRoot)
                    stack.Push((mapSourceItem, mapTargetParentItem));
                else
                    if (includeChildren)
                        foreach (Item childItem in mapSourceItem.GetChildren())
                            stack.Push((childItem, mapTargetParentItem));

                while (stack.Count > 0)
                {
                    var (sourceItem, targetParentItem) = stack.Pop();

                    Console.WriteLine($"Checking if source item exists in target with ID: {sourceItem.ID}");
                    var targetItem = targetDb.GetItem(sourceItem.ID, Language.Invariant, Version.Latest);
                    var idealPath = $"{targetParentItem.Paths.FullPath}/{sourceItem.Name}";
                    if (targetItem == null)
                    {
                        Console.WriteLine($"Source item not found in target. Creating item: {idealPath}");
                        targetItem = ItemManager.CreateItem(sourceItem.Name, targetParentItem, sourceItem.TemplateID, sourceItem.ID, sourceItem.Created, SecurityCheck.Disable);
                    }
                    else
                    {
                        Console.WriteLine($"Source item exists in target");
                        if (!string.Equals(targetItem.Paths.Path, idealPath, StringComparison.OrdinalIgnoreCase))
                        {
                            if(sourceItem.Name != targetItem.Name)
                            {
                                Console.WriteLine($"Restoring name from '{targetItem.Name}' to '{sourceItem.Name}'");
                                using (new EditContext(targetItem, false, true))
                                {
                                    targetItem.Name = sourceItem.Name;
                                }
                            }
                            Console.WriteLine($"Moving to ideal path.");
                            targetItem.MoveTo(targetParentItem);
                        }

                        Console.WriteLine($"Removing all existing versions.");
                        targetItem.Versions.RemoveAll(true);
                    }

                    if (includeChildren)
                        foreach (Item childItem in sourceItem.GetChildren())
                            stack.Push((childItem, targetItem));

                    //Console.WriteLine($"Setting shared field values for: {targetItem.Paths.Path}");
                    //using (new EditContext(targetItem, false, true))
                    //{
                    //    foreach (Field field in sourceItem.Fields)
                    //    {
                    //        if (field.Shared && field.HasValue && !field.ContainsFallbackValue && !field.ContainsStandardValue)
                    //        {
                    //            if (field.IsBlobField)
                    //            {
                    //                using var blobStream = field.GetBlobStream();
                    //                if (blobStream != null)
                    //                    targetItem.Fields[field.ID].SetBlobStream(blobStream);
                    //            }
                    //            else
                    //            {
                    //                targetItem.Fields[field.ID].Value = field.Value;
                    //            }
                    //        }
                    //    }
                    //}

                    foreach (var lang in sourceItem.Languages)
                    {
                        var sourceLangItem = sourceDb.GetItem(sourceItem.ID, lang);
                        if (sourceLangItem.Versions.Count == 0)
                            continue;

                        Console.WriteLine($"Setting {lang.Name} field values for: {idealPath}");
                        using (new LanguageSwitcher(lang))
                        {
                            var targetLangItem = targetDb.GetItem(targetItem.ID, lang);
                            targetLangItem = ItemManager.AddVersion(targetLangItem, SecurityCheck.Disable);
                            using (new EditContext(targetLangItem, false, true))
                            {
                                foreach (Field field in sourceLangItem.Fields)
                                {
                                    if (!field.HasValue || field.ContainsFallbackValue || field.ContainsStandardValue)
                                        continue;

                                    if(field.IsBlobField)
                                    {
                                        using var blobStream = field.GetBlobStream();
                                        if(blobStream != null)
                                            targetLangItem.Fields[field.ID].SetBlobStream(blobStream);
                                    }
                                    else
                                    {
                                        targetLangItem.Fields[field.ID].Value = field.Value;
                                    }
                                }
                            }
                        }
                    }

                    itemLookup.Add(targetItem.ID, (targetItem.Name, idealPath, targetItem.TemplateID));
                }
            }

            // Change typed folders to regular Folder template
            var typedFolders = new ID[] {
                new ID("D7C3F6A9-C618-44E8-B880-AA776A91B08A"), // Folder Base
                new ID("8B5EC679-88EF-497C-95C4-24E384F72DB7"), // Media Article Page Folder
                new ID("A9BFC301-D68F-467B-9F49-8E31C093DCFB"), // Insight Article Page Folder
                new ID("68673B05-7039-4648-AEDA-2F32ABE8CD58"), // Press Release Page Folder
                new ID("B06EF251-1407-420B-A623-B26941D19D65"), // Person Folder
                new ID("8A9FAB8E-488A-4767-A2F6-4B69896505BE"), // Article Type Folder
                new ID("82EDC80C-2774-4DE0-A585-75A8FD43AD80"), // Asset Class Folder
                new ID("11D696C0-AD93-4C43-B791-53DD38BEB108"), // Background Section Colors
                new ID("B1DD72E3-13AB-4311-B6DC-5F8307468281"), // Country Folder
                new ID("5B0D96A4-505E-4ACA-8166-E48E62171EDD"), // Currency Folder
                new ID("4F8C775F-B1E0-495A-A280-B1CE45FAEF14"), // Data Folder
                new ID("C007DC7B-241E-43F2-AE43-5070044B94DF"), // Document Type Category Folder
                new ID("2EB9A718-A68E-4368-A1C2-AE9B3568690D"), // Document Type Folder
                new ID("1623837D-A687-40DF-8B90-638FD17F5C86"), // Footer Social Media Links Folder
                new ID("B46AEC1D-EE95-4AAE-A672-0C8404124F65"), // Footer Utility Links Folder
                new ID("0990619C-8B7B-434A-8814-10A1AD101409"), // Footnote Folder
                new ID("8E94D46D-25F4-4632-BA7D-9185C65CE58C"), // Media Type Folder
                new ID("A6098DD1-589F-4F97-B268-1D570C9B6B74"), // Person Group Folder
                new ID("EEA293A6-29FB-49B4-9A69-446FED9B8A8E"), // Person Role Folder
                new ID("3B11899F-0A6A-4539-BFC3-3BEF8F27FF30"), // TCW Language Folder
                new ID("BB011016-09C5-48F4-A270-815D245C8DA8"), // Lookup Folder
                new ID("41F60F2E-8770-4CE0-B818-912ACFEC8459"), // Translation Lookup Folder
                new ID("E85B7BB3-7F4B-458E-82DF-386AA83E969E"), // Month Folder
                new ID("CF5C9717-9777-4DA7-8806-EB085EE5AE58"), // Components
                new ID("219AF5A0-0D29-442C-9CEB-F29FEAE1E817"), // Featured Contacts
                new ID("E00C9348-1A55-4B92-9427-79E044E90D22"), // Featured Media Folder
                new ID("2F19DFBB-C6F1-41B6-AB54-5BAFAEEBDDFD"), // Featured Messages Folder
                new ID("57F6F133-5CD4-4D6F-A9A4-86AE9CD40B81"), // Featured Module Folder
                new ID("DA24E71C-3828-4BBB-ADA1-9C2C6BE220A7"), // Footnote List Folder
                new ID("99E425EF-272E-4F28-860D-2913BFAAF1BB"), // Fund Overview Folder
                new ID("46C05F73-C653-482F-BF78-2CFE53B7DC0B"), // Headlines Folder
                new ID("DF405D68-3347-479A-BD11-FA724E9ED20F"), // Hero Folder
                new ID("AADFD487-C0B1-4660-9AB9-5B68B71FA0A9"), // IFrame Folder
                new ID("84C43EF9-64D0-4E07-99DD-5E6E864EE455"), // Javascript Folder
                new ID("9D8625B6-62E3-4AD3-A430-05C55855018B"), // Link List Folder
                new ID("F4042EE2-49BA-49F7-B765-E8494430F3D1"), // Generic Modal Page Folder
                new ID("CE56E393-59A1-400D-8570-934F49769A80"), // Page Headline Folder
                new ID("D2D3EB76-AF4D-4B64-8CB6-C62418C199B1"), // Related Products Folder
                new ID("11BC3662-D7B7-4338-8FF2-A6648AA6EDD7"), // RTE Folder
                new ID("020EBB9B-964C-4A9E-9867-58A2B95A2988"), // Tabbed Areas Folder
                new ID("A1D2B3F6-68D8-4C50-9B70-20D18DEE1EC4"), // Video Folder
                new ID("7E7F6B8E-28E3-4F20-9DA8-8D00D33163E9"), // Analyst Ratings Folder
                new ID("82EDC80C-2774-4DE0-A585-75A8FD43AD80"), // Asset Class Folder
                new ID("8D365754-F5D6-45C5-A6C2-A0DD3FA95755"), // Distribution Section Folder
                new ID("BA101589-D615-4422-8D50-785E17CB0D34"), // Fund Family Folder
                new ID("B49C82C1-8BE6-48A9-B543-5A4E77CDA5EC"), // Fund Measure Folder
                new ID("8D318D73-D80B-464B-92D7-8D01C80B74C7"), // Fund Folder
                new ID("F8197B3A-47D1-4C07-AD39-42F267DDECED"), // Share Class Type Folder
                new ID("7195D104-9FE1-4966-B5DA-D8879A7A147F"), // Strategy Folder
            };
            var folders = itemLookup.Where(i => typedFolders.Contains(i.Value.templateId));
            foreach (var i in folders)
            {
                var item = targetDb.GetItem(i.Key, Language.Invariant, Version.Latest);
                Console.WriteLine($"Changing template for: {i.Value.path}");
                using (new EditContext(item, false, true))
                {
                    item.TemplateID = Sitecore.TemplateIDs.Folder;
                }
            }
        }
    }
}
