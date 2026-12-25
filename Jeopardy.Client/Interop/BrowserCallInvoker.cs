using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Grpc.Core;

namespace Jeopardy.Client.Interop;

/// <summary>
/// gRPC transport over the browser's WebSocket using GrpcWebSocketBridge's server protocol.
/// Subs out Grpc.Net.Client which can't be used because it needs sockets that NetWasm doesn't have in a browser.
/// Only supports duplex calls (what the streaming hub uses).
/// </summary>
public sealed class BrowserCallInvoker(string origin) : CallInvoker, IDisposable
{
    private event Action? Disposing;

    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options)
    {
        var call = new WebSocketCall<TRequest, TResponse>("ws" + origin["http".Length..] + method.FullName, method, options.Headers ?? []);
        Disposing += call.Dispose;
        return new(
            requestStream: call,
            responseStream: call,
            responseHeadersAsync: call.Headers,
            getStatusFunc: call.GetStatus,
            getTrailersFunc: call.GetTrailers,
            disposeAction: call.Dispose);
    }

    /// <summary>Close the sockets of all calls.</summary>
    public void Dispose() => Disposing?.Invoke();

    public override TResponse BlockingUnaryCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();

    public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();

    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
}

/// <summary>
/// Duplex call on its own WebSocket. Both sides send frames with a kind byte, big-endian length, and a body.
/// Headers come in the first metadata frame, and the second one has the trailers.
/// When a call fails before it starts, the first frame has the trailers as well.
/// </summary>
internal sealed class WebSocketCall<TRequest, TResponse> : IClientStreamWriter<TRequest>, IAsyncStreamReader<TResponse>, IDisposable
{
    private const byte MessageFrame = 0;
    private const byte MetadataFrame = 0x80;
    private const int FrameHeaderLength = 5;
    private const string StatusKey = "grpc-status";

    private readonly Method<TRequest, TResponse> method;
    private readonly JSObject socket;
    private readonly JSSubscription[] subscriptions;
    private readonly TaskCompletionSource<Metadata> headers = new();
    private readonly Channel<TResponse> responses = Channel.CreateUnbounded<TResponse>();
    private Metadata? trailers;
    private byte[] unread = [];
    private bool disposed;

    public WebSocketCall(string url, Method<TRequest, TResponse> method, Metadata requestHeaders)
    {
        this.method = method;
        socket = BrowserJs.OpenSocket(url, "cs-grpc-bridge-v1");
        var opening = Frame(MetadataFrame, WriteMetadata(requestHeaders));
        subscriptions =
        [
            BrowserJs.OnOpen(socket, () => BrowserJs.Send(socket, opening)),
            BrowserJs.OnMessage(socket, Received),
            BrowserJs.OnClose(socket, Closed),
        ];
    }

    public Task<Metadata> Headers => headers.Task;

    public WriteOptions? WriteOptions { get; set; }

    public TResponse Current { get; private set; } = default!;

    public Metadata GetTrailers() => trailers ?? [];

    public Status GetStatus() =>
        int.TryParse(trailers?.GetValue(StatusKey), CultureInfo.InvariantCulture, out var code)
            ? new Status((StatusCode)code, trailers?.GetValue("grpc-message") ?? "")
            : new Status(StatusCode.Unavailable, "The connection closed.");

    public Task WriteAsync(TRequest message)
    {
        var context = new BufferedSerializationContext();
        method.RequestMarshaller.ContextualSerializer(message, context);
        Send(Frame(MessageFrame, context.ToArray()));
        return Task.CompletedTask;
    }

    public Task CompleteAsync()
    {
        Send(Frame(MetadataFrame, []));
        return Task.CompletedTask;
    }

    public async Task<bool> MoveNext(CancellationToken cancellationToken)
    {
        if (await responses.Reader.WaitToReadAsync(cancellationToken) && responses.Reader.TryRead(out var next))
        {
            Current = next;
            return true;
        }

        if (trailers is not null && GetStatus() is { StatusCode: not StatusCode.OK } error) throw new RpcException(error, trailers);
        return false;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var subscription in subscriptions) subscription.Dispose();
        BrowserJs.Close(socket);
        socket.Dispose();
        Closed();
    }

    private void Send(byte[] frame)
    {
        if (!disposed) BrowserJs.Send(socket, frame);
    }

    private void Received(byte[] data)
    {
        unread = [.. unread, .. data];
        while (unread.Length >= FrameHeaderLength)
        {
            var end = FrameHeaderLength + BinaryPrimitives.ReadInt32BigEndian(unread.AsSpan(1));
            if (unread.Length < end) return;
            var kind = unread[0];
            var body = unread[FrameHeaderLength..end];
            unread = unread[end..];
            ReceivedFrame(kind, body);
        }
    }

    private void ReceivedFrame(byte kind, byte[] body)
    {
        if (kind != MetadataFrame)
        {
            _ = responses.Writer.TryWrite(method.ResponseMarshaller.ContextualDeserializer(new BufferedDeserializationContext(body)));
            return;
        }

        var metadata = ReadMetadata(body);
        var isFirst = headers.TrySetResult(metadata);
        if (isFirst && metadata.GetValue(StatusKey) is null) return;

        // The bridge sends an empty trailers frame after a call that failed before its headers were sent, so need to keep the first.
        trailers ??= metadata;
        _ = responses.Writer.TryComplete();
    }

    private void Closed()
    {
        _ = headers.TrySetException(new RpcException(new Status(StatusCode.Unavailable, "The server didn't answer.")));
        _ = responses.Writer.TryComplete();
    }

    private static byte[] WriteMetadata(Metadata metadata)
    {
        var text = new StringBuilder();
        foreach (var entry in metadata) _ = text.Append(entry.Key).Append(": ").Append(entry.Value).Append("\r\n");
        return Encoding.ASCII.GetBytes(text.ToString());
    }

    private static Metadata ReadMetadata(byte[] body)
    {
        var metadata = new Metadata();
        foreach (var line in Encoding.ASCII.GetString(body).Split("\r\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = line.IndexOf(':');
            // Metadata takes binary values (keys end in "-bin") as bytes. Unused by the game currently.
            if (colon > 0 && !line[..colon].EndsWith("-bin", StringComparison.Ordinal)) metadata.Add(line[..colon], line[(colon + 1)..].Trim());
        }

        return metadata;
    }

    private static byte[] Frame(byte kind, byte[] body)
    {
        var frame = new byte[FrameHeaderLength + body.Length];
        frame[0] = kind;
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), body.Length);
        body.CopyTo(frame, FrameHeaderLength);
        return frame;
    }
}

internal sealed class BufferedSerializationContext : SerializationContext
{
    private readonly ArrayBufferWriter<byte> buffer = new();

    public byte[] ToArray() => buffer.WrittenSpan.ToArray();

    public override IBufferWriter<byte> GetBufferWriter() => buffer;

    public override void SetPayloadLength(int payloadLength)
    {
    }

    public override void Complete()
    {
    }

    public override void Complete(byte[] payload) => buffer.Write(payload);
}

internal sealed class BufferedDeserializationContext(byte[] payload) : DeserializationContext
{
    public override int PayloadLength => payload.Length;

    public override byte[] PayloadAsNewBuffer() => payload;

    public override ReadOnlySequence<byte> PayloadAsReadOnlySequence() => new(payload);
}
