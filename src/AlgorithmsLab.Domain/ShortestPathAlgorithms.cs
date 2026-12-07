namespace AlgorithmsLab.Domain;

public sealed record ShortestPathResult(
    bool Reachable,
    double Distance,
    IReadOnlyList<int> NodePath,
    IReadOnlyList<int> EdgePath,
    bool HasNegativeCycle = false);

public static class ShortestPathAlgorithms
{
    public static ShortestPathResult RunDijkstra(
        Graph graph,
        int startId,
        int targetId,
        Action<GraphStep> report,
        CancellationToken token = default)
    {
        if (graph.FindNode(startId) is null || graph.FindNode(targetId) is null)
            throw new ArgumentException("Выберите начальную и конечную вершины.");
        if (graph.Edges.Any(e => e.Weight < 0))
            throw new InvalidOperationException("Алгоритм Дейкстры требует неотрицательных весов рёбер. Для графа с отрицательными весами выберите алгоритм Беллмана–Форда.");

        var dist = graph.Nodes.ToDictionary(n => n.Id, _ => double.PositiveInfinity);
        var parentNode = new Dictionary<int, int>();
        var parentEdge = new Dictionary<int, int>();
        var settled = new HashSet<int>();
        dist[startId] = 0;

        GraphSnapshot BuildSnapshot(
            int? currentId = null,
            int? inspectingEdgeId = null,
            EdgeVisualState? inspectState = null,
            HashSet<int>? finalNodes = null,
            HashSet<int>? finalEdges = null)
        {
            var nodeStates = new Dictionary<int, NodeVisualState>();
            var nodeBadges = new Dictionary<int, string>();
            foreach (var node in graph.Nodes)
            {
                if (finalNodes is not null && finalNodes.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Path;
                else if (node.Id == currentId)
                    nodeStates[node.Id] = NodeVisualState.Current;
                else if (settled.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Visited;
                else if (!double.IsPositiveInfinity(dist[node.Id]))
                    nodeStates[node.Id] = NodeVisualState.Frontier;
                else if (node.Id == targetId)
                    nodeStates[node.Id] = NodeVisualState.Target;
                else
                    nodeStates[node.Id] = NodeVisualState.Default;

                var prefix = node.Id == startId ? "S · " : node.Id == targetId ? "T · " : "";
                nodeBadges[node.Id] = $"{prefix}d={Graph.FormatWeight(dist[node.Id])}";
            }

            var sptEdges = new HashSet<int>(parentEdge.Values);
            var edgeStates = new Dictionary<int, EdgeVisualState>();
            foreach (var edge in graph.Edges)
            {
                if (finalEdges is not null && finalEdges.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.ShortestPath;
                else if (inspectingEdgeId == edge.Id && inspectState is { } st)
                    edgeStates[edge.Id] = st;
                else if (sptEdges.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.Traversed;
                else
                    edgeStates[edge.Id] = EdgeVisualState.Default;
            }

            var tableItems = graph.Nodes
                .Select(n => $"{n.Label}: {Graph.FormatWeight(dist[n.Id])}")
                .ToArray();

            var metricValue = double.IsPositiveInfinity(dist[targetId])
                ? "∞"
                : Graph.FormatWeight(dist[targetId]);

            return new GraphSnapshot(
                nodeStates,
                nodeBadges,
                edgeStates,
                AuxiliaryTitle: "Таблица текущих расстояний",
                AuxiliaryItems: tableItems,
                MetricLabel: $"Дистанция {graph.LabelOf(startId)} → {graph.LabelOf(targetId)}",
                MetricValue: metricValue);
        }

        token.ThrowIfCancellationRequested();
        report(new GraphStep(
            GraphStepKind.Start,
            "Инициализация алгоритма Дейкстры",
            $"Устанавливаем d({graph.LabelOf(startId)}) = 0, для остальных вершин d = ∞. Ищем кратчайший путь до {graph.LabelOf(targetId)}.",
            BuildSnapshot()));

        while (settled.Count < graph.Nodes.Count)
        {
            token.ThrowIfCancellationRequested();
            var next = graph.Nodes
                .Where(n => !settled.Contains(n.Id) && !double.IsPositiveInfinity(dist[n.Id]))
                .OrderBy(n => dist[n.Id])
                .ThenBy(n => n.Label, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            if (next is null)
                break;

            settled.Add(next.Id);

            report(new GraphStep(
                GraphStepKind.Visit,
                $"Фиксация вершины {next.Label} (d = {Graph.FormatWeight(dist[next.Id])})",
                $"Выбираем непосещённую вершину с минимальным расстоянием: {next.Label} (d = {Graph.FormatWeight(dist[next.Id])}). Это расстояние окончательно.",
                BuildSnapshot(currentId: next.Id)));

            if (next.Id == targetId)
                break;

            foreach (var (edge, neighbor) in graph.OutgoingEdges(next.Id))
            {
                token.ThrowIfCancellationRequested();
                if (settled.Contains(neighbor.Id))
                    continue;

                var candidate = dist[next.Id] + edge.Weight;
                var w = Graph.FormatWeight(edge.Weight);
                var oldStr = Graph.FormatWeight(dist[neighbor.Id]);

                if (candidate + 1e-9 < dist[neighbor.Id])
                {
                    dist[neighbor.Id] = candidate;
                    parentNode[neighbor.Id] = next.Id;
                    parentEdge[neighbor.Id] = edge.Id;

                    report(new GraphStep(
                        GraphStepKind.Update,
                        $"Релаксация {next.Label} → {neighbor.Label}",
                        $"Путь через {next.Label} короче: {Graph.FormatWeight(dist[next.Id])} + {w} = {Graph.FormatWeight(candidate)} < {oldStr}. Обновляем d({neighbor.Label}) = {Graph.FormatWeight(candidate)}.",
                        BuildSnapshot(currentId: next.Id, inspectingEdgeId: edge.Id, inspectState: EdgeVisualState.Inspecting)));
                }
                else
                {
                    report(new GraphStep(
                        GraphStepKind.Inspect,
                        $"Проверка {next.Label} → {neighbor.Label}",
                        $"Ребро весом {w} даёт {Graph.FormatWeight(candidate)} ≥ {oldStr} — улучшение для {neighbor.Label} не требуется.",
                        BuildSnapshot(currentId: next.Id, inspectingEdgeId: edge.Id, inspectState: EdgeVisualState.Rejected)));
                }
            }
        }

        return FinalizeShortestPath(graph, startId, targetId, dist, parentNode, parentEdge, BuildSnapshot, report);
    }

    public static ShortestPathResult RunBellmanFord(
        Graph graph,
        int startId,
        int targetId,
        Action<GraphStep> report,
        CancellationToken token = default)
    {
        if (graph.FindNode(startId) is null || graph.FindNode(targetId) is null)
            throw new ArgumentException("Выберите начальную и конечную вершины.");

        var dist = graph.Nodes.ToDictionary(n => n.Id, _ => double.PositiveInfinity);
        var parentNode = new Dictionary<int, int>();
        var parentEdge = new Dictionary<int, int>();
        dist[startId] = 0;

        // Список направленных переходов (для неориентированного графа — обе стороны).
        var arcs = new List<(GraphEdge Edge, int FromId, int ToId)>();
        foreach (var edge in graph.Edges)
        {
            arcs.Add((edge, edge.FromId, edge.ToId));
            if (!graph.IsDirected && edge.FromId != edge.ToId)
                arcs.Add((edge, edge.ToId, edge.FromId));
        }

        GraphSnapshot BuildSnapshot(
            int? currentId = null,
            int? inspectingEdgeId = null,
            EdgeVisualState? inspectState = null,
            HashSet<int>? finalNodes = null,
            HashSet<int>? finalEdges = null)
        {
            var nodeStates = new Dictionary<int, NodeVisualState>();
            var nodeBadges = new Dictionary<int, string>();
            foreach (var node in graph.Nodes)
            {
                if (finalNodes is not null && finalNodes.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Path;
                else if (node.Id == currentId)
                    nodeStates[node.Id] = NodeVisualState.Current;
                else if (!double.IsPositiveInfinity(dist[node.Id]))
                    nodeStates[node.Id] = NodeVisualState.Frontier;
                else if (node.Id == targetId)
                    nodeStates[node.Id] = NodeVisualState.Target;
                else
                    nodeStates[node.Id] = NodeVisualState.Default;

                var prefix = node.Id == startId ? "S · " : node.Id == targetId ? "T · " : "";
                nodeBadges[node.Id] = $"{prefix}d={Graph.FormatWeight(dist[node.Id])}";
            }

            var sptEdges = new HashSet<int>(parentEdge.Values);
            var edgeStates = new Dictionary<int, EdgeVisualState>();
            foreach (var edge in graph.Edges)
            {
                if (finalEdges is not null && finalEdges.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.ShortestPath;
                else if (inspectingEdgeId == edge.Id && inspectState is { } st)
                    edgeStates[edge.Id] = st;
                else if (sptEdges.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.Traversed;
                else
                    edgeStates[edge.Id] = EdgeVisualState.Default;
            }

            var tableItems = graph.Nodes
                .Select(n => $"{n.Label}: {Graph.FormatWeight(dist[n.Id])}")
                .ToArray();

            var metricValue = double.IsPositiveInfinity(dist[targetId])
                ? "∞"
                : Graph.FormatWeight(dist[targetId]);

            return new GraphSnapshot(
                nodeStates,
                nodeBadges,
                edgeStates,
                AuxiliaryTitle: "Таблица расстояний (Беллман–Форд)",
                AuxiliaryItems: tableItems,
                MetricLabel: $"Дистанция {graph.LabelOf(startId)} → {graph.LabelOf(targetId)}",
                MetricValue: metricValue);
        }

        token.ThrowIfCancellationRequested();
        report(new GraphStep(
            GraphStepKind.Start,
            "Инициализация алгоритма Беллмана–Форда",
            $"Устанавливаем d({graph.LabelOf(startId)}) = 0, для остальных вершин d = ∞. Выполняем до {Math.Max(0, graph.Nodes.Count - 1)} проходов релаксации всех рёбер.",
            BuildSnapshot()));

        var passes = Math.Max(0, graph.Nodes.Count - 1);
        for (var pass = 1; pass <= passes; pass++)
        {
            token.ThrowIfCancellationRequested();
            var updatedAny = false;

            report(new GraphStep(
                GraphStepKind.Phase,
                $"Проход релаксации {pass} из {passes}",
                $"Проверяем все рёбра графа на возможность уменьшить оценки расстояний.",
                BuildSnapshot()));

            foreach (var (edge, u, v) in arcs)
            {
                token.ThrowIfCancellationRequested();
                if (double.IsPositiveInfinity(dist[u]))
                    continue;

                var candidate = dist[u] + edge.Weight;
                if (candidate + 1e-9 < dist[v])
                {
                    var oldStr = Graph.FormatWeight(dist[v]);
                    dist[v] = candidate;
                    parentNode[v] = u;
                    parentEdge[v] = edge.Id;
                    updatedAny = true;

                    report(new GraphStep(
                        GraphStepKind.Update,
                        $"Релаксация {graph.LabelOf(u)} → {graph.LabelOf(v)}",
                        $"Проход {pass}: {Graph.FormatWeight(dist[u])} + {Graph.FormatWeight(edge.Weight)} = {Graph.FormatWeight(candidate)} < {oldStr}. Обновляем d({graph.LabelOf(v)}) = {Graph.FormatWeight(candidate)}.",
                        BuildSnapshot(currentId: v, inspectingEdgeId: edge.Id, inspectState: EdgeVisualState.Inspecting)));
                }
            }

            if (!updatedAny)
            {
                report(new GraphStep(
                    GraphStepKind.Phase,
                    $"Досрочная остановка после прохода {pass}",
                    $"На проходе {pass} ни одно расстояние не изменилось — оптимальные оценки уже достигнуты.",
                    BuildSnapshot()));
                break;
            }
        }

        // Проверка на цикл отрицательного веса.
        foreach (var (edge, u, v) in arcs)
        {
            if (!double.IsPositiveInfinity(dist[u]) && dist[u] + edge.Weight + 1e-9 < dist[v])
            {
                report(new GraphStep(
                    GraphStepKind.Complete,
                    "Обнаружен цикл отрицательного веса",
                    $"Ребро {graph.LabelOf(u)} → {graph.LabelOf(v)} (вес {Graph.FormatWeight(edge.Weight)}) допускает дальнейшее уменьшение расстояния — в графе есть достижимый цикл отрицательного веса, кратчайший путь не определён.",
                    BuildSnapshot(currentId: v, inspectingEdgeId: edge.Id, inspectState: EdgeVisualState.Rejected)));

                return new ShortestPathResult(false, double.NegativeInfinity, [], [], HasNegativeCycle: true);
            }
        }

        return FinalizeShortestPath(graph, startId, targetId, dist, parentNode, parentEdge, BuildSnapshot, report);
    }

    private static ShortestPathResult FinalizeShortestPath(
        Graph graph,
        int startId,
        int targetId,
        Dictionary<int, double> dist,
        Dictionary<int, int> parentNode,
        Dictionary<int, int> parentEdge,
        Func<int?, int?, EdgeVisualState?, HashSet<int>?, HashSet<int>?, GraphSnapshot> buildSnapshot,
        Action<GraphStep> report)
    {
        if (double.IsPositiveInfinity(dist[targetId]))
        {
            report(new GraphStep(
                GraphStepKind.Complete,
                "Путь не существует",
                $"Вершина {graph.LabelOf(targetId)} недостижима из {graph.LabelOf(startId)}.",
                buildSnapshot(null, null, null, null, null)));

            return new ShortestPathResult(false, double.PositiveInfinity, [], []);
        }

        var nodePath = new List<int>();
        var edgePath = new List<int>();
        var cursor = targetId;
        var guard = 0;
        while (cursor != startId && guard++ <= graph.Nodes.Count)
        {
            nodePath.Add(cursor);
            if (!parentNode.TryGetValue(cursor, out var prev) || !parentEdge.TryGetValue(cursor, out var edgeId))
                break;
            edgePath.Add(edgeId);
            cursor = prev;
        }
        nodePath.Add(startId);
        nodePath.Reverse();
        edgePath.Reverse();

        var pathStr = string.Join(" → ", nodePath.Select(graph.LabelOf));
        var finalSnapshot = buildSnapshot(null, null, null, new HashSet<int>(nodePath), new HashSet<int>(edgePath));

        report(new GraphStep(
            GraphStepKind.Complete,
            "Кратчайший путь найден",
            $"Кратчайший путь от {graph.LabelOf(startId)} до {graph.LabelOf(targetId)}: {pathStr}. Суммарная длина пути: {Graph.FormatWeight(dist[targetId])}.",
            finalSnapshot with
            {
                AuxiliaryTitle = "Найденный кратчайший путь",
                AuxiliaryItems = [pathStr, $"Длина пути = {Graph.FormatWeight(dist[targetId])}", $"Рёбер в пути: {edgePath.Count}"]
            }));

        return new ShortestPathResult(true, dist[targetId], nodePath, edgePath);
    }
}
