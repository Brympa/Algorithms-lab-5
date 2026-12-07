namespace AlgorithmsLab.Domain;

public sealed record MstResult(
    Graph SpanningTree,
    double TotalWeight,
    IReadOnlyList<int> SelectedEdgeIds,
    bool IsConnected);

public static class MstAlgorithms
{
    public static MstResult RunPrim(
        Graph graph,
        int startNodeId,
        Action<GraphStep> report,
        CancellationToken token = default)
    {
        if (graph.Nodes.Count == 0)
            throw new InvalidOperationException("Граф не содержит вершин.");
        if (graph.FindNode(startNodeId) is null)
            startNodeId = graph.Nodes[0].Id;

        var undirectedView = BuildUndirectedEdges(graph);
        var inTree = new HashSet<int> { startNodeId };
        var selectedEdges = new List<GraphEdge>();
        var selectedIds = new HashSet<int>();
        var rejectedIds = new HashSet<int>();
        var totalWeight = 0d;

        GraphSnapshot BuildSnapshot(
            int? currentNodeId = null,
            int? inspectingEdgeId = null,
            EdgeVisualState? inspectState = null,
            IReadOnlyList<string>? frontierInfo = null)
        {
            var nodeStates = new Dictionary<int, NodeVisualState>();
            var nodeBadges = new Dictionary<int, string>();
            foreach (var node in graph.Nodes)
            {
                if (node.Id == currentNodeId)
                    nodeStates[node.Id] = NodeVisualState.Current;
                else if (inTree.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.InTree;
                else
                    nodeStates[node.Id] = NodeVisualState.Default;

                if (inTree.Contains(node.Id))
                    nodeBadges[node.Id] = node.Id == startNodeId ? "Старт · в остове" : "в остове";
            }

            var edgeStates = new Dictionary<int, EdgeVisualState>();
            foreach (var edge in graph.Edges)
            {
                if (inspectingEdgeId == edge.Id && inspectState is { } st)
                    edgeStates[edge.Id] = st;
                else if (selectedIds.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.InTree;
                else if (rejectedIds.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.Rejected;
                else
                    edgeStates[edge.Id] = EdgeVisualState.Default;
            }

            return new GraphSnapshot(
                nodeStates,
                nodeBadges,
                edgeStates,
                AuxiliaryTitle: "Рёбра разреза (кандидаты Прима)",
                AuxiliaryItems: frontierInfo ?? ["Ожидаем выбора рёбер"],
                MetricLabel: "Вес остова / рёбер",
                MetricValue: $"{Graph.FormatWeight(totalWeight)} · ({selectedEdges.Count}/{Math.Max(0, graph.Nodes.Count - 1)})");
        }

        token.ThrowIfCancellationRequested();
        report(new GraphStep(
            GraphStepKind.Start,
            "Инициализация алгоритма Прима",
            $"Начинаем построение минимального остовного дерева (Прим) из вершины {graph.LabelOf(startNodeId)}. Включаем {graph.LabelOf(startNodeId)} в остов.",
            BuildSnapshot(currentNodeId: startNodeId)));

        while (inTree.Count < graph.Nodes.Count)
        {
            token.ThrowIfCancellationRequested();

            var candidates = undirectedView
                .Where(e => !selectedIds.Contains(e.Id) &&
                            (inTree.Contains(e.FromId) ^ inTree.Contains(e.ToId)))
                .OrderBy(e => e.Weight)
                .ThenBy(e => graph.LabelOf(e.FromId), StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => graph.LabelOf(e.ToId), StringComparer.OrdinalIgnoreCase)
                .ToList();

            // Отмечаем рёбра, оба конца которых уже внутри остова.
            foreach (var edge in undirectedView)
            {
                if (!selectedIds.Contains(edge.Id) && inTree.Contains(edge.FromId) && inTree.Contains(edge.ToId))
                    rejectedIds.Add(edge.Id);
            }

            if (candidates.Count == 0)
            {
                // Несвязный граф: переходим к следующей непосещённой компоненте для построения остовного леса.
                var nextComponent = graph.Nodes.First(n => !inTree.Contains(n.Id));
                inTree.Add(nextComponent.Id);
                report(new GraphStep(
                    GraphStepKind.Phase,
                    $"Новая компонента связности · {nextComponent.Label}",
                    $"Граф несвязный: из текущего остова нет рёбер к оставшимся вершинам. Начинаем новую компоненту остовного леса с вершины {nextComponent.Label}.",
                    BuildSnapshot(currentNodeId: nextComponent.Id, frontierInfo: ["Переход к следующей компоненте"])));
                continue;
            }

            var candidateLabels = candidates
                .Take(6)
                .Select(e => $"{graph.LabelOf(e.FromId)}–{graph.LabelOf(e.ToId)} ({Graph.FormatWeight(e.Weight)})")
                .ToArray();

            var best = candidates[0];
            var newNodeId = inTree.Contains(best.FromId) ? best.ToId : best.FromId;
            var oldNodeId = inTree.Contains(best.FromId) ? best.FromId : best.ToId;

            report(new GraphStep(
                GraphStepKind.Inspect,
                $"Выбор минимального ребра разреза",
                $"Среди {candidates.Count} рёбер, выходящих из остова, минимальным является ребро {graph.LabelOf(oldNodeId)}–{graph.LabelOf(newNodeId)} весом {Graph.FormatWeight(best.Weight)}.",
                BuildSnapshot(currentNodeId: oldNodeId, inspectingEdgeId: best.Id, inspectState: EdgeVisualState.Inspecting, frontierInfo: candidateLabels)));

            selectedEdges.Add(best);
            selectedIds.Add(best.Id);
            inTree.Add(newNodeId);
            totalWeight += best.Weight;

            report(new GraphStep(
                GraphStepKind.Select,
                $"Добавление вершины {graph.LabelOf(newNodeId)} в остов",
                $"Включаем ребро {graph.LabelOf(oldNodeId)}–{graph.LabelOf(newNodeId)} (вес {Graph.FormatWeight(best.Weight)}) и вершину {graph.LabelOf(newNodeId)} в остов. Суммарный вес: {Graph.FormatWeight(totalWeight)}.",
                BuildSnapshot(currentNodeId: newNodeId, frontierInfo: candidateLabels)));
        }

        // Остальные рёбра не вошли в остов.
        foreach (var edge in graph.Edges)
        {
            if (!selectedIds.Contains(edge.Id))
                rejectedIds.Add(edge.Id);
        }

        var isConnected = selectedEdges.Count == Math.Max(0, graph.Nodes.Count - 1);
        var treeGraph = BuildSpanningTreeGraph(graph, selectedEdges);
        var edgeSummary = selectedEdges
            .Select(e => $"{graph.LabelOf(e.FromId)}–{graph.LabelOf(e.ToId)} ({Graph.FormatWeight(e.Weight)})")
            .ToArray();

        report(new GraphStep(
            GraphStepKind.Complete,
            isConnected ? "Минимальное остовное дерево построено" : "Построен минимальный остовный лес",
            isConnected
                ? $"Алгоритм Прима завершён. Выбрано рёбер: {selectedEdges.Count}, суммарный вес МОД: {Graph.FormatWeight(totalWeight)}."
                : $"Граф оказался несвязным. Построен минимальный остовный лес из {selectedEdges.Count} рёбер суммарным весом {Graph.FormatWeight(totalWeight)}.",
            BuildSnapshot(frontierInfo: edgeSummary.Length > 0 ? edgeSummary : ["Рёбер нет"])));

        return new MstResult(treeGraph, totalWeight, selectedEdges.Select(e => e.Id).ToArray(), isConnected);
    }

    public static MstResult RunKruskal(
        Graph graph,
        Action<GraphStep> report,
        CancellationToken token = default)
    {
        if (graph.Nodes.Count == 0)
            throw new InvalidOperationException("Граф не содержит вершин.");

        var sortedEdges = BuildUndirectedEdges(graph)
            .OrderBy(e => e.Weight)
            .ThenBy(e => graph.LabelOf(e.FromId), StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => graph.LabelOf(e.ToId), StringComparer.OrdinalIgnoreCase)
            .ToList();

        var parent = graph.Nodes.ToDictionary(n => n.Id, n => n.Id);
        var compNumber = new Dictionary<int, int>();
        for (var i = 0; i < graph.Nodes.Count; i++)
            compNumber[graph.Nodes[i].Id] = i + 1;

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        void Union(int a, int b)
        {
            var ra = Find(a);
            var rb = Find(b);
            if (ra == rb)
                return;

            var keep = Math.Min(compNumber[ra], compNumber[rb]);
            parent[rb] = ra;
            compNumber[ra] = keep;
        }

        var selectedEdges = new List<GraphEdge>();
        var selectedIds = new HashSet<int>();
        var rejectedIds = new HashSet<int>();
        var connectedNodes = new HashSet<int>();
        var totalWeight = 0d;

        GraphSnapshot BuildSnapshot(int? inspectingEdgeId = null, EdgeVisualState? inspectState = null, int cursor = 0)
        {
            var nodeStates = new Dictionary<int, NodeVisualState>();
            var nodeBadges = new Dictionary<int, string>();
            foreach (var node in graph.Nodes)
            {
                nodeStates[node.Id] = connectedNodes.Contains(node.Id)
                    ? NodeVisualState.InTree
                    : NodeVisualState.Default;
                var root = Find(node.Id);
                nodeBadges[node.Id] = $"C{compNumber[root]}";
            }

            if (inspectingEdgeId is { } activeId && graph.Edges.FirstOrDefault(e => e.Id == activeId) is { } activeEdge)
            {
                nodeStates[activeEdge.FromId] = NodeVisualState.Current;
                nodeStates[activeEdge.ToId] = NodeVisualState.Current;
            }

            var edgeStates = new Dictionary<int, EdgeVisualState>();
            foreach (var edge in graph.Edges)
            {
                if (inspectingEdgeId == edge.Id && inspectState is { } st)
                    edgeStates[edge.Id] = st;
                else if (selectedIds.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.InTree;
                else if (rejectedIds.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.Rejected;
                else
                    edgeStates[edge.Id] = EdgeVisualState.Default;
            }

            var remaining = sortedEdges
                .Skip(cursor)
                .Take(6)
                .Select(e => $"{graph.LabelOf(e.FromId)}–{graph.LabelOf(e.ToId)} ({Graph.FormatWeight(e.Weight)})")
                .ToArray();

            return new GraphSnapshot(
                nodeStates,
                nodeBadges,
                edgeStates,
                AuxiliaryTitle: "Отсортированные рёбра (Крускал)",
                AuxiliaryItems: remaining.Length > 0 ? remaining : ["Все рёбра рассмотрены"],
                MetricLabel: "Вес остова / рёбер",
                MetricValue: $"{Graph.FormatWeight(totalWeight)} · ({selectedEdges.Count}/{Math.Max(0, graph.Nodes.Count - 1)})");
        }

        token.ThrowIfCancellationRequested();
        report(new GraphStep(
            GraphStepKind.Start,
            "Сортировка рёбер по возрастанию веса",
            $"Алгоритм Крускала: отсортировано {sortedEdges.Count} рёбер. Каждая из {graph.Nodes.Count} вершин изначально образует отдельную компоненту связности C1..C{graph.Nodes.Count}.",
            BuildSnapshot(cursor: 0)));

        var targetCount = Math.Max(0, graph.Nodes.Count - 1);
        for (var i = 0; i < sortedEdges.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var edge = sortedEdges[i];
            var uLabel = graph.LabelOf(edge.FromId);
            var vLabel = graph.LabelOf(edge.ToId);
            var w = Graph.FormatWeight(edge.Weight);

            if (selectedEdges.Count >= targetCount)
            {
                rejectedIds.Add(edge.Id);
                continue;
            }

            var ru = Find(edge.FromId);
            var rv = Find(edge.ToId);

            report(new GraphStep(
                GraphStepKind.Inspect,
                $"Проверка ребра {uLabel}–{vLabel} (вес {w})",
                $"Проверяем компоненты концов: {uLabel} ∈ C{compNumber[ru]}, {vLabel} ∈ C{compNumber[rv]}.",
                BuildSnapshot(inspectingEdgeId: edge.Id, inspectState: EdgeVisualState.Inspecting, cursor: i)));

            if (ru != rv)
            {
                Union(ru, rv);
                selectedEdges.Add(edge);
                selectedIds.Add(edge.Id);
                connectedNodes.Add(edge.FromId);
                connectedNodes.Add(edge.ToId);
                totalWeight += edge.Weight;

                report(new GraphStep(
                    GraphStepKind.Select,
                    $"Добавлено ребро {uLabel}–{vLabel}",
                    $"Компоненты различны — цикла не возникает. Добавляем ребро {uLabel}–{vLabel} (вес {w}) в остов и объединяем компоненты в C{compNumber[Find(edge.FromId)]}.",
                    BuildSnapshot(cursor: i + 1)));

                if (selectedEdges.Count == targetCount)
                    break;
            }
            else
            {
                rejectedIds.Add(edge.Id);
                report(new GraphStep(
                    GraphStepKind.Reject,
                    $"Отклонено ребро {uLabel}–{vLabel} (цикл)",
                    $"Обе вершины {uLabel} и {vLabel} уже принадлежат компоненте C{compNumber[ru]}. Добавление ребра создаст цикл — отклоняем.",
                    BuildSnapshot(inspectingEdgeId: edge.Id, inspectState: EdgeVisualState.Rejected, cursor: i + 1)));
            }
        }

        foreach (var edge in graph.Edges)
        {
            if (!selectedIds.Contains(edge.Id))
                rejectedIds.Add(edge.Id);
        }

        var isConnected = selectedEdges.Count == targetCount;
        var treeGraph = BuildSpanningTreeGraph(graph, selectedEdges);
        var edgeSummary = selectedEdges
            .Select(e => $"{graph.LabelOf(e.FromId)}–{graph.LabelOf(e.ToId)} ({Graph.FormatWeight(e.Weight)})")
            .ToArray();

        report(new GraphStep(
            GraphStepKind.Complete,
            isConnected ? "Минимальное остовное дерево построено" : "Построен минимальный остовный лес",
            isConnected
                ? $"Алгоритм Крускала завершён. Выбрано рёбер: {selectedEdges.Count}, суммарный вес МОД: {Graph.FormatWeight(totalWeight)}."
                : $"Граф несвязный. Построен минимальный остовный лес из {selectedEdges.Count} рёбер суммарным весом {Graph.FormatWeight(totalWeight)}.",
            new GraphSnapshot(
                graph.Nodes.ToDictionary(n => n.Id, n => connectedNodes.Contains(n.Id) ? NodeVisualState.InTree : NodeVisualState.Default),
                graph.Nodes.ToDictionary(n => n.Id, n => $"C{compNumber[Find(n.Id)]}"),
                graph.Edges.ToDictionary(e => e.Id, e => selectedIds.Contains(e.Id) ? EdgeVisualState.InTree : EdgeVisualState.Rejected),
                AuxiliaryTitle: "Состав остовного дерева",
                AuxiliaryItems: edgeSummary.Length > 0 ? edgeSummary : ["Рёбер нет"],
                MetricLabel: "Вес остова / рёбер",
                MetricValue: $"{Graph.FormatWeight(totalWeight)} · ({selectedEdges.Count}/{targetCount})")));

        return new MstResult(treeGraph, totalWeight, selectedEdges.Select(e => e.Id).ToArray(), isConnected);
    }

    private static List<GraphEdge> BuildUndirectedEdges(Graph graph)
    {
        // Исключаем петли и выбираем минимальный вес при встречных дугах, если граф был ориентированным.
        var bestByPair = new Dictionary<(int, int), GraphEdge>();
        foreach (var edge in graph.Edges)
        {
            if (edge.FromId == edge.ToId)
                continue;

            var key = (Math.Min(edge.FromId, edge.ToId), Math.Max(edge.FromId, edge.ToId));
            if (!bestByPair.TryGetValue(key, out var existing) || edge.Weight < existing.Weight)
                bestByPair[key] = edge;
        }

        return bestByPair.Values.ToList();
    }

    private static Graph BuildSpanningTreeGraph(Graph source, IReadOnlyList<GraphEdge> selectedEdges)
    {
        var tree = new Graph(isDirected: false);
        foreach (var node in source.Nodes)
            tree.AddNodeWithId(node.Id, node.Label, node.X, node.Y);
        foreach (var edge in selectedEdges)
            tree.AddEdgeWithId(edge.Id, edge.FromId, edge.ToId, edge.Weight);
        return tree;
    }
}
