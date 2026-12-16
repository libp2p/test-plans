using Nethermind.Libp2p.Core;
using Nethermind.Libp2p.Protocols.Pubsub;

namespace GossipsubInterop;

static class NodeSettings
{
    public static PubsubSettings Create(GossipSubParams? p)
    {
        PubsubSettings settings = new()
        {
            // Unsigned messages without an author, like the go and rust nodes.
            DefaultSignaturePolicy = PubsubSettings.SignaturePolicy.StrictNoSign,
            // The message ID is the first 8 bytes of the message.
            GetMessageId = message => new MessageId(message.Data.Span[..8].ToArray()),
            // Matches pubsub.WithMaxMessageSize in the go node.
            MaxRpcBytes = 10 * 1024 * 1024,
        };
        if (p is null)
        {
            return settings;
        }

        if (p.D is int d) settings.Degree = d;
        if (p.Dlo is int dlo) settings.LowestDegree = dlo;
        if (p.Dhi is int dhi) settings.HighestDegree = dhi;
        if (p.Dscore is int dscore) settings.DScore = dscore;
        if (p.Dout is int dout) settings.DOut = dout;
        if (p.HistoryLength is int historyLength) settings.mcache_len = historyLength;
        if (p.HistoryGossip is int historyGossip) settings.mcache_gossip = historyGossip;
        if (p.Dlazy is int dlazy) settings.LazyDegree = dlazy;
        if (p.GossipFactor is double gossipFactor) settings.GossipFactor = gossipFactor;
        if (p.GossipRetransmission is int gossipRetransmission) settings.GossipRetransmission = gossipRetransmission;
        if (p.HeartbeatInterval is double heartbeatInterval) settings.HeartbeatInterval = Milliseconds(heartbeatInterval);
        if (p.FanoutTTL is double fanoutTtl) settings.FanoutTtl = Milliseconds(fanoutTtl);
        if (p.PrunePeers is int prunePeers) settings.PrunePeers = prunePeers;
        if (p.PruneBackoff is double pruneBackoff) settings.PruneBackoff = Milliseconds(pruneBackoff);
        if (p.UnsubscribeBackoff is double unsubscribeBackoff) settings.UnsubscribeBackoff = Milliseconds(unsubscribeBackoff);
        if (p.DirectConnectTicks is int directConnectTicks) settings.DirectConnectPeriod = directConnectTicks * settings.HeartbeatInterval;
        if (p.OpportunisticGraftTicks is int opportunisticGraftTicks) settings.OpportunisticGraftTicks = opportunisticGraftTicks;
        if (p.OpportunisticGraftPeers is int opportunisticGraftPeers) settings.OpportunisticGraftPeers = opportunisticGraftPeers;
        if (p.MaxIHaveLength is int maxIHaveLength) settings.MaxIHaveLength = maxIHaveLength;
        if (p.MaxIHaveMessages is int maxIHaveMessages) settings.MaxIHaveMessages = maxIHaveMessages;
        if (p.MaxIDontWantLength is int maxIDontWantLength) settings.MaxIdontwantLength = maxIDontWantLength;
        if (p.MaxIDontWantMessages is int maxIDontWantMessages) settings.MaxIdontwantMessages = maxIDontWantMessages;
        if (p.IWantFollowupTime is double iwantFollowupTime) settings.IWantFollowupTime = Milliseconds(iwantFollowupTime);
        if (p.IDontWantMessageThreshold is int idontwantThreshold) settings.IdontwantMessageThreshold = idontwantThreshold;
        // A number of heartbeats in go-libp2p-pubsub.
        if (p.IDontWantMessageTTL is int idontwantTtl) settings.IdontwantTtlHeartbeats = idontwantTtl;

        if (p.HeartbeatInitialDelay is not null)
        {
            Console.Error.WriteLine("HeartbeatInitialDelay is not supported by dotnet-libp2p; the first heartbeat runs one HeartbeatInterval after start");
        }
        return settings;
    }

    private static int Milliseconds(double nanoseconds) => (int)(nanoseconds / 1_000_000);
}
