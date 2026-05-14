using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Runtime.Plugins;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class MigrationRuntimeTests
    {
        [Fact]
        public async Task GenerateInstructionsAsync_ActionConfigurator_UsesTargetRepository()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.TargetFields);

            var provider = new FakeItemRepositoryProvider("yaml")
            {
                SourceRepository = source,
                TargetRepository = target
            };
            var runtime = new MigrationRuntime(new[] { provider });
            var outputPath = CreateTempPath(".ndjson");

            try
            {
                var options = new MigrationGenerationOptions
                {
                    SourcePath = "source-root",
                    OutputPath = outputPath,
                    TargetIndexPath = "target-index"
                };

                await runtime.GenerateInstructionsAsync(options, builder =>
                    builder.Path(InstructionGeneratorTestData.RootData.Path)
                        .RootOnly()
                        .Then(ctx =>
                        {
                            Assert.NotNull(ctx.TargetItem);
                            Assert.Equal(InstructionGeneratorTestData.RootData.Id, ctx.TargetItem.Id);
                            return Enumerable.Empty<IInstruction>();
                        }));

                Assert.True(File.Exists(outputPath));
                Assert.Empty(File.ReadAllLines(outputPath));
                Assert.Equal(1, target.GetByIdCalls);
            }
            finally
            {
                TryDelete(outputPath);
            }
        }

        [Fact]
        public async Task GenerateInstructionsAsync_FuncConfigurator_IsAwaited()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var provider = new FakeItemRepositoryProvider("yaml")
            {
                SourceRepository = source
            };
            var runtime = new MigrationRuntime(new[] { provider });
            var outputPath = CreateTempPath(".ndjson");
            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            try
            {
                var options = new MigrationGenerationOptions
                {
                    SourcePath = "source-root",
                    OutputPath = outputPath
                };

                var execution = runtime.GenerateInstructionsAsync(options, async builder =>
                {
                    entered.TrySetResult(true);
                    await gate.Task;
                    builder.Path(InstructionGeneratorTestData.RootData.Path)
                        .RootOnly()
                        .CreateItem();
                });

                await entered.Task;
                Assert.False(execution.IsCompleted);

                gate.SetResult(true);
                await execution;

                var line = Assert.Single(File.ReadAllLines(outputPath));
                var instruction = JsonSerializer.Deserialize<CreateItemInstruction>(line);

                Assert.NotNull(instruction);
                Assert.Equal("CreateItem", instruction.Action);
                Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), instruction.ItemId);
            }
            finally
            {
                TryDelete(outputPath);
            }
        }

        [Fact]
        public async Task BuildIndexAsync_WritesIndexFile()
        {
            var repository = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var provider = new FakeItemRepositoryProvider("yaml")
            {
                IndexableRepository = repository
            };
            var runtime = new MigrationRuntime(new[] { provider });
            var outputPath = CreateTempPath(".pb");

            try
            {
                var built = await runtime.BuildIndexAsync(new MigrationIndexOptions
                {
                    SourcePath = "source-root",
                    OutputPath = outputPath
                });

                Assert.True(File.Exists(outputPath));
                Assert.Same(repository, built);
                Assert.Equal(repository.ItemCount.ToString(), File.ReadAllText(outputPath));
                Assert.Equal(1, repository.SaveIndexAsyncCalls);
            }
            finally
            {
                TryDelete(outputPath);
            }
        }

        [Fact]
        public async Task BuildIndexAsync_CanKeepIndexInMemory()
        {
            var repository = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var provider = new FakeItemRepositoryProvider("yaml")
            {
                IndexableRepository = repository
            };
            var runtime = new MigrationRuntime(new[] { provider });

            var built = await runtime.BuildIndexAsync(new MigrationIndexOptions
            {
                SourcePath = "source-root"
            });

            Assert.Same(repository, built);
            Assert.Equal(1, provider.CreateIndexableAsyncCalls);
            Assert.Equal(0, repository.SaveIndexAsyncCalls);
        }

        [Fact]
        public async Task Session_ReusesBuiltIndexAcrossMultipleGenerates()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var provider = new FakeItemRepositoryProvider("yaml")
            {
                IndexableRepository = source
            };
            var runtime = new MigrationRuntime(new[] { provider });
            var session = runtime.CreateSession(new MigrationSessionOptions
            {
                SourcePath = "source-root"
            });
            var outputPath1 = CreateTempPath(".ndjson");
            var outputPath2 = CreateTempPath(".ndjson");

            try
            {
                await session.BuildSourceIndexAsync();

                await session.GenerateInstructionsAsync(new MigrationGenerationOptions
                {
                    OutputPath = outputPath1
                }, builder =>
                    builder.Path(InstructionGeneratorTestData.RootData.Path)
                        .RootOnly()
                        .Then(_ => Enumerable.Empty<IInstruction>()));

                await session.GenerateInstructionsAsync(new MigrationGenerationOptions
                {
                    OutputPath = outputPath2
                }, builder =>
                    builder.Path(InstructionGeneratorTestData.RootData.Path)
                        .RootOnly()
                        .Then(_ => Enumerable.Empty<IInstruction>()));

                Assert.Equal(1, provider.CreateIndexableAsyncCalls);
                Assert.True(File.Exists(outputPath1));
                Assert.True(File.Exists(outputPath2));
            }
            finally
            {
                TryDelete(outputPath1);
                TryDelete(outputPath2);
            }
        }

        [Fact]
        public async Task Session_GenerateInstructionsAsync_RequiresPreloadedSourceRepository()
        {
            var provider = new FakeItemRepositoryProvider("yaml");
            var runtime = new MigrationRuntime(new[] { provider });
            var session = runtime.CreateSession(new MigrationSessionOptions
            {
                SourcePath = "source-root"
            });
            var outputPath = CreateTempPath(".ndjson");

            try
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => session.GenerateInstructionsAsync(new MigrationGenerationOptions
                {
                    OutputPath = outputPath
                }, builder =>
                    builder.Path(InstructionGeneratorTestData.RootData.Path)
                        .RootOnly()
                        .Then(_ => Enumerable.Empty<IInstruction>())));
            }
            finally
            {
                TryDelete(outputPath);
            }
        }

        [Fact]
        public async Task DefaultYamlProviderEmitsIndexProgressLogs()
        {
            var messages = new List<string>();
            var runtime = new MigrationRuntime(new CapturingLogger(messages), new IRepositoryProvider[]
            {
                new Nevnet.Sitecore.Migration.Yaml.YamlRepositoryProvider(new CapturingLogger(messages))
            });
            var outputPath = CreateTempPath(".ndjson");

            try
            {
                await runtime.GenerateInstructionsAsync(new MigrationGenerationOptions
                {
                    SourcePath = FixtureRoot(),
                    OutputPath = outputPath
                }, builder =>
                    builder.Path("/sitecore/content/Parent Item")
                        .RootOnly()
                        .Then(_ => Enumerable.Empty<IInstruction>()));

                Assert.Contains(messages, message => message.IndexOf("Indexing YAML item files:", StringComparison.OrdinalIgnoreCase) >= 0);
            }
            finally
            {
                TryDelete(outputPath);
            }
        }

        [Fact]
        public async Task GenerateInstructionsAsync_RejectsMissingConfigurator()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var provider = new FakeItemRepositoryProvider("yaml")
            {
                SourceRepository = source
            };
            var runtime = new MigrationRuntime(new[] { provider });

            await Assert.ThrowsAsync<ArgumentNullException>(() => runtime.GenerateInstructionsAsync(new MigrationGenerationOptions
            {
                SourcePath = "source-root",
                OutputPath = CreateTempPath(".ndjson")
            }, (Func<IMigrationBuilder, Task>)null));
        }

        [Fact]
        public async Task ResolveAsync_FindsAttributedEntryPointAndExecutesIt()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var provider = new FakeItemRepositoryProvider("yaml")
            {
                SourceRepository = source
            };
            var runtime = new MigrationRuntime(new[] { provider });
            var outputPath = CreateTempPath(".ndjson");

            try
            {
                var configure = await MigrationPluginInvoker.ResolveAsync(Assembly.GetExecutingAssembly().Location, "runtime.sample");
                await runtime.GenerateInstructionsAsync(new MigrationGenerationOptions
                {
                    SourcePath = "source-root",
                    OutputPath = outputPath
                }, configure);

                var line = Assert.Single(File.ReadAllLines(outputPath));
                var instruction = JsonSerializer.Deserialize<CreateItemInstruction>(line);

                Assert.NotNull(instruction);
                Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), instruction.ItemId);
            }
            finally
            {
                TryDelete(outputPath);
            }
        }

        [Fact]
        public async Task ResolveManyAsync_FindsMultipleAttributedEntryPoints()
        {
            var resolved = await MigrationPluginInvoker.ResolveManyAsync(
                Assembly.GetExecutingAssembly().Location,
                new[] { "runtime.sample", "tests.content" });

            Assert.Equal(2, resolved.Count);
            Assert.Equal("runtime.sample", resolved[0].Name);
            Assert.Equal("tests.content", resolved[1].Name);
            Assert.NotNull(resolved[0].Configure);
            Assert.NotNull(resolved[1].Configure);
        }

        [Fact]
        public async Task Cli_GeneratesInstructions_FromPluginAssemblyDependencies()
        {
            var sourceRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "NeutralFixtures"));
            var outputFolder = Path.Combine(AppContext.BaseDirectory, "plugin-out-dependency");
            var pluginAssembly = Path.Combine(AppContext.BaseDirectory, "Nevnet.Sitecore.Migration.Tests.dll");

            Directory.CreateDirectory(outputFolder);

            try
            {
                var result = await RunCliAsync(
                    new[]
                    {
                        "generate-instructions",
                        "--source", sourceRoot,
                        "--output-folder", outputFolder,
                        "--provider", "yaml",
                        "--plugin-assembly", pluginAssembly,
                        "--entry-point", "runtime.dependency"
                    });

                Assert.Equal(0, result.ExitCode);
                Assert.True(File.Exists(Path.Combine(outputFolder, "runtime.dependency.ndjson")));
            }
            finally
            {
                TryDeleteDirectory(outputFolder);
            }
        }

        private static string CreateTempPath(string extension)
        {
            return Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        }

        private static string FixtureRoot()
        {
            return Path.Combine(AppContext.BaseDirectory, "NeutralFixtures");
        }

        private static void TryDelete(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            if (File.Exists(path))
                File.Delete(path);
        }

        private static void TryDeleteDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }

        private static async Task<(int ExitCode, string StandardOutput, string StandardError)> RunCliAsync(IEnumerable<string> args)
        {
            var cliHost = GetCliHostPath();
            var startInfo = CreateCliStartInfo(cliHost, args);
            var output = new StringBuilder();
            var errors = new StringBuilder();

            using (var process = new Process())
            {
                process.StartInfo = startInfo;
                process.OutputDataReceived += (_, eventArgs) =>
                {
                    if (eventArgs.Data != null)
                        output.AppendLine(eventArgs.Data);
                };
                process.ErrorDataReceived += (_, eventArgs) =>
                {
                    if (eventArgs.Data != null)
                        errors.AppendLine(eventArgs.Data);
                };

                if (!process.Start())
                    throw new InvalidOperationException("The CLI process could not be started.");

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                await Task.Run(() => process.WaitForExit()).ConfigureAwait(false);

                return (process.ExitCode, output.ToString(), errors.ToString());
            }
        }

        private static ProcessStartInfo CreateCliStartInfo(string cliHost, IEnumerable<string> args)
        {
            var isDotnetHost = string.Equals(Path.GetExtension(cliHost), ".dll", StringComparison.OrdinalIgnoreCase);
            var fileName = isDotnetHost ? "dotnet" : cliHost;
            var arguments = isDotnetHost
                ? string.Join(" ", new[] { QuoteArgument(cliHost) }.Concat(args.Select(QuoteArgument)))
                : string.Join(" ", args.Select(QuoteArgument));

            return new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
        }

        private static string GetCliHostPath()
        {
            var isNet481 = AppContext.BaseDirectory.IndexOf("net481", StringComparison.OrdinalIgnoreCase) >= 0;
            var targetFramework = isNet481 ? "net481" : "net8.0";
            var fileName = isNet481 ? "Migrate.exe" : "Migrate.dll";

            return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Cli", "bin", "Debug", targetFramework, fileName));
        }

        private static string QuoteArgument(string argument)
        {
            if (string.IsNullOrWhiteSpace(argument))
                return "\"\"";

            if (argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
                return argument;

            return "\"" + argument.Replace("\"", "\\\"") + "\"";
        }
    }

    internal sealed class FakeItemRepositoryProvider : IRepositoryProvider
    {
        public FakeItemRepositoryProvider(string name)
        {
            Name = name;
        }

        public string Name { get; }
            public IItemRepository SourceRepository { get; set; }
            public IItemRepository TargetRepository { get; set; }
            public IIndexableItemRepository IndexableRepository { get; set; }
            public int CreateAsyncCalls { get; private set; }
            public int CreateIndexableAsyncCalls { get; private set; }
            public int CreateFromIndexAsyncCalls { get; private set; }
            public object LastCreateAsyncOptions { get; private set; }
            public object LastCreateIndexableOptions { get; private set; }
            public object LastCreateFromIndexOptions { get; private set; }

        public Task<IItemRepository> CreateAsync(string rootPath, object options = null, System.Threading.CancellationToken cancellationToken = default)
        {
            CreateAsyncCalls++;
            LastCreateAsyncOptions = options;
            return Task.FromResult(SourceRepository);
        }

        public Task<IIndexableItemRepository> CreateIndexableAsync(string rootPath, object options = null, System.Threading.CancellationToken cancellationToken = default)
        {
            CreateIndexableAsyncCalls++;
            LastCreateIndexableOptions = options;
            return Task.FromResult(IndexableRepository ?? (IIndexableItemRepository)SourceRepository);
        }

        public Task<IItemRepository> CreateFromIndexAsync(string indexFilePath, object options = null, System.Threading.CancellationToken cancellationToken = default)
        {
            CreateFromIndexAsyncCalls++;
            LastCreateFromIndexOptions = options;
            return Task.FromResult(TargetRepository ?? SourceRepository);
        }
    }

    internal static class RuntimePluginSamples
    {
        [MigrationEntry("runtime.sample")]
        public static void Configure(IMigrationBuilder builder)
        {
            builder.Path(InstructionGeneratorTestData.RootData.Path)
                .RootOnly()
                .CreateItem();
        }

        [MigrationEntry("runtime.dependency")]
        public static void ConfigureWithDependency(IMigrationBuilder builder)
        {
            Assert.NotNull(builder);
            Assert.True(true);

            builder.Path("/sitecore/content/EXAMPLE/EXAMPLE/Home/underwriting/Data/More Resources/Page")
                .RootOnly()
                .CreateItem();
        }
    }

    internal sealed class CapturingLogger : ILogger
    {
        private readonly List<string> messages;

        public CapturingLogger(List<string> messages)
        {
            this.messages = messages ?? throw new ArgumentNullException(nameof(messages));
        }

        public IDisposable BeginScope<TState>(TState state)
        {
            return NullScope.Instance;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            messages.Add(formatter(state, exception));
        }
    }

    internal sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new NullScope();

        public void Dispose()
        {
        }
    }
}


