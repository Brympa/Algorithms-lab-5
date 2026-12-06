namespace AlgorithmsLab.Domain;

public enum GraphStepKind
{
    Start,
    Visit,
    Inspect,
    Update,
    Augment,
    Select,
    Reject,
    Path,
    Phase,
    Complete
}

public enum NodeVisualState
{
    Default,
    Source,
    Target,
    Current,
    Frontier,
    Visited,
    InTree,
    Path,
    MinCutSource,
    MinCutSink
}

public enum EdgeVisualState
{
    Default,
    Inspecting,
    Traversed,
    Augmenting,
    BackwardAugment,
    Saturated,
    InTree,
    Rejected,
    ShortestPath
}

public sealed record GraphSnapshot(
    IReadOnlyDictionary<int, NodeVisualState> NodeStates,
    IReadOnlyDictionary<int, string> NodeBadges,
    IReadOnlyDictionary<int, EdgeVisualState> EdgeStates,
    IReadOnlyDictionary<int, double>? EdgeFlows = null,
    string AuxiliaryTitle = "",
    IReadOnlyList<string>? AuxiliaryItems = null,
    string MetricLabel = "",
    string MetricValue = "")
{
    public static GraphSnapshot Empty { get; } = new(
        new Dictionary<int, NodeVisualState>(),
        new Dictionary<int, string>(),
        new Dictionary<int, EdgeVisualState>());
}

public sealed record GraphStep(
    GraphStepKind Kind,
    string Stage,
    string Message,
    GraphSnapshot Snapshot);
