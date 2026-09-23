using System;
using System.Collections.Generic;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public static class IndexedItemInstructionExtensions
    {
        public static CreateItemInstruction CreateItem(
            this IndexedItem item,
            string itemId = null,
            string name = null,
            string parentId = null,
            Guid? templateId = null)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            return new CreateItemInstruction
            {
                ItemId = itemId ?? FormatId(item.Id),
                Name = name ?? item.Name,
                Parent = parentId ?? FormatId(item.ParentId),
                TemplateId = templateId ?? item.TemplateId
            };
        }

        public static UpdateFieldsInstruction UpdateFields(this IndexedItem item, FieldContainer fields, string itemId = null)
            => new UpdateFieldsInstruction { ItemId = ResolveItemId(item, itemId), Fields = fields };

        public static RenameItemInstruction RenameItem(this IndexedItem item, string name, string itemId = null)
            => new RenameItemInstruction { ItemId = ResolveItemId(item, itemId), Name = name };

        public static MoveItemInstruction MoveItem(this IndexedItem item, string parentId, string itemId = null)
            => new MoveItemInstruction { ItemId = ResolveItemId(item, itemId), Parent = parentId };

        public static DeleteItemInstruction DeleteItem(this IndexedItem item, string itemId = null)
            => new DeleteItemInstruction { ItemId = ResolveItemId(item, itemId) };

        public static ChangeTemplateInstruction ChangeTemplate(this IndexedItem item, Guid templateId, string itemId = null)
            => new ChangeTemplateInstruction { ItemId = ResolveItemId(item, itemId), TemplateId = templateId };

        public static ResetVersionsInstruction ResetVersions(this IndexedItem item, string itemId = null)
            => new ResetVersionsInstruction { ItemId = ResolveItemId(item, itemId) };

        private static string ResolveItemId(IndexedItem item, string itemId)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            return itemId ?? FormatId(item.Id);
        }

        internal static string FormatId(Guid id) => id.ToString("B").ToUpperInvariant();
    }

    public static class InstructionSinkExtensions
    {
        public static void CreateItem(this IInstructionSink sink, string itemId, string name, string parentId, Guid templateId)
            => RequireSink(sink).Add(new CreateItemInstruction
            {
                ItemId = itemId,
                Name = name,
                Parent = parentId,
                TemplateId = templateId
            });

        public static void CreateItem(this IInstructionSink sink, IndexedItem item, string itemId = null, string name = null, string parentId = null, Guid? templateId = null)
            => RequireSink(sink).Add(item.CreateItem(itemId, name, parentId, templateId));

        public static void UpdateFields(this IInstructionSink sink, string itemId, FieldContainer fields)
            => RequireSink(sink).Add(new UpdateFieldsInstruction { ItemId = itemId, Fields = fields });

        public static void UpdateFields(this IInstructionSink sink, IndexedItem item, FieldContainer fields, string itemId = null)
            => RequireSink(sink).Add(item.UpdateFields(fields, itemId));

        public static void RenameItem(this IInstructionSink sink, IndexedItem item, string name, string itemId = null)
            => RequireSink(sink).Add(item.RenameItem(name, itemId));

        public static void RenameItem(this IInstructionSink sink, string itemId, string name)
            => RequireSink(sink).Add(new RenameItemInstruction { ItemId = itemId, Name = name });

        public static void MoveItem(this IInstructionSink sink, IndexedItem item, string parentId, string itemId = null)
            => RequireSink(sink).Add(item.MoveItem(parentId, itemId));

        public static void MoveItem(this IInstructionSink sink, string itemId, string parentId)
            => RequireSink(sink).Add(new MoveItemInstruction { ItemId = itemId, Parent = parentId });

        public static void DeleteItem(this IInstructionSink sink, IndexedItem item, string itemId = null)
            => RequireSink(sink).Add(item.DeleteItem(itemId));

        public static void DeleteItem(this IInstructionSink sink, string itemId)
            => RequireSink(sink).Add(new DeleteItemInstruction { ItemId = itemId });

        public static void ChangeTemplate(this IInstructionSink sink, IndexedItem item, Guid templateId, string itemId = null)
            => RequireSink(sink).Add(item.ChangeTemplate(templateId, itemId));

        public static void ChangeTemplate(this IInstructionSink sink, string itemId, Guid templateId)
            => RequireSink(sink).Add(new ChangeTemplateInstruction { ItemId = itemId, TemplateId = templateId });

        public static void ResetVersions(this IInstructionSink sink, IndexedItem item, string itemId = null)
            => RequireSink(sink).Add(item.ResetVersions(itemId));

        public static void ResetVersions(this IInstructionSink sink, string itemId)
            => RequireSink(sink).Add(new ResetVersionsInstruction { ItemId = itemId });

        public static void CreateItemWithFields(
            this IInstructionSink sink,
            string itemId,
            string name,
            string parentId,
            Guid templateId,
            FieldContainer fields)
        {
            var create = new CreateItemInstruction
            {
                ItemId = itemId,
                Name = name,
                Parent = parentId,
                TemplateId = templateId
            };
            CreateItemWithFields(sink, create, fields);
        }

        public static void CreateItemWithFields(this IInstructionSink sink, IndexedItem item, FieldContainer fields, string itemId = null, string name = null, string parentId = null, Guid? templateId = null)
        {
            var target = RequireSink(sink);
            var create = item.CreateItem(itemId, name, parentId, templateId);
            if (fields == null || fields.IsEmpty)
            {
                target.Add(create);
                return;
            }

            target.AddRange(new IInstruction[]
            {
                create,
                item.UpdateFields(fields, itemId)
            });
        }

        public static void CreateItemWithFields(this IInstructionSink sink, CreateItemInstruction create, FieldContainer fields)
        {
            if (create == null)
                throw new ArgumentNullException(nameof(create));

            var target = RequireSink(sink);
            if (fields == null || fields.IsEmpty)
            {
                target.Add(create);
                return;
            }

            target.AddRange(new IInstruction[]
            {
                create,
                new UpdateFieldsInstruction { ItemId = create.ItemId, Fields = fields }
            });
        }

        private static IInstructionSink RequireSink(IInstructionSink sink)
            => sink ?? throw new ArgumentNullException(nameof(sink));
    }
}
