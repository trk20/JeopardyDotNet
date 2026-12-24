using System.Buffers;
using System.Reflection;
using Grpc.Core;
using MagicOnion.Serialization;
using MessagePack;

namespace Jeopardy.Client.Interop;

/// <summary>
/// Serializer that only reads messages from spans. 
/// MagicOnion's default serializer would also read from sequences, 
/// which would make the download bigger because it would create a reader version for each.
/// </summary>
internal sealed class SpanMessagePackSerializer(MessagePackSerializerOptions options) : IMagicOnionSerializerProvider, IMagicOnionSerializer
{
    public IMagicOnionSerializer Create(MethodType methodType, MethodInfo? methodInfo) => this;

    public void Serialize<T>(IBufferWriter<byte> writer, in T value) => MessagePackSerializer.Serialize(writer, value, options);

    public T Deserialize<T>(in ReadOnlySequence<byte> bytes) =>
        MessagePackSerializer.Deserialize<T>(bytes.IsSingleSegment ? bytes.FirstSpan : bytes.ToArray(), options)!;
}
