using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Multiformats.Address;
using Nethermind.Libp2p;
using Nethermind.Libp2p.Core;
using Nethermind.Libp2p.Core.Discovery;
using Nethermind.Libp2p.Protocols;
using Nethermind.Libp2p.Protocols.Pubsub;
using GossipsubInterop;

Stopwatch elapsed = Stopwatch.StartNew();

int paramsIndex = Array.IndexOf(args, "--params");
if (paramsIndex < 0 || paramsIndex + 1 >= args.Length)
{
    Console.Error.WriteLine("Usage: --params <params.json>");
    return 1;
}
ExperimentParams experiment = ExperimentParams.Load(args[paramsIndex + 1]);

string hostname = Dns.GetHostName();
int nodeId = int.Parse(hostname.AsSpan("node".Length));

PubsubSettings settings = NodeSettings.Create(FindGossipSubParams(experiment.Script, nodeId));

await using ServiceProvider services = new ServiceCollection()
    .AddSingleton(settings)
    .AddPubsub()
    .AddLibp2p<NoiseOnlyBuilder>(builder => ((ILibp2pPeerFactoryBuilder)builder).WithPubsub())
    .AddLogging(builder => builder
        .SetMinimumLevel(LogLevel.Warning)
        .AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace)
        .AddProvider(new ReceivedMessageLoggerProvider())
        .AddFilter<ReceivedMessageLoggerProvider>(null, LogLevel.Trace))
    .BuildServiceProvider();

await using ILocalPeer peer = services.GetRequiredService<IPeerFactory>().Create(NodeIdentity.Create(nodeId));
await peer.StartListenAsync([Multiaddress.Decode("/ip4/0.0.0.0/tcp/9000")]);

PubsubRouter router = services.GetRequiredService<PubsubRouter>();
ScriptedNode node = new(nodeId, elapsed, router, services.GetRequiredService<IPeerStore>());
await router.StartAsync(peer);

StdoutLog.Write("PeerID", ("id", peer.Identity.PeerId.ToString()), ("node_id", nodeId));

foreach (ScriptInstruction instruction in experiment.Script)
{
    await node.RunAsync(instruction);
}
return 0;

static GossipSubParams? FindGossipSubParams(IEnumerable<ScriptInstruction> script, int nodeId)
{
    foreach (ScriptInstruction instruction in script)
    {
        switch (instruction)
        {
            case InitGossipSub init:
                return init.GossipSubParams;
            case IfNodeIDEquals { NodeID: int id, Instruction: InitGossipSub init } when id == nodeId:
                return init.GossipSubParams;
        }
    }
    return null;
}

// Noise and yamux over TCP, like the rust and jvm nodes. The default stack also offers TLS.
sealed class NoiseOnlyBuilder(IServiceProvider provider) : Libp2pPeerFactoryBuilder(provider)
{
    protected override ProtocolRef[] Encryption() => [Get<NoiseProtocol>()];
}

static class NodeIdentity
{
    // The little-endian node ID in a zeroed 32-byte ed25519 seed, as in test-specs/implementation.md.
    public static Identity Create(int nodeId)
    {
        byte[] seed = new byte[32];
        BinaryPrimitives.WriteInt32LittleEndian(seed, nodeId);
        return new Identity(seed);
    }
}
