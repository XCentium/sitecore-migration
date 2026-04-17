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
    internal class LegacyRemoveUnusedTask
    {
        public static async Task Run()
        {
            Console.WriteLine("Removing Unused Items...");

            var targetDb = Factory.GetDatabase("master");
            var stack = new Stack<Item>();
            var templateUsage = new Dictionary<ID, int>();
            var templateNameLookup = new Dictionary<ID, string>();
            var controllerRenderingId = new ID("{2A3E91A0-7987-44B5-AB34-35C2D9DE83B9}");

            var rootItem = targetDb.GetItem("/sitecore", Language.Invariant, Version.Latest);
            stack.Push(rootItem);

            while (stack.Count > 0)
            {
                var item = stack.Pop();

                Console.WriteLine($"{item.Paths.FullPath}");

                // Standard values DOESN'T count as usage
                if (item.Name != "__Standard Values")
                    templateUsage[item.TemplateID] = templateUsage.TryGetValue(item.TemplateID, out int count) ? count + 1 : 1;

                // Being used as a base template by another template DOES count as usage
                if (item.TemplateID == Sitecore.TemplateIDs.Template)
                {
                    var baseTemplates = new MultilistField(item.Fields["__Base template"]);
                    foreach (var baseTemplateId in baseTemplates.GetItems().Select(i => i.ID))
                        templateUsage[baseTemplateId] = templateUsage.TryGetValue(baseTemplateId, out int count) ? count + 1 : 1;
                }

                if (item.TemplateID == controllerRenderingId)
                {
                    var field = ((ReferenceField)item.Fields["Parameters Template"]);
                    if(field.TargetID != ID.Null)
                        templateUsage[field.TargetID] = templateUsage.TryGetValue(field.TargetID, out int count) ? count + 1 : 1;
                }

                foreach (Item childItem in item.GetChildren())
                    stack.Push(childItem);
            }

            // Remove unused templates
            rootItem = targetDb.GetItem("/sitecore/templates/Legacy", Language.Invariant, Version.Latest);
            stack.Push(rootItem);

            while (stack.Count > 0)
            {
                var item = stack.Pop();

                if (item.TemplateID == Sitecore.TemplateIDs.Template && !templateUsage.ContainsKey(item.ID))
                {
                    Console.WriteLine($"Deleting template {item.Paths.FullPath}");
                    item.Delete();
                }

                foreach (Item childItem in item.GetChildren())
                    stack.Push(childItem);
            }

            // Remove empty template folders
            var runAgain = false;
            do
            {
                runAgain = false;
                stack.Push(rootItem);
                while (stack.Count > 0)
                {
                    var item = stack.Pop();

                    if (item.TemplateID == Sitecore.TemplateIDs.TemplateFolder && !item.HasChildren)
                    {
                        Console.WriteLine($"Deleting empty template folder {item.Paths.FullPath}");
                        item.Delete();
                        runAgain = true;
                    }

                    foreach (Item childItem in item.GetChildren())
                        stack.Push(childItem);
                }
            } while (runAgain);

            // Delete invalid items
            var deleteItem = targetDb.GetItem(new ID("7c848717-5de6-4dbd-a384-74046a5d76db"), Language.Invariant, Version.Latest);
            if (deleteItem != null)
                ItemManager.DeleteItem(deleteItem, SecurityCheck.Disable);
            
        }
    }
}
