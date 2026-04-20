using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    internal sealed class PathContext : IPathContext
    {
        private readonly Dictionary<Guid, FieldContainer> fieldCache = new Dictionary<Guid, FieldContainer>();

        internal PathContext(RootSpec spec)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            RootItem = spec.RootItem;
            Item = spec.RootItem;
            RootPath = spec.Path ?? string.Empty;
            RootId = spec.RootId;
            IncludeRoot = spec.IncludeRoot;
            IncludeChildren = spec.IncludeChildren;
            IncludeDescendants = spec.IncludeDescendants;
            EnableFieldCache = !spec.DisableFieldCache;
            DownloadHost = spec.DownloadHost;
        }

        public ISourceItem Item { get; internal set; }
        public ISourceItem RootItem { get; internal set; }
        public string RootPath { get; internal set; }
        public Guid? RootId { get; internal set; }
        public bool IncludeRoot { get; internal set; }
        public bool IncludeChildren { get; internal set; }
        public bool IncludeDescendants { get; internal set; }
        public bool EnableFieldCache { get; internal set; }
        public string DownloadHost { get; internal set; }
        public IReadOnlyDictionary<Guid, FieldContainer> FieldCache => fieldCache;
        public string Path => RootPath;

        public async Task<FieldContainer> GetOrAddFieldsAsync(Guid id, Func<Task<FieldContainer>> loader, System.Threading.CancellationToken cancellationToken = default)
        {
            if (loader == null)
                throw new ArgumentNullException(nameof(loader));

            if (EnableFieldCache && fieldCache.TryGetValue(id, out var cached))
                return cached;

            cancellationToken.ThrowIfCancellationRequested();
            var fields = await loader().ConfigureAwait(false) ?? new FieldContainer();
            if (EnableFieldCache)
                fieldCache[id] = fields;
            return fields;
        }
    }

    internal sealed class Rule
    {
        public Rule(Func<PathContext, bool> predicate, Func<PathContext, Task<IEnumerable<IInstruction>>> action)
        {
            Predicate = predicate ?? (_ => true);
            Action = action ?? (_ => Task.FromResult<IEnumerable<IInstruction>>(Array.Empty<IInstruction>()));
        }

        public Func<PathContext, bool> Predicate { get; }
        public Func<PathContext, Task<IEnumerable<IInstruction>>> Action { get; }
    }

    internal sealed class RootSpec
    {
        public ISourceItem RootItem { get; set; }
        public string Path { get; set; }
        public Guid? RootId { get; set; }
        public bool IncludeRoot { get; set; }
        public bool IncludeChildren { get; set; }
        public bool IncludeDescendants { get; set; }
        public bool DisableFieldCache { get; set; }
        public string DownloadHost { get; set; }
        public List<Rule> Rules { get; } = new List<Rule>();
    }

    internal sealed class InstructionGenerator : IMigrationBuilder
    {
        private readonly ISourceRepository repository;
        private readonly string defaultDownloadHost;
        private readonly List<RootSpec> specs = new List<RootSpec>();

        internal InstructionGenerator(ISourceRepository repository, string downloadHost = null)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            defaultDownloadHost = NormalizeDownloadHost(downloadHost);
        }

        public IRootStage Path(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A source path is required.", nameof(path));

            return Start(null, path);
        }

        public IRootStage Path(ISourceItem root)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));

            return Start(root, root.Path);
        }

        internal Task<IEnumerable<IInstruction>> ExecuteAsync()
        {
            return ExecuteInternalAsync();
        }

        private IRootStage Start(ISourceItem root, string path)
        {
            var spec = new RootSpec
            {
                RootItem = root,
                Path = path,
                RootId = root?.Id,
                DownloadHost = defaultDownloadHost
            };

            specs.Add(spec);
            return new RootBuilder(this, spec);
        }

        private static string NormalizeDownloadHost(string downloadHost)
        {
            if (string.IsNullOrWhiteSpace(downloadHost))
                return null;

            var trimmed = downloadHost.Trim().TrimEnd('/');
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out _))
                return trimmed;

            if (trimmed.Contains("://"))
                return trimmed;

            return $"https://{trimmed.TrimStart('/')}";
        }

        internal async Task<IEnumerable<IInstruction>> ExecuteInternalAsync()
        {
            var instructions = new List<IInstruction>();

            foreach (var spec in specs)
            {
                var ctx = new PathContext(spec);
                if (spec.RootItem == null)
                {
                    if (string.IsNullOrWhiteSpace(spec.Path))
                        continue;

                    var root = await repository.GetByPathAsync(spec.Path, ctx).ConfigureAwait(false);
                    if (root == null)
                        continue;

                    spec.RootItem = root;
                    ctx.RootItem = root;
                    ctx.Item = root;
                }
                else
                {
                    ctx.RootItem = spec.RootItem;
                    ctx.Item = spec.RootItem;
                }

                foreach (var item in await EnumerateAsync(spec, ctx).ConfigureAwait(false))
                {
                    ctx.Item = item;
                    foreach (var rule in spec.Rules)
                    {
                        if (!rule.Predicate(ctx))
                            continue;

                        var ruleInstructions = await rule.Action(ctx).ConfigureAwait(false);
                        if (ruleInstructions != null)
                            instructions.AddRange(ruleInstructions);
                    }
                }
            }

            return instructions;
        }

        private async Task<IReadOnlyList<ISourceItem>> EnumerateAsync(RootSpec spec, PathContext context)
        {
            var items = new List<ISourceItem>();

            if (spec.IncludeRoot && spec.RootItem != null)
                items.Add(spec.RootItem);

            if (spec.IncludeDescendants && spec.RootItem != null)
            {
                items.AddRange(await EnumerateDescendantsAsync(spec.RootItem, context).ConfigureAwait(false));
            }
            else if (spec.IncludeChildren && spec.RootItem != null)
            {
                items.AddRange(await repository.GetChildrenAsync(spec.RootItem.Id, context).ConfigureAwait(false));
            }

            return items;
        }

        private async Task<IReadOnlyList<ISourceItem>> EnumerateDescendantsAsync(ISourceItem root, PathContext context)
        {
            var results = new List<ISourceItem>();
            var stack = new Stack<ISourceItem>();
            var children = await repository.GetChildrenAsync(root.Id, context).ConfigureAwait(false);
            foreach (var child in children)
                stack.Push(child);

            while (stack.Count > 0)
            {
                var item = stack.Pop();
                results.Add(item);

                var grandChildren = await repository.GetChildrenAsync(item.Id, context).ConfigureAwait(false);
                foreach (var child in grandChildren)
                    stack.Push(child);
            }

            return results;
        }

        private sealed class RootBuilder : IRootStage, IAfterScope, IWhenStage, IThenStage
        {
            private readonly InstructionGenerator owner;
            private readonly RootSpec spec;
            private Func<PathContext, bool> predicate = _ => true;
            private bool awaitingThen;

            internal RootBuilder(InstructionGenerator owner, RootSpec spec)
            {
                this.owner = owner;
                this.spec = spec;
            }

            public IRootStage WithDownloadHost(string downloadHost)
            {
                spec.DownloadHost = NormalizeDownloadHost(downloadHost);
                return this;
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

            public IWhenStage When(Func<ISourceItem, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                return When((item, _) => predicate(item));
            }

            public IWhenStage When(Func<ISourceItem, IPathContext, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                if (awaitingThen)
                    throw new InvalidOperationException("When(...) must be followed by at least one Then(...) before another When(...).");

                this.predicate = ctx => predicate(ctx.Item, ctx);
                awaitingThen = true;
                return this;
            }

            public IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null)
            {
                return AddRule(ctx => Task.FromResult<IEnumerable<IInstruction>>(new IInstruction[]
                {
                    new CreateItemInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Name = name ?? ctx.Item.Name,
                        Parent = parentId ?? ctx.Item.ParentId.ToString("B").ToUpperInvariant(),
                        TemplateId = ParseTemplateId(templateId, ctx.Item)
                    }
                }));
            }

            public IThenStage UpdateFields(Func<ISourceItem, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddRule(async ctx => new IInstruction[]
                {
                    new UpdateFieldsInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Fields = fields(ctx.Item) ?? await LoadDefaultFieldsAsync(ctx.Item).ConfigureAwait(false)
                    }
                });
            }

            public IThenStage UpdateFields(Func<ISourceItem, IPathContext, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddRule(async ctx => new IInstruction[]
                {
                    new UpdateFieldsInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Fields = fields(ctx.Item, ctx) ?? await LoadDefaultFieldsAsync(ctx.Item).ConfigureAwait(false)
                    }
                });
            }

            public IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddRule(async ctx => new IInstruction[]
                {
                    new UpdateFieldsInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Fields = fields(ctx) ?? await LoadDefaultFieldsAsync(ctx.Item).ConfigureAwait(false)
                    }
                });
            }

            public IThenStage UpdateFields(Func<ISourceItem, Task<FieldContainer>> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddRule(async ctx => new IInstruction[]
                {
                    new UpdateFieldsInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Fields = await fields(ctx.Item).ConfigureAwait(false) ?? await LoadDefaultFieldsAsync(ctx.Item).ConfigureAwait(false)
                    }
                });
            }

            public IThenStage UpdateFields(Func<ISourceItem, IPathContext, Task<FieldContainer>> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddRule(async ctx => new IInstruction[]
                {
                    new UpdateFieldsInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Fields = await fields(ctx.Item, ctx).ConfigureAwait(false) ?? await LoadDefaultFieldsAsync(ctx.Item).ConfigureAwait(false)
                    }
                });
            }

            public IThenStage UpdateFields(Func<IPathContext, Task<FieldContainer>> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddRule(async ctx => new IInstruction[]
                {
                    new UpdateFieldsInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Fields = await fields(ctx).ConfigureAwait(false) ?? await LoadDefaultFieldsAsync(ctx.Item).ConfigureAwait(false)
                    }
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
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Name = newName
                    }
                }));
            }

            public IThenStage MoveItem(string parentId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(parentId))
                    throw new ArgumentException("A target parent ID is required.", nameof(parentId));

                return AddRule(ctx => Task.FromResult<IEnumerable<IInstruction>>(new IInstruction[]
                {
                    new MoveItemInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        Parent = parentId
                    }
                }));
            }

            public IThenStage ChangeTemplate(string templateId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(templateId))
                    throw new ArgumentException("A target template ID is required.", nameof(templateId));

                return AddRule(ctx => Task.FromResult<IEnumerable<IInstruction>>(new IInstruction[]
                {
                    new ChangeTemplateInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                        TemplateId = ParseTemplateId(templateId, ctx.Item)
                    }
                }));
            }

            public IThenStage ResetVersions(string itemId = null)
            {
                return AddRule(ctx => Task.FromResult<IEnumerable<IInstruction>>(new IInstruction[]
                {
                    new ResetVersionsInstruction
                    {
                        ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant()
                    }
                }));
            }

            public IThenStage Then(Func<ISourceItem, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(ctx => Task.FromResult(action(ctx.Item) ?? Enumerable.Empty<IInstruction>()));
            }

            public IThenStage Then(Func<ISourceItem, IPathContext, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(ctx => Task.FromResult(action(ctx.Item, ctx) ?? Enumerable.Empty<IInstruction>()));
            }

            public IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(ctx => Task.FromResult(action(ctx) ?? Enumerable.Empty<IInstruction>()));
            }

            public IThenStage Then(Func<ISourceItem, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx =>
                {
                    var result = await action(ctx.Item).ConfigureAwait(false);
                    return result ?? Enumerable.Empty<IInstruction>();
                });
            }

            public IThenStage Then(Func<ISourceItem, IPathContext, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx =>
                {
                    var result = await action(ctx.Item, ctx).ConfigureAwait(false);
                    return result ?? Enumerable.Empty<IInstruction>();
                });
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

            public IThenStage Then(Func<ISourceItem, IInstruction> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(ctx => Task.FromResult(ToEnumerable(action(ctx.Item))));
            }

            public IThenStage Then(Func<ISourceItem, IPathContext, IInstruction> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(ctx => Task.FromResult(ToEnumerable(action(ctx.Item, ctx))));
            }

            public IThenStage Then(Func<IPathContext, IInstruction> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(ctx => Task.FromResult(ToEnumerable(action(ctx))));
            }

            public IThenStage Then(Func<ISourceItem, Task<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx => ToEnumerable(await action(ctx.Item).ConfigureAwait(false)));
            }

            public IThenStage Then(Func<ISourceItem, IPathContext, Task<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx => ToEnumerable(await action(ctx.Item, ctx).ConfigureAwait(false)));
            }

            public IThenStage Then(Func<IPathContext, Task<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                return AddRule(async ctx => ToEnumerable(await action(ctx).ConfigureAwait(false)));
            }

            public IRootStage Path(string path)
            {
                if (awaitingThen)
                    throw new InvalidOperationException("Dangling When(...) with no Then(...). Add at least one Then(...) before starting a new Path.");

                return owner.Path(path);
            }

            public IRootStage Path(ISourceItem root)
            {
                if (awaitingThen)
                    throw new InvalidOperationException("Dangling When(...) with no Then(...). Add at least one Then(...) before starting a new Path.");

                return owner.Path(root);
            }

            IAfterScope IAfterScope.DisableFieldCache() => DisableFieldCache();
            IAfterScope IAfterScope.WithDownloadHost(string downloadHost)
            {
                WithDownloadHost(downloadHost);
                return this;
            }
            IWhenStage IAfterScope.When(Func<ISourceItem, bool> predicate) => When(predicate);
            IWhenStage IAfterScope.When(Func<ISourceItem, IPathContext, bool> predicate) => When(predicate);
            IThenStage IAfterScope.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IAfterScope.UpdateFields(Func<ISourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<ISourceItem, IPathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<IPathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<ISourceItem, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<ISourceItem, IPathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<IPathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IAfterScope.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IAfterScope.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IAfterScope.ResetVersions(string itemId) => ResetVersions(itemId);
            IThenStage IAfterScope.Then(Func<ISourceItem, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<ISourceItem, IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<ISourceItem, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<ISourceItem, IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<ISourceItem, IInstruction> action) => Then(action);
            IThenStage IAfterScope.Then(Func<ISourceItem, IPathContext, IInstruction> action) => Then(action);
            IThenStage IAfterScope.Then(Func<IPathContext, IInstruction> action) => Then(action);
            IThenStage IAfterScope.Then(Func<ISourceItem, Task<IInstruction>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<ISourceItem, IPathContext, Task<IInstruction>> action) => Then(action);
            IThenStage IAfterScope.Then(Func<IPathContext, Task<IInstruction>> action) => Then(action);

            IWhenStage IWhenStage.DisableFieldCache() => this;
            IWhenStage IWhenStage.WithDownloadHost(string downloadHost)
            {
                WithDownloadHost(downloadHost);
                return this;
            }
            IThenStage IWhenStage.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IWhenStage.UpdateFields(Func<ISourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<ISourceItem, IPathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<IPathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<ISourceItem, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<ISourceItem, IPathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<IPathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IWhenStage.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IWhenStage.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IWhenStage.ResetVersions(string itemId) => ResetVersions(itemId);
            IThenStage IWhenStage.Then(Func<ISourceItem, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<ISourceItem, IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<ISourceItem, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<ISourceItem, IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<ISourceItem, IInstruction> action) => Then(action);
            IThenStage IWhenStage.Then(Func<ISourceItem, IPathContext, IInstruction> action) => Then(action);
            IThenStage IWhenStage.Then(Func<IPathContext, IInstruction> action) => Then(action);
            IThenStage IWhenStage.Then(Func<ISourceItem, Task<IInstruction>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<ISourceItem, IPathContext, Task<IInstruction>> action) => Then(action);
            IThenStage IWhenStage.Then(Func<IPathContext, Task<IInstruction>> action) => Then(action);

            IThenStage IThenStage.DisableFieldCache() => this;
            IThenStage IThenStage.WithDownloadHost(string downloadHost)
            {
                WithDownloadHost(downloadHost);
                return this;
            }
            IThenStage IThenStage.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IThenStage.UpdateFields(Func<ISourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<ISourceItem, IPathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<IPathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<ISourceItem, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<ISourceItem, IPathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<IPathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IThenStage.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IThenStage.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IThenStage.ResetVersions(string itemId) => ResetVersions(itemId);
            IThenStage IThenStage.Then(Func<ISourceItem, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IThenStage.Then(Func<ISourceItem, IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IThenStage.Then(Func<IPathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IThenStage.Then(Func<ISourceItem, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IThenStage.Then(Func<ISourceItem, IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IThenStage.Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IThenStage.Then(Func<ISourceItem, IInstruction> action) => Then(action);
            IThenStage IThenStage.Then(Func<ISourceItem, IPathContext, IInstruction> action) => Then(action);
            IThenStage IThenStage.Then(Func<IPathContext, IInstruction> action) => Then(action);
            IThenStage IThenStage.Then(Func<ISourceItem, Task<IInstruction>> action) => Then(action);
            IThenStage IThenStage.Then(Func<ISourceItem, IPathContext, Task<IInstruction>> action) => Then(action);
            IThenStage IThenStage.Then(Func<IPathContext, Task<IInstruction>> action) => Then(action);
            IWhenStage IThenStage.When(Func<ISourceItem, bool> predicate) => When(predicate);
            IWhenStage IThenStage.When(Func<ISourceItem, IPathContext, bool> predicate) => When(predicate);
            IRootStage IThenStage.Path(string path) => Path(path);
            IRootStage IThenStage.Path(ISourceItem root) => Path(root);

            private IThenStage AddRule(Func<PathContext, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, action));
                predicate = _ => true;
                awaitingThen = false;
                return this;
            }

            private static IEnumerable<IInstruction> ToEnumerable(IInstruction instruction)
            {
                return instruction == null
                    ? Enumerable.Empty<IInstruction>()
                    : new[] { instruction };
            }

            private static Guid ParseTemplateId(string templateId, ISourceItem item)
            {
                if (Guid.TryParse(templateId, out var parsed))
                    return parsed;

                return item?.TemplateId ?? Guid.Empty;
            }

            private static Task<FieldContainer> LoadDefaultFieldsAsync(ISourceItem item)
            {
                return item.GetFieldsAsync(fieldNames: null, renameFields: null, includeStandardValues: false);
            }
        }
    }
}
