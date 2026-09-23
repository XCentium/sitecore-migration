using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.Invocation;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Runtime.Plugins;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Runtime.V3.Indexing;
using Nevnet.Sitecore.Migration.Runtime.V3.Instructions;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Yaml.V3;

namespace Nevnet.Sitecore.Migration.Cli
{
    internal static class Program
    {
        private const int PluginError = 3;
        private const int RepositoryError = 4;
        private const int MigrationError = 5;
        private const int PublicationError = 6;
        private const int Cancelled = 130;
        private static readonly JsonSerializerOptions JsonOutputOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private static async Task<int> Main(string[] args)
        {
            using var cancellation = new CancellationTokenSource();
            Console.CancelKeyPress += (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                cancellation.Cancel();
            };

            return await InvokeAsync(args, cancellation.Token).ConfigureAwait(false);
        }

        internal static async Task<int> InvokeAsync(string[] args, CancellationToken cancellationToken = default)
        {
            args = NormalizeArguments(args ?? Array.Empty<string>());
            var jsonRequested = args.Any(argument => string.Equals(argument, "--json", StringComparison.OrdinalIgnoreCase));
            var root = CreateRootCommand(cancellationToken);
            var parseResult = root.Parse(args.Length == 0 ? new[] { "--help" } : args);
            if (parseResult.Errors.Count > 0)
            {
                return ReportError(string.Join(" ", parseResult.Errors.Select(error => error.Message)), 2, jsonRequested);
            }

            try
            {
                return await parseResult.InvokeAsync(new InvocationConfiguration
                {
                    EnableDefaultExceptionHandler = false
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return ReportError("Migration cancelled.", Cancelled, jsonRequested);
            }
            catch (Exception exception)
            {
                return ReportError(exception.Message, MigrationError, jsonRequested);
            }
        }

        internal static RootCommand CreateRootCommand(CancellationToken cancellationToken)
        {
            var root = new RootCommand("Sitecore migration utility.");
            root.Add(CreateGenerateCommand(cancellationToken));
            root.Add(CreateEntriesCommand());

            var index = new Command("index", "Build and inspect provider neutral repository indexes.");
            index.Add(CreateIndexBuildCommand("build", cancellationToken));
            index.Add(CreateIndexInspectCommand(cancellationToken));
            root.Add(index);

            var compatibleBuild = CreateIndexBuildCommand("build-index", cancellationToken);
            compatibleBuild.Aliases.Add("build");
            root.Add(compatibleBuild);
            return root;
        }

        private static Command CreateGenerateCommand(CancellationToken cancellationToken)
        {
            var command = new Command("generate", "Generate migration NDJSON instruction files.");
            command.Aliases.Add("generate-instructions");

            var job = new Option<string>("--job") { Description = "Optional versioned JSON job file." };
            var source = OptionalOption("--source", "Repository source path.", "-s");
            var output = new Option<string>("--output") { Description = "Output directory. Defaults to the current directory." };
            output.Aliases.Add("--output-folder");
            output.Aliases.Add("-o");
            var assembly = OptionalOption("--assembly", "Migration plugin assembly. May also be configured in --job.", "--plugin-assembly", "-a");
            var entries = new Option<string[]>("--entry")
            {
                Description = "Migration entry name. Repeat or use comma separated values.",
                Arity = ArgumentArity.OneOrMore
            };
            entries.Aliases.Add("--entry-point");
            entries.Aliases.Add("-e");
            var provider = new Option<string>("--source-provider") { Description = "Repository provider name. Defaults to yaml." };
            provider.Aliases.Add("--provider");
            provider.Aliases.Add("-p");
            var index = new Option<string>("--source-index") { Description = "Optional persisted source index." };
            index.Aliases.Add("--index");
            index.Aliases.Add("-i");
            var target = new Option<string>("--target") { Description = "Optional target repository source path." };
            target.Aliases.Add("-t");
            var targetIndex = new Option<string>("--target-index") { Description = "Optional persisted target index." };
            targetIndex.Aliases.Add("-ti");
            var targetProvider = new Option<string>("--target-provider") { Description = "Target provider name. Defaults to --provider." };
            targetProvider.Aliases.Add("-tp");
            var cacheMb = new Option<long?>("--field-cache-memory-mb") { Description = "Optional approximate field cache memory cap in MB." };
            var check = new Option<bool>("--check") { Description = "Validate providers, indexes, plugin entries, and output names without invoking migration code." };
            var json = new Option<bool>("--json") { Description = "Write versioned JSON output." };

            command.Add(job);
            command.Add(source);
            command.Add(output);
            command.Add(assembly);
            command.Add(entries);
            command.Add(provider);
            command.Add(index);
            command.Add(target);
            command.Add(targetIndex);
            command.Add(targetProvider);
            command.Add(cacheMb);
            command.Add(check);
            command.Add(json);

            command.SetAction((parse, invocationToken) => ExecuteGenerateAsync(
                parse,
                job,
                source,
                output,
                assembly,
                entries,
                provider,
                index,
                target,
                targetIndex,
                targetProvider,
                cacheMb,
                check,
                json,
                cancellationToken,
                invocationToken));

            return command;
        }

        private static async Task<int> ExecuteGenerateAsync(
            ParseResult parse,
            Option<string> job,
            Option<string> source,
            Option<string> output,
            Option<string> assembly,
            Option<string[]> entries,
            Option<string> provider,
            Option<string> index,
            Option<string> target,
            Option<string> targetIndex,
            Option<string> targetProvider,
            Option<long?> cacheMb,
            Option<bool> check,
            Option<bool> json,
            CancellationToken hostCancellationToken,
            CancellationToken invocationCancellationToken)
        {
            GenerateConfiguration configuration;
            FieldCacheOptions cacheOptions;
            try
            {
                configuration = GenerateConfigurationLoader.Load(new GenerateCommandValues
                {
                    JobPath = parse.GetValue(job),
                    SourcePath = parse.GetValue(source),
                    OutputFolder = parse.GetValue(output),
                    AssemblyPath = parse.GetValue(assembly),
                    Entries = NormalizeEntryPoints(parse.GetValue(entries)),
                    SourceProvider = parse.GetValue(provider),
                    SourceIndexPath = parse.GetValue(index),
                    TargetPath = parse.GetValue(target),
                    TargetIndexPath = parse.GetValue(targetIndex),
                    TargetProvider = parse.GetValue(targetProvider),
                    FieldCacheMemoryMb = parse.GetValue(cacheMb)
                });
                cacheOptions = BuildCacheOptions(configuration.FieldCacheMemoryMb);
            }
            catch (Exception exception) when (
                exception is JobFileValidationException ||
                exception is ArgumentException ||
                exception is OverflowException ||
                exception is PathTooLongException)
            {
                return ReportError(exception.Message, 2, parse.GetValue(json));
            }

            IReadOnlyList<MigrationPluginInvoker.ResolvedEntryPoint> resolvedEntries;
            try
            {
                resolvedEntries = await MigrationPluginInvoker.ResolveManyAsync(
                    configuration.AssemblyPath,
                    configuration.Entries).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return ReportError("Plugin discovery cancelled.", Cancelled, parse.GetValue(json));
            }
            catch (Exception exception)
            {
                return ReportError(exception.Message, PluginError, parse.GetValue(json));
            }

            try
            {
                var outputNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in resolvedEntries)
                {
                    var outputName = InstructionOutputName.GetFileName(entry.Name);
                    if (!outputNames.Add(outputName))
                        throw new InvalidOperationException($"More than one requested entry resolves to output file '{outputName}'.");
                }
            }
            catch (Exception exception)
            {
                return ReportError(exception.Message, PluginError, parse.GetValue(json));
            }

            try
            {
                Directory.CreateDirectory(configuration.OutputFolder);
            }
            catch (Exception exception) when (
                exception is IOException ||
                exception is UnauthorizedAccessException ||
                exception is NotSupportedException)
            {
                return ReportError(exception.Message, PublicationError, parse.GetValue(json));
            }

            using var linkedCancellation = CreateLinkedCancellation(hostCancellationToken, invocationCancellationToken);
            using var runtime = CreateRuntime(configuration.YamlMaxConcurrentReads);
            var results = new List<GenerateResult>();
            MigrationSession session;
            try
            {
                session = await runtime.OpenSessionAsync(new MigrationSessionOptions
                {
                    Repositories = configuration.Repositories,
                    FieldCache = cacheOptions
                }, linkedCancellation.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return ReportError("Repository opening cancelled.", Cancelled, parse.GetValue(json));
            }
            catch (Exception exception)
            {
                return ReportError(exception.Message, RepositoryError, parse.GetValue(json));
            }

            await using (session)
            {
                foreach (var entry in resolvedEntries)
                {
                    var elapsed = Stopwatch.StartNew();
                    if (parse.GetValue(check))
                    {
                        MigrationJob validationJob;
                        try
                        {
                            validationJob = session.CreateJob(entry.Name, configuration.OutputFolder);
                        }
                        catch (Exception exception)
                        {
                            return ReportError(exception.Message, PublicationError, parse.GetValue(json));
                        }

                        await using (validationJob)
                            await validationJob.AbortAsync().ConfigureAwait(false);
                        elapsed.Stop();
                        results.Add(GenerateResult.Validated(
                            entry.Name,
                            elapsed.ElapsedMilliseconds,
                            session.FieldCacheStatistics,
                            session.GetProviderDiagnostics()));
                        if (!parse.GetValue(json))
                            Console.Error.WriteLine($"Validated entry '{entry.Name}' in {elapsed.ElapsedMilliseconds} ms.");
                        continue;
                    }

                    try
                    {
                        var report = await session.RunAsync(
                            entry.Name,
                            configuration.OutputFolder,
                            entry.Run,
                            linkedCancellation.Token).ConfigureAwait(false);
                        elapsed.Stop();
                        results.Add(GenerateResult.Generated(
                            entry.Name,
                            report,
                            elapsed.ElapsedMilliseconds,
                            session.FieldCacheStatistics,
                            session.GetProviderDiagnostics()));
                        if (!parse.GetValue(json))
                        {
                            var paths = string.Join(", ", report.Files.Select(file => file.Path));
                            Console.Error.WriteLine(
                                $"Generated '{entry.Name}': {report.InstructionCount} instruction(s) to {paths} " +
                                $"in {elapsed.ElapsedMilliseconds} ms.");
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        return ReportError("Migration cancelled.", Cancelled, parse.GetValue(json));
                    }
                    catch (InstructionPublicationException exception)
                    {
                        return ReportError(exception.Message, PublicationError, parse.GetValue(json));
                    }
                    catch (Exception exception)
                    {
                        return ReportError(exception.Message, MigrationError, parse.GetValue(json));
                    }
                }
            }

            if (parse.GetValue(json))
            {
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    schemaVersion = 1,
                    check = parse.GetValue(check),
                    entries = results.Select(result => new
                    {
                        name = result.Name,
                        validated = result.IsValidated,
                        instructionCount = result.InstructionCount,
                        outputPaths = result.OutputPaths,
                        elapsedMilliseconds = result.ElapsedMilliseconds,
                        fieldCaches = result.FieldCaches,
                        providerDiagnostics = result.ProviderDiagnostics
                    })
                }, JsonOutputOptions));
            }

            return 0;
        }

        private static Command CreateEntriesCommand()
        {
            var command = new Command("entries", "List migration entries in a plugin assembly.");
            var assembly = RequiredOption("--assembly", "Migration plugin assembly.", "--plugin-assembly", "-a");
            var json = new Option<bool>("--json") { Description = "Write versioned JSON output." };
            command.Add(assembly);
            command.Add(json);
            command.SetAction(async (parse, cancellationToken) =>
            {
                try
                {
                    var discovered = await MigrationPluginInvoker.DiscoverAsync(parse.GetValue(assembly)).ConfigureAwait(false);
                    if (parse.GetValue(json))
                    {
                        Console.WriteLine(JsonSerializer.Serialize(new
                        {
                            schemaVersion = 1,
                            entries = discovered.Select(entry => new
                            {
                                entry.Name,
                                entry.Description,
                                entry.DeclaringType,
                                entry.MethodName,
                                entry.SignatureValid,
                                entry.SdkCompatible,
                                entry.Diagnostic
                            })
                        }, JsonOutputOptions));
                        return 0;
                    }

                    foreach (var entry in discovered)
                    {
                        var status = entry.SignatureValid && entry.SdkCompatible ? "valid" : "invalid";
                        var description = string.IsNullOrWhiteSpace(entry.Description) ? string.Empty : $"\t{entry.Description}";
                        var diagnostic = string.IsNullOrWhiteSpace(entry.Diagnostic) ? string.Empty : $"\t{entry.Diagnostic}";
                        Console.WriteLine($"{entry.Name}\t{entry.DeclaringType}.{entry.MethodName}\t{status}{description}{diagnostic}");
                    }
                    return 0;
                }
                catch (OperationCanceledException)
                {
                    return ReportError("Plugin discovery cancelled.", Cancelled, parse.GetValue(json));
                }
                catch (Exception exception)
                {
                    return ReportError(exception.Message, PluginError, parse.GetValue(json));
                }
            });
            return command;
        }

        private static Command CreateIndexBuildCommand(string name, CancellationToken cancellationToken)
        {
            var command = new Command(name, "Build a provider neutral protobuf repository index.");
            var source = RequiredOption("--source", "Repository source path.", "-s");
            var output = RequiredOption("--output", "Protobuf index output path.", "-o");
            var provider = new Option<string>("--provider") { Description = "Repository provider name. Defaults to yaml." };
            provider.Aliases.Add("-p");
            var json = new Option<bool>("--json") { Description = "Write versioned JSON output." };
            command.Add(source);
            command.Add(output);
            command.Add(provider);
            command.Add(json);
            command.SetAction(async (parse, invocationToken) =>
            {
                try
                {
                    using var linkedCancellation = CreateLinkedCancellation(cancellationToken, invocationToken);
                    using var runtime = CreateRuntime();
                    var temporaryOutput = Path.Combine(Path.GetTempPath(), "Nevnet.Sitecore.Migration", "index-build", Guid.NewGuid().ToString("N"));
                    var definition = RepositoryDefinition.Source(ResolveProviderName(parse.GetValue(provider)), parse.GetValue(source));
                    definition.IndexOutputPath = Path.GetFullPath(parse.GetValue(output));
                    try
                    {
                        await using var openedJob = await runtime.CreateJobAsync(new MigrationJobOptions
                        {
                            MigrationName = "index-build",
                            OutputFolder = temporaryOutput,
                            Repositories = new[] { definition }
                        }, linkedCancellation.Token).ConfigureAwait(false);
                        await openedJob.AbortAsync().ConfigureAwait(false);
                        var itemCount = openedJob.Repositories.Get("source").ItemCount;
                        if (parse.GetValue(json))
                        {
                            Console.WriteLine(JsonSerializer.Serialize(new
                            {
                                schemaVersion = 1,
                                index = new
                                {
                                    path = definition.IndexOutputPath,
                                    provider = definition.ProviderName,
                                    repositoryAlias = definition.Alias,
                                    itemCount
                                }
                            }, JsonOutputOptions));
                        }
                        else
                        {
                            Console.WriteLine($"Built index '{definition.IndexOutputPath}' from {itemCount} item(s).");
                        }
                        return 0;
                    }
                    finally
                    {
                        if (Directory.Exists(temporaryOutput))
                            Directory.Delete(temporaryOutput, true);
                    }
                }
                catch (OperationCanceledException)
                {
                    return ReportError("Index build cancelled.", Cancelled, parse.GetValue(json));
                }
                catch (Exception exception)
                {
                    return ReportError(exception.Message, RepositoryError, parse.GetValue(json));
                }
            });
            return command;
        }

        private static Command CreateIndexInspectCommand(CancellationToken cancellationToken)
        {
            var command = new Command("inspect", "Inspect a provider neutral protobuf repository index.");
            var inputArgument = new Argument<string>("index-path")
            {
                Description = "Protobuf index path.",
                Arity = ArgumentArity.ZeroOrOne
            };
            var input = OptionalOption("--index", "Protobuf index path.", "-i");
            var json = new Option<bool>("--json") { Description = "Write versioned JSON output." };
            command.Add(inputArgument);
            command.Add(input);
            command.Add(json);
            command.SetAction(async (parse, invocationToken) =>
            {
                try
                {
                    using var linkedCancellation = CreateLinkedCancellation(cancellationToken, invocationToken);
                    var optionPath = parse.GetValue(input);
                    var argumentPath = parse.GetValue(inputArgument);
                    if (!string.IsNullOrWhiteSpace(optionPath) && !string.IsNullOrWhiteSpace(argumentPath))
                        return ReportError("Specify the index path as an argument or with --index, not both.", 2, parse.GetValue(json));
                    var indexPath = optionPath ?? argumentPath;
                    if (string.IsNullOrWhiteSpace(indexPath))
                        return ReportError("An index path is required.", 2, parse.GetValue(json));
                    var inspection = await new RepositoryIndexStore().InspectAsync(indexPath, linkedCancellation.Token).ConfigureAwait(false);
                    if (parse.GetValue(json))
                    {
                        Console.WriteLine(JsonSerializer.Serialize(new
                        {
                            schemaVersion = 1,
                            index = new
                            {
                                indexSchemaVersion = inspection.SchemaVersion,
                                inspection.Compatible,
                                inspection.ExpectedSchemaVersion,
                                inspection.ProviderName,
                                inspection.ProviderFormatVersion,
                                inspection.CorpusIdentity,
                                inspection.RepositoryAlias,
                                inspection.CreatedUtc,
                                inspection.ItemCount,
                                inspection.Provenance,
                                inspection.ValidationMode,
                                inspection.LocatorTypes
                            }
                        }, JsonOutputOptions));
                        return 0;
                    }

                    Console.WriteLine($"Provider: {inspection.ProviderName}");
                    Console.WriteLine($"Schema version: {inspection.SchemaVersion}");
                    Console.WriteLine($"Compatible: {inspection.Compatible}");
                    Console.WriteLine($"Expected schema version: {inspection.ExpectedSchemaVersion}");
                    Console.WriteLine($"Provider format version: {inspection.ProviderFormatVersion}");
                    Console.WriteLine($"Corpus: {inspection.CorpusIdentity}");
                    Console.WriteLine($"Alias: {inspection.RepositoryAlias}");
                    Console.WriteLine($"Created UTC: {inspection.CreatedUtc:O}");
                    Console.WriteLine($"Items: {inspection.ItemCount}");
                    Console.WriteLine($"Provenance: {inspection.Provenance}");
                    Console.WriteLine($"Validation mode: {inspection.ValidationMode}");
                    Console.WriteLine($"Locator types: {string.Join(", ", inspection.LocatorTypes)}");
                    return 0;
                }
                catch (OperationCanceledException)
                {
                    return ReportError("Index inspection cancelled.", Cancelled, parse.GetValue(json));
                }
                catch (Exception exception)
                {
                    return ReportError(exception.Message, RepositoryError, parse.GetValue(json));
                }
            });
            return command;
        }

        private static MigrationRuntime CreateRuntime(int? yamlMaxConcurrentReads = null)
        {
            var yamlOptions = new YamlProviderOptions();
            if (yamlMaxConcurrentReads.HasValue)
                yamlOptions.MaxConcurrentReads = yamlMaxConcurrentReads.Value;
            return new MigrationRuntimeBuilder()
                .AddProvider(new YamlRepositoryProvider(yamlOptions))
                .Build();
        }

        private static FieldCacheOptions BuildCacheOptions(long? memoryLimitMb)
        {
            if (!memoryLimitMb.HasValue)
                return FieldCacheOptions.Default;
            if (memoryLimitMb.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(memoryLimitMb), "The field cache limit cannot be negative.");
            return new FieldCacheOptions { MemoryLimitBytes = checked(memoryLimitMb.Value * 1024L * 1024L) };
        }

        private static Option<string> RequiredOption(string name, string description, params string[] aliases)
        {
            var option = new Option<string>(name) { Description = description, Required = true };
            foreach (var alias in aliases)
                option.Aliases.Add(alias);
            return option;
        }

        private static Option<string> OptionalOption(string name, string description, params string[] aliases)
        {
            var option = new Option<string>(name) { Description = description };
            foreach (var alias in aliases)
                option.Aliases.Add(alias);
            return option;
        }

        private static CancellationTokenSource CreateLinkedCancellation(
            CancellationToken first,
            CancellationToken second)
        {
            return CancellationTokenSource.CreateLinkedTokenSource(first, second);
        }

        private static int ReportError(string message, int exitCode, bool json = false)
        {
            Console.Error.WriteLine(message);
            if (json)
            {
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    schemaVersion = 1,
                    error = new { code = exitCode, message }
                }, JsonOutputOptions));
            }
            return exitCode;
        }

        private sealed class GenerateResult
        {
            public string Name { get; private set; }
            public bool IsValidated { get; private set; }
            public long InstructionCount { get; private set; }
            public IReadOnlyList<string> OutputPaths { get; private set; }
            public long ElapsedMilliseconds { get; private set; }
            public IReadOnlyDictionary<string, CacheStatisticsResult> FieldCaches { get; private set; }
            public IReadOnlyDictionary<string, ProviderDiagnosticsSnapshot> ProviderDiagnostics { get; private set; }

            public static GenerateResult Validated(
                string name,
                long elapsedMilliseconds,
                IReadOnlyDictionary<string, FieldCacheStatistics> statistics,
                IReadOnlyDictionary<string, ProviderDiagnosticsSnapshot> providerDiagnostics)
            {
                return new GenerateResult
                {
                    Name = name,
                    IsValidated = true,
                    OutputPaths = Array.Empty<string>(),
                    ElapsedMilliseconds = elapsedMilliseconds,
                    FieldCaches = SnapshotStatistics(statistics),
                    ProviderDiagnostics = providerDiagnostics
                };
            }

            public static GenerateResult Generated(
                string name,
                Nevnet.Sitecore.Migration.Runtime.V3.Instructions.InstructionPublicationReport report,
                long elapsedMilliseconds,
                IReadOnlyDictionary<string, FieldCacheStatistics> statistics,
                IReadOnlyDictionary<string, ProviderDiagnosticsSnapshot> providerDiagnostics)
            {
                return new GenerateResult
                {
                    Name = name,
                    InstructionCount = report.InstructionCount,
                    OutputPaths = report.Files.Select(file => file.Path).ToArray(),
                    ElapsedMilliseconds = elapsedMilliseconds,
                    FieldCaches = SnapshotStatistics(statistics),
                    ProviderDiagnostics = providerDiagnostics
                };
            }

            private static IReadOnlyDictionary<string, CacheStatisticsResult> SnapshotStatistics(
                IReadOnlyDictionary<string, FieldCacheStatistics> statistics)
            {
                return statistics.ToDictionary(
                    pair => pair.Key,
                    pair => new CacheStatisticsResult(pair.Value),
                    StringComparer.OrdinalIgnoreCase);
            }
        }

        private sealed class CacheStatisticsResult
        {
            public CacheStatisticsResult(FieldCacheStatistics statistics)
            {
                Hits = statistics.Hits;
                Misses = statistics.Misses;
                SharedLoads = statistics.SharedLoads;
                ProviderLoads = statistics.ProviderLoads;
                Evictions = statistics.Evictions;
                OversizedValues = statistics.OversizedValues;
                RetainedBytes = statistics.RetainedBytes;
                PeakRetainedBytes = statistics.PeakRetainedBytes;
                ConfiguredLimitBytes = statistics.ConfiguredLimitBytes;
            }

            public long Hits { get; }
            public long Misses { get; }
            public long SharedLoads { get; }
            public long ProviderLoads { get; }
            public long Evictions { get; }
            public long OversizedValues { get; }
            public long RetainedBytes { get; }
            public long PeakRetainedBytes { get; }
            public long? ConfiguredLimitBytes { get; }
        }

        private static string ResolveProviderName(string value) => string.IsNullOrWhiteSpace(value) ? "yaml" : value.Trim();

        internal static IReadOnlyList<string> NormalizeEntryPoints(IEnumerable<string> entryPoints)
        {
            if (entryPoints == null)
                return Array.Empty<string>();
            return entryPoints
                .Where(group => !string.IsNullOrWhiteSpace(group))
                .SelectMany(group => group.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                .Select(value => value.Trim())
                .Where(value => value.Length > 0)
                .ToArray();
        }

        internal static string[] NormalizeArguments(string[] args)
        {
            if (args == null || args.Length == 0)
                return Array.Empty<string>();

            var normalized = new List<string>(args.Length);
            for (var index = 0; index < args.Length; index++)
            {
                var current = args[index];
                if (!IsEntryOption(current))
                {
                    normalized.Add(current);
                    continue;
                }

                normalized.Add(current);
                var values = new List<string>();
                while (index + 1 < args.Length && !IsOption(args[index + 1]))
                    values.Add(args[++index]);
                if (values.Count > 0)
                    normalized.Add(string.Join(",", values));
            }
            return normalized.ToArray();
        }

        private static bool IsEntryOption(string value)
        {
            return string.Equals(value, "-e", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "--entry", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "--entry-point", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsOption(string value) => !string.IsNullOrEmpty(value) && value.StartsWith("-", StringComparison.Ordinal);
    }
}
