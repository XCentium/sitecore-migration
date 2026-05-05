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

    internal sealed class PathContext : IPathContext
    {
        private readonly IItemRepository targetRepository;
        private readonly Dictionary<Guid, FieldContainer> sourceFieldCache = new Dictionary<Guid, FieldContainer>();
        private readonly Dictionary<Guid, FieldContainer> targetFieldCache = new Dictionary<Guid, FieldContainer>();
        private IItem sourceItem;
        private IItem targetItem;
        private Guid? resolvedTargetSourceId;

        internal PathContext(RootSpec spec, IItemRepository targetRepository, string rootPath = null)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            this.targetRepository = targetRepository;
            RootPath = rootPath ?? string.Empty;
            IncludeRoot = spec.IncludeRoot;
            IncludeChildren = spec.IncludeChildren;
            IncludeDescendants = spec.IncludeDescendants;
            EnableFieldCache = !spec.DisableFieldCache;
        }

        public IItem SourceItem
        {
            get => sourceItem;
            internal set
            {
                if (sourceItem?.Id == value?.Id)
                {
                    sourceItem = value;
                    return;
                }

                sourceItem = value;
                targetItem = null;
                resolvedTargetSourceId = null;
            }
        }

        public IItem TargetItem
        {
            get
            {
                if (SourceItem == null || targetRepository == null)
                    return null;

                if (resolvedTargetSourceId == SourceItem.Id)
                    return targetItem;

                var targetData = targetRepository.GetByIdAsync(SourceItem.Id, this).GetAwaiter().GetResult();
                targetItem = ResolvedItem.FromTargetData(targetRepository, this, targetData);
                resolvedTargetSourceId = SourceItem.Id;
                return targetItem;
            }
        }

        public IItem RootItem { get; internal set; }
        public string RootPath { get; internal set; }
        public Guid? RootId { get; internal set; }
        public bool IncludeRoot { get; internal set; }
        public bool IncludeChildren { get; internal set; }
        public bool IncludeDescendants { get; internal set; }
        public bool EnableFieldCache { get; internal set; }
        public IReadOnlyDictionary<Guid, FieldContainer> SourceFieldCache => sourceFieldCache;
        public IReadOnlyDictionary<Guid, FieldContainer> TargetFieldCache => targetFieldCache;
        public string Path => RootPath;

        public Task<FieldContainer> GetOrAddSourceFieldsAsync(Guid id, Func<Task<FieldContainer>> loader, System.Threading.CancellationToken cancellationToken = default)
        {
            return GetOrAddCachedFieldsAsync(sourceFieldCache, id, loader, cancellationToken);
        }

        public Task<FieldContainer> GetOrAddTargetFieldsAsync(Guid id, Func<Task<FieldContainer>> loader, System.Threading.CancellationToken cancellationToken = default)
        {
            return GetOrAddCachedFieldsAsync(targetFieldCache, id, loader, cancellationToken);
        }

        private async Task<FieldContainer> GetOrAddCachedFieldsAsync(Dictionary<Guid, FieldContainer> cache, Guid id, Func<Task<FieldContainer>> loader, System.Threading.CancellationToken cancellationToken)
        {
            if (loader == null)
                throw new ArgumentNullException(nameof(loader));

            if (EnableFieldCache && cache.TryGetValue(id, out var cached))
                return cached;

            cancellationToken.ThrowIfCancellationRequested();
            var fields = await loader().ConfigureAwait(false) ?? new FieldContainer();
            if (EnableFieldCache)
                cache[id] = fields;
            return fields;
        }
    }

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
        private readonly List<RootSpec> specs = new List<RootSpec>();
        private bool parallelRootGenerationEnabled;
        private int parallelRootGenerationDegree;

        internal InstructionGenerator(IItemRepository repository, IItemRepository targetRepository = null)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            this.targetRepository = targetRepository;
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

        private IRootStage Start(string path)
        {
            var spec = new RootSpec();

            specs.Add(spec);
            AddRoot(spec, null, path);
            return new RootBuilder(this, spec);
        }

        private IRootStage Start(params string[] paths)
        {
            var spec = new RootSpec();

            specs.Add(spec);
            AddRoots(spec, paths);
            return new RootBuilder(this, spec);
        }

        private IRootStage Start(IItem root)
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

        private IRootStage Start(string path, RootSpec template)
        {
            var spec = CreateSpec(template);
            specs.Add(spec);
            AddRoot(spec, null, path);
            return new RootBuilder(this, spec);
        }

        private IRootStage Start(RootSpec template, params string[] paths)
        {
            var spec = CreateSpec(template);
            specs.Add(spec);
            AddRoots(spec, paths);
            return new RootBuilder(this, spec);
        }

        private IRootStage Start(IItem root, RootSpec template)
        {
            var spec = CreateSpec(template);
            specs.Add(spec);
            AddRoot(spec, root, root?.Path);
            return new RootBuilder(this, spec);
        }

        private static void AddRoots(RootSpec spec, params string[] paths)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            if (paths == null)
                throw new ArgumentNullException(nameof(paths));

            foreach (var path in paths)
                AddRoot(spec, null, path);
        }

        private static void AddRoot(RootSpec spec, IItem root, string path)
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

        private void EnableParallelRootGeneration(int maxDegreeOfParallelism)
        {
            parallelRootGenerationEnabled = true;
            parallelRootGenerationDegree = maxDegreeOfParallelism;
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

        private async IAsyncEnumerable<IInstruction> ExecuteRootSelectorAsync(RootSpec spec, RootSelector selector)
        {
            var ctx = new PathContext(spec, targetRepository, selector?.Path);
            var root = selector?.RootItem;

            if (root == null)
            {
                if (string.IsNullOrWhiteSpace(selector?.Path))
                    yield break;

                root = ResolvedItem.FromSourceData(repository, ctx, await repository.GetByPathAsync(selector.Path, ctx).ConfigureAwait(false));
                if (root == null)
                    throw new InvalidOperationException($"Source root not found: {selector.Path}");
            }

            ctx.RootItem = root;
            ctx.SourceItem = root;
            ctx.RootId = root.Id;
            if (string.IsNullOrWhiteSpace(ctx.RootPath))
                ctx.RootPath = root.Path;

            await foreach (var item in EnumerateAsync(spec, ctx, root))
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

            var degreeOfParallelism = parallelRootGenerationDegree > 0
                ? parallelRootGenerationDegree
                : Environment.ProcessorCount;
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

        private async IAsyncEnumerable<IItem> EnumerateAsync(RootSpec spec, PathContext context, IItem root)
        {
            if (spec.IncludeRoot && root != null)
                yield return root;

            if (spec.IncludeDescendants && root != null)
            {
                await foreach (var item in EnumerateDescendantsAsync(root, context))
                    yield return item;
            }
            else if (spec.IncludeChildren && root != null)
            {
                var children = await ResolveChildrenAsync(root.Id, context).ConfigureAwait(false);
                foreach (var child in children)
                    yield return child;
            }
        }

        private async IAsyncEnumerable<IItem> EnumerateDescendantsAsync(IItem root, PathContext context)
        {
            var stack = new Stack<IItem>();
            var children = await ResolveChildrenAsync(root.Id, context).ConfigureAwait(false);
            foreach (var child in children)
                stack.Push(child);

            while (stack.Count > 0)
            {
                var item = stack.Pop();
                yield return item;

                var grandChildren = await ResolveChildrenAsync(item.Id, context).ConfigureAwait(false);
                foreach (var child in grandChildren)
                    stack.Push(child);
            }
        }

        private async Task<IReadOnlyList<IItem>> ResolveChildrenAsync(Guid parentId, PathContext context)
        {
            var children = await repository.GetChildrenAsync(parentId, context).ConfigureAwait(false);
            return (children ?? Array.Empty<ItemData>())
                .Select(child => ResolvedItem.FromSourceData(repository, context, child))
                .Where(child => child != null)
                .Cast<IItem>()
                .ToArray();
        }

        private sealed class RootBuilder : IRootStage, IAfterScope, IWhenStage, IThenStage
        {
            private readonly InstructionGenerator owner;
            private readonly RootSpec spec;
            private Func<PathContext, Task<bool>> predicate = _ => Task.FromResult(true);

            internal RootBuilder(InstructionGenerator owner, RootSpec spec)
            {
                this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
                this.spec = spec;
            }

            public IRootStage Path(string path)
            {
                if (spec.Rules.Count == 0)
                {
                    AddRoot(spec, null, path);
                    return this;
                }

                return owner.Start(path, spec);
            }

            public IRootStage Path(params string[] paths)
            {
                if (spec.Rules.Count == 0)
                {
                    AddRoots(spec, paths);
                    return this;
                }

                return owner.Start(spec, paths);
            }

            public IRootStage Path(IItem root)
            {
                if (spec.Rules.Count == 0)
                {
                    AddRoot(spec, root, root?.Path);
                    return this;
                }

                return owner.Start(root, spec);
            }

            public IAfterScope RootOnly()
            {
                spec.IncludeRoot = true;
                spec.IncludeChildren = false;
                spec.IncludeDescendants = false;
                return this;
            }

            public IAfterScope ChildrenOnly()
            {
                spec.IncludeRoot = false;
                spec.IncludeChildren = true;
                spec.IncludeDescendants = false;
                return this;
            }

            public IAfterScope DescendantsOnly()
            {
                spec.IncludeRoot = false;
                spec.IncludeChildren = false;
                spec.IncludeDescendants = true;
                return this;
            }

            public IAfterScope RootAndChildren()
            {
                spec.IncludeRoot = true;
                spec.IncludeChildren = true;
                spec.IncludeDescendants = false;
                return this;
            }

            public IAfterScope RootAndDescendants()
            {
                spec.IncludeRoot = true;
                spec.IncludeChildren = false;
                spec.IncludeDescendants = true;
                return this;
            }

            public IAfterScope DisableFieldCache()
            {
                spec.DisableFieldCache = true;
                return this;
            }

            public IWhenStage When(Func<IPathContext, FieldContainer, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(async ctx =>
                {
                    var fields = await LoadPredicateFieldsAsync(ctx).ConfigureAwait(false);
                    return predicate(ctx, fields);
                });
            }

            public IWhenStage When(Func<IPathContext, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(ctx => Task.FromResult(predicate(ctx)));
            }

            public IWhenStage When(Func<IItem, IPathContext, FieldContainer, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(async ctx =>
                {
                    var fields = await LoadPredicateFieldsAsync(ctx).ConfigureAwait(false);
                    return predicate(ctx.SourceItem, ctx, fields);
                });
            }

            public IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null)
            {
                return CreateItem(ctx => ctx.SourceItem.ToCreateItemInstruction(itemId, name, parentId, templateId));
            }

            public IThenStage CreateItem(Func<IPathContext, CreateItemInstruction> create)
            {
                if (create == null)
                    throw new ArgumentNullException(nameof(create));

                return CreateItem(ctx => ToSingle(create(ctx)));
            }

            public IThenStage CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create)
            {
                if (create == null)
                    throw new ArgumentNullException(nameof(create));

                return AddRule(ctx => Task.FromResult(OrEmpty(create(ctx)).Select(instruction => ApplyCreateItemDefaults(ctx, instruction)).Cast<IInstruction>()));
            }

            public IThenStage CreateItem(Func<IPathContext, string> itemId = null, Func<IPathContext, string> name = null, Func<IPathContext, string> parentId = null, Func<IPathContext, Guid> templateId = null)
            {
                return CreateItem(ctx => new CreateItemInstruction
                {
                    ItemId = itemId?.Invoke(ctx),
                    Name = name?.Invoke(ctx),
                    Parent = parentId?.Invoke(ctx),
                    TemplateId = templateId?.Invoke(ctx) ?? Guid.Empty
                });
            }

            public IThenStage UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update)
            {
                if (update == null)
                    throw new ArgumentNullException(nameof(update));

                return UpdateFields(ctx => ToSingle(update(ctx)));
            }

            public IThenStage UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update)
            {
                if (update == null)
                    throw new ArgumentNullException(nameof(update));

                return AddRule(async ctx => await ResolveUpdateFieldsInstructionsAsync(ctx, update(ctx)).ConfigureAwait(false));
            }

            public IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return UpdateFields(ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId?.Invoke(ctx),
                    Fields = fields(ctx)
                });
            }

            public IThenStage RenameItem(string newName, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(newName))
                    throw new ArgumentException("A new item name is required.", nameof(newName));

                return AddRule(ctx => Task.FromResult<IEnumerable<IInstruction>>(new IInstruction[]
                {
                    new RenameItemInstruction
                    {
                        ItemId = itemId ?? ctx.SourceItem.Id.ToString("B").ToUpperInvariant(),
                        Name = newName
                    }
                }));
            }

            public IThenStage RenameItem(Func<IPathContext, RenameItemInstruction> rename)
            {
                if (rename == null)
                    throw new ArgumentNullException(nameof(rename));

                return RenameItem(ctx => ToSingle(rename(ctx)));
            }

            public IThenStage RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename)
            {
                if (rename == null)
                    throw new ArgumentNullException(nameof(rename));

                return AddRule(ctx => Task.FromResult(OrEmpty(rename(ctx)).Select(instruction => ApplyRenameItemDefaults(ctx, instruction)).Cast<IInstruction>()));
            }

            public IThenStage RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId = null)
            {
                if (name == null)
                    throw new ArgumentNullException(nameof(name));

                return RenameItem(ctx => new RenameItemInstruction
                {
                    ItemId = itemId?.Invoke(ctx),
                    Name = name(ctx)
                });
            }

            public IThenStage MoveItem(string parentId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(parentId))
                    throw new ArgumentException("A target parent ID is required.", nameof(parentId));

                return AddRule(ctx => Task.FromResult<IEnumerable<IInstruction>>(new IInstruction[]
                {
                    new MoveItemInstruction
                    {
                        ItemId = itemId ?? ctx.SourceItem.Id.ToString("B").ToUpperInvariant(),
                        Parent = parentId
                    }
                }));
            }

            public IThenStage MoveItem(Func<IPathContext, MoveItemInstruction> move)
            {
                if (move == null)
                    throw new ArgumentNullException(nameof(move));

                return MoveItem(ctx => ToSingle(move(ctx)));
            }

            public IThenStage MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move)
            {
                if (move == null)
                    throw new ArgumentNullException(nameof(move));

                return AddRule(ctx => Task.FromResult(OrEmpty(move(ctx)).Select(instruction => ApplyMoveItemDefaults(ctx, instruction)).Cast<IInstruction>()));
            }

            public IThenStage MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId = null)
            {
                if (parentId == null)
                    throw new ArgumentNullException(nameof(parentId));

                return MoveItem(ctx => new MoveItemInstruction
                {
                    ItemId = itemId?.Invoke(ctx),
                    Parent = parentId(ctx)
                });
            }

            public IThenStage ChangeTemplate(string templateId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(templateId))
                    throw new ArgumentException("A target template ID is required.", nameof(templateId));

                return AddRule(ctx => Task.FromResult<IEnumerable<IInstruction>>(new IInstruction[]
                {
                    new ChangeTemplateInstruction
                    {
                        ItemId = itemId ?? ctx.SourceItem.Id.ToString("B").ToUpperInvariant(),
                        TemplateId = ParseTemplateId(templateId, ctx.SourceItem)
                    }
                }));
            }

            public IThenStage ChangeTemplate(Guid templateId, string itemId = null)
            {
                return ChangeTemplate(ctx => new ChangeTemplateInstruction
                {
                    ItemId = itemId,
                    TemplateId = templateId
                });
            }

            public IThenStage ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change)
            {
                if (change == null)
                    throw new ArgumentNullException(nameof(change));

                return ChangeTemplate(ctx => ToSingle(change(ctx)));
            }

            public IThenStage ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change)
            {
                if (change == null)
                    throw new ArgumentNullException(nameof(change));

                return AddRule(ctx => Task.FromResult(OrEmpty(change(ctx)).Select(instruction => ApplyChangeTemplateDefaults(ctx, instruction)).Cast<IInstruction>()));
            }

            public IThenStage ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId = null)
            {
                if (templateId == null)
                    throw new ArgumentNullException(nameof(templateId));

                return ChangeTemplate(ctx => new ChangeTemplateInstruction
                {
                    ItemId = itemId?.Invoke(ctx),
                    TemplateId = templateId(ctx)
                });
            }

            public IThenStage ResetVersions(string itemId = null)
            {
                return AddRule(ctx => Task.FromResult<IEnumerable<IInstruction>>(new IInstruction[]
                {
                    new ResetVersionsInstruction
                    {
                        ItemId = itemId ?? ctx.SourceItem.Id.ToString("B").ToUpperInvariant()
                    }
                }));
            }

            public IThenStage ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset)
            {
                if (reset == null)
                    throw new ArgumentNullException(nameof(reset));

                return ResetVersions(ctx => ToSingle(reset(ctx)));
            }

            public IThenStage ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset)
            {
                if (reset == null)
                    throw new ArgumentNullException(nameof(reset));

                return AddRule(ctx => Task.FromResult(OrEmpty(reset(ctx)).Select(instruction => ApplyResetVersionsDefaults(ctx, instruction)).Cast<IInstruction>()));
            }

            public IThenStage ResetVersions(Func<IPathContext, string> itemId = null)
            {
                return ResetVersions(ctx => new ResetVersionsInstruction
                {
                    ItemId = itemId?.Invoke(ctx)
                });
            }

            public IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(ctx => Task.FromResult(action(ctx) ?? Enumerable.Empty<IInstruction>()));
            }

            public IThenStage Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx =>
                {
                    var result = await action(ctx).ConfigureAwait(false);
                    return result ?? Enumerable.Empty<IInstruction>();
                });
            }

            public IThenStage Then(Func<IPathContext, IAsyncEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddStreamingRule(ctx => action(ctx));
            }

            public IThenStage Then(Func<IPathContext, IInstruction> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(ctx => Task.FromResult(ToEnumerable(action(ctx))));
            }

            public IThenStage Then(Func<IPathContext, Task<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx => ToEnumerable(await action(ctx).ConfigureAwait(false)));
            }

            public IThenStage AsParallel(int maxDegreeOfParallelism = 0)
            {
                owner.EnableParallelRootGeneration(maxDegreeOfParallelism);
                return this;
            }

            IAfterScope IAfterScope.DisableFieldCache() => DisableFieldCache();
            IWhenStage IAfterScope.When(Func<IPathContext, bool> predicate) => When(predicate);
            IWhenStage IAfterScope.When(Func<IPathContext, FieldContainer, bool> predicate) => When(predicate);
            IThenStage IAfterScope.CreateItem(Func<IPathContext, CreateItemInstruction> create) => CreateItem(create);
            IThenStage IAfterScope.CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create) => CreateItem(create);
            IThenStage IAfterScope.CreateItem(Func<IPathContext, string> itemId, Func<IPathContext, string> name, Func<IPathContext, string> parentId, Func<IPathContext, Guid> templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IAfterScope.UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update) => UpdateFields(update);
            IThenStage IAfterScope.UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update) => UpdateFields(update);
            IThenStage IAfterScope.UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IAfterScope.RenameItem(Func<IPathContext, RenameItemInstruction> rename) => RenameItem(rename);
            IThenStage IAfterScope.RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename) => RenameItem(rename);
            IThenStage IAfterScope.RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId) => RenameItem(name, itemId);
            IThenStage IAfterScope.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IAfterScope.MoveItem(Func<IPathContext, MoveItemInstruction> move) => MoveItem(move);
            IThenStage IAfterScope.MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move) => MoveItem(move);
            IThenStage IAfterScope.MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId) => MoveItem(parentId, itemId);
            IThenStage IAfterScope.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IAfterScope.ChangeTemplate(Guid templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IAfterScope.ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change) => ChangeTemplate(change);
            IThenStage IAfterScope.ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change) => ChangeTemplate(change);
            IThenStage IAfterScope.ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IAfterScope.ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset) => ResetVersions(reset);
            IThenStage IAfterScope.ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset) => ResetVersions(reset);
            IThenStage IAfterScope.ResetVersions(Func<IPathContext, string> itemId) => ResetVersions(itemId);
            IThenStage IAfterScope.Then(Func<IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<IPathContext, IAsyncEnumerable<IInstruction>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<IPathContext, IInstruction> action) => Then(action);
            IThenStage IAfterScope.Then(Func<IPathContext, Task<IInstruction>> action) => Then(action);
            IThenStage IAfterScope.AsParallel(int maxDegreeOfParallelism) => AsParallel(maxDegreeOfParallelism);

            IWhenStage IWhenStage.DisableFieldCache() => this;
            IThenStage IWhenStage.CreateItem(Func<IPathContext, CreateItemInstruction> create) => CreateItem(create);
            IThenStage IWhenStage.CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create) => CreateItem(create);
            IThenStage IWhenStage.CreateItem(Func<IPathContext, string> itemId, Func<IPathContext, string> name, Func<IPathContext, string> parentId, Func<IPathContext, Guid> templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IWhenStage.UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update) => UpdateFields(update);
            IThenStage IWhenStage.UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update) => UpdateFields(update);
            IThenStage IWhenStage.UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IWhenStage.RenameItem(Func<IPathContext, RenameItemInstruction> rename) => RenameItem(rename);
            IThenStage IWhenStage.RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename) => RenameItem(rename);
            IThenStage IWhenStage.RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId) => RenameItem(name, itemId);
            IThenStage IWhenStage.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IWhenStage.MoveItem(Func<IPathContext, MoveItemInstruction> move) => MoveItem(move);
            IThenStage IWhenStage.MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move) => MoveItem(move);
            IThenStage IWhenStage.MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId) => MoveItem(parentId, itemId);
            IThenStage IWhenStage.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IWhenStage.ChangeTemplate(Guid templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IWhenStage.ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change) => ChangeTemplate(change);
            IThenStage IWhenStage.ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change) => ChangeTemplate(change);
            IThenStage IWhenStage.ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IWhenStage.ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset) => ResetVersions(reset);
            IThenStage IWhenStage.ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset) => ResetVersions(reset);
            IThenStage IWhenStage.ResetVersions(Func<IPathContext, string> itemId) => ResetVersions(itemId);
            IThenStage IWhenStage.Then(Func<IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<IPathContext, IAsyncEnumerable<IInstruction>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<IPathContext, IInstruction> action) => Then(action);
            IThenStage IWhenStage.Then(Func<IPathContext, Task<IInstruction>> action) => Then(action);
            IThenStage IWhenStage.AsParallel(int maxDegreeOfParallelism) => AsParallel(maxDegreeOfParallelism);

            IThenStage IThenStage.DisableFieldCache() => this;
            IThenStage IThenStage.CreateItem(Func<IPathContext, CreateItemInstruction> create) => CreateItem(create);
            IThenStage IThenStage.CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create) => CreateItem(create);
            IThenStage IThenStage.CreateItem(Func<IPathContext, string> itemId, Func<IPathContext, string> name, Func<IPathContext, string> parentId, Func<IPathContext, Guid> templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IThenStage.UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update) => UpdateFields(update);
            IThenStage IThenStage.UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update) => UpdateFields(update);
            IThenStage IThenStage.UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IThenStage.RenameItem(Func<IPathContext, RenameItemInstruction> rename) => RenameItem(rename);
            IThenStage IThenStage.RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename) => RenameItem(rename);
            IThenStage IThenStage.RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId) => RenameItem(name, itemId);
            IThenStage IThenStage.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IThenStage.MoveItem(Func<IPathContext, MoveItemInstruction> move) => MoveItem(move);
            IThenStage IThenStage.MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move) => MoveItem(move);
            IThenStage IThenStage.MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId) => MoveItem(parentId, itemId);
            IThenStage IThenStage.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IThenStage.ChangeTemplate(Guid templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IThenStage.ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change) => ChangeTemplate(change);
            IThenStage IThenStage.ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change) => ChangeTemplate(change);
            IThenStage IThenStage.ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IThenStage.ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset) => ResetVersions(reset);
            IThenStage IThenStage.ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset) => ResetVersions(reset);
            IThenStage IThenStage.ResetVersions(Func<IPathContext, string> itemId) => ResetVersions(itemId);
            IThenStage IThenStage.Then(Func<IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IThenStage.Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IThenStage.Then(Func<IPathContext, IAsyncEnumerable<IInstruction>> action) => Then(action);
            IThenStage IThenStage.Then(Func<IPathContext, IInstruction> action) => Then(action);
            IThenStage IThenStage.Then(Func<IPathContext, Task<IInstruction>> action) => Then(action);
            IThenStage IThenStage.AsParallel(int maxDegreeOfParallelism) => AsParallel(maxDegreeOfParallelism);
            IWhenStage IThenStage.When(Func<IPathContext, bool> predicate) => When(predicate);
            IWhenStage IThenStage.When(Func<IPathContext, FieldContainer, bool> predicate) => When(predicate);
            IRootStage IThenStage.Path(string path)
            {
                return Path(path);
            }

            IRootStage IThenStage.Path(params string[] paths)
            {
                return Path(paths);
            }

            IRootStage IThenStage.Path(IItem root)
            {
                return Path(root);
            }

            private IThenStage AddRule(Func<PathContext, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddStreamingRule(ctx => ToAsyncEnumerable(action(ctx)));
            }

            private IThenStage AddStreamingRule(RuleAction action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, ctx => action(ctx) ?? EmptyAsync()));
                return this;
            }

            private IWhenStage SetPredicate(Func<PathContext, Task<bool>> nextPredicate)
            {
                predicate = nextPredicate ?? throw new ArgumentNullException(nameof(nextPredicate));
                return this;
            }

            private static async Task<FieldContainer> LoadPredicateFieldsAsync(PathContext ctx)
            {
                if (ctx?.SourceItem == null)
                    return new FieldContainer();

                return ctx.SourceItem.Fields;
            }

            private static IEnumerable<IInstruction> ToEnumerable(IInstruction instruction)
            {
                return instruction == null
                    ? Enumerable.Empty<IInstruction>()
                    : new[] { instruction };
            }

            private static IEnumerable<TInstruction> ToSingle<TInstruction>(TInstruction instruction)
                where TInstruction : class, IInstruction
            {
                return instruction == null
                    ? Enumerable.Empty<TInstruction>()
                    : new[] { instruction };
            }

            private static IEnumerable<TInstruction> OrEmpty<TInstruction>(IEnumerable<TInstruction> instructions)
            {
                return instructions ?? Enumerable.Empty<TInstruction>();
            }

            private static string CurrentItemId(IPathContext ctx)
            {
                return ctx?.SourceItem?.Id.ToString("B").ToUpperInvariant();
            }

            private static CreateItemInstruction ApplyCreateItemDefaults(IPathContext ctx, CreateItemInstruction instruction)
            {
                if (instruction == null)
                    return null;

                if (ctx?.SourceItem != null)
                {
                    instruction.ItemId = instruction.ItemId ?? CurrentItemId(ctx);
                    instruction.Name = instruction.Name ?? ctx.SourceItem.Name;
                    instruction.Parent = instruction.Parent ?? ctx.SourceItem.ParentId.ToString("B").ToUpperInvariant();
                    if (instruction.TemplateId == Guid.Empty)
                        instruction.TemplateId = ctx.SourceItem.TemplateId;
                }

                return instruction;
            }

            private static RenameItemInstruction ApplyRenameItemDefaults(IPathContext ctx, RenameItemInstruction instruction)
            {
                if (instruction == null)
                    return null;

                instruction.ItemId = instruction.ItemId ?? CurrentItemId(ctx);
                return instruction;
            }

            private static MoveItemInstruction ApplyMoveItemDefaults(IPathContext ctx, MoveItemInstruction instruction)
            {
                if (instruction == null)
                    return null;

                instruction.ItemId = instruction.ItemId ?? CurrentItemId(ctx);
                return instruction;
            }

            private static ChangeTemplateInstruction ApplyChangeTemplateDefaults(IPathContext ctx, ChangeTemplateInstruction instruction)
            {
                if (instruction == null)
                    return null;

                instruction.ItemId = instruction.ItemId ?? CurrentItemId(ctx);
                if (instruction.TemplateId == Guid.Empty && ctx?.SourceItem != null)
                    instruction.TemplateId = ctx.SourceItem.TemplateId;
                return instruction;
            }

            private static ResetVersionsInstruction ApplyResetVersionsDefaults(IPathContext ctx, ResetVersionsInstruction instruction)
            {
                if (instruction == null)
                    return null;

                instruction.ItemId = instruction.ItemId ?? CurrentItemId(ctx);
                return instruction;
            }

            private static async Task<IEnumerable<IInstruction>> ResolveUpdateFieldsInstructionsAsync(PathContext ctx, IEnumerable<UpdateFieldsInstruction> instructions)
            {
                var resolved = new List<IInstruction>();
                foreach (var instruction in OrEmpty(instructions))
                {
                    if (instruction == null)
                        continue;

                    instruction.ItemId = instruction.ItemId ?? CurrentItemId(ctx);
                    if (instruction.Fields != null)
                        instruction.Fields = await instruction.Fields.ResolveBlobSentinelsAsync(ctx).ConfigureAwait(false);
                    resolved.Add(instruction);
                }

                return resolved;
            }

            private static async IAsyncEnumerable<IInstruction> ToAsyncEnumerable(Task<IEnumerable<IInstruction>> instructionsTask)
            {
                var instructions = await instructionsTask.ConfigureAwait(false);
                if (instructions == null)
                    yield break;

                foreach (var instruction in instructions)
                {
                    if (instruction != null)
                        yield return instruction;
                }
            }

            private static async IAsyncEnumerable<IInstruction> EmptyAsync()
            {
                await Task.CompletedTask.ConfigureAwait(false);
                yield break;
            }

            private static Guid ParseTemplateId(string templateId, IItem item)
            {
                if (Guid.TryParse(templateId, out var parsed))
                    return parsed;

                return item?.TemplateId ?? Guid.Empty;
            }

        }
    }
}
