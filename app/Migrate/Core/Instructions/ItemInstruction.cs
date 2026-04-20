using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nevnet.Sitecore.Migration.Instructions
{
    internal class CreateItemInstruction : IInstruction
    {
        public string Action { get; } = "CreateItem";
        public string ItemId { get; set; }
        public string Name { get; set; }
        public string Parent { get; set; }
        [JsonConverter(typeof(GuidWithBracesConverter))]
        public Guid TemplateId { get; set; }
    }

    internal class ResetVersionsInstruction : IInstruction
    {
        public string Action { get; } = "ResetVersions";
        public string ItemId { get; set; }
    }

    internal class ChangeTemplateInstruction : IInstruction
    {
        public string Action { get; } = "ChangeTemplate";
        public string ItemId { get; set; }
        [JsonConverter(typeof(GuidWithBracesConverter))]
        public Guid TemplateId { get; set; }
    }

    internal class UpdateFieldsInstruction : IInstruction
    {
        public string Action { get; } = "UpdateFields";
        public string ItemId { get; set; }
        public FieldContainer Fields { get; set; } = null;
    }

    internal class RenameItemInstruction : IInstruction
    {
        public string Action { get; } = "RenameItem";
        public string ItemId { get; set; }
        public string Name { get; set; }
    }

    internal class MoveItemInstruction : IInstruction
    {
        public string Action { get; } = "MoveItem";
        public string ItemId { get; set; }
        public string Parent { get; set; }
    }

    internal sealed class GuidWithBracesConverter : JsonConverter<Guid>
    {
        public override Guid Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Guid.Parse(r.GetString()!);

        public override void Write(Utf8JsonWriter w, Guid value, JsonSerializerOptions o) => w.WriteStringValue(value.ToString("B").ToUpperInvariant());
    }
}
