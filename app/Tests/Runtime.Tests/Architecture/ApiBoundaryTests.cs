using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Sdk;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Architecture
{
    public sealed class ApiBoundaryTests
    {
        private static readonly HashSet<string> RetiredTypeNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "BuildIndexTask",
            "Extensions",
            "GenerateInstructionsTask",
            "IIndexableItemRepository",
            "IItem",
            "IMigrationBuilder",
            "IPathContext",
            "InstructionGenerator",
            "InstructionPlan",
            "ItemData",
            "ItemScopeEnumerator",
            "MigrationApp",
            "MigrationAppOptions",
            "MigrationBatchEntry",
            "MigrationBatchOptions",
            "MigrationGenerationOptions",
            "MigrationIndexOptions",
            "PathContext",
            "ResolvedItem",
            "RootBuilder",
            "ScopeKind"
        };

        [Fact]
        public void SdkAndRuntimeDoNotExportRetiredBuilderTypes()
        {
            var exportedTypes = new[]
                {
                    typeof(IMigrationJob).Assembly,
                    typeof(MigrationRuntime).Assembly
                }
                .SelectMany(assembly => assembly.GetExportedTypes())
                .Select(type => type.Name)
                .ToArray();

            Assert.DoesNotContain(exportedTypes, RetiredTypeNames.Contains);
        }

        [Fact]
        public void RuntimeDoesNotReferenceTheYamlProviderAssembly()
        {
            var references = typeof(MigrationRuntime).Assembly
                .GetReferencedAssemblies()
                .Select(reference => reference.Name);

            Assert.DoesNotContain("Nevnet.Sitecore.Migration.Yaml", references);
        }
    }
}
