using System;
using System.Collections.Generic;
using System.Linq;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public interface IRootStage
    {
        IAfterScope RootOnly();
        IAfterScope ChildrenOnly();
        IAfterScope DescendantsOnly();
        IAfterScope RootAndChildren();
        IAfterScope RootAndDescendants();
    }

    public interface IAfterScope
    {
        IAfterScope DisableFieldCache();
        IWhenStage When(Func<SourceItem, bool> predicate);
        IWhenStage When(Func<SourceItem, PathContext, bool> predicate);
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage CreateItem(Func<SourceItem, CreateItemInstruction> item);
        IThenStage CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item);
        IThenStage CreateItem(Func<PathContext, CreateItemInstruction> item);
        IThenStage UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, FieldContainer> fields, string itemId = null);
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
    }

    public interface IWhenStage
    {
        IWhenStage DisableFieldCache();
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage CreateItem(Func<SourceItem, CreateItemInstruction> item);
        IThenStage CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item);
        IThenStage CreateItem(Func<PathContext, CreateItemInstruction> item);
        IThenStage UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, FieldContainer> fields, string itemId = null);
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
    }

    public interface IThenStage
    {
        IThenStage DisableFieldCache();
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage CreateItem(Func<SourceItem, CreateItemInstruction> item);
        IThenStage CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item);
        IThenStage CreateItem(Func<PathContext, CreateItemInstruction> item);
        IThenStage UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<PathContext, FieldContainer> fields, string itemId = null);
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
        IWhenStage When(Func<SourceItem, bool> predicate);
        IWhenStage When(Func<SourceItem, PathContext, bool> predicate);
        IRootStage Path(string path);
        IRootStage Path(SourceItem root);
        IEnumerable<IInstruction> Execute();
    }

    public sealed class PathContext : IPathContext
    {
        private readonly Dictionary<Guid, FieldContainer> fieldCache = new Dictionary<Guid, FieldContainer>();

        internal PathContext(RootSpec spec)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            RootItem = spec.RootItem ?? throw new ArgumentNullException(nameof(spec.RootItem));
            Item = spec.RootItem;
            RootPath = spec.Path ?? string.Empty;
            RootId = spec.RootId;
            IncludeRoot = spec.IncludeRoot;
            IncludeChildren = spec.IncludeChildren;
            IncludeDescendants = spec.IncludeDescendants;
            EnableFieldCache = !spec.DisableFieldCache;
        }

        public SourceItem Item { get; internal set; }
        public SourceItem RootItem { get; internal set; }
        public string RootPath { get; internal set; }
        public Guid? RootId { get; internal set; }
        public bool IncludeRoot { get; internal set; }
        public bool IncludeChildren { get; internal set; }
        public bool IncludeDescendants { get; internal set; }
        public bool EnableFieldCache { get; internal set; }
        public IReadOnlyDictionary<Guid, FieldContainer> FieldCache => fieldCache;
        public string Path => RootPath;

        public FieldContainer GetOrAddFields(Guid id, Func<FieldContainer> loader)
        {
            if (loader == null)
                throw new ArgumentNullException(nameof(loader));

            if (EnableFieldCache && fieldCache.TryGetValue(id, out var cached))
                return cached;

            var fields = loader() ?? new FieldContainer();
            if (EnableFieldCache)
                fieldCache[id] = fields;
            return fields;
        }
    }

    internal sealed class Rule
    {
        public Rule(Func<PathContext, bool> predicate, Func<PathContext, IEnumerable<IInstruction>> action)
        {
            Predicate = predicate ?? (_ => true);
            Action = action ?? (_ => Enumerable.Empty<IInstruction>());
        }

        public Func<PathContext, bool> Predicate { get; }
        public Func<PathContext, IEnumerable<IInstruction>> Action { get; }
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
        public List<Rule> Rules { get; } = new List<Rule>();
    }

    public sealed class InstructionGenerator
    {
        private readonly ISourceRepository repository;
        private readonly List<RootSpec> specs = new List<RootSpec>();

        public InstructionGenerator(ISourceRepository repository)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        public IRootStage Path(string path)
        {
            var item = repository.GetByPath(path, null);
            if (item == null)
            {
                throw new ArgumentException($"Path not found: {path}");
            }

            return Start(item, path);
        }

        public IRootStage Path(SourceItem root)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));

            return Start(root, root.Path);
        }

        public IEnumerable<IInstruction> Execute()
        {
            return ExecuteInternal();
        }

        private IRootStage Start(SourceItem root, string path)
        {
            var spec = new RootSpec
            {
                RootItem = root,
                Path = path,
                RootId = root.Id
            };

            specs.Add(spec);
            return new RootBuilder(this, spec);
        }

        internal IEnumerable<IInstruction> ExecuteInternal()
        {
            foreach (var spec in specs)
            {
                var ctx = new PathContext(spec);
                foreach (var item in Enumerate(spec))
                {
                    ctx.Item = item;
                    foreach (var rule in spec.Rules)
                    {
                        if (!rule.Predicate(ctx))
                            continue;

                        var instructions = rule.Action(ctx);
                        if (instructions == null)
                            continue;

                        foreach (var instruction in instructions)
                            yield return instruction;
                    }
                }
            }
        }

        private IEnumerable<SourceItem> Enumerate(RootSpec spec)
        {
            if (spec.IncludeRoot)
                yield return spec.RootItem;

            if (spec.IncludeDescendants)
            {
                foreach (var descendant in EnumerateDescendants(spec.RootItem))
                    yield return descendant;
            }
            else if (spec.IncludeChildren)
            {
                foreach (var child in spec.RootItem.Children)
                    yield return child;
            }
        }

        private static IEnumerable<SourceItem> EnumerateDescendants(SourceItem root)
        {
            var stack = new Stack<SourceItem>();
            foreach (var child in root.Children)
                stack.Push(child);

            while (stack.Count > 0)
            {
                var item = stack.Pop();
                yield return item;

                foreach (var child in item.Children)
                    stack.Push(child);
            }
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
                return AddInstruction(ctx => new CreateItemInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Name = name ?? ctx.Item.Name,
                    Parent = parentId ?? ctx.Item.ParentId.ToString("B").ToUpperInvariant(),
                    TemplateId = ParseTemplateId(templateId, ctx.Item)
                });
            }

            public IThenStage CreateItem(Func<SourceItem, CreateItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item));
            }

            public IThenStage CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item, ctx));
            }

            public IThenStage CreateItem(Func<PathContext, CreateItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(item);
            }

            public IThenStage UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstruction(ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = fields(ctx.Item) ?? ctx.Item.GetFields()
                });
            }

            public IThenStage UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstruction(ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = fields(ctx.Item, ctx) ?? ctx.Item.GetFields()
                });
            }

            public IThenStage UpdateFields(Func<PathContext, FieldContainer> fields, string itemId = null)
            {
                if (fields == null)
                    throw new ArgumentNullException(nameof(fields));

                return AddInstruction(ctx => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Fields = fields(ctx) ?? ctx.Item.GetFields()
                });
            }

            public IThenStage RenameItem(string newName, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(newName))
                    throw new ArgumentException("A new item name is required.", nameof(newName));

                return AddInstruction(ctx => new RenameItemInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Name = newName
                });
            }

            public IThenStage RenameItem(Func<SourceItem, RenameItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item));
            }

            public IThenStage RenameItem(Func<SourceItem, PathContext, RenameItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item, ctx));
            }

            public IThenStage RenameItem(Func<PathContext, RenameItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(item);
            }

            public IThenStage MoveItem(string parentId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(parentId))
                    throw new ArgumentException("A target parent ID is required.", nameof(parentId));

                return AddInstruction(ctx => new MoveItemInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    Parent = parentId
                });
            }

            public IThenStage MoveItem(Func<SourceItem, MoveItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item));
            }

            public IThenStage MoveItem(Func<SourceItem, PathContext, MoveItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item, ctx));
            }

            public IThenStage MoveItem(Func<PathContext, MoveItemInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(item);
            }

            public IThenStage ChangeTemplate(string templateId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(templateId))
                    throw new ArgumentException("A target template ID is required.", nameof(templateId));

                return AddInstruction(ctx => new ChangeTemplateInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant(),
                    TemplateId = ParseTemplateId(templateId, ctx.Item)
                });
            }

            public IThenStage ChangeTemplate(Func<SourceItem, ChangeTemplateInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item));
            }

            public IThenStage ChangeTemplate(Func<SourceItem, PathContext, ChangeTemplateInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item, ctx));
            }

            public IThenStage ChangeTemplate(Func<PathContext, ChangeTemplateInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(item);
            }

            public IThenStage ResetVersions(string itemId = null)
            {
                return AddInstruction(ctx => new ResetVersionsInstruction
                {
                    ItemId = itemId ?? ctx.Item.Id.ToString("B").ToUpperInvariant()
                });
            }

            public IThenStage ResetVersions(Func<SourceItem, ResetVersionsInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item));
            }

            public IThenStage ResetVersions(Func<SourceItem, PathContext, ResetVersionsInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(ctx => item(ctx.Item, ctx));
            }

            public IThenStage ResetVersions(Func<PathContext, ResetVersionsInstruction> item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));

                return AddInstruction(item);
            }

            public IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, ctx => action(ctx.Item)));
                whenSet = false;
                return this;
            }

            public IThenStage Then(Func<SourceItem, PathContext, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, ctx => action(ctx.Item, ctx)));
                whenSet = false;
                return this;
            }

            public IThenStage Then(Func<PathContext, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, action));
                whenSet = false;
                return this;
            }

            IAfterScope IAfterScope.DisableFieldCache() => DisableFieldCache();
            IThenStage IAfterScope.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IAfterScope.CreateItem(Func<SourceItem, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IAfterScope.CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IAfterScope.CreateItem(Func<PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IAfterScope.UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.UpdateFields(Func<PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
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
            IThenStage IWhenStage.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IWhenStage.CreateItem(Func<SourceItem, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IWhenStage.CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IWhenStage.CreateItem(Func<PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IWhenStage.UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.UpdateFields(Func<PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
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
            IThenStage IThenStage.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IThenStage.CreateItem(Func<SourceItem, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IThenStage.CreateItem(Func<SourceItem, PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IThenStage.CreateItem(Func<PathContext, CreateItemInstruction> item) => CreateItem(item);
            IThenStage IThenStage.UpdateFields(Func<SourceItem, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<SourceItem, PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.UpdateFields(Func<PathContext, FieldContainer> fields, string itemId) => UpdateFields(fields, itemId);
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

            public IEnumerable<IInstruction> Execute()
            {
                if (whenSet)
                    throw new InvalidOperationException("Dangling When(...) with no Then(...). Add at least one Then(...) before Execute().");

                return owner.ExecuteInternal();
            }

            private IThenStage AddInstruction(Func<PathContext, IInstruction> factory)
            {
                if (factory == null)
                    throw new ArgumentNullException(nameof(factory));

                spec.Rules.Add(new Rule(predicate, ctx =>
                {
                    var instruction = factory(ctx);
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
