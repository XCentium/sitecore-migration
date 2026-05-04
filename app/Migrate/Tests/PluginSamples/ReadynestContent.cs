using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Plugins;
using Nevnet.Sitecore.Migration.Source;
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
                .CreateItem(c => c.Item.ToCreateItemInstruction(parentId: c.Item.Equals(c.RootItem) ? "/sitecore/content/mgic/readynest" : c.Item.ParentId.ToIDString()))
                .UpdateFields(c => c.Item.Fields.Latest().NormalizeToLatest())

            ;
        }

        private static string ToIDString(this Guid guid)
        {
            return guid.ToString("B").ToUpperInvariant();
        }
    }
}

