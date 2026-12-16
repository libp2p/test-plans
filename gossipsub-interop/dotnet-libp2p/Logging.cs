using System.Buffers;
using System.Buffers.Binary;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nethermind.Libp2p.Core;
using Nethermind.Libp2p.Protocols;
using Nethermind.Libp2p.Protocols.Pubsub.Dto;

namespace GossipsubInterop;

// Newline-delimited JSON events on stdout, as described in test-specs/implementation.md.
static class StdoutLog
{
    private static readonly Stream Stdout = Console.OpenStandardOutput();
    private static readonly Lock WriteLock = new();

    public static void Write(string msg, params (string Key, object Value)[] fields)
    {
        ArrayBufferWriter<byte> buffer = new();
        using (Utf8JsonWriter json = new(buffer))
        {
            json.WriteStartObject();
            json.WriteString("time", DateTime.UtcNow.ToString("o"));
            json.WriteString("level", "INFO");
            json.WriteString("msg", msg);
            foreach ((string key, object value) in fields)
            {
                if (value is int number)
                {
                    json.WriteNumber(key, number);
                }
                else
                {
                    json.WriteString(key, value.ToString());
                }
            }
            json.WriteEndObject();
        }

        lock (WriteLock)
        {
            Stdout.Write(buffer.WrittenSpan);
            Stdout.WriteByte((byte)'\n');
            Stdout.Flush();
        }
    }
}

// dotnet-libp2p has no tracer hook for received RPCs, so this reads the RPC that each pubsub
// protocol handler logs at trace level when it reads one from a peer. That covers every copy of a
// message, including duplicates, before deduplication, like the go node's RECV_RPC tracer.
sealed class ReceivedMessageLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) =>
        typeof(PubsubProtocol).Assembly.GetType(categoryName)?.IsAssignableTo(typeof(PubsubProtocol)) == true
            ? new ReceivedMessageLogger()
            : NullLogger.Instance;

    public void Dispose() { }

    private sealed class ReceivedMessageLogger : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Trace;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (state is not IReadOnlyList<KeyValuePair<string, object?>> values)
            {
                return;
            }

            PeerId? from = null;
            Rpc? rpc = null;
            string? format = null;
            foreach (KeyValuePair<string, object?> value in values)
            {
                switch (value.Value)
                {
                    case PeerId peerId:
                        from = peerId;
                        break;
                    case Rpc received:
                        rpc = received;
                        break;
                    case string text when value.Key == "{OriginalFormat}":
                        format = text;
                        break;
                }
            }
            if (from is null || rpc is null || format?.StartsWith("Received message", StringComparison.Ordinal) != true)
            {
                return;
            }

            foreach (Message message in rpc.Publish)
            {
                if (message.Data.Length < 8)
                {
                    continue;
                }
                StdoutLog.Write("Received Message",
                    ("from", from),
                    ("topic", message.Topic),
                    ("id", BinaryPrimitives.ReadUInt64BigEndian(message.Data.Span).ToString()));
            }
        }
    }
}
