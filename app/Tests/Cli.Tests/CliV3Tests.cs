using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using Nevnet.Sitecore.Migration.Runtime.Plugins;
using Xunit;

namespace Nevnet.Sitecore.Migration.Cli.Tests
{
    public sealed class CliV3Tests
    {
        [Fact]
        public void RootExposesCanonicalCommandsAndCompatibilityAliases()
        {
            var root = Program.CreateRootCommand(default);

            Assert.NotNull(root.Subcommands.Single(command => command.Name == "generate"));
            Assert.NotNull(root.Subcommands.Single(command => command.Name == "entries"));
            Assert.NotNull(root.Subcommands.Single(command => command.Name == "index"));
            Assert.Contains("generate-instructions", root.Subcommands.Single(command => command.Name == "generate").Aliases);
            Assert.Contains("build", root.Subcommands.Single(command => command.Name == "build-index").Aliases);

            var generate = root.Subcommands.Single(command => command.Name == "generate");
            Assert.Contains("--index", generate.Options.Single(option => option.Name.TrimStart('-') == "source-index").Aliases);
            Assert.Contains("--provider", generate.Options.Single(option => option.Name.TrimStart('-') == "source-provider").Aliases);
            Assert.NotNull(generate.Options.Single(option => option.Name.TrimStart('-') == "job"));
            Assert.NotNull(generate.Options.Single(option => option.Name.TrimStart('-') == "json"));
        }

        [Fact]
        public void EntryNormalizationPreservesCallerOrderAndDuplicates()
        {
            var entries = Program.NormalizeEntryPoints(new[] { "First,Second", "First" });

            Assert.Equal(new[] { "First", "Second", "First" }, entries);
        }

        [Fact]
        public async Task DiscoveryReportsInvalidAttributedMethodsWithoutHidingValidEntries()
        {
            var entries = await MigrationPluginInvoker.DiscoverAsync(typeof(CliPlugin).Assembly.Location);
            var valid = entries.Single(entry => entry.Name == "cli.contract");
            var invalid = entries.Single(entry => entry.Name == "cli.invalid");

            Assert.Equal(nameof(CliPlugin.RunAsync), valid.MethodName);
            Assert.True(valid.SignatureValid);
            Assert.True(valid.SdkCompatible);
            Assert.False(invalid.SignatureValid);
            Assert.True(invalid.SdkCompatible);
            Assert.Contains("Task Method", invalid.Diagnostic);
        }

        [Fact]
        public async Task GenerateLoadsSdkOnlyEntryAndPublishesAttributeNamedFile()
        {
            var rootPath = NewDirectory();
            var outputPath = NewDirectory();
            try
            {
                File.WriteAllText(Path.Combine(rootPath, "item.yml"), @"---
ID: ""11111111-1111-1111-1111-111111111111""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""22222222-2222-2222-2222-222222222222""
Path: /sitecore/content/Example
");

                var root = Program.CreateRootCommand(default);
                var result = await root.Parse(new[]
                {
                    "generate",
                    "--source", rootPath,
                    "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.contract",
                    "--output", outputPath
                }).InvokeAsync();

                Assert.Equal(0, result);
                var lines = File.ReadAllLines(Path.Combine(outputPath, "cli.contract.ndjson"));
                Assert.Single(lines);
                Assert.Contains("DeleteItem", lines[0]);
            }
            finally
            {
                Directory.Delete(rootPath, true);
                Directory.Delete(outputPath, true);
            }
        }

        [Fact]
        public async Task GenerateJobFileResolvesRelativePathsAndAllowsCommandLineOverrides()
        {
            var rootPath = NewDirectory();
            try
            {
                var configuredItems = Path.Combine(rootPath, "configured-items");
                var overriddenItems = Path.Combine(rootPath, "overridden-items");
                Directory.CreateDirectory(configuredItems);
                Directory.CreateDirectory(overriddenItems);
                WriteItem(configuredItems, "Configured");
                WriteItem(overriddenItems, "Example");

                File.WriteAllText(Path.Combine(rootPath, "migration.job.json"), @"{
  ""schemaVersion"": 1,
  ""assembly"": ""plugin.dll"",
  ""entries"": [ ""cli.contract"" ],
  ""output"": ""output"",
  ""fieldCacheMemoryMb"": 8,
  ""providerConcurrency"": { ""yaml"": 2 },
  ""repositories"": [
    { ""alias"": ""source"", ""provider"": ""yaml"", ""source"": ""configured-items"" },
    { ""alias"": ""comparison"", ""provider"": ""yaml"", ""source"": ""configured-items"" },
    { ""alias"": ""archive"", ""provider"": ""yaml"", ""source"": ""configured-items"" }
  ]
}");
                File.Copy(typeof(CliPlugin).Assembly.Location, Path.Combine(rootPath, "plugin.dll"));

                var exitCode = await Program.InvokeAsync(new[]
                {
                    "generate",
                    "--job", Path.Combine(rootPath, "migration.job.json"),
                    "--source", overriddenItems
                });

                Assert.Equal(0, exitCode);
                Assert.True(File.Exists(Path.Combine(rootPath, "output", "cli.contract.ndjson")));
            }
            finally
            {
                Directory.Delete(rootPath, true);
            }
        }

        [Fact]
        public async Task StableExitCodesCoverUsageDiscoveryRepositoryAndMigrationFailures()
        {
            var rootPath = NewDirectory();
            var outputPath = NewDirectory();
            try
            {
                WriteItem(rootPath, "Example");

                Assert.Equal(2, await Program.InvokeAsync(new[] { "generate", "--entry", "cli.contract" }));
                Assert.Equal(3, await Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--assembly", Path.Combine(rootPath, "missing.dll"),
                    "--entry", "cli.contract", "--output", outputPath
                }));
                Assert.Equal(4, await Program.InvokeAsync(new[]
                {
                    "generate", "--source", Path.Combine(rootPath, "missing-items"),
                    "--assembly", typeof(CliPlugin).Assembly.Location, "--entry", "cli.contract", "--output", outputPath
                }));
                Assert.Equal(5, await Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.failure", "--output", outputPath
                }));

                var blockedOutput = Path.Combine(rootPath, "blocked-output");
                File.WriteAllText(blockedOutput, "not a directory");
                Assert.Equal(6, await Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.contract", "--output", blockedOutput
                }));

                var invalidOutput = Path.Combine(rootPath, "output-is-a-file");
                File.WriteAllText(invalidOutput, string.Empty);
                Assert.Equal(6, await Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.contract", "--output", invalidOutput
                }));

                using var cancellation = new CancellationTokenSource();
                cancellation.Cancel();
                Assert.Equal(130, await Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.contract", "--output", outputPath
                }, cancellation.Token));
            }
            finally
            {
                Directory.Delete(rootPath, true);
                Directory.Delete(outputPath, true);
            }
        }

        [Fact]
        public async Task JsonCommandsWriteVersionedMachineReadableResults()
        {
            var rootPath = NewDirectory();
            var outputPath = NewDirectory();
            try
            {
                WriteItem(rootPath, "Example");
                var indexPath = Path.Combine(outputPath, "items.index.pb");

                var checkOutput = await CaptureOutputAsync(() => Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.contract", "--output", outputPath, "--check", "--json"
                }));
                using (var document = JsonDocument.Parse(checkOutput.Output))
                {
                    Assert.Equal(0, checkOutput.ExitCode);
                    Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
                    Assert.True(document.RootElement.GetProperty("check").GetBoolean());
                }
                Assert.False(File.Exists(Path.Combine(outputPath, "cli.contract.ndjson")));

                var generateOutput = await CaptureOutputAsync(() => Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.contract", "--output", outputPath, "--json"
                }));
                using (var document = JsonDocument.Parse(generateOutput.Output))
                {
                    Assert.Equal(0, generateOutput.ExitCode);
                    Assert.False(document.RootElement.GetProperty("check").GetBoolean());
                    Assert.Equal(1, document.RootElement.GetProperty("entries")[0].GetProperty("instructionCount").GetInt64());
                }

                var indexOutput = await CaptureOutputAsync(() => Program.InvokeAsync(new[]
                {
                    "index", "build", "--source", rootPath, "--output", indexPath, "--json"
                }));
                using (var document = JsonDocument.Parse(indexOutput.Output))
                {
                    Assert.Equal(0, indexOutput.ExitCode);
                    Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
                    Assert.Equal(1, document.RootElement.GetProperty("index").GetProperty("itemCount").GetInt32());
                }
                Assert.True(File.Exists(indexPath));
            }
            finally
            {
                Directory.Delete(rootPath, true);
                Directory.Delete(outputPath, true);
            }
        }

        [Fact]
        public async Task MultiEntryGenerateReusesOneRepositorySession()
        {
            var rootPath = NewDirectory();
            var outputPath = NewDirectory();
            try
            {
                WriteItem(rootPath, "Example");
                CliPlugin.FirstRepository = null;

                var exitCode = await Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.session.first,cli.session.second", "--output", outputPath
                });

                Assert.Equal(0, exitCode);
                Assert.True(File.Exists(Path.Combine(outputPath, "cli.session.first.ndjson")));
                Assert.True(File.Exists(Path.Combine(outputPath, "cli.session.second.ndjson")));
            }
            finally
            {
                CliPlugin.FirstRepository = null;
                Directory.Delete(rootPath, true);
                Directory.Delete(outputPath, true);
            }
        }

        private static async Task<(int ExitCode, string Output)> CaptureOutputAsync(Func<Task<int>> action)
        {
            var original = Console.Out;
            using var output = new StringWriter();
            Console.SetOut(output);
            try
            {
                var exitCode = await action();
                return (exitCode, output.ToString());
            }
            finally
            {
                Console.SetOut(original);
            }
        }

        [Fact]
        public async Task AssemblyMustComeFromCommandLineOrJobFile()
        {
            var rootPath = NewDirectory();
            var outputPath = NewDirectory();
            try
            {
                WriteItem(rootPath, "Example");

                var exitCode = await Program.InvokeAsync(new[]
                {
                    "generate", "--source", rootPath, "--entry", "cli.contract", "--output", outputPath
                });

                Assert.Equal(2, exitCode);
                Assert.False(File.Exists(Path.Combine(outputPath, "cli.contract.ndjson")));
            }
            finally
            {
                Directory.Delete(rootPath, true);
                Directory.Delete(outputPath, true);
            }
        }

        [Fact]
        public async Task JsonModeEmitsVersionedMachineReadableErrors()
        {
            var original = Console.Out;
            using var output = new StringWriter();
            var rootPath = NewDirectory();
            try
            {
                Console.SetOut(output);
                var exitCode = await Program.InvokeAsync(new[]
                {
                    "generate",
                    "--source", Path.Combine(rootPath, "missing"),
                    "--assembly", typeof(CliPlugin).Assembly.Location,
                    "--entry", "cli.contract",
                    "--json"
                });

                Assert.Equal(4, exitCode);
                using var document = JsonDocument.Parse(output.ToString());
                Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
                Assert.Equal(4, document.RootElement.GetProperty("error").GetProperty("code").GetInt32());
            }
            finally
            {
                Console.SetOut(original);
                Directory.Delete(rootPath, true);
            }
        }

        [Fact]
        public async Task JsonModeEmitsVersionedErrorsForCommandLineParseFailures()
        {
            var original = Console.Out;
            using var output = new StringWriter();
            try
            {
                Console.SetOut(output);
                var exitCode = await Program.InvokeAsync(new[] { "generate", "--unknown-option", "--json" });

                Assert.Equal(2, exitCode);
                using var document = JsonDocument.Parse(output.ToString());
                Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
                Assert.Equal(2, document.RootElement.GetProperty("error").GetProperty("code").GetInt32());
            }
            finally
            {
                Console.SetOut(original);
            }
        }

        private static void WriteItem(string directory, string name)
        {
            File.WriteAllText(Path.Combine(directory, "item.yml"), $@"---
ID: ""11111111-1111-1111-1111-111111111111""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""22222222-2222-2222-2222-222222222222""
Path: /sitecore/content/{name}
");
        }

        private static string NewDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "Nevnet.Sitecore.Migration.Cli.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }
    }

    public static class CliPlugin
    {
        internal static IItemRepository FirstRepository { get; set; }

        [MigrationEntry("cli.contract")]
        public static Task RunAsync(IMigrationJob job, CancellationToken cancellationToken)
        {
            var item = job.Repositories.Get("source").FindByPath("/sitecore/content/Example");
            job.Instructions.DeleteItem(item);
            return Task.CompletedTask;
        }

        [MigrationEntry("cli.failure")]
        public static Task FailAsync(IMigrationJob job, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Intentional migration failure.");
        }

        [MigrationEntry("cli.session.first")]
        public static Task FirstAsync(IMigrationJob job, CancellationToken cancellationToken)
        {
            FirstRepository = job.Repositories.Get("source");
            job.Instructions.DeleteItem(FirstRepository.FindByPath("/sitecore/content/Example"));
            return Task.CompletedTask;
        }

        [MigrationEntry("cli.session.second")]
        public static Task SecondAsync(IMigrationJob job, CancellationToken cancellationToken)
        {
            var repository = job.Repositories.Get("source");
            if (!ReferenceEquals(FirstRepository, repository))
                throw new InvalidOperationException("The CLI opened a second repository session.");
            job.Instructions.DeleteItem(repository.FindByPath("/sitecore/content/Example"));
            return Task.CompletedTask;
        }

        [MigrationEntry("cli.invalid")]
        public static void Invalid()
        {
        }
    }
}
