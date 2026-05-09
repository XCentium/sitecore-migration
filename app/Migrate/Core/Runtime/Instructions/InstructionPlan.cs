using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Runtime.Instructions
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
}
