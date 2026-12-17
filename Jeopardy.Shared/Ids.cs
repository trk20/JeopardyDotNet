using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jeopardy.Shared;

[JsonConverter(typeof(PlayerIdJsonConverter))]
public readonly record struct PlayerId(Guid Value);

[JsonConverter(typeof(TeamIdJsonConverter))]
public readonly record struct TeamId(Guid Value);

/// <summary>Colour that marks a team on every view. Each team has a different colour.</summary>
public enum TeamColour
{
    Red,
    Blue,
    Green,
    Orange,
    Purple,
    Pink,
    Teal,
}

/// <summary>Position of a clue on the board: category column and row of the clue.</summary>
public sealed record ClueRef(int Category, int Row);

/// <summary>Converter that writes an id as its bare GUID string instead of an object.</summary>
public abstract class GuidIdJsonConverter<TId> : JsonConverter<TId>
{
    protected abstract TId Wrap(Guid value);

    protected abstract Guid Unwrap(TId id);

    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        Wrap(reader.GetGuid());

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Unwrap(value));
}

public sealed class PlayerIdJsonConverter : GuidIdJsonConverter<PlayerId>
{
    protected override PlayerId Wrap(Guid value) => new(value);

    protected override Guid Unwrap(PlayerId id) => id.Value;
}

public sealed class TeamIdJsonConverter : GuidIdJsonConverter<TeamId>
{
    protected override TeamId Wrap(Guid value) => new(value);

    protected override Guid Unwrap(TeamId id) => id.Value;
}
