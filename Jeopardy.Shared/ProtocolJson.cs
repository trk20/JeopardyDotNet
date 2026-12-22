using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Jeopardy.Shared;

/// <summary>
/// JSON format of the messages between the server and the browsers. 
/// Jeopardy.Generators writes the methods for each message type instead of using JsonSerializer to reduce WASM size.
/// </summary>
[JsonProtocol(typeof(ServerMessage), typeof(HostCommand), typeof(PlayerCommand))]
public static partial class ProtocolJson
{
    private static byte[] SerializeObject<T>(T value, Action<Utf8JsonWriter, T> writeProperties)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writeProperties(writer, value);
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static T? Parse<T>(ReadOnlyMemory<byte> utf8, Func<JsonElement, T?> read) where T : class
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(utf8);
        }
        // A client can send invalid JSON, but JsonDocument has no way to report it other than an exception.
        catch (JsonException)
        {
            return null;
        }

        using (document) return read(document.RootElement);
    }

    /// <summary>Write the value as a nested object, or null.</summary>
    private static void WriteObject<T>(Utf8JsonWriter w, string name, T? value, Action<Utf8JsonWriter, T> writeProperties) where T : class
    {
        if (value is null)
        {
            w.WriteNull(name);
            return;
        }

        w.WriteStartObject(name);
        writeProperties(w, value);
        w.WriteEndObject();
    }

    private static void WriteList<T>(Utf8JsonWriter w, string name, IReadOnlyList<T> items, Action<Utf8JsonWriter, T> writeProperties)
    {
        w.WriteStartArray(name);
        foreach (var item in items)
        {
            w.WriteStartObject();
            writeProperties(w, item);
            w.WriteEndObject();
        }

        w.WriteEndArray();
    }

    private static void WriteIds<TId>(Utf8JsonWriter w, string name, IReadOnlyList<TId> ids, Func<TId, Guid> unwrap)
    {
        w.WriteStartArray(name);
        foreach (var id in ids) w.WriteStringValue(unwrap(id));
        w.WriteEndArray();
    }

    private static void WriteId(Utf8JsonWriter w, string name, Guid? id)
    {
        if (id is { } value) w.WriteString(name, value);
        else w.WriteNull(name);
    }

    private static void WriteNumber(Utf8JsonWriter w, string name, int? number)
    {
        if (number is { } value) w.WriteNumber(name, value);
        else w.WriteNull(name);
    }
}
