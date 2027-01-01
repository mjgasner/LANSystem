using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace LANCommander.Launcher.Skins;

/// <summary>A JSON Schema of skin.json, made from the types that read it. The skin kit holds a copy, kept the same by a test.</summary>
public static class SkinSchema
{
    public static string Create()
    {
        var options = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, node) =>
            {
                // Written in lower case, as everywhere in the kit. Reading doesn't mind.
                if (context.TypeInfo.Type.IsEnum && node is JsonObject named)
                    named["enum"] = new JsonArray([.. Enum.GetNames(context.TypeInfo.Type).Select(n => (JsonNode)n.ToLowerInvariant())]);

                if (context.PropertyInfo is not { } property || node is not JsonObject schema)
                    return node;

                IEnumerable<string>? known = (property.DeclaringType.Name, property.Name) switch
                {
                    (nameof(SkinElement), "action") => SkinActions.All,
                    (nameof(SkinElement), "view") => SkinViews.All,
                    (nameof(SkinElement), "bind") => SkinValues.Text.Concat(SkinValues.Progress),
                    _ => null,
                };

                if (known != null)
                    schema["enum"] = new JsonArray([.. known.Order(StringComparer.Ordinal).Select(v => (JsonNode)v)]);

                return schema;
            },
        };

        var root = (JsonObject)SkinJsonContext.Default.SkinDefinition.GetJsonSchemaAsNode(options);

        root["title"] = "LAN System skin.json, version 1";
        root["required"] = new JsonArray("schema", "name", "size", "body", "outline", "content", "elements");

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, TypeInfoResolver = SkinJsonContext.Default }).ReplaceLineEndings("\n") + "\n";
    }
}
