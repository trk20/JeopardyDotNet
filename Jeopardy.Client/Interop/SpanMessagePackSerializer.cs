using System.Buffers;
using System.Reflection;
using Grpc.Core;
using MagicOnion.Serialization;
using MessagePack;

namespace Jeopardy.Client.Interop;

/// <summary>
/// Serializer that only reads messages from spans. 
/// MagicOnion's default serializer also reads from sequences, 
/// which makes the download bigger because it creates a version of each message's reader for each.
/// </summary>
internal sealed class SpanMessagePackSerializer(MessagePackSerializerOptions options) : IMagicOnionSerializerProvider, IMagicOnionSerializer
{
    public IMagicOnionSerializer Create(MethodType methodType, MethodInfo? methodInfo) => this;

    public void Serialize<T>(IBufferWriter<byte> writer, in T value) => MessagePackSerializer.Serialize(writer, value, options);

    public T Deserialize<T>(in ReadOnlySequence<byte> bytes) =>
        MessagePackSerializer.Deserialize<T>(bytes.IsSingleSegment ? bytes.FirstSpan : bytes.ToArray(), options)!;
}
