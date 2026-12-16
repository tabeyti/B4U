using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Reads Swarm review project payloads across server versions.
/// </summary>
internal sealed class SwarmProjectsJsonConverter : JsonConverter<Dictionary<string, List<string>>?>
{
    public override Dictionary<string, List<string>>? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        var projects = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        JsonElement root = document.RootElement;

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty projectProperty in root.EnumerateObject())
            {
                projects[projectProperty.Name] = ReadStringList(projectProperty.Value);
            }

            return projects;
        }

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in root.EnumerateArray())
            {
                string? projectName = ReadName(item);
                if (!string.IsNullOrWhiteSpace(projectName))
                {
                    projects[projectName] = [];
                }
            }

            return projects;
        }

        return projects;
    }

    public override void Write(
        Utf8JsonWriter writer,
        Dictionary<string, List<string>>? value,
        JsonSerializerOptions options)
    {
        if (value == null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        foreach (KeyValuePair<string, List<string>> project in value)
        {
            writer.WritePropertyName(project.Key);
            writer.WriteStartArray();
            foreach (string branch in project.Value)
            {
                writer.WriteStringValue(branch);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static List<string> ReadStringList(JsonElement element)
    {
        var values = new List<string>();

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                string? name = ReadName(item);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    values.Add(name);
                }
            }
        }
        else
        {
            string? name = ReadName(element);
            if (!string.IsNullOrWhiteSpace(name))
            {
                values.Add(name);
            }
        }

        return values;
    }

    private static string? ReadName(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            return element.GetString();
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (string propertyName in new[] { "id", "name", "project", "Project" })
        {
            if (element.TryGetProperty(propertyName, out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }
}

/// <summary>
/// Reads Swarm fields that are strings on some servers and small objects on others.
/// </summary>
internal sealed class SwarmStringOrObjectJsonConverter : JsonConverter<string?>
{
    public override string? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString();
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (string propertyName in new[] { "url", "href", "link", "avatar", "small", "medium", "large" })
        {
            if (root.TryGetProperty(propertyName, out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString();
            }
        }

        return null;
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value == null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(value);
    }
}
