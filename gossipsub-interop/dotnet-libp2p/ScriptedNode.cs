using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Multiformats.Address;
using Nethermind.Libp2p.Core.Discovery;
using Nethermind.Libp2p.Protocols.Pubsub;

namespace GossipsubInterop;

sealed class ScriptedNode
{
    private readonly int nodeId;
    private readonly Stopwatch elapsed;
    private readonly PubsubRouter router;
    private readonly IPeerStore peerStore;
    private readonly ConcurrentDictionary<string, TimeSpan> validationDelays = new();

    public ScriptedNode(int nodeId, Stopwatch elapsed, PubsubRouter router, IPeerStore peerStore)
    {
        this.nodeId = nodeId;
        this.elapsed = elapsed;
        this.router = router;
        this.peerStore = peerStore;

        // Mocks validation work by accepting messages after the topic's delay.
        router.OnDeferredMessage = async (_, message) =>
        {
            await Task.Delay(validationDelays[message.Topic]);
            router.CompleteValidation(message, MessageValidity.Accepted);
        };
        router.VerifyMessage = (_, message) =>
            validationDelays.ContainsKey(message.Topic) ? MessageValidity.Deferred : MessageValidity.Accepted;
    }

    public async Task RunAsync(ScriptInstruction instruction)
    {
        switch (instruction)
        {
            case InitGossipSub:
                // Applied before the router was created.
                break;
            case Connect connect:
                foreach (int target in connect.ConnectTo)
                {
                    IPAddress[] addresses = Dns.GetHostAddresses($"node{target}", AddressFamily.InterNetwork);
                    // The router dials discovered peers and opens the pubsub stream.
                    peerStore.Discover([Multiaddress.Decode($"/ip4/{addresses[0]}/tcp/9000/p2p/{NodeIdentity.Create(target).PeerId}")]);
                }
                break;
            case IfNodeIDEquals ifNodeIdEquals:
                if (ifNodeIdEquals.NodeID == nodeId)
                {
                    await RunAsync(ifNodeIdEquals.Instruction);
                }
                break;
            case WaitUntil waitUntil:
                TimeSpan wait = TimeSpan.FromSeconds(waitUntil.ElapsedSeconds) - elapsed.Elapsed;
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait);
                }
                break;
            case Publish publish:
                byte[] message = new byte[publish.MessageSizeBytes];
                BinaryPrimitives.WriteUInt64BigEndian(message, publish.MessageID);
                router.Publish(publish.TopicID, message);
                break;
            case SubscribeToTopic subscribe:
                router.GetTopic(subscribe.TopicID);
                break;
            case SetTopicValidationDelay setDelay:
                validationDelays[setDelay.TopicID] = TimeSpan.FromSeconds(setDelay.DelaySeconds);
                break;
        }
    }
}
