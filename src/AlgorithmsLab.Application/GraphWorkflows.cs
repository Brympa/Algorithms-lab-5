using AlgorithmsLab.Domain;

namespace AlgorithmsLab.Application;

public enum TraversalMethod
{
    Bfs,
    Dfs
}

public enum MstMethod
{
    Prim,
    Kruskal
}

public enum ShortestPathMethod
{
    Dijkstra,
    BellmanFord
}

public sealed class GraphWorkflows
{
    public TraversalResult RunTraversal(
        Graph graph,
        int startNodeId,
        TraversalMethod method,
        Action<GraphStep> report,
        CancellationToken token = default) =>
        method switch
        {
            TraversalMethod.Bfs => TraversalAlgorithms.RunBfs(graph, startNodeId, report, token),
            TraversalMethod.Dfs => TraversalAlgorithms.RunDfs(graph, startNodeId, report, token),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

    public MaxFlowResult RunMaxFlow(
        Graph graph,
        int sourceId,
        int sinkId,
        Action<GraphStep> report,
        CancellationToken token = default) =>
        MaxFlowAlgorithms.RunEdmondsKarp(graph, sourceId, sinkId, report, token);

    public MstResult RunMst(
        Graph graph,
        int startNodeId,
        MstMethod method,
        Action<GraphStep> report,
        CancellationToken token = default) =>
        method switch
        {
            MstMethod.Prim => MstAlgorithms.RunPrim(graph, startNodeId, report, token),
            MstMethod.Kruskal => MstAlgorithms.RunKruskal(graph, report, token),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

    public ShortestPathResult RunShortestPath(
        Graph graph,
        int startId,
        int targetId,
        ShortestPathMethod method,
        Action<GraphStep> report,
        CancellationToken token = default) =>
        method switch
        {
            ShortestPathMethod.Dijkstra => ShortestPathAlgorithms.RunDijkstra(graph, startId, targetId, report, token),
            ShortestPathMethod.BellmanFord => ShortestPathAlgorithms.RunBellmanFord(graph, startId, targetId, report, token),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };
}
