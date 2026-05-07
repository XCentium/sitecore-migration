using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using System;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Tests.PluginSamples
{
    public static class MgicContent
    {
        [MigrationEntry("MgicContent")]
        public static void Sample(IMigrationBuilder generator)
        {

            generator

                .Path("/sitecore/content/MGIC/MGIC/Home")
                .RootAndDescendants()
                .When(c => !MgicCommon.DoNotMigrateList.IsExcluded(c.SourceItem))
                .CreateItem(c => new CreateItemInstruction() {
                    Parent = c.SourceItem.Equals(c.RootItem) ? "/sitecore/content/mgic/mgic" : c.SourceItem.ParentId.ToIDString()
                })
                .UpdateFields((c, f) => f.Project().Latest().NormalizeToFirst().Build())

            ;
        }

    }
}
