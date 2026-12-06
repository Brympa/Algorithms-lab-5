namespace AlgorithmsLab.Domain;

public sealed record MaxFlowResult(
    double MaxFlow,
    IReadOnlyDictionary<int, double> EdgeFlows,
    int Iterations,
    IReadOnlyList<int> SourceCutNodeIds);

public static class MaxFlowAlgorithms
{
    private sealed record ResidualStep(GraphEdge Edge, bool IsForward, int FromId, int ToId, double ResidualCapacity);

    public static MaxFlowResult RunEdmondsKarp(
        Graph graph,
        int sourceId,
        int sinkId,
        Action<GraphStep> report,
        CancellationToken token = default)
    {
        if (graph.FindNode(sourceId) is null || graph.FindNode(sinkId) is null)
            throw new ArgumentException("Выберите исток и сток транспортной сети.");
        if (sourceId == sinkId)
            throw new InvalidOperationException("Исток и сток должны быть разными вершинами.");
        if (graph.Edges.Any(e => e.Weight <= 0))
            throw new InvalidOperationException("Пропускная способность всех дуг транспортной сети должна быть строго положительной (> 0).");

        var flows = graph.Edges.ToDictionary(e => e.Id, _ => 0d);
        var totalFlow = 0d;
        var iteration = 0;

        GraphSnapshot BuildSnapshot(
            HashSet<int>? bfsVisited = null,
            int? currentNodeId = null,
            IReadOnlyList<ResidualStep>? activePath = null,
            int? inspectingEdgeId = null,
            bool inspectingBackward = false,
            HashSet<int>? minCutSource = null,
            string auxTitle = "Текущий увеличивающий путь",
            IReadOnlyList<string>? auxItems = null)
        {
            var pathNodes = new HashSet<int>();
            var pathForwardEdges = new HashSet<int>();
            var pathBackwardEdges = new HashSet<int>();
            if (activePath is not null)
            {
                foreach (var step in activePath)
                {
                    pathNodes.Add(step.FromId);
                    pathNodes.Add(step.ToId);
                    if (step.IsForward)
                        pathForwardEdges.Add(step.Edge.Id);
                    else
                        pathBackwardEdges.Add(step.Edge.Id);
                }
            }

            var nodeStates = new Dictionary<int, NodeVisualState>();
            var nodeBadges = new Dictionary<int, string>();
            foreach (var node in graph.Nodes)
            {
                if (minCutSource is not null)
                {
                    nodeStates[node.Id] = minCutSource.Contains(node.Id)
                        ? NodeVisualState.MinCutSource
                        : NodeVisualState.MinCutSink;
                }
                else if (node.Id == currentNodeId)
                    nodeStates[node.Id] = NodeVisualState.Current;
                else if (pathNodes.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Path;
                else if (node.Id == sourceId)
                    nodeStates[node.Id] = NodeVisualState.Source;
                else if (node.Id == sinkId)
                    nodeStates[node.Id] = NodeVisualState.Target;
                else if (bfsVisited is not null && bfsVisited.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Frontier;
                else
                    nodeStates[node.Id] = NodeVisualState.Default;

                if (node.Id == sourceId)
                    nodeBadges[node.Id] = minCutSource is not null ? "S · разрез" : "Исток";
                else if (node.Id == sinkId)
                    nodeBadges[node.Id] = minCutSource is not null ? "T · разрез" : "Сток";
                else if (minCutSource is not null)
                    nodeBadges[node.Id] = minCutSource.Contains(node.Id) ? "S-часть" : "T-часть";
            }

            var edgeStates = new Dictionary<int, EdgeVisualState>();
            foreach (var edge in graph.Edges)
            {
                var saturated = Math.Abs(flows[edge.Id] - edge.Weight) < 1e-9;
                if (inspectingEdgeId == edge.Id)
                    edgeStates[edge.Id] = inspectingBackward ? EdgeVisualState.BackwardAugment : EdgeVisualState.Inspecting;
                else if (pathForwardEdges.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.Augmenting;
                else if (pathBackwardEdges.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.BackwardAugment;
                else if (saturated)
                    edgeStates[edge.Id] = EdgeVisualState.Saturated;
                else if (flows[edge.Id] > 1e-9)
                    edgeStates[edge.Id] = EdgeVisualState.Traversed;
                else
                    edgeStates[edge.Id] = EdgeVisualState.Default;
            }

            return new GraphSnapshot(
                nodeStates,
                nodeBadges,
                edgeStates,
                EdgeFlows: new Dictionary<int, double>(flows),
                AuxiliaryTitle: auxTitle,
                AuxiliaryItems: auxItems ?? ["Потоки обнулены (0 / C)"],
                MetricLabel: "Максимальный поток",
                MetricValue: Graph.FormatWeight(totalFlow));
        }

        IReadOnlyList<ResidualStep> GetResidualMoves(int nodeId)
        {
            var moves = new List<ResidualStep>();
            foreach (var edge in graph.Edges)
            {
                if (edge.FromId == edge.ToId)
                    continue;

                if (graph.IsDirected)
                {
                    if (edge.FromId == nodeId)
                    {
                        var cap = edge.Weight - flows[edge.Id];
                        if (cap > 1e-9)
                            moves.Add(new ResidualStep(edge, true, edge.FromId, edge.ToId, cap));
                    }
                    else if (edge.ToId == nodeId)
                    {
                        var back = flows[edge.Id];
                        if (back > 1e-9)
                            moves.Add(new ResidualStep(edge, false, edge.ToId, edge.FromId, back));
                    }
                }
                else
                {
                    if (edge.FromId == nodeId)
                    {
                        var cap = edge.Weight - flows[edge.Id];
                        if (cap > 1e-9)
                            moves.Add(new ResidualStep(edge, true, edge.FromId, edge.ToId, cap));
                    }
                    else if (edge.ToId == nodeId)
                    {
                        var cap = edge.Weight + flows[edge.Id];
                        if (cap > 1e-9)
                            moves.Add(new ResidualStep(edge, false, edge.ToId, edge.FromId, cap));
                    }
                }
            }

            moves.Sort((a, b) =>
            {
                var forwardOrder = b.IsForward.CompareTo(a.IsForward);
                return forwardOrder != 0
                    ? forwardOrder
                    : string.Compare(graph.LabelOf(a.ToId), graph.LabelOf(b.ToId), StringComparison.OrdinalIgnoreCase);
            });
            return moves;
        }

        token.ThrowIfCancellationRequested();
        report(new GraphStep(
            GraphStepKind.Start,
            "Инициализация транспортной сети",
            $"Запускаем алгоритм Эдмондса–Карпа (Форда–Фалкерсона с поиском кратчайшего увеличивающего пути BFS) от истока {graph.LabelOf(sourceId)} к стоку {graph.LabelOf(sinkId)}. Начальный поток = 0.",
            BuildSnapshot()));

        HashSet<int> lastVisited;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            iteration++;

            var visited = new HashSet<int> { sourceId };
            var parentMove = new Dictionary<int, ResidualStep>();
            var queue = new Queue<int>();
            queue.Enqueue(sourceId);

            report(new GraphStep(
                GraphStepKind.Phase,
                $"Итерация {iteration}: поиск пути в остаточной сети",
                $"Ищем кратчайший увеличивающий путь от {graph.LabelOf(sourceId)} к {graph.LabelOf(sinkId)} по остаточным пропускным способностям.",
                BuildSnapshot(bfsVisited: visited, currentNodeId: sourceId,
                    auxTitle: $"Поиск BFS (итерация {iteration})",
                    auxItems: [$"Очередь: {graph.LabelOf(sourceId)}"])));

            while (queue.Count > 0 && !visited.Contains(sinkId))
            {
                token.ThrowIfCancellationRequested();
                var u = queue.Dequeue();

                foreach (var move in GetResidualMoves(u))
                {
                    if (visited.Contains(move.ToId))
                        continue;

                    visited.Add(move.ToId);
                    parentMove[move.ToId] = move;
                    queue.Enqueue(move.ToId);

                    var dirNote = move.IsForward
                        ? $"прямая дуга {graph.LabelOf(move.FromId)} → {graph.LabelOf(move.ToId)} (остаток {Graph.FormatWeight(move.ResidualCapacity)})"
                        : $"обратная дуга {graph.LabelOf(move.FromId)} ⇢ {graph.LabelOf(move.ToId)} (можно перенаправить {Graph.FormatWeight(move.ResidualCapacity)})";

                    report(new GraphStep(
                        GraphStepKind.Inspect,
                        $"Обход остаточной сети · {graph.LabelOf(move.ToId)}",
                        $"Достигаем вершины {graph.LabelOf(move.ToId)} через {dirNote}.",
                        BuildSnapshot(bfsVisited: visited, currentNodeId: u, inspectingEdgeId: move.Edge.Id,
                            inspectingBackward: !move.IsForward,
                            auxTitle: $"Поиск BFS (итерация {iteration})",
                            auxItems: queue.Select(graph.LabelOf).ToArray())));

                    if (move.ToId == sinkId)
                        break;
                }
            }

            lastVisited = visited;
            if (!parentMove.ContainsKey(sinkId))
                break;

            var path = new List<ResidualStep>();
            var nodeCursor = sinkId;
            while (nodeCursor != sourceId)
            {
                var step = parentMove[nodeCursor];
                path.Add(step);
                nodeCursor = step.FromId;
            }
            path.Reverse();

            var bottleneck = path.Min(s => s.ResidualCapacity);
            var pathLabels = new List<string> { graph.LabelOf(sourceId) };
            pathLabels.AddRange(path.Select(s => graph.LabelOf(s.ToId)));
            var pathText = string.Join(" → ", pathLabels);

            var pathSummaryItems = path
                .Select(s =>
                {
                    var arrow = s.IsForward ? "→" : "⇢ (откат)";
                    return $"{graph.LabelOf(s.FromId)} {arrow} {graph.LabelOf(s.ToId)} (ост. {Graph.FormatWeight(s.ResidualCapacity)})";
                })
                .Prepend($"Узкое место Δ = {Graph.FormatWeight(bottleneck)}")
                .ToArray();

            report(new GraphStep(
                GraphStepKind.Path,
                $"Найден увеличивающий путь (Δ = {Graph.FormatWeight(bottleneck)})",
                $"Путь: {pathText}. Минимальная остаточная пропускная способность вдоль пути Δ = {Graph.FormatWeight(bottleneck)}.",
                BuildSnapshot(activePath: path, auxTitle: "Увеличивающий путь", auxItems: pathSummaryItems)));

            foreach (var step in path)
            {
                if (step.IsForward)
                    flows[step.Edge.Id] += bottleneck;
                else
                    flows[step.Edge.Id] -= bottleneck;
            }

            totalFlow += bottleneck;

            report(new GraphStep(
                GraphStepKind.Augment,
                $"Проталкивание потока +{Graph.FormatWeight(bottleneck)}",
                $"Увеличиваем поток вдоль пути {pathText} на Δ = {Graph.FormatWeight(bottleneck)}. Текущий суммарный поток через сеть: {Graph.FormatWeight(totalFlow)}.",
                BuildSnapshot(activePath: path, auxTitle: "Обновление потока",
                    auxItems: [$"Путь: {pathText}", $"Прирост Δ = +{Graph.FormatWeight(bottleneck)}", $"Суммарный поток = {Graph.FormatWeight(totalFlow)}"])));
        }

        var cutEdges = graph.Edges
            .Where(e => lastVisited.Contains(e.FromId) && !lastVisited.Contains(e.ToId))
            .Select(e => $"{graph.LabelOf(e.FromId)}→{graph.LabelOf(e.ToId)} ({Graph.FormatWeight(e.Weight)})")
            .ToArray();

        var sNames = string.Join(", ", graph.Nodes.Where(n => lastVisited.Contains(n.Id)).Select(n => n.Label));
        var tNames = string.Join(", ", graph.Nodes.Where(n => !lastVisited.Contains(n.Id)).Select(n => n.Label));
        var finalItems = new List<string>
        {
            $"Макс. поток = {Graph.FormatWeight(totalFlow)}",
            $"S-разрез: {{{sNames}}}",
            $"T-разрез: {{{tNames}}}"
        };
        if (cutEdges.Length > 0)
            finalItems.Add($"Дуги мин. разреза: {string.Join(", ", cutEdges)}");

        report(new GraphStep(
            GraphStepKind.Complete,
            "Максимальный поток найден",
            $"Увеличивающих путей больше нет. Максимальный поток из {graph.LabelOf(sourceId)} в {graph.LabelOf(sinkId)} равен {Graph.FormatWeight(totalFlow)} (выполнено итераций: {iteration - 1}). По теореме Форда–Фалкерсона величина потока равна пропускной способности минимального разреза.",
            BuildSnapshot(minCutSource: lastVisited, auxTitle: "Итог и минимальный разрез", auxItems: finalItems)));

        return new MaxFlowResult(totalFlow, flows, iteration - 1, lastVisited.ToArray());
    }
}
