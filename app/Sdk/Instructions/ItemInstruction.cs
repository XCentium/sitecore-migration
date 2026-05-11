using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public class CreateItemInstruction : IInstruction
    {
        public string Action { get; } = "CreateItem";
        public string ItemId { get; set; }
        public string Name { get; set; }
        public string Parent { get; set; }
        [JsonConverter(typeof(GuidWithBracesConverter))]
        public Guid TemplateId { get; set; }
    }

    public class ResetVersionsInstruction : IInstruction
    {
        public string Action { get; } = "ResetVersions";
        public string ItemId { get; set; }
    }

    public class ChangeTemplateInstruction : IInstruction
    {
        public string Action { get; } = "ChangeTemplate";
        public string ItemId { get; set; }
        [JsonConverter(typeof(GuidWithBracesConverter))]
        public Guid TemplateId { get; set; }
    }

    public class UpdateFieldsInstruction : IInstruction
    {
        public string Action { get; } = "UpdateFields";
        public string ItemId { get; set; }
        public FieldContainer Fields { get; set; } = null;
    }

    public class RenameItemInstruction : IInstruction
    {
        public string Action { get; } = "RenameItem";
        public string ItemId { get; set; }
        public string Name { get; set; }
    }

    public class MoveItemInstruction : IInstruction
    {
        public string Action { get; } = "MoveItem";
        public string ItemId { get; set; }
        public string Parent { get; set; }
    }

    public class DeleteItemInstruction : IInstruction
    {
        public string Action { get; } = "DeleteItem";
        public string ItemId { get; set; }
    }

    public sealed class GuidWithBracesConverter : JsonConverter<Guid>
    {
        public override Guid Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Guid.Parse(r.GetString()!);

        public override void Write(Utf8JsonWriter w, Guid value, JsonSerializerOptions o) => w.WriteStringValue(value.ToString("B").ToUpperInvariant());
    }
}
