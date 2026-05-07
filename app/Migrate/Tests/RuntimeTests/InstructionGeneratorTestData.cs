using System;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    internal static class InstructionGeneratorTestData
    {
        internal static readonly ItemData RootData = new ItemData(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Guid.Empty,
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "Home",
            "/sitecore/content/Home",
            "/sitecore/content/Home.yml");

        internal static readonly FieldContainer SourceFields = new FieldContainer()
            .SetShared("Title", "Source Title");

        internal static readonly FieldContainer TargetFields = new FieldContainer()
            .SetShared("Title", "Target Title");

        internal static readonly ItemData SecondaryRootData = new ItemData(
            Guid.Parse("55555555-5555-5555-5555-555555555555"),
            Guid.Empty,
            Guid.Parse("66666666-6666-6666-6666-666666666666"),
            "About",
            "/sitecore/content/About",
            "/sitecore/content/About.yml");

        internal static readonly FieldContainer SecondaryFields = new FieldContainer()
            .SetShared("Title", "Secondary Title");
    }
}
