using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    internal delegate IAsyncEnumerable<IInstruction> RuleAction(PathContext context);

    internal sealed class Rule
    {
        public Rule(Func<PathContext, Task<bool>> predicate, RuleAction action)
        {
            Predicate = predicate ?? (_ => Task.FromResult(true));
            Action = action ?? (_ => EmptyAsync());
        }

        public Func<PathContext, Task<bool>> Predicate { get; }
        public RuleAction Action { get; }

        private static async IAsyncEnumerable<IInstruction> EmptyAsync()
        {
            await Task.CompletedTask.ConfigureAwait(false);
            yield break;
        }
    }

    internal sealed class RootSpec
    {
        public bool IncludeRoot { get; set; }
        public bool IncludeChildren { get; set; }
        public bool IncludeDescendants { get; set; }
        public bool DisableFieldCache { get; set; }
        public List<RootSelector> Roots { get; } = new List<RootSelector>();
        public List<Rule> Rules { get; } = new List<Rule>();
    }

    internal sealed class RootSelector
    {
        public IItem RootItem { get; set; }
        public string Path { get; set; }
    }

    internal sealed class RootWorkItem
    {
        public RootWorkItem(RootSpec spec, RootSelector selector)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            Selector = selector ?? throw new ArgumentNullException(nameof(selector));
        }

        public RootSpec Spec { get; }
        public RootSelector Selector { get; }
    }

    internal sealed class InstructionGenerator : IMigrationBuilder
    {
        private readonly IItemRepository repository;
        private readonly IItemRepository targetRepository;
        private readonly ItemScopeEnumerator itemScopeEnumerator;
        private readonly List<RootSpec> specs = new List<RootSpec>();
        private bool parallelRootGenerationEnabled;
        private int parallelRootGenerationDegree;

        internal InstructionGenerator(IItemRepository repository, IItemRepository targetRepository = null)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            this.targetRepository = targetRepository;
            itemScopeEnumerator = new ItemScopeEnumerator(this.repository);
        }

        public IRootStage Path(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A source path is required.", nameof(path));

            return Start(path);
        }

        public IRootStage Path(params string[] paths)
        {
            if (paths == null)
                throw new ArgumentNullException(nameof(paths));

            if (paths.Length == 0)
                throw new ArgumentException("At least one source path is required.", nameof(paths));

            return Start(paths);
        }

        public IRootStage Path(IItem root)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));

            return Start(root);
        }

        internal async Task<IEnumerable<IInstruction>> ExecuteAsync()
        {
            var instructions = new List<IInstruction>();
            await foreach (var instruction in ExecuteStreamingAsync())
                instructions.Add(instruction);
            return instructions;
        }

        internal async IAsyncEnumerable<IInstruction> ExecuteStreamingAsync()
        {
            if (parallelRootGenerationEnabled)
            {
                await foreach (var instruction in ExecuteStreamingInParallelAsync())
                    yield return instruction;
                yield break;
            }

            foreach (var spec in specs)
            {
                foreach (var selector in spec.Roots)
                {
                    await foreach (var instruction in ExecuteRootSelectorAsync(spec, selector))
                        yield return instruction;
                }
            }
        }

        internal IRootStage Start(string path)
        {
            var spec = new RootSpec();
            specs.Add(spec);
            AddRoot(spec, null, path);
            return new RootBuilder(this, spec);
        }

        internal IRootStage Start(params string[] paths)
        {
            var spec = new RootSpec();
            specs.Add(spec);
            AddRoots(spec, paths);
            return new RootBuilder(this, spec);
        }

        internal IRootStage Start(IItem root)
        {
            var spec = new RootSpec();
            specs.Add(spec);
            AddRoot(spec, root, root.Path);
            return new RootBuilder(this, spec);
        }

        private RootSpec CreateSpec(RootSpec template = null)
        {
            return new RootSpec
            {
                DisableFieldCache = template?.DisableFieldCache ?? false
            };
        }

        internal IRootStage Start(string path, RootSpec template)
        {
            var spec = CreateSpec(template);
            specs.Add(spec);
            AddRoot(spec, null, path);
            return new RootBuilder(this, spec);
        }

        internal IRootStage Start(RootSpec template, params string[] paths)
        {
            var spec = CreateSpec(template);
            specs.Add(spec);
            AddRoots(spec, paths);
            return new RootBuilder(this, spec);
        }

        internal IRootStage Start(IItem root, RootSpec template)
        {
            var spec = CreateSpec(template);
            specs.Add(spec);
            AddRoot(spec, root, root?.Path);
            return new RootBuilder(this, spec);
        }

        internal static void AddRoots(RootSpec spec, params string[] paths)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            if (paths == null)
                throw new ArgumentNullException(nameof(paths));

            foreach (var path in paths)
                AddRoot(spec, null, path);
        }

        internal static void AddRoot(RootSpec spec, IItem root, string path)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            if (root == null && string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A source path or root item is required.");

            spec.Roots.Add(new RootSelector
            {
                RootItem = root,
                Path = root?.Path ?? path
            });
        }

        internal void EnableParallelRootGeneration(int maxDegreeOfParallelism)
        {
            parallelRootGenerationEnabled = true;
            parallelRootGenerationDegree = maxDegreeOfParallelism;
        }

        private async IAsyncEnumerable<IInstruction> ExecuteRootSelectorAsync(RootSpec spec, RootSelector selector)
        {
            var ctx = new PathContext(spec, repository, targetRepository, selector?.Path);
            var root = selector?.RootItem;

            if (root == null)
            {
                if (string.IsNullOrWhiteSpace(selector?.Path))
                    yield break;

                root = ResolvedItem.FromSourceData(repository, ctx, await repository.GetByPathAsync(selector.Path, ctx).ConfigureAwait(false), ctx.GetSourceFieldsAsync);
                if (root == null)
                    throw new InvalidOperationException($"Source root not found: {selector.Path}");
            }
            else
            {
                root = ResolvedItem.FromSourceData(repository, ctx, await repository.GetByIdAsync(root.Id, ctx).ConfigureAwait(false), ctx.GetSourceFieldsAsync) ?? root;
            }

            ctx.RootItem = root;
            ctx.SourceItem = root;
            ctx.RootId = root.Id;
            if (string.IsNullOrWhiteSpace(ctx.RootPath))
                ctx.RootPath = root.Path;

            await foreach (var item in itemScopeEnumerator.EnumerateAsync(spec, ctx, root))
            {
                ctx.SourceItem = item;
                foreach (var rule in spec.Rules)
                {
                    if (!await rule.Predicate(ctx).ConfigureAwait(false))
                        continue;

                    await foreach (var instruction in rule.Action(ctx))
                    {
                        if (instruction != null)
                            yield return instruction;
                    }
                }
            }
        }

        private async IAsyncEnumerable<IInstruction> ExecuteStreamingInParallelAsync()
        {
            var workItems = specs.SelectMany(spec => spec.Roots.Select(selector => new RootWorkItem(spec, selector))).ToArray();
            if (workItems.Length == 0)
                yield break;

            var degreeOfParallelism = parallelRootGenerationDegree > 0 ? parallelRootGenerationDegree : Environment.ProcessorCount;
            degreeOfParallelism = Math.Max(1, Math.Min(degreeOfParallelism, workItems.Length));

            var channel = Channel.CreateUnbounded<IInstruction>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });
            var throttler = new SemaphoreSlim(degreeOfParallelism);

            var producers = workItems.Select(async workItem =>
            {
                await throttler.WaitAsync().ConfigureAwait(false);
                try
                {
                    await foreach (var instruction in ExecuteRootSelectorAsync(workItem.Spec, workItem.Selector))
                        await channel.Writer.WriteAsync(instruction).ConfigureAwait(false);
                }
                finally
                {
                    throttler.Release();
                }
            }).ToArray();

            _ = Task.WhenAll(producers).ContinueWith(task =>
            {
                throttler.Dispose();
                channel.Writer.TryComplete(task.IsFaulted ? task.Exception?.GetBaseException() : null);
            }, TaskScheduler.Default);

            while (await channel.Reader.WaitToReadAsync().ConfigureAwait(false))
            {
                while (channel.Reader.TryRead(out var instruction))
                    yield return instruction;
            }
        }


    }
}
