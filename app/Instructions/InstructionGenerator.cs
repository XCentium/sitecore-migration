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
        IWhenStage When(Func<SourceItem, bool> predicate);
        IWhenStage When(Func<SourceItem, RootContext, bool> predicate);
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage UpdateFields(FieldContainer fields = null, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ResetVersions(string itemId = null);
        IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, RootContext, IEnumerable<IInstruction>> action);
    }

    public interface IWhenStage
    {
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage UpdateFields(FieldContainer fields = null, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ResetVersions(string itemId = null);
        IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, RootContext, IEnumerable<IInstruction>> action);
    }

    public interface IThenStage
    {
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage UpdateFields(FieldContainer fields = null, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ResetVersions(string itemId = null);
        IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<SourceItem, RootContext, IEnumerable<IInstruction>> action);
        IWhenStage When(Func<SourceItem, bool> predicate);
        IWhenStage When(Func<SourceItem, RootContext, bool> predicate);
        IRootStage Path(string path);
        IRootStage Path(SourceItem root);
        IEnumerable<IInstruction> Execute();
    }

    public sealed class RootContext
    {
        public RootContext(SourceItem root, string path, bool includeRoot, bool includeChildren)
        {
            RootItem = root;
            Path = path;
            IncludeRoot = includeRoot;
            IncludeChildren = includeChildren;
        }

        public SourceItem RootItem { get; }
        public string Path { get; }
        public bool IncludeRoot { get; }
        public bool IncludeChildren { get; }
    }

    internal sealed class Rule
    {
        public Rule(Func<SourceItem, RootContext, bool> predicate, Func<SourceItem, RootContext, IEnumerable<IInstruction>> action)
        {
            Predicate = predicate ?? ((_, __) => true);
            Action = action ?? ((_, __) => Enumerable.Empty<IInstruction>());
        }

        public Func<SourceItem, RootContext, bool> Predicate { get; }
        public Func<SourceItem, RootContext, IEnumerable<IInstruction>> Action { get; }
    }

    internal sealed class RootSpec
    {
        public SourceItem RootItem { get; set; }
        public string Path { get; set; }
        public IPathExecutionScope Scope { get; set; }
        public bool IncludeRoot { get; set; }
        public bool IncludeChildren { get; set; }
        public bool IncludeDescendants { get; set; }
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
            var scope = repository.BeginPathScope();
            var item = repository.GetByPath(path, scope);
            if (item == null)
            {
                scope.Dispose();
                throw new ArgumentException($"Path not found: {path}");
            }

            return Start(item, path, scope);
        }

        public IRootStage Path(SourceItem root)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));

            return Start(root, root.Path, root.Scope);
        }

        public IEnumerable<IInstruction> Execute()
        {
            return ExecuteInternal();
        }

        private IRootStage Start(SourceItem root, string path, IPathExecutionScope scope)
        {
            var spec = new RootSpec
            {
                RootItem = root,
                Path = path,
                Scope = scope ?? throw new ArgumentNullException(nameof(scope))
            };

            specs.Add(spec);
            return new RootBuilder(this, spec);
        }

        internal IEnumerable<IInstruction> ExecuteInternal()
        {
            foreach (var spec in specs)
            {
                try
                {
                    var ctx = new RootContext(spec.RootItem, spec.Path, spec.IncludeRoot, spec.IncludeChildren);
                    foreach (var item in Enumerate(spec))
                    {
                        foreach (var rule in spec.Rules)
                        {
                            if (!rule.Predicate(item, ctx))
                                continue;

                            var instructions = rule.Action(item, ctx);
                            if (instructions == null)
                                continue;

                            foreach (var instruction in instructions)
                                yield return instruction;
                        }
                    }
                }
                finally
                {
                    spec.Scope?.Dispose();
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
            private Func<SourceItem, RootContext, bool> predicate = (_, __) => true;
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

            public IWhenStage When(Func<SourceItem, bool> predicate) => When((item, _) => predicate(item));

            public IWhenStage When(Func<SourceItem, RootContext, bool> predicate)
            {
                if (predicate == null)
                    throw new ArgumentNullException(nameof(predicate));

                if (whenSet)
                    throw new InvalidOperationException("When(...) must be followed by at least one Then(...) before another When(...).");

                this.predicate = predicate;
                whenSet = true;
                return this;
            }

            public IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null)
            {
                return AddInstruction((item, ctx) => new CreateItemInstruction
                {
                    ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                    Name = name ?? item.Name,
                    Parent = parentId ?? item.ParentId.ToString("B").ToUpperInvariant(),
                    TemplateId = ParseTemplateId(templateId, item)
                });
            }

            public IThenStage UpdateFields(FieldContainer fields = null, string itemId = null)
            {
                return AddInstruction((item, ctx) => new UpdateFieldsInstruction
                {
                    ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                    Fields = fields ?? item.GetFields()
                });
            }

            public IThenStage RenameItem(string newName, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(newName))
                    throw new ArgumentException("A new item name is required.", nameof(newName));

                return AddInstruction((item, ctx) => new RenameItemInstruction
                {
                    ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                    Name = newName
                });
            }

            public IThenStage MoveItem(string parentId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(parentId))
                    throw new ArgumentException("A target parent ID is required.", nameof(parentId));

                return AddInstruction((item, ctx) => new MoveItemInstruction
                {
                    ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                    Parent = parentId
                });
            }

            public IThenStage ChangeTemplate(string templateId, string itemId = null)
            {
                if (string.IsNullOrWhiteSpace(templateId))
                    throw new ArgumentException("A target template ID is required.", nameof(templateId));

                return AddInstruction((item, ctx) => new ChangeTemplateInstruction
                {
                    ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                    TemplateId = ParseTemplateId(templateId, item)
                });
            }

            public IThenStage ResetVersions(string itemId = null)
            {
                return AddInstruction((item, ctx) => new ResetVersionsInstruction
                {
                    ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant()
                });
            }

            public IThenStage Then(Func<SourceItem, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, (item, ctx) => action(item)));
                whenSet = false;
                return this;
            }

            public IThenStage Then(Func<SourceItem, RootContext, IEnumerable<IInstruction>> action)
            {
                if (action == null)
                    throw new ArgumentNullException(nameof(action));

                spec.Rules.Add(new Rule(predicate, action));
                whenSet = false;
                return this;
            }

            IThenStage IAfterScope.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IAfterScope.UpdateFields(FieldContainer fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IAfterScope.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IAfterScope.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IAfterScope.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IAfterScope.ResetVersions(string itemId) => ResetVersions(itemId);

            IThenStage IWhenStage.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IWhenStage.UpdateFields(FieldContainer fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IWhenStage.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IWhenStage.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IWhenStage.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IWhenStage.ResetVersions(string itemId) => ResetVersions(itemId);

            IThenStage IThenStage.CreateItem(string itemId, string name, string parentId, string templateId) => CreateItem(itemId, name, parentId, templateId);
            IThenStage IThenStage.UpdateFields(FieldContainer fields, string itemId) => UpdateFields(fields, itemId);
            IThenStage IThenStage.RenameItem(string newName, string itemId) => RenameItem(newName, itemId);
            IThenStage IThenStage.MoveItem(string parentId, string itemId) => MoveItem(parentId, itemId);
            IThenStage IThenStage.ChangeTemplate(string templateId, string itemId) => ChangeTemplate(templateId, itemId);
            IThenStage IThenStage.ResetVersions(string itemId) => ResetVersions(itemId);
            IWhenStage IThenStage.When(Func<SourceItem, bool> predicate) => When(predicate);
            IWhenStage IThenStage.When(Func<SourceItem, RootContext, bool> predicate) => When(predicate);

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

            private IThenStage AddInstruction(Func<SourceItem, RootContext, IInstruction> factory)
            {
                if (factory == null)
                    throw new ArgumentNullException(nameof(factory));

                spec.Rules.Add(new Rule(predicate, (item, ctx) =>
                {
                    var instruction = factory(item, ctx);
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
