using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Plugins;
using Nevnet.Sitecore.Migration.Source;
using System;
using System.Collections.Generic;

namespace Nevnet.Sitecore.Migration.Tests.PluginSamples
{
    public static class MgicMediaLibrary
    {
        [MigrationEntry("MgicMediaLibrary")]
        public static void Migrate(IMigrationBuilder generator)
        {
            var databaseName = "web_legacy";

            generator

            .Path("/sitecore/media library/Themes/MGIC")
            .Path("/sitecore/media library/campaigns")
            .Path("/sitecore/media library/Employment and other income worksheet")
            .Path("/sitecore/media library/Images")
            .Path("/sitecore/media library/email-collateral")
            .Path("/sitecore/media library/loan-officer-hub")
            .Path("/sitecore/media library/MGIC")
            .Path("/sitecore/media library/mi")
            .Path("/sitecore/media library/Readynest")
            .Path("/sitecore/media library/sport")
            .Path("/sitecore/media library/value-adds")
            .Path("/sitecore/media library/Christian Leask")
            .Path("/sitecore/media library/Jen Davenport")
            .Path("/sitecore/media library/Lyle Radke")
            .Path("/sitecore/media library/Rob-Kessel")
            .Path("/sitecore/media library/Ryan-Grant")
            .Path("/sitecore/media library/SeanMurphy")
            .Path("/sitecore/media library/Tim Davis")
            .Path("/sitecore/media library/FSTS-BookA-svg")
            .Path("/sitecore/media library/TMC logo")
            .RootAndDescendants()
            .CreateItem()
            .UpdateFields((c, f) => f.Latest().WithDownloadHost(c, c.DownloadHost, databaseName).NormalizeVersion())

            .Path("/sitecore/media library/Project/MGIC/LOHub")
            .Path("/sitecore/media library/Project/MGIC/shared")
            .RootAndDescendants()
            .CreateItem(c => c.Item.ToCreateItemInstruction(parentId: c.Item.Id == c.RootId ? "/sitecore/media library/Project/mgic" : c.Item.ParentId.ToIDString()))
            .UpdateFields((c, f) => f.Latest().WithDownloadHost(c, c.DownloadHost, databaseName).NormalizeVersion())

            .Path("/sitecore/media library/Project/MGIC/MGIC")
            .DescendantsOnly()
            .CreateItem(c => c.Item.ToCreateItemInstruction(parentId: c.Item.Parent.Id == c.RootId ? "/sitecore/media library/Project/mgic/mgic" : c.Item.ParentId.ToIDString()))
            .UpdateFields((c, f) => f.Latest().WithDownloadHost(c, c.DownloadHost, databaseName).NormalizeVersion())

            ;
        }

        private static IEnumerable<IInstruction> CreateItem(ISourceItem item, string itemId = null, string name = null, string parentId = null, string templateId = null)
        {
            Guid parsedTemplateId;
            yield return new CreateItemInstruction()
            {
                ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                Name = name ?? item.Name,
                Parent = parentId ?? item.ParentId.ToString("B").ToUpperInvariant(),
                TemplateId = Guid.TryParse(templateId, out parsedTemplateId) ? parsedTemplateId : item.TemplateId
            };
        }

        private static string ToIDString(this Guid guid)
        {
            return guid.ToString("B").ToUpperInvariant();
        }
    }
}
