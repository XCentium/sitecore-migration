using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public interface IRootStage
    {
        IRootStage WithDownloadHost(string downloadHost);
        IAfterScope RootOnly();
        IAfterScope ChildrenOnly();
        IAfterScope DescendantsOnly();
        IAfterScope RootAndChildren();
        IAfterScope RootAndDescendants();
    }

    public interface IAfterScope
    {
        IAfterScope DisableFieldCache();
        IAfterScope WithDownloadHost(string downloadHost);
        IWhenStage When(Func<SourceItem, bool> predicate);
        IWhenStage When(Func<SourceItem, PathContext, bool> predicate);
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage CreateItem(Func<SourceItem, CreateItemInstruction> item);
        IThenStage CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item);
        IThenStage CreateItem(Func<PathContext, CreateItemInstruction> item);
        IThenStage UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage RenameItem(Func<SourceItem, RenameItemInstruction> item);
        IThenStage RenameItem(Func<SourceItem, PathContext, RenameItemInstruction> item);
        IThenStage RenameItem(Func<PathContext, RenameItemInstruction> item);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage MoveItem(Func<SourceItem, MoveItemInstruction> item);
        IThenStage MoveItem(Func<SourceItem, PathContext, MoveItemInstruction> item);
        IThenStage MoveItem(Func<PathContext, MoveItemInstruction> item);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ChangeTemplate(Func<SourceItem, ChangeTemplateInstruction> item);
        IThenStage ChangeTemplate(Func<SourceItem, PathContext, ChangeTemplateInstruction> item);
        IThenStage ChangeTemplate(Func<PathContext, ChangeTemplateInstruction> item);
        IThenStage ResetVersions(string itemId = null);
        IThenStage ResetVersions(Func<SourceItem, ResetVersionsInstruction> item);
        IThenStage ResetVersions(Func<SourceItem, PathContext, ResetVersionsInstruction> item);
        IThenStage ResetVersions(Func<PathContext, ResetVersionsInstruction> item);
        IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, PathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<PathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<SourceItem, PathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<PathContext, Task<IEnumerable<IInstruction>>> action);
    }

    public interface IWhenStage
    {
        IWhenStage DisableFieldCache();
        IWhenStage WithDownloadHost(string downloadHost);
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage CreateItem(Func<SourceItem, CreateItemInstruction> item);
        IThenStage CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item);
        IThenStage CreateItem(Func<PathContext, CreateItemInstruction> item);
        IThenStage UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage RenameItem(Func<SourceItem, RenameItemInstruction> item);
        IThenStage RenameItem(Func<SourceItem, PathContext, RenameItemInstruction> item);
        IThenStage RenameItem(Func<PathContext, RenameItemInstruction> item);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage MoveItem(Func<SourceItem, MoveItemInstruction> item);
        IThenStage MoveItem(Func<SourceItem, PathContext, MoveItemInstruction> item);
        IThenStage MoveItem(Func<PathContext, MoveItemInstruction> item);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ChangeTemplate(Func<SourceItem, ChangeTemplateInstruction> item);
        IThenStage ChangeTemplate(Func<SourceItem, PathContext, ChangeTemplateInstruction> item);
        IThenStage ChangeTemplate(Func<PathContext, ChangeTemplateInstruction> item);
        IThenStage ResetVersions(string itemId = null);
        IThenStage ResetVersions(Func<SourceItem, ResetVersionsInstruction> item);
        IThenStage ResetVersions(Func<SourceItem, PathContext, ResetVersionsInstruction> item);
        IThenStage ResetVersions(Func<PathContext, ResetVersionsInstruction> item);
        IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, PathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<PathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<SourceItem, PathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<PathContext, Task<IEnumerable<IInstruction>>> action);
    }

    public interface IThenStage
    {
        IThenStage DisableFieldCache();
        IThenStage WithDownloadHost(string downloadHost);
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage CreateItem(Func<SourceItem, CreateItemInstruction> item);
        IThenStage CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item);
        IThenStage CreateItem(Func<PathContext, CreateItemInstruction> item);
        IThenStage UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage RenameItem(Func<SourceItem, RenameItemInstruction> item);
        IThenStage RenameItem(Func<SourceItem, PathContext, RenameItemInstruction> item);
        IThenStage RenameItem(Func<PathContext, RenameItemInstruction> item);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage MoveItem(Func<SourceItem, MoveItemInstruction> item);
        IThenStage MoveItem(Func<SourceItem, PathContext, MoveItemInstruction> item);
        IThenStage MoveItem(Func<PathContext, MoveItemInstruction> item);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ChangeTemplate(Func<SourceItem, ChangeTemplateInstruction> item);
        IThenStage ChangeTemplate(Func<SourceItem, PathContext, ChangeTemplateInstruction> item);
        IThenStage ChangeTemplate(Func<PathContext, ChangeTemplateInstruction> item);
        IThenStage ResetVersions(string itemId = null);
        IThenStage ResetVersions(Func<SourceItem, ResetVersionsInstruction> item);
        IThenStage ResetVersions(Func<SourceItem, PathContext, ResetVersionsInstruction> item);
        IThenStage ResetVersions(Func<PathContext, ResetVersionsInstruction> item);
        IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, PathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<PathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<SourceItem, PathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<PathContext, Task<IEnumerable<IInstruction>>> action);
        IWhenStage When(Func<SourceItem, bool> predicate);
        IWhenStage When(Func<SourceItem, PathContext, bool> predicate);
        IRootStage Path(string path);
        IRootStage Path(SourceItem root);
        Task<IEnumerable<IInstruction>> ExecuteAsync();
    }

    public sealed class PathContext : IPathContext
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

        public SourceItem Item { get; internal set; }
        public SourceItem RootItem { get; internal set; }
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
        public SourceItem RootItem { get; set; }
        public string Path { get; set; }
        public Guid? RootId { get; set; }
        public bool IncludeRoot { get; set; }
        public bool IncludeChildren { get; set; }
        public bool IncludeDescendants { get; set; }
        public bool DisableFieldCache { get; set; }
        public string DownloadHost { get; set; }
        public List<Rule> Rules { get; } = new List<Rule>();
    }

    public sealed class InstructionGenerator
    {
        private readonly ISourceRepository repository;
        private readonly string defaultDownloadHost;
        private readonly List<RootSpec> specs = new List<RootSpec>();

        public InstructionGenerator(ISourceRepository repository, string downloadHost = null)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            defaultDownloadHost = NormalizeDownloadHost(downloadHost);
        }

        public ISourceRepository SourceRepository => repository;

        public IRootStage Path(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A source path is required.", nameof(path));

            return Start(null, path);
        }

        public IRootStage Path(SourceItem root)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));

            return Start(root, root.Path);
        }

        public Task<IEnumerable<IInstruction>> ExecuteAsync()
        {
            return ExecuteInternalAsync();
        }

        private IRootStage Start(SourceItem root, string path)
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
                        if (ruleInstructions == null)
                            continue;

                        instructions.AddRange(ruleInstructions);
                    }
                }
            }

            return instructions;
        }

        private async Task<IReadOnlyList<SourceItem>> EnumerateAsync(RootSpec spec, PathContext context)
        {
            var items = new List<SourceItem>();

            if (spec.IncludeRoot)
                items.Add(spec.RootItem);

            if (spec.IncludeDescendants)
            {
                var descendants = await EnumerateDescendantsAsync(spec.RootItem, context).ConfigureAwait(false);
                items.AddRange(descendants);
            }
            else if (spec.IncludeChildren)
            {
                items.AddRange(await repository.GetChildrenAsync(spec.RootItem.Id, context).ConfigureAwait(false));
            }

            return items;
        }

        private async Task<IReadOnlyList<SourceItem>> EnumerateDescendantsAsync(SourceItem root, PathContext context)
        {
            var results = new List<SourceItem>();
            var stack = new Stack<SourceItem>();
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
            private bool whenSet;

            public RootBuilder(InstructionGenerator owner, RootSpec spec)
            {
                this.owner = owner;
                this.spec = spec;
            }

            public IAfterScope RootOnly()
            {
                spec.IncludeRoot = true;
                spec.IncludeChildren = false;
                spec.IncludeDescendants = false;
                return this;
            }

            public IRootStage WithDownloadHost(string downloadHost)
            {
                spec.DownloadHost = NormalizeDownloadHost(downloadHost);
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

            public IWhenStage When(Func<SourceItem, bool> predicate) => When((item, _) => predicate(item));

            public IWhenStage When(Func<SourceItem, PathContext, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                if (whenSet)
                    throw new InvalidOperationException("When(...) must be followed by at least one Then(...) before another When(...).");

                this.predicate = ctx => predicate(ctx.Item, ctx);
                whenSet = true;
                return this;
            }

            public IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null)
            {
                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(new CreateItemInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Name = name ?? ctx.Item.Name,
                    Parent = parentId ?? ctx.Item.ParentId.ToString("B").ToUpperInvariant(),
                    TemplateId = ParseTemplateId(templateId, ctx.Item)
                }));
            }

            public IThenStage CreateItem(Func<SourceItem, CreateItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item)));
            }

            public IThenStage CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item, ctx)));
            }

            public IThenStage CreateItem(Func<PathContext, CreateItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx)));
            }

            public IThenStage UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstructionAsync(async ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = fields(ctx.Item) ?? await ctx.Item.GetFieldsAsync(fieldNames: null, renameFields: null, includeStandardValues: false).ConfigureAwait(false)
                });
            }

            public IThenStage UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstructionAsync(async ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = fields(ctx.Item, ctx) ?? await ctx.Item.GetFieldsAsync(fieldNames: null, renameFields: null, includeStandardValues: false).ConfigureAwait(false)
                });
            }

            public IThenStage UpdateFields(Func<PathContext, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstructionAsync(async ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = fields(ctx) ?? await ctx.Item.GetFieldsAsync(fieldNames: null, renameFields: null, includeStandardValues: false).ConfigureAwait(false)
                });
            }

            public IThenStage UpdateFields(Func<SourceItem, Task<FieldContainer>> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstructionAsync(async ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = await fields(ctx.Item).ConfigureAwait(false) ?? await ctx.Item.GetFieldsAsync(fieldNames: null, renameFields: null, includeStandardValues: false).ConfigureAwait(false)
                });
            }

            public IThenStage UpdateFields(Func<SourceItem, PathContext, Task<FieldContainer>> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstructionAsync(async ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = await fields(ctx.Item, ctx).ConfigureAwait(false) ?? await ctx.Item.GetFieldsAsync(fieldNames: null, renameFields: null, includeStandardValues: false).ConfigureAwait(false)
                });
            }

            public IThenStage UpdateFields(Func<PathContext, Task<FieldContainer>> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstructionAsync(async ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = await fields(ctx).ConfigureAwait(false) ?? await ctx.Item.GetFieldsAsync(fieldNames: null, renameFields: null, includeStandardValues: false).ConfigureAwait(false)
                });
            }

            public IThenStage RenameItem(string newName, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(newName))
                    throw new ArgumentException("A new item name is required.", nameof(newName));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(new RenameItemInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Name = newName
                }));
            }

            public IThenStage RenameItem(Func<SourceItem, RenameItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item)));
            }

            public IThenStage RenameItem(Func<SourceItem, PathContext, RenameItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item, ctx)));
            }

            public IThenStage RenameItem(Func<PathContext, RenameItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx)));
            }

            public IThenStage MoveItem(string parentId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(parentId))
                    throw new ArgumentException("A target parent ID is required.", nameof(parentId));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(new MoveItemInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Parent = parentId
                }));
            }

            public IThenStage MoveItem(Func<SourceItem, MoveItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item)));
            }

            public IThenStage MoveItem(Func<SourceItem, PathContext, MoveItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item, ctx)));
            }

            public IThenStage MoveItem(Func<PathContext, MoveItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx)));
            }

            public IThenStage ChangeTemplate(string templateId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(templateId))
                    throw new ArgumentException("A target template ID is required.", nameof(templateId));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(new ChangeTemplateInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    TemplateId = ParseTemplateId(templateId, ctx.Item)
                }));
            }

            public IThenStage ChangeTemplate(Func<SourceItem, ChangeTemplateInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item)));
            }

            public IThenStage ChangeTemplate(Func<SourceItem, PathContext, ChangeTemplateInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item, ctx)));
            }

            public IThenStage ChangeTemplate(Func<PathContext, ChangeTemplateInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx)));
            }

            public IThenStage ResetVersions(string itemId = null)
            {
                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(new ResetVersionsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant()
                }));
            }

            public IThenStage ResetVersions(Func<SourceItem, ResetVersionsInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item)));
            }

            public IThenStage ResetVersions(Func<SourceItem, PathContext, ResetVersionsInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx.Item, ctx)));
            }

            public IThenStage ResetVersions(Func<PathContext, ResetVersionsInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstructionAsync(ctx => Task.FromResult<IInstruction>(item(ctx)));
            }

            public IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, ctx => Task.FromResult(action(ctx.Item))));
                whenSet = false;
                return this;
            }

            public IThenStage Then(Func<SourceItem, PathContext, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, ctx => Task.FromResult(action(ctx.Item, ctx))));
                whenSet = false;
                return this;
            }

            public IThenStage Then(Func<PathContext, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, ctx => Task.FromResult(action(ctx))));
                whenSet = false;
                return this;
            }

            public IThenStage Then(Func<SourceItem, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, ctx => action(ctx.Item)));
                whenSet = false;
                return this;
            }

            public IThenStage Then(Func<SourceItem, PathContext, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, ctx => action(ctx.Item, ctx)));
                whenSet = false;
                return this;
            }

            public IThenStage Then(Func<PathContext, Task<IEnumerable<IInstruction>>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, action));
                whenSet = false;
                return this;
            }

            IAfterScope IAfterScope.DisableFieldCache() => DisableFieldCache();
            IAfterScope IAfterScope.WithDownloadHost(string downloadHost) => this;
            IThenStage IAfterScope.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IAfterScope.CreateItem(Func<SourceItem, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IAfterScope.CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IAfterScope.CreateItem(Func<PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IAfterScope.UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<SourceItem, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<SourceItem, PathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<PathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IAfterScope.RenameItem(Func<SourceItem, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IAfterScope.RenameItem(Func<SourceItem, PathContext, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IAfterScope.RenameItem(Func<PathContext, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IAfterScope.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IAfterScope.MoveItem(Func<SourceItem, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IAfterScope.MoveItem(Func<SourceItem, PathContext, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IAfterScope.MoveItem(Func<PathContext, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IAfterScope.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IAfterScope.ChangeTemplate(Func<SourceItem, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IAfterScope.ChangeTemplate(Func<SourceItem, PathContext, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IAfterScope.ChangeTemplate(Func<PathContext, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IAfterScope.ResetVersions(string itemId) => ResetVersions(itemId);
            IThenStage IAfterScope.ResetVersions(Func<SourceItem, ResetVersionsInstruction> item) => ResetVersions(item);
            IThenStage IAfterScope.ResetVersions(Func<SourceItem, PathContext, ResetVersionsInstruction> item) => ResetVersions(item);
            IThenStage IAfterScope.ResetVersions(Func<PathContext, ResetVersionsInstruction> item) => ResetVersions(item);

            IWhenStage IWhenStage.DisableFieldCache() => this;
            IWhenStage IWhenStage.WithDownloadHost(string downloadHost) => this;
            IThenStage IWhenStage.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IWhenStage.CreateItem(Func<SourceItem, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IWhenStage.CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IWhenStage.CreateItem(Func<PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IWhenStage.UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<SourceItem, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<SourceItem, PathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<PathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IWhenStage.RenameItem(Func<SourceItem, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IWhenStage.RenameItem(Func<SourceItem, PathContext, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IWhenStage.RenameItem(Func<PathContext, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IWhenStage.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IWhenStage.MoveItem(Func<SourceItem, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IWhenStage.MoveItem(Func<SourceItem, PathContext, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IWhenStage.MoveItem(Func<PathContext, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IWhenStage.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IWhenStage.ChangeTemplate(Func<SourceItem, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IWhenStage.ChangeTemplate(Func<SourceItem, PathContext, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IWhenStage.ChangeTemplate(Func<PathContext, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IWhenStage.ResetVersions(string itemId) => ResetVersions(itemId);
            IThenStage IWhenStage.ResetVersions(Func<SourceItem, ResetVersionsInstruction> item) => ResetVersions(item);
            IThenStage IWhenStage.ResetVersions(Func<SourceItem, PathContext, ResetVersionsInstruction> item) => ResetVersions(item);
            IThenStage IWhenStage.ResetVersions(Func<PathContext, ResetVersionsInstruction> item) => ResetVersions(item);

            IThenStage IThenStage.DisableFieldCache() => this;
            IThenStage IThenStage.WithDownloadHost(string downloadHost) => this;
            IThenStage IThenStage.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IThenStage.CreateItem(Func<SourceItem, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IThenStage.CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IThenStage.CreateItem(Func<PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IThenStage.UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<SourceItem, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<SourceItem, PathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<PathContext, Task<FieldContainer>> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IThenStage.RenameItem(Func<SourceItem, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IThenStage.RenameItem(Func<SourceItem, PathContext, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IThenStage.RenameItem(Func<PathContext, RenameItemInstruction> item) => RenameItem(item);
            IThenStage IThenStage.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IThenStage.MoveItem(Func<SourceItem, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IThenStage.MoveItem(Func<SourceItem, PathContext, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IThenStage.MoveItem(Func<PathContext, MoveItemInstruction> item) => MoveItem(item);
            IThenStage IThenStage.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IThenStage.ChangeTemplate(Func<SourceItem, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IThenStage.ChangeTemplate(Func<SourceItem, PathContext, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IThenStage.ChangeTemplate(Func<PathContext, ChangeTemplateInstruction> item) => ChangeTemplate(item);
            IThenStage IThenStage.ResetVersions(string itemId) => ResetVersions(itemId);
            IThenStage IThenStage.ResetVersions(Func<SourceItem, ResetVersionsInstruction> item) => ResetVersions(item);
            IThenStage IThenStage.ResetVersions(Func<SourceItem, PathContext, ResetVersionsInstruction> item) => ResetVersions(item);
            IThenStage IThenStage.ResetVersions(Func<PathContext, ResetVersionsInstruction> item) => ResetVersions(item);
            IThenStage IThenStage.Then(Func<PathContext, IEnumerable<IInstruction>> action) => Then(action);
            IThenStage IThenStage.Then(Func<SourceItem, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IThenStage.Then(Func<SourceItem, PathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IThenStage IThenStage.Then(Func<PathContext, Task<IEnumerable<IInstruction>>> action) => Then(action);
            IWhenStage IThenStage.When(Func<SourceItem, bool> predicate) => When(predicate);
            IWhenStage IThenStage.When(Func<SourceItem, PathContext, bool> predicate) => When(predicate);

            public IRootStage Path(string path)
            {
                if (whenSet)
                    throw new InvalidOperationException("Dangling When(...) with no Then(...). Add at least one Then(...) before starting a new Path.");

                return owner.Path(path);
            }

            public IRootStage Path(SourceItem root)
            {
                if (whenSet)
                    throw new InvalidOperationException("Dangling When(...) with no Then(...). Add at least one Then(...) before starting a new Path.");

                return owner.Path(root);
            }

            IRootStage IRootStage.WithDownloadHost(string downloadHost) => WithDownloadHost(downloadHost);

            public Task<IEnumerable<IInstruction>> ExecuteAsync()
            {
                if (whenSet)
                    throw new InvalidOperationException("Dangling When(...) with no Then(...). Add at least one Then(...) before ExecuteAsync().");

                return owner.ExecuteInternalAsync();
            }

            private IThenStage AddInstructionAsync(Func<PathContext, Task<IInstruction>> factory)
            {
                if (factory == null)
                    throw new ArgumentNullException(nameof(factory));

                spec.Rules.Add(new Rule(predicate, async ctx =>
                {
                    var instruction = await factory(ctx).ConfigureAwait(false);
                    return instruction == null ? Enumerable.Empty<IInstruction>() : new[] { instruction };
                }));

                whenSet = false;
                return this;
            }

            private static Guid ParseTemplateId(string templateId, SourceItem item)
            {
                if (Guid.TryParse(templateId, out var parsed))
                    return parsed;

                return item.TemplateId;
            }

        }
    }
}
