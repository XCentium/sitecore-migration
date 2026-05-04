using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Plugins;
using Nevnet.Sitecore.Migration.Source;
using System;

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
                .CreateItem(c => c.Item.ToCreateItemInstruction(parentId: c.Item.Equals(c.RootItem) ? "/sitecore/content/mgic/mgic" : c.Item.ParentId.ToIDString()))
                .UpdateFields(c => c.Item.Fields.Latest().NormalizeToLatest())

            ;
        }

        private static string ToIDString(this Guid guid)
        {
            return guid.ToString("B").ToUpperInvariant();
        }
    }
}

