using System.Text.Json;
using System.Text.Json.Serialization;

namespace GossipsubInterop;

// Mirrors script_instruction.py. Partial message instructions are not supported yet.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Connect), "connect")]
[JsonDerivedType(typeof(IfNodeIDEquals), "ifNodeIDEquals")]
[JsonDerivedType(typeof(WaitUntil), "waitUntil")]
[JsonDerivedType(typeof(Publish), "publish")]
[JsonDerivedType(typeof(SubscribeToTopic), "subscribeToTopic")]
[JsonDerivedType(typeof(SetTopicValidationDelay), "setTopicValidationDelay")]
[JsonDerivedType(typeof(InitGossipSub), "initGossipSub")]
public abstract record ScriptInstruction;

public record Connect(int[] ConnectTo) : ScriptInstruction;
public record IfNodeIDEquals(int NodeID, ScriptInstruction Instruction) : ScriptInstruction;
public record WaitUntil(int ElapsedSeconds) : ScriptInstruction;
public record Publish(ulong MessageID, int MessageSizeBytes, string TopicID) : ScriptInstruction;
public record SubscribeToTopic(string TopicID) : ScriptInstruction;
public record SetTopicValidationDelay(string TopicID, double DelaySeconds) : ScriptInstruction;
public record InitGossipSub(GossipSubParams GossipSubParams) : ScriptInstruction;

// go-libp2p-pubsub's GossipSubParams. Durations are in nanoseconds.
public record GossipSubParams(
    int? D, int? Dlo, int? Dhi, int? Dscore, int? Dout,
    int? HistoryLength, int? HistoryGossip, int? Dlazy, double? GossipFactor, int? GossipRetransmission,
    double? HeartbeatInitialDelay, double? HeartbeatInterval,
    double? FanoutTTL, int? PrunePeers, double? PruneBackoff, double? UnsubscribeBackoff,
    int? DirectConnectTicks,
    int? OpportunisticGraftTicks, int? OpportunisticGraftPeers,
    int? MaxIHaveLength, int? MaxIHaveMessages, int? MaxIDontWantLength, int? MaxIDontWantMessages,
    double? IWantFollowupTime, int? IDontWantMessageThreshold, int? IDontWantMessageTTL);

public record ExperimentParams(ScriptInstruction[] Script)
{
    public static ExperimentParams Load(string path) =>
        JsonSerializer.Deserialize<ExperimentParams>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
}
