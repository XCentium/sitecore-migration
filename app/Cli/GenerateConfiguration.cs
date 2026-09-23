using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Nevnet.Sitecore.Migration.Runtime;

namespace Nevnet.Sitecore.Migration.Cli
{
    internal sealed class GenerateConfiguration
    {
        public string AssemblyPath { get; set; }
        public IReadOnlyList<string> Entries { get; set; } = Array.Empty<string>();
        public string OutputFolder { get; set; }
        public IReadOnlyList<RepositoryDefinition> Repositories { get; set; } = Array.Empty<RepositoryDefinition>();
        public long? FieldCacheMemoryMb { get; set; }
        public int? YamlMaxConcurrentReads { get; set; }
    }

    internal sealed class GenerateCommandValues
    {
        public string JobPath { get; set; }
        public string AssemblyPath { get; set; }
        public IReadOnlyList<string> Entries { get; set; }
        public string OutputFolder { get; set; }
        public string SourcePath { get; set; }
        public string SourceIndexPath { get; set; }
        public string SourceProvider { get; set; }
        public string TargetPath { get; set; }
        public string TargetIndexPath { get; set; }
        public string TargetProvider { get; set; }
        public long? FieldCacheMemoryMb { get; set; }
    }

    internal static class GenerateConfigurationLoader
    {
        private const int SupportedSchemaVersion = 1;

        public static GenerateConfiguration Load(GenerateCommandValues values)
        {
            if (values == null)
                throw new ArgumentNullException(nameof(values));

            var job = LoadJobFile(values.JobPath);
            var repositories = CreateRepositories(job);
            ApplyCommandLineRepositories(repositories, values);
            ValidateRepositories(repositories);

            var entries = NormalizeEntries(values.Entries != null && values.Entries.Count > 0
                ? values.Entries
                : (IReadOnlyList<string>)(job?.Entries ?? Array.Empty<string>()));
            if (entries.Count == 0)
                throw new JobFileValidationException("At least one migration entry is required. Supply --entry or configure entries in --job.");

            var assemblyPath = !string.IsNullOrWhiteSpace(values.AssemblyPath)
                ? ResolveFromCurrentDirectory(values.AssemblyPath)
                : job?.Assembly;
            if (string.IsNullOrWhiteSpace(assemblyPath))
                throw new JobFileValidationException("A migration plugin assembly is required. Supply --assembly or configure assembly in --job.");
            var outputFolder = !string.IsNullOrWhiteSpace(values.OutputFolder)
                ? ResolveFromCurrentDirectory(values.OutputFolder)
                : job?.Output;

            return new GenerateConfiguration
            {
                AssemblyPath = assemblyPath,
                Entries = entries,
                OutputFolder = string.IsNullOrWhiteSpace(outputFolder) ? Environment.CurrentDirectory : outputFolder,
                Repositories = repositories,
                FieldCacheMemoryMb = values.FieldCacheMemoryMb ?? job?.FieldCacheMemoryMb,
                YamlMaxConcurrentReads = ResolveYamlConcurrency(job)
            };
        }

        private static JobFile LoadJobFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            var fullPath = ResolveFromCurrentDirectory(path);
            if (!File.Exists(fullPath))
                throw new JobFileValidationException($"Job file not found: {fullPath}");

            JobFile job;
            try
            {
                job = JsonSerializer.Deserialize<JobFile>(File.ReadAllText(fullPath), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    AllowTrailingCommas = true,
                    ReadCommentHandling = JsonCommentHandling.Skip
                });
            }
            catch (JsonException exception)
            {
                throw new JobFileValidationException($"Job file '{fullPath}' is not valid JSON: {exception.Message}", exception);
            }

            if (job == null)
                throw new JobFileValidationException($"Job file '{fullPath}' is empty.");
            if (job.SchemaVersion != SupportedSchemaVersion)
                throw new JobFileValidationException(
                    $"Job file '{fullPath}' uses schemaVersion {job.SchemaVersion}; expected {SupportedSchemaVersion}.");

            var baseDirectory = Path.GetDirectoryName(fullPath);
            job.Assembly = ResolveJobPath(job.Assembly, baseDirectory);
            job.Output = ResolveJobPath(job.Output, baseDirectory);
            foreach (var repository in job.Repositories ?? Array.Empty<JobRepository>())
            {
                if (repository == null)
                    continue;
                repository.Source = ResolveJobPath(repository.Source, baseDirectory);
                repository.Index = ResolveJobPath(repository.Index, baseDirectory);
                repository.IndexOutput = ResolveJobPath(repository.IndexOutput, baseDirectory);
            }

            return job;
        }

        private static List<RepositoryDefinition> CreateRepositories(JobFile job)
        {
            return (job?.Repositories ?? Array.Empty<JobRepository>())
                .Where(repository => repository != null)
                .Select(repository => new RepositoryDefinition
                {
                    Alias = repository.Alias?.Trim(),
                    ProviderName = repository.Provider?.Trim(),
                    SourcePath = repository.Source,
                    IndexPath = repository.Index,
                    IndexOutputPath = repository.IndexOutput,
                    ProviderOptions = repository.Options
                })
                .ToList();
        }

        private static void ApplyCommandLineRepositories(
            List<RepositoryDefinition> repositories,
            GenerateCommandValues values)
        {
            ApplyRepositoryOverride(
                repositories,
                "source",
                values.SourcePath,
                values.SourceIndexPath,
                values.SourceProvider,
                createWhenMissing: !string.IsNullOrWhiteSpace(values.SourcePath),
                defaultProvider: "yaml");

            var sourceProvider = repositories
                .SingleOrDefault(repository => string.Equals(repository.Alias, "source", StringComparison.OrdinalIgnoreCase))
                ?.ProviderName;

            var hasTargetOverride = !string.IsNullOrWhiteSpace(values.TargetPath) ||
                !string.IsNullOrWhiteSpace(values.TargetIndexPath) ||
                !string.IsNullOrWhiteSpace(values.TargetProvider);
            ApplyRepositoryOverride(
                repositories,
                "target",
                values.TargetPath,
                values.TargetIndexPath,
                values.TargetProvider,
                createWhenMissing: hasTargetOverride,
                defaultProvider: string.IsNullOrWhiteSpace(sourceProvider) ? "yaml" : sourceProvider);
        }

        private static void ApplyRepositoryOverride(
            List<RepositoryDefinition> repositories,
            string alias,
            string source,
            string index,
            string provider,
            bool createWhenMissing,
            string defaultProvider)
        {
            var matches = repositories
                .Where(repository => string.Equals(repository.Alias, alias, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (matches.Length > 1)
                throw new JobFileValidationException($"Repository alias '{alias}' is configured more than once.");

            var repository = matches.SingleOrDefault();
            if (repository == null && createWhenMissing)
            {
                repository = RepositoryDefinition.Create(alias, defaultProvider, null);
                repositories.Add(repository);
            }
            if (repository == null)
                return;

            if (!string.IsNullOrWhiteSpace(source))
                repository.SourcePath = ResolveFromCurrentDirectory(source);
            if (!string.IsNullOrWhiteSpace(index))
                repository.IndexPath = ResolveFromCurrentDirectory(index);
            if (!string.IsNullOrWhiteSpace(provider))
                repository.ProviderName = provider.Trim();
            if (string.IsNullOrWhiteSpace(repository.ProviderName))
                repository.ProviderName = defaultProvider;
        }

        private static void ValidateRepositories(IReadOnlyList<RepositoryDefinition> repositories)
        {
            if (repositories.Count == 0)
                throw new JobFileValidationException("A source repository is required. Supply --source or configure repositories in --job.");

            var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var repository in repositories)
            {
                if (string.IsNullOrWhiteSpace(repository.Alias))
                    throw new JobFileValidationException("Every job-file repository requires an alias.");
                if (!aliases.Add(repository.Alias))
                    throw new JobFileValidationException($"Repository alias '{repository.Alias}' is configured more than once.");
                if (string.IsNullOrWhiteSpace(repository.ProviderName))
                    throw new JobFileValidationException($"Repository '{repository.Alias}' requires a provider.");
                if (string.IsNullOrWhiteSpace(repository.SourcePath))
                    throw new JobFileValidationException($"Repository '{repository.Alias}' requires a source path.");
            }

            if (!aliases.Contains("source"))
                throw new JobFileValidationException("The repository collection must contain the 'source' alias.");
        }

        private static int? ResolveYamlConcurrency(JobFile job)
        {
            if (job?.ProviderConcurrency == null)
                return null;
            foreach (var setting in job.ProviderConcurrency)
            {
                if (setting.Value <= 0)
                    throw new JobFileValidationException($"providerConcurrency.{setting.Key} must be greater than zero.");
                if (!string.Equals(setting.Key, "yaml", StringComparison.OrdinalIgnoreCase))
                    throw new JobFileValidationException(
                        $"Provider concurrency cannot be configured for unregistered provider '{setting.Key}'.");
            }

            var yamlSettings = job.ProviderConcurrency
                .Where(setting => string.Equals(setting.Key, "yaml", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (yamlSettings.Length == 0)
                return null;
            if (yamlSettings.Length > 1)
                throw new JobFileValidationException("providerConcurrency configures yaml more than once.");
            var maxConcurrentReads = yamlSettings[0].Value;
            if (maxConcurrentReads <= 0)
                throw new JobFileValidationException("providerConcurrency.yaml must be greater than zero.");
            return maxConcurrentReads;
        }

        private static IReadOnlyList<string> NormalizeEntries(IEnumerable<string> entries)
        {
            return (entries ?? Array.Empty<string>())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .ToArray();
        }

        private static string ResolveJobPath(string path, string baseDirectory)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path));
        }

        private static string ResolveFromCurrentDirectory(string path)
        {
            return string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);
        }

        private sealed class JobFile
        {
            public int SchemaVersion { get; set; }
            public string Assembly { get; set; }
            public string[] Entries { get; set; }
            public string Output { get; set; }
            public long? FieldCacheMemoryMb { get; set; }
            public JobRepository[] Repositories { get; set; }
            public Dictionary<string, int> ProviderConcurrency { get; set; }
        }

        private sealed class JobRepository
        {
            public string Alias { get; set; }
            public string Provider { get; set; }
            public string Source { get; set; }
            public string Index { get; set; }
            public string IndexOutput { get; set; }
            public Dictionary<string, string> Options { get; set; }
        }
    }

    internal sealed class JobFileValidationException : Exception
    {
        public JobFileValidationException(string message)
            : base(message)
        {
        }

        public JobFileValidationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
