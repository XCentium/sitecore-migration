using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Runtime.Instructions
{
    internal sealed class ItemScopeEnumerator
    {
        private readonly IItemRepository repository;

        internal ItemScopeEnumerator(IItemRepository repository)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        internal async IAsyncEnumerable<IItem> EnumerateAsync(RootSpec spec, PathContext context, IItem root)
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
            for (var i = children.Count - 1; i >= 0; i--)
                stack.Push(children[i]);

            while (stack.Count > 0)
            {
                var item = stack.Pop();
                yield return item;

                var grandChildren = await ResolveChildrenAsync(item.Id, context).ConfigureAwait(false);
                for (var i = grandChildren.Count - 1; i >= 0; i--)
                    stack.Push(grandChildren[i]);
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
    }
}
