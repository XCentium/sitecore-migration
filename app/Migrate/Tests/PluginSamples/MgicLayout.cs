using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;

namespace Nevnet.Sitecore.Migration.Tests.PluginSamples
{
    public static class MgicLayout
    {
        [MigrationEntry("MgicLayout")]
        public static void Sample(IMigrationBuilder generator)
        {

            generator

            .Path("/sitecore/layout/Layouts/MGIC")
            .Path("/sitecore/layout/Layouts/Feature/MGIC SXA")
            .Path("/sitecore/layout/Layouts/Project/MGIC")
            .Path("/sitecore/layout/Layouts/Project/Readynest")
            .Path("/sitecore/layout/Layouts/Project/Talent")
            .Path("/sitecore/layout/Placeholder Settings/Feature/MGIC SXA")
            .Path("/sitecore/layout/Placeholder Settings/Project/Common")
            .Path("/sitecore/layout/Placeholder Settings/Project/MGIC2")
            .Path("/sitecore/layout/Placeholder Settings/Project/Readynest")
            .Path("/sitecore/layout/Placeholder Settings/Project/Talent")
            .Path("/sitecore/layout/Renderings/Foundation/Content")
            .Path("/sitecore/layout/Renderings/Feature/Analytics")
            .Path("/sitecore/layout/Renderings/Feature/Articles")
            .Path("/sitecore/layout/Renderings/Feature/Careers")
            .Path("/sitecore/layout/Renderings/Feature/Components")
            .Path("/sitecore/layout/Renderings/Feature/Consumer")
            .Path("/sitecore/layout/Renderings/Feature/ConsumerSearch")
            .Path("/sitecore/layout/Renderings/Feature/Content")
            .Path("/sitecore/layout/Renderings/Feature/Forms")
            .Path("/sitecore/layout/Renderings/Feature/Glossary")
            .Path("/sitecore/layout/Renderings/Feature/Metadata")
            .Path("/sitecore/layout/Renderings/Feature/MGIC SXA")
            .Path("/sitecore/layout/Renderings/Feature/Navigation")
            .Path("/sitecore/layout/Renderings/Feature/Navigation2")
            .Path("/sitecore/layout/Renderings/Feature/RelatedContent")
            .Path("/sitecore/layout/Renderings/Feature/Social")
            .Path("/sitecore/layout/Renderings/Feature/Stories")
            .Path("/sitecore/layout/Renderings/Project/Common")
            .Path("/sitecore/layout/Renderings/Project/Readynest")
            .Path("/sitecore/layout/Renderings/Project/Talent")
            .Path("/sitecore/layout/Renderings/MGIC")
            .RootAndDescendants()
            .CreateItem()
            .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

            .Path("/sitecore/layout/Placeholder Settings/Project/MGIC")
            .DescendantsOnly()
            .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Parent.Equals(c.RootItem) ? "/sitecore/layout/Placeholder Settings/Project/mgic" : c.SourceItem.ParentId.ToIDString()))
            .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

            .Path("/sitecore/layout/Renderings/Project/MGIC")
            .DescendantsOnly()
            .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Parent.Equals(c.RootItem) ? "/sitecore/layout/Renderings/Project/mgic" : c.SourceItem.ParentId.ToIDString()))
            .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

            .AsParallel(8);
        }
        private static string ToIDString(this Guid guid)
        {
            return guid.ToString("B").ToUpperInvariant();
        }
    }
}

