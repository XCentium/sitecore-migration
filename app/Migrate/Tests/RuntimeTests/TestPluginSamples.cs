using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public static class TestContent
    {
        [MigrationEntry("tests.content")]
        public static void Sample(IMigrationBuilder generator)
        {
            generator
                .Path("/sitecore/content/Example/Example/Home")
                .RootAndDescendants()
                .CreateItem();
        }
    }

    public static class TestLayout
    {
        [MigrationEntry("tests.layout")]
        public static void Sample(IMigrationBuilder generator)
        {
            generator
                .Path("/sitecore/layout/Layouts/Example")
                .RootAndDescendants()
                .CreateItem();
        }
    }

    public static class TestSettings
    {
        [MigrationEntry("tests.settings")]
        public static void Sample(IMigrationBuilder generator)
        {
            generator
                .Path("/sitecore/system/Settings/Example")
                .RootAndDescendants()
                .CreateItem();
        }
    }
}
