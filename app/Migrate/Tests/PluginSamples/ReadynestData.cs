using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;

namespace Nevnet.Sitecore.Migration.Tests.PluginSamples
{
    public static class ReadynestData
    {
        [MigrationEntry("ReadynestData")]
        public static void Sample(IMigrationBuilder generator)
        {

            generator

                .Path("/sitecore/content/Readynest/Global")
                .DescendantsOnly()
                .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Parent.Equals(c.RootItem) ? "/sitecore/content/mgic/readynest/Data" : c.SourceItem.ParentId.ToIDString()))
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/Readynest/settings/Datasources")
                .Path("/sitecore/content/Readynest/settings/Footer Settings")
                .Path("/sitecore/content/Readynest/settings/Header and Nav Settings")
                .Path("/sitecore/content/Readynest/settings/Page Categories")
                .Path("/sitecore/content/Readynest/settings/Story Types")
                .RootAndDescendants()
                .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Equals(c.RootItem) ? "/sitecore/content/mgic/readynest/Settings" : c.SourceItem.ParentId.ToIDString()))
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/MGIC/MGIC/Presentation/Partial Designs")
                .DescendantsOnly()
                .When(c => c.SourceItem.TemplateId == Guid.Parse("{25F01F50-5534-44F9-B1BA-BCBB60B2D13D}") || c.SourceItem.TemplateId == Guid.Parse("{97A9E64E-2A12-4AD2-B86E-E2C2119C4F79}")) // JSS Partial Design Folder | Old MGIC PD Folder
                .ChangeTemplate("{9A721785-0352-4495-A57B-2B1461BFC6B9}")
                .When(c => true)
                .CreateItem(c => {
                    var instruction = c.SourceItem.ToCreateItemInstruction();
                    if (c.SourceItem.Parent.Equals(c.RootItem))
                        instruction.Parent = "/sitecore/content/mgic/mgic/Presentation/Partial Designs";
                    if (c.SourceItem.TemplateId == Guid.Parse("{25F01F50-5534-44F9-B1BA-BCBB60B2D13D}") || c.SourceItem.TemplateId == Guid.Parse("{97A9E64E-2A12-4AD2-B86E-E2C2119C4F79}"))
                        instruction.TemplateId = Guid.Parse("{9A721785-0352-4495-A57B-2B1461BFC6B9}");
                    return instruction;
                })
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

            ;
        }

        private static string ToIDString(this Guid guid)
        {
            return guid.ToString("B").ToUpperInvariant();
        }
    }
}

