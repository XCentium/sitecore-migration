using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Sdk
{
    public static class Extensions
    {
        public static string ToIDString(this Guid guid)
        {
            if (guid == Guid.Empty || guid == null)
                return null;

            return guid.ToString("B").ToUpperInvariant();
        }

        public static Guid ToID(this string id)
        {
            return new Guid(id);
        }

        public static bool IsExcluded(this Guid[] excludeList, IItem item)
        {
            while (item != null)
            {
                if (excludeList.Contains(item.Id))
                    return true;

                item = item.Parent;
            }

            return false;
        }
    }
}
