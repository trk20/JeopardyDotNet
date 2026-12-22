using System;

namespace Jeopardy.Shared;

/// <summary>
/// Marker for a static partial class that Jeopardy.Generators fills with a Serialize and a Read method for each type
/// given, and with the methods for every type those reach.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class JsonProtocolAttribute(params Type[] messages) : Attribute
{
    public Type[] Messages { get; } = messages;
}

/// <summary>
/// Marker for an abstract record that is written as one of the records nested in it. 
/// The discriminator property names which one, as its type name in camelCase.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class JsonUnionAttribute(string discriminator) : Attribute
{
    public string Discriminator { get; } = discriminator;
}
