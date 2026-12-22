using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Jeopardy.Shared;

/// <summary>
/// Reader for the properties of a JSON object. A property that is missing, null where a value is required, or of the
/// wrong kind marks the object as malformed and reads as a placeholder, so <see cref="Read{T}"/> discards the object.
/// </summary>
internal sealed class JsonObjectReader
{
    private readonly JsonElement element;
    private bool isMalformed;

    private JsonObjectReader(JsonElement element) => this.element = element;

    /// <summary>Builds a value from the object's properties. Returns null when the element isn't an object or a property is malformed.</summary>
    public static T? Read<T>(JsonElement element, Func<JsonObjectReader, T?> build) where T : class
    {
        if (element.ValueKind != JsonValueKind.Object) return null;
        var reader = new JsonObjectReader(element);
        var value = build(reader);
        return reader.isMalformed ? null : value;
    }

    /// <summary>Mark the object as malformed, such as for a type name that no type has.</summary>
    public T? Malformed<T>() where T : class
    {
        isMalformed = true;
        return null;
    }

    public string String(string name) => Required(name, JsonValueKind.String)?.GetString() ?? "";

    public string? NullableString(string name) => Optional(name, JsonValueKind.String)?.GetString();

    public int Int(string name) => Required(name, JsonValueKind.Number) is { } value ? Int32(value) : 0;

    public int? NullableInt(string name) => Optional(name, JsonValueKind.Number) is { } value ? Int32(value) : null;

    public bool Bool(string name)
    {
        if (element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }

        isMalformed = true;
        return false;
    }

    public TId Id<TId>(string name, Func<Guid, TId> wrap) => wrap(Guid(Required(name, JsonValueKind.String)));

    public TId? NullableId<TId>(string name, Func<Guid, TId> wrap) where TId : struct =>
        Optional(name, JsonValueKind.String) is { } value ? wrap(Guid(value)) : null;

    /// <summary>
    /// Reads an enum value from its name, or from a number. 
    /// A number reads as that value even when no member has it, so that the game's rules can reject it.
    /// </summary>
    public TEnum Enum<TEnum>(string name) where TEnum : struct, Enum
    {
        if (element.TryGetProperty(name, out var value)
            && value.ValueKind is JsonValueKind.String or JsonValueKind.Number
            && System.Enum.TryParse<TEnum>(
                value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText(), ignoreCase: true, out var result))
        {
            return result;
        }

        isMalformed = true;
        return default;
    }

    public T Object<T>(string name, Func<JsonElement, T?> read) where T : class
    {
        if (Required(name, JsonValueKind.Object) is { } value && read(value) is { } result) return result;

        isMalformed = true;
        // The object is discarded, so the placeholder never reaches a caller.
        return null!;
    }

    public T? NullableObject<T>(string name, Func<JsonElement, T?> read) where T : class
    {
        if (Optional(name, JsonValueKind.Object) is not { } value) return null;
        if (read(value) is { } result) return result;

        isMalformed = true;
        return null;
    }

    public IReadOnlyList<T> List<T>(string name, Func<JsonElement, T?> read) where T : class
    {
        var items = new List<T>();
        if (Required(name, JsonValueKind.Array) is not { } array) return items;

        foreach (var item in array.EnumerateArray())
        {
            if (read(item) is { } value) items.Add(value);
            else isMalformed = true;
        }

        return items;
    }

    public IReadOnlyList<TId> Ids<TId>(string name, Func<Guid, TId> wrap)
    {
        var items = new List<TId>();
        if (Required(name, JsonValueKind.Array) is not { } array) return items;

        foreach (var item in array.EnumerateArray()) items.Add(wrap(Guid(item.ValueKind == JsonValueKind.String ? item : null)));

        return items;
    }

    private JsonElement? Required(string name, JsonValueKind kind)
    {
        if (element.TryGetProperty(name, out var value) && value.ValueKind == kind) return value;

        isMalformed = true;
        return null;
    }

    /// <summary>Returns null for a property that is null or missing. A property of another kind is malformed.</summary>
    private JsonElement? Optional(string name, JsonValueKind kind)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind == kind) return value;

        isMalformed = true;
        return null;
    }

    private int Int32(JsonElement value)
    {
        if (value.TryGetInt32(out var result)) return result;

        isMalformed = true;
        return 0;
    }

    private Guid Guid(JsonElement? value)
    {
        if (value is { } text && text.TryGetGuid(out var result)) return result;

        isMalformed = true;
        return System.Guid.Empty;
    }
}
