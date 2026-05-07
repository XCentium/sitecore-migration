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
        private readonly IItemRepository sourceRepository;
        private readonly IItemRepository targetRepository;
        private readonly Dictionary<Guid, ItemFieldSnapshot> sourceFieldCache = new Dictionary<Guid, ItemFieldSnapshot>();
        private readonly Dictionary<Guid, ItemFieldSnapshot> targetFieldCache = new Dictionary<Guid, ItemFieldSnapshot>();
        private IItem sourceItem;
        private IItem targetItem;
        private Guid? resolvedTargetSourceId;

        internal PathContext(RootSpec spec, IItemRepository sourceRepository, IItemRepository targetRepository, string rootPath = null)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            this.sourceRepository = sourceRepository ?? throw new ArgumentNullException(nameof(sourceRepository));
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

                var targetData = targetRepository.GetById(SourceItem.Id);
                targetItem = ResolvedItem.FromTargetData(targetRepository, this, targetData, GetTargetFieldsAsync);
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
        public string Path => RootPath;

        internal Task<IItemFields> GetSourceFieldsAsync(CancellationToken cancellationToken = default)
        {
            if (SourceItem == null)
                return Task.FromResult<IItemFields>(ItemFieldSnapshot.Empty);

            return GetSourceFieldsAsync(SourceItem.Id, cancellationToken);
        }

        internal Task<IItemFields> GetSourceFieldsAsync(Guid itemId, CancellationToken cancellationToken = default)
        {
            return GetOrAddCachedFieldsAsync(
                sourceFieldCache,
                itemId,
                () => sourceRepository.GetFieldsAsync(itemId, this, cancellationToken),
                cancellationToken);
        }

        internal async Task<IItemFields> GetTargetFieldsAsync(IItem target, CancellationToken cancellationToken = default)
        {
            if (target == null)
                return null;

            return await GetTargetFieldsAsync(target.Id, cancellationToken).ConfigureAwait(false);
        }

        internal async Task<IItemFields> GetTargetFieldsAsync(Guid itemId, CancellationToken cancellationToken = default)
        {
            if (targetRepository == null)
                return null;

            return await GetOrAddCachedFieldsAsync(
                targetFieldCache,
                itemId,
                () => targetRepository.GetFieldsAsync(itemId, this, cancellationToken),
                cancellationToken).ConfigureAwait(false);
        }

        private async Task<IItemFields> GetOrAddCachedFieldsAsync(Dictionary<Guid, ItemFieldSnapshot> cache, Guid id, Func<Task<ItemFieldSnapshot>> loader, CancellationToken cancellationToken)
        {
            if (loader == null)
                throw new ArgumentNullException(nameof(loader));

            if (EnableFieldCache && cache.TryGetValue(id, out var cached))
                return cached;

            cancellationToken.ThrowIfCancellationRequested();
            var fields = await loader().ConfigureAwait(false) ?? ItemFieldSnapshot.Empty;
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
                .Select(child => ResolvedItem.FromSourceData(repository, context, child, context.GetSourceFieldsAsync))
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
                this.spec = spec ?? throw new ArgumentNullException(nameof(spec));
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

            IWhenStage IActionStage<IWhenStage>.DisableFieldCache()
            {
                spec.DisableFieldCache = true;
                return this;
            }

            IThenStage IActionStage<IThenStage>.DisableFieldCache()
            {
                spec.DisableFieldCache = true;
                return this;
            }

            public IWhenStage When(Func<IPathContext, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(ctx => Task.FromResult(predicate(ctx)));
            }

            public IWhenStage When(Func<IPathContext, IItemFields, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(ctx => WithSourceFieldsAsync(ctx, sourceFields => Task.FromResult(predicate(ctx, sourceFields))));
            }

            public IWhenStage When(Func<IPathContext, IItemFields, IItemFields, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => Task.FromResult(predicate(ctx, sourceFields, targetFields))));
            }

            public IWhenStage WhenAsync(Func<IPathContext, Task<bool>> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(ctx => predicate(ctx));
            }

            public IWhenStage WhenAsync(Func<IPathContext, IItemFields, Task<bool>> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(ctx => WithSourceFieldsAsync(ctx, sourceFields => predicate(ctx, sourceFields)));
            }

            public IWhenStage WhenAsync(Func<IPathContext, IItemFields, IItemFields, Task<bool>> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return SetPredicate(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => predicate(ctx, sourceFields, targetFields)));
            }

            public IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null)
            {
                return CreateItem(ctx => ctx.SourceItem.ToCreateItemInstruction(itemId, name, parentId, templateId));
            }

            public IThenStage CreateItem(Func<IPathContext, CreateItemInstruction> create) => CreateItemAsync(AsAsync(create));
            public IThenStage CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create) => CreateItemAsync(AsAsync(create));
            public IThenStage CreateItem(Func<IPathContext, IItemFields, CreateItemInstruction> create) => CreateItemAsync(AsAsync(create));
            public IThenStage CreateItem(Func<IPathContext, IItemFields, IEnumerable<CreateItemInstruction>> create) => CreateItemAsync(AsAsync(create));
            public IThenStage CreateItem(Func<IPathContext, IItemFields, IItemFields, CreateItemInstruction> create) => CreateItemAsync(AsAsync(create));
            public IThenStage CreateItem(Func<IPathContext, IItemFields, IItemFields, IEnumerable<CreateItemInstruction>> create) => CreateItemAsync(AsAsync(create));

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

            public IThenStage CreateItemAsync(Func<IPathContext, Task<CreateItemInstruction>> create) => CreateItemAsync(async ctx => ToSingle(await create(ctx).ConfigureAwait(false)));
            public IThenStage CreateItemAsync(Func<IPathContext, Task<IEnumerable<CreateItemInstruction>>> create) => AddInstructionRule(ctx => create(ctx), ApplyCreateItemDefaults);
            public IThenStage CreateItemAsync(Func<IPathContext, IItemFields, Task<CreateItemInstruction>> create) => CreateItemAsync(async (ctx, sourceFields) => ToSingle(await create(ctx, sourceFields).ConfigureAwait(false)));
            public IThenStage CreateItemAsync(Func<IPathContext, IItemFields, Task<IEnumerable<CreateItemInstruction>>> create) => AddInstructionRule(ctx => WithSourceFieldsAsync(ctx, sourceFields => create(ctx, sourceFields)), ApplyCreateItemDefaults);
            public IThenStage CreateItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<CreateItemInstruction>> create) => CreateItemAsync(async (ctx, sourceFields, targetFields) => ToSingle(await create(ctx, sourceFields, targetFields).ConfigureAwait(false)));
            public IThenStage CreateItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<CreateItemInstruction>>> create) => AddInstructionRule(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => create(ctx, sourceFields, targetFields)), ApplyCreateItemDefaults);

            public IThenStage UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update) => UpdateFieldsAsync(AsAsync(update));
            public IThenStage UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update) => UpdateFieldsAsync(AsAsync(update));
            public IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId = null) => UpdateFieldsAsync(AsAsync(fields), itemId);
            public IThenStage UpdateFields(Func<IPathContext, IItemFields, FieldContainer> fields, Func<IPathContext, string> itemId = null) => UpdateFieldsAsync(AsAsync(fields), itemId);
            public IThenStage UpdateFields(Func<IPathContext, IItemFields, IItemFields, FieldContainer> fields, Func<IPathContext, string> itemId = null) => UpdateFieldsAsync(AsAsync(fields), itemId);
            public IThenStage UpdateFieldsAsync(Func<IPathContext, Task<UpdateFieldsInstruction>> update) => UpdateFieldsAsync(async ctx => ToSingle(await update(ctx).ConfigureAwait(false)));
            public IThenStage UpdateFieldsAsync(Func<IPathContext, Task<IEnumerable<UpdateFieldsInstruction>>> update) => AddUpdateFieldsRule(ctx => update(ctx));
            public IThenStage UpdateFieldsAsync(Func<IPathContext, Task<FieldContainer>> fields, Func<IPathContext, string> itemId = null) => UpdateFieldsAsync(async ctx => new UpdateFieldsInstruction { ItemId = itemId?.Invoke(ctx), Fields = await fields(ctx).ConfigureAwait(false) });
            public IThenStage UpdateFieldsAsync(Func<IPathContext, IItemFields, Task<FieldContainer>> fields, Func<IPathContext, string> itemId = null) => AddUpdateFieldsRule(ctx => WithSourceFieldsAsync(ctx, async sourceFields => ToSingle(new UpdateFieldsInstruction { ItemId = itemId?.Invoke(ctx), Fields = await fields(ctx, sourceFields).ConfigureAwait(false) })));
            public IThenStage UpdateFieldsAsync(Func<IPathContext, IItemFields, IItemFields, Task<FieldContainer>> fields, Func<IPathContext, string> itemId = null) => AddUpdateFieldsRule(ctx => WithSourceAndTargetFieldsAsync(ctx, async (sourceFields, targetFields) => ToSingle(new UpdateFieldsInstruction { ItemId = itemId?.Invoke(ctx), Fields = await fields(ctx, sourceFields, targetFields).ConfigureAwait(false) })));

            public IThenStage RenameItem(string newName, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(newName))
                    throw new ArgumentException("A new item name is required.", nameof(newName));

                return RenameItem(ctx => new RenameItemInstruction { ItemId = itemId, Name = newName });
            }

            public IThenStage RenameItem(Func<IPathContext, RenameItemInstruction> rename) => RenameItemAsync(AsAsync(rename));
            public IThenStage RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename) => RenameItemAsync(AsAsync(rename));
            public IThenStage RenameItem(Func<IPathContext, IItemFields, RenameItemInstruction> rename) => RenameItemAsync(AsAsync(rename));
            public IThenStage RenameItem(Func<IPathContext, IItemFields, IEnumerable<RenameItemInstruction>> rename) => RenameItemAsync(AsAsync(rename));
            public IThenStage RenameItem(Func<IPathContext, IItemFields, IItemFields, RenameItemInstruction> rename) => RenameItemAsync(AsAsync(rename));
            public IThenStage RenameItem(Func<IPathContext, IItemFields, IItemFields, IEnumerable<RenameItemInstruction>> rename) => RenameItemAsync(AsAsync(rename));
            public IThenStage RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId = null) => RenameItem(ctx => new RenameItemInstruction { ItemId = itemId?.Invoke(ctx), Name = name(ctx) });
            public IThenStage RenameItemAsync(Func<IPathContext, Task<RenameItemInstruction>> rename) => RenameItemAsync(async ctx => ToSingle(await rename(ctx).ConfigureAwait(false)));
            public IThenStage RenameItemAsync(Func<IPathContext, Task<IEnumerable<RenameItemInstruction>>> rename) => AddInstructionRule(ctx => rename(ctx), ApplyRenameItemDefaults);
            public IThenStage RenameItemAsync(Func<IPathContext, IItemFields, Task<RenameItemInstruction>> rename) => RenameItemAsync(async (ctx, sourceFields) => ToSingle(await rename(ctx, sourceFields).ConfigureAwait(false)));
            public IThenStage RenameItemAsync(Func<IPathContext, IItemFields, Task<IEnumerable<RenameItemInstruction>>> rename) => AddInstructionRule(ctx => WithSourceFieldsAsync(ctx, sourceFields => rename(ctx, sourceFields)), ApplyRenameItemDefaults);
            public IThenStage RenameItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<RenameItemInstruction>> rename) => RenameItemAsync(async (ctx, sourceFields, targetFields) => ToSingle(await rename(ctx, sourceFields, targetFields).ConfigureAwait(false)));
            public IThenStage RenameItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<RenameItemInstruction>>> rename) => AddInstructionRule(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => rename(ctx, sourceFields, targetFields)), ApplyRenameItemDefaults);

            public IThenStage MoveItem(string parentId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(parentId))
                    throw new ArgumentException("A target parent ID is required.", nameof(parentId));

                return MoveItem(ctx => new MoveItemInstruction { ItemId = itemId, Parent = parentId });
            }

            public IThenStage MoveItem(Func<IPathContext, MoveItemInstruction> move) => MoveItemAsync(AsAsync(move));
            public IThenStage MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move) => MoveItemAsync(AsAsync(move));
            public IThenStage MoveItem(Func<IPathContext, IItemFields, MoveItemInstruction> move) => MoveItemAsync(AsAsync(move));
            public IThenStage MoveItem(Func<IPathContext, IItemFields, IEnumerable<MoveItemInstruction>> move) => MoveItemAsync(AsAsync(move));
            public IThenStage MoveItem(Func<IPathContext, IItemFields, IItemFields, MoveItemInstruction> move) => MoveItemAsync(AsAsync(move));
            public IThenStage MoveItem(Func<IPathContext, IItemFields, IItemFields, IEnumerable<MoveItemInstruction>> move) => MoveItemAsync(AsAsync(move));
            public IThenStage MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId = null) => MoveItem(ctx => new MoveItemInstruction { ItemId = itemId?.Invoke(ctx), Parent = parentId(ctx) });
            public IThenStage MoveItemAsync(Func<IPathContext, Task<MoveItemInstruction>> move) => MoveItemAsync(async ctx => ToSingle(await move(ctx).ConfigureAwait(false)));
            public IThenStage MoveItemAsync(Func<IPathContext, Task<IEnumerable<MoveItemInstruction>>> move) => AddInstructionRule(ctx => move(ctx), ApplyMoveItemDefaults);
            public IThenStage MoveItemAsync(Func<IPathContext, IItemFields, Task<MoveItemInstruction>> move) => MoveItemAsync(async (ctx, sourceFields) => ToSingle(await move(ctx, sourceFields).ConfigureAwait(false)));
            public IThenStage MoveItemAsync(Func<IPathContext, IItemFields, Task<IEnumerable<MoveItemInstruction>>> move) => AddInstructionRule(ctx => WithSourceFieldsAsync(ctx, sourceFields => move(ctx, sourceFields)), ApplyMoveItemDefaults);
            public IThenStage MoveItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<MoveItemInstruction>> move) => MoveItemAsync(async (ctx, sourceFields, targetFields) => ToSingle(await move(ctx, sourceFields, targetFields).ConfigureAwait(false)));
            public IThenStage MoveItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<MoveItemInstruction>>> move) => AddInstructionRule(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => move(ctx, sourceFields, targetFields)), ApplyMoveItemDefaults);

            public IThenStage DeleteItem(Func<IPathContext, DeleteItemInstruction> delete) => DeleteItemAsync(AsAsync(delete));
            public IThenStage DeleteItem(Func<IPathContext, IEnumerable<DeleteItemInstruction>> delete) => DeleteItemAsync(AsAsync(delete));
            public IThenStage DeleteItem(Func<IPathContext, IItemFields, DeleteItemInstruction> delete) => DeleteItemAsync(AsAsync(delete));
            public IThenStage DeleteItem(Func<IPathContext, IItemFields, IEnumerable<DeleteItemInstruction>> delete) => DeleteItemAsync(AsAsync(delete));
            public IThenStage DeleteItem(Func<IPathContext, IItemFields, IItemFields, DeleteItemInstruction> delete) => DeleteItemAsync(AsAsync(delete));
            public IThenStage DeleteItem(Func<IPathContext, IItemFields, IItemFields, IEnumerable<DeleteItemInstruction>> delete) => DeleteItemAsync(AsAsync(delete));
            public IThenStage DeleteItemAsync(Func<IPathContext, Task<DeleteItemInstruction>> delete) => DeleteItemAsync(async ctx => ToSingle(await delete(ctx).ConfigureAwait(false)));
            public IThenStage DeleteItemAsync(Func<IPathContext, Task<IEnumerable<DeleteItemInstruction>>> delete) => AddInstructionRule(ctx => delete(ctx), ApplyDeleteItemDefaults);
            public IThenStage DeleteItemAsync(Func<IPathContext, IItemFields, Task<DeleteItemInstruction>> delete) => DeleteItemAsync(async (ctx, sourceFields) => ToSingle(await delete(ctx, sourceFields).ConfigureAwait(false)));
            public IThenStage DeleteItemAsync(Func<IPathContext, IItemFields, Task<IEnumerable<DeleteItemInstruction>>> delete) => AddInstructionRule(ctx => WithSourceFieldsAsync(ctx, sourceFields => delete(ctx, sourceFields)), ApplyDeleteItemDefaults);
            public IThenStage DeleteItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<DeleteItemInstruction>> delete) => DeleteItemAsync(async (ctx, sourceFields, targetFields) => ToSingle(await delete(ctx, sourceFields, targetFields).ConfigureAwait(false)));
            public IThenStage DeleteItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<DeleteItemInstruction>>> delete) => AddInstructionRule(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => delete(ctx, sourceFields, targetFields)), ApplyDeleteItemDefaults);

            public IThenStage ChangeTemplate(string templateId, string itemId = null) => ChangeTemplate(ctx => new ChangeTemplateInstruction { ItemId = itemId, TemplateId = ParseTemplateId(templateId, ctx.SourceItem) });
            public IThenStage ChangeTemplate(Guid templateId, string itemId = null) => ChangeTemplate(ctx => new ChangeTemplateInstruction { ItemId = itemId, TemplateId = templateId });
            public IThenStage ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change) => ChangeTemplateAsync(AsAsync(change));
            public IThenStage ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change) => ChangeTemplateAsync(AsAsync(change));
            public IThenStage ChangeTemplate(Func<IPathContext, IItemFields, ChangeTemplateInstruction> change) => ChangeTemplateAsync(AsAsync(change));
            public IThenStage ChangeTemplate(Func<IPathContext, IItemFields, IEnumerable<ChangeTemplateInstruction>> change) => ChangeTemplateAsync(AsAsync(change));
            public IThenStage ChangeTemplate(Func<IPathContext, IItemFields, IItemFields, ChangeTemplateInstruction> change) => ChangeTemplateAsync(AsAsync(change));
            public IThenStage ChangeTemplate(Func<IPathContext, IItemFields, IItemFields, IEnumerable<ChangeTemplateInstruction>> change) => ChangeTemplateAsync(AsAsync(change));
            public IThenStage ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId = null) => ChangeTemplate(ctx => new ChangeTemplateInstruction { ItemId = itemId?.Invoke(ctx), TemplateId = templateId(ctx) });
            public IThenStage ChangeTemplateAsync(Func<IPathContext, Task<ChangeTemplateInstruction>> change) => ChangeTemplateAsync(async ctx => ToSingle(await change(ctx).ConfigureAwait(false)));
            public IThenStage ChangeTemplateAsync(Func<IPathContext, Task<IEnumerable<ChangeTemplateInstruction>>> change) => AddInstructionRule(ctx => change(ctx), ApplyChangeTemplateDefaults);
            public IThenStage ChangeTemplateAsync(Func<IPathContext, IItemFields, Task<ChangeTemplateInstruction>> change) => ChangeTemplateAsync(async (ctx, sourceFields) => ToSingle(await change(ctx, sourceFields).ConfigureAwait(false)));
            public IThenStage ChangeTemplateAsync(Func<IPathContext, IItemFields, Task<IEnumerable<ChangeTemplateInstruction>>> change) => AddInstructionRule(ctx => WithSourceFieldsAsync(ctx, sourceFields => change(ctx, sourceFields)), ApplyChangeTemplateDefaults);
            public IThenStage ChangeTemplateAsync(Func<IPathContext, IItemFields, IItemFields, Task<ChangeTemplateInstruction>> change) => ChangeTemplateAsync(async (ctx, sourceFields, targetFields) => ToSingle(await change(ctx, sourceFields, targetFields).ConfigureAwait(false)));
            public IThenStage ChangeTemplateAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<ChangeTemplateInstruction>>> change) => AddInstructionRule(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => change(ctx, sourceFields, targetFields)), ApplyChangeTemplateDefaults);

            public IThenStage ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset) => ResetVersionsAsync(AsAsync(reset));
            public IThenStage ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset) => ResetVersionsAsync(AsAsync(reset));
            public IThenStage ResetVersions(Func<IPathContext, IItemFields, ResetVersionsInstruction> reset) => ResetVersionsAsync(AsAsync(reset));
            public IThenStage ResetVersions(Func<IPathContext, IItemFields, IEnumerable<ResetVersionsInstruction>> reset) => ResetVersionsAsync(AsAsync(reset));
            public IThenStage ResetVersions(Func<IPathContext, IItemFields, IItemFields, ResetVersionsInstruction> reset) => ResetVersionsAsync(AsAsync(reset));
            public IThenStage ResetVersions(Func<IPathContext, IItemFields, IItemFields, IEnumerable<ResetVersionsInstruction>> reset) => ResetVersionsAsync(AsAsync(reset));
            public IThenStage ResetVersions(Func<IPathContext, string> itemId = null) => ResetVersions(ctx => new ResetVersionsInstruction { ItemId = itemId?.Invoke(ctx) });
            public IThenStage ResetVersionsAsync(Func<IPathContext, Task<ResetVersionsInstruction>> reset) => ResetVersionsAsync(async ctx => ToSingle(await reset(ctx).ConfigureAwait(false)));
            public IThenStage ResetVersionsAsync(Func<IPathContext, Task<IEnumerable<ResetVersionsInstruction>>> reset) => AddInstructionRule(ctx => reset(ctx), ApplyResetVersionsDefaults);
            public IThenStage ResetVersionsAsync(Func<IPathContext, IItemFields, Task<ResetVersionsInstruction>> reset) => ResetVersionsAsync(async (ctx, sourceFields) => ToSingle(await reset(ctx, sourceFields).ConfigureAwait(false)));
            public IThenStage ResetVersionsAsync(Func<IPathContext, IItemFields, Task<IEnumerable<ResetVersionsInstruction>>> reset) => AddInstructionRule(ctx => WithSourceFieldsAsync(ctx, sourceFields => reset(ctx, sourceFields)), ApplyResetVersionsDefaults);
            public IThenStage ResetVersionsAsync(Func<IPathContext, IItemFields, IItemFields, Task<ResetVersionsInstruction>> reset) => ResetVersionsAsync(async (ctx, sourceFields, targetFields) => ToSingle(await reset(ctx, sourceFields, targetFields).ConfigureAwait(false)));
            public IThenStage ResetVersionsAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<ResetVersionsInstruction>>> reset) => AddInstructionRule(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => reset(ctx, sourceFields, targetFields)), ApplyResetVersionsDefaults);

            public IThenStage Then(Func<IPathContext, IInstruction> action) => ThenAsync(AsAsync(action));
            public IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action) => ThenAsync(AsAsync(action));
            public IThenStage Then(Func<IPathContext, IItemFields, IInstruction> action) => ThenAsync(AsAsync(action));
            public IThenStage Then(Func<IPathContext, IItemFields, IEnumerable<IInstruction>> action) => ThenAsync(AsAsync(action));
            public IThenStage Then(Func<IPathContext, IItemFields, IItemFields, IInstruction> action) => ThenAsync(AsAsync(action));
            public IThenStage Then(Func<IPathContext, IItemFields, IItemFields, IEnumerable<IInstruction>> action) => ThenAsync(AsAsync(action));
            public IThenStage ThenAsync(Func<IPathContext, Task<IInstruction>> action) => ThenAsync(async ctx => ToEnumerable(await action(ctx).ConfigureAwait(false)));
            public IThenStage ThenAsync(Func<IPathContext, Task<IEnumerable<IInstruction>>> action) => AddThenRule(ctx => action(ctx));
            public IThenStage ThenAsync(Func<IPathContext, IItemFields, Task<IInstruction>> action) => ThenAsync(async (ctx, sourceFields) => ToEnumerable(await action(ctx, sourceFields).ConfigureAwait(false)));
            public IThenStage ThenAsync(Func<IPathContext, IItemFields, Task<IEnumerable<IInstruction>>> action) => AddThenRule(ctx => WithSourceFieldsAsync(ctx, sourceFields => action(ctx, sourceFields)));
            public IThenStage ThenAsync(Func<IPathContext, IItemFields, IItemFields, Task<IInstruction>> action) => ThenAsync(async (ctx, sourceFields, targetFields) => ToEnumerable(await action(ctx, sourceFields, targetFields).ConfigureAwait(false)));
            public IThenStage ThenAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<IInstruction>>> action) => AddThenRule(ctx => WithSourceAndTargetFieldsAsync(ctx, (sourceFields, targetFields) => action(ctx, sourceFields, targetFields)));
            public IThenStage AsParallel(int maxDegreeOfParallelism = 0)
            {
                owner.EnableParallelRootGeneration(maxDegreeOfParallelism);
                return this;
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

            private IThenStage AddInstructionRule<TInstruction>(Func<PathContext, Task<IEnumerable<TInstruction>>> action, Func<IPathContext, TInstruction, TInstruction> applyDefaults)
                where TInstruction : class, IInstruction
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                if (applyDefaults == null)
                    throw new ArgumentNullException(nameof(applyDefaults));

                return AddRule(async ctx => OrEmpty(await action(ctx).ConfigureAwait(false))
                    .Select(instruction => applyDefaults(ctx, instruction))
                    .Where(instruction => instruction != null)
                    .Cast<IInstruction>());
            }

            private IThenStage AddUpdateFieldsRule(Func<PathContext, Task<IEnumerable<UpdateFieldsInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx => await ResolveUpdateFieldsInstructionsAsync(ctx, await action(ctx).ConfigureAwait(false)).ConfigureAwait(false));
            }

            private IThenStage AddThenRule(Func<PathContext, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx => await action(ctx).ConfigureAwait(false) ?? Enumerable.Empty<IInstruction>());
            }

            private static async Task<T> WithSourceFieldsAsync<T>(PathContext ctx, Func<IItemFields, Task<T>> action)
            {
                var sourceFields = await ctx.GetSourceFieldsAsync().ConfigureAwait(false);
                return await action(sourceFields).ConfigureAwait(false);
            }

            private static async Task<T> WithSourceAndTargetFieldsAsync<T>(PathContext ctx, Func<IItemFields, IItemFields, Task<T>> action)
            {
                var sourceFields = await ctx.GetSourceFieldsAsync().ConfigureAwait(false);
                var targetFields = await ctx.GetTargetFieldsAsync(ctx.TargetItem).ConfigureAwait(false);
                return await action(sourceFields, targetFields).ConfigureAwait(false);
            }

            private static Func<IPathContext, Task<T>> AsAsync<T>(Func<IPathContext, T> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return ctx => Task.FromResult(action(ctx));
            }

            private static Func<IPathContext, IItemFields, Task<T>> AsAsync<T>(Func<IPathContext, IItemFields, T> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return (ctx, sourceFields) => Task.FromResult(action(ctx, sourceFields));
            }

            private static Func<IPathContext, IItemFields, IItemFields, Task<T>> AsAsync<T>(Func<IPathContext, IItemFields, IItemFields, T> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return (ctx, sourceFields, targetFields) => Task.FromResult(action(ctx, sourceFields, targetFields));
            }

            private static IEnumerable<IInstruction> ToEnumerable(IInstruction instruction)
            {
                return instruction == null ? Enumerable.Empty<IInstruction>() : new[] { instruction };
            }

            private static IEnumerable<TInstruction> ToSingle<TInstruction>(TInstruction instruction)
                where TInstruction : class, IInstruction
            {
                return instruction == null ? Enumerable.Empty<TInstruction>() : new[] { instruction };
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

            private static DeleteItemInstruction ApplyDeleteItemDefaults(IPathContext ctx, DeleteItemInstruction instruction)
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
