using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;

namespace Nevnet.Sitecore.Migration.Tests.PluginSamples
{
    public static class ReadynestContent
    {
        [MigrationEntry("ReadynestContent")]
        public static void Sample(IMigrationBuilder generator)
        {

            generator

                .Path("/sitecore/content/Readynest/home")
                .RootAndDescendants()
                .CreateItem(c => c.SourceItem.ToCreateItemInstruction(parentId: c.SourceItem.Equals(c.RootItem) ? "/sitecore/content/mgic/readynest" : c.SourceItem.ParentId.ToIDString()))
                .UpdateFields((c, fields) => fields.Project().Latest().NormalizeToLatest().Build())

            ;
        }

        private static string ToIDString(this Guid guid)
        {
            return guid.ToString("B").ToUpperInvariant();
        }
    }
}

