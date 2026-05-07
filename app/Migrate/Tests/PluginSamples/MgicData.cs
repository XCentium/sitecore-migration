using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;

namespace Nevnet.Sitecore.Migration.Tests.PluginSamples
{
    public static class MgicData
    {
        [MigrationEntry("MgicData")]
        public static void Sample(IMigrationBuilder generator)
        {

            generator

                .Path("/sitecore/content/MGIC/MGIC/Settings/Browser Title")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Datasource Configurations")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Default links")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Facets")
                .Path("/sitecore/content/MGIC/MGIC/Settings/HTML Snippets")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Item Queries")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Maps Provider")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Podcast Types")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Privacy Warning")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Scopes")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Social Media Groups")
                .Path("/sitecore/content/MGIC/MGIC/Settings/Twitter Apps")
                .RootAndDescendants()
                .CreateItem(parentId: c => c.SourceItem.Equals(c.RootItem) ? "/sitecore/content/mgic/mgic/Settings" : c.SourceItem.ParentId.ToIDString())
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/MGIC/MGIC/Presentation/Page Designs")
                .DescendantsOnly()
                .When(c => c.SourceItem.TemplateId == Guid.Parse("{023F5D48-979D-4381-BC5E-149E36ABD3BD}") || c.SourceItem.TemplateId == Guid.Parse("{F9536457-1A8D-4E61-990D-3F79E4746EA6}")) // JSS Page Design Folder | Old MGIC PD Folder
                .ChangeTemplate("{B85B6FCB-F5C2-42DC-AD21-A7D6914CDEF6}")
                .When(c => true)
                .CreateItem(c =>
                {
                    var instruction = c.SourceItem.ToCreateItemInstruction();
                    if (c.SourceItem.Parent.Equals(c.RootItem))
                        instruction.Parent = "/sitecore/content/mgic/mgic/Presentation/Page Designs";
                    if (c.SourceItem.TemplateId == Guid.Parse("{023F5D48-979D-4381-BC5E-149E36ABD3BD}") || c.SourceItem.TemplateId == Guid.Parse("{F9536457-1A8D-4E61-990D-3F79E4746EA6}"))
                        instruction.TemplateId = Guid.Parse("{B85B6FCB-F5C2-42DC-AD21-A7D6914CDEF6}");
                    return instruction;
                })
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/MGIC/MGIC/Presentation/Partial Designs")
                .DescendantsOnly()
                .When(c => c.SourceItem.TemplateId == Guid.Parse("{25F01F50-5534-44F9-B1BA-BCBB60B2D13D}") || c.SourceItem.TemplateId == Guid.Parse("{97A9E64E-2A12-4AD2-B86E-E2C2119C4F79}")) // JSS Partial Design Folder | Old MGIC PD Folder
                .ChangeTemplate("{9A721785-0352-4495-A57B-2B1461BFC6B9}")
                .When(c => true)
                .CreateItem(c =>
                {
                    var instruction = c.SourceItem.ToCreateItemInstruction();
                    if (c.SourceItem.Parent.Equals(c.RootItem))
                        instruction.Parent = "/sitecore/content/mgic/mgic/Presentation/Partial Designs";
                    if (c.SourceItem.TemplateId == Guid.Parse("{25F01F50-5534-44F9-B1BA-BCBB60B2D13D}") || c.SourceItem.TemplateId == Guid.Parse("{97A9E64E-2A12-4AD2-B86E-E2C2119C4F79}"))
                        instruction.TemplateId = Guid.Parse("{9A721785-0352-4495-A57B-2B1461BFC6B9}");
                    return instruction;
                })
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/MGIC/MGIC/Presentation/Placeholder Settings")
                .DescendantsOnly()
                .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Parent.Equals(c.RootItem) ? "/sitecore/content/mgic/mgic/Presentation/Placeholder Settings" : c.SourceItem.ParentId.ToIDString()))
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/MGIC/MGIC/Presentation/Styles")
                .DescendantsOnly()
                .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Parent.Equals(c.RootItem) ? "/sitecore/content/mgic/mgic/Presentation/Styles" : c.SourceItem.ParentId.ToIDString()))
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/MGIC/MGIC/Presentation/Rendering Parameters")
                .RootAndDescendants()
                .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Equals(c.RootItem) ? "/sitecore/content/MGIC/MGIC/Presentation" : c.SourceItem.ParentId.ToIDString()))
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/MGIC/MGIC/MGIC Dictionary")
                .DescendantsOnly()
                .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Parent.Equals(c.RootItem) ? "/sitecore/content/mgic/mgic/Dictionary" : c.SourceItem.ParentId.ToIDString()))
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

                .Path("/sitecore/content/MGIC/MGIC/Data")
                .DescendantsOnly()
                .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Parent.Equals(c.RootItem) ? "/sitecore/content/mgic/mgic/Data" : c.SourceItem.ParentId.ToIDString()))
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

            ;
        }

        private static string ToIDString(this Guid guid)
        {
            return guid.ToString("B").ToUpperInvariant();
        }
    }
}

