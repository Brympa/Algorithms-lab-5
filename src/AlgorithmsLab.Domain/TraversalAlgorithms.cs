namespace AlgorithmsLab.Domain;

public sealed record TraversalResult(
    IReadOnlyList<int> VisitOrder,
    IReadOnlyList<int> TreeEdgeIds,
    double TreeWeight,
    int UnreachableCount);

public static class TraversalAlgorithms
{
    public static TraversalResult RunBfs(
        Graph graph,
        int startNodeId,
        Action<GraphStep> report,
        CancellationToken token = default)
    {
        if (graph.FindNode(startNodeId) is null)
            throw new ArgumentException("Начальная вершина не найдена в графе.");

        var visited = new HashSet<int>();
        var discovered = new HashSet<int> { startNodeId };
        var queue = new Queue<int>();
        queue.Enqueue(startNodeId);

        var order = new List<int>();
        var treeEdges = new List<int>();
        var distance = new Dictionary<int, double> { [startNodeId] = 0 };
        var orderNumber = new Dictionary<int, int>();
        var treeWeight = 0d;

        GraphSnapshot BuildSnapshot(int? currentId = null, int? inspectingEdgeId = null, EdgeVisualState? inspectState = null)
        {
            var nodeStates = new Dictionary<int, NodeVisualState>();
            var nodeBadges = new Dictionary<int, string>();
            foreach (var node in graph.Nodes)
            {
                if (node.Id == currentId)
                    nodeStates[node.Id] = NodeVisualState.Current;
                else if (visited.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Visited;
                else if (discovered.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Frontier;
                else
                    nodeStates[node.Id] = NodeVisualState.Default;

                if (orderNumber.TryGetValue(node.Id, out var num))
                    nodeBadges[node.Id] = $"#{num} · d={Graph.FormatWeight(distance[node.Id])}";
                else if (discovered.Contains(node.Id))
                    nodeBadges[node.Id] = $"в очереди · d={Graph.FormatWeight(distance[node.Id])}";
            }

            var edgeStates = new Dictionary<int, EdgeVisualState>();
            foreach (var edge in graph.Edges)
            {
                if (inspectingEdgeId == edge.Id && inspectState is { } st)
                    edgeStates[edge.Id] = st;
                else if (treeEdges.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.Traversed;
                else
                    edgeStates[edge.Id] = EdgeVisualState.Default;
            }

            var queueItems = queue.Count == 0
                ? (IReadOnlyList<string>)["(пусто)"]
                : queue.Select(id => graph.LabelOf(id)).ToArray();

            return new GraphSnapshot(
                nodeStates,
                nodeBadges,
                edgeStates,
                AuxiliaryTitle: "Очередь BFS (FIFO)",
                AuxiliaryItems: queueItems,
                MetricLabel: "Посещено / вес дерева",
                MetricValue: $"{order.Count} из {graph.Nodes.Count} · Σ={Graph.FormatWeight(treeWeight)}");
        }

        token.ThrowIfCancellationRequested();
        report(new GraphStep(
            GraphStepKind.Start,
            "Инициализация BFS",
            $"Начинаем обход в ширину (BFS) из вершины {graph.LabelOf(startNodeId)}. Помещаем {graph.LabelOf(startNodeId)} в очередь.",
            BuildSnapshot()));

        while (queue.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            var currentId = queue.Dequeue();
            var currentLabel = graph.LabelOf(currentId);

            visited.Add(currentId);
            order.Add(currentId);
            orderNumber[currentId] = order.Count;

            report(new GraphStep(
                GraphStepKind.Visit,
                $"Извлечение вершины {currentLabel}",
                $"Извлекаем вершину {currentLabel} из головы очереди (порядок #{order.Count}, накопленный вес пути d = {Graph.FormatWeight(distance[currentId])}).",
                BuildSnapshot(currentId)));

            foreach (var (edge, neighbor) in graph.OutgoingEdges(currentId))
            {
                token.ThrowIfCancellationRequested();
                var w = Graph.FormatWeight(edge.Weight);
                if (!discovered.Contains(neighbor.Id))
                {
                    discovered.Add(neighbor.Id);
                    distance[neighbor.Id] = distance[currentId] + edge.Weight;
                    treeEdges.Add(edge.Id);
                    treeWeight += edge.Weight;
                    queue.Enqueue(neighbor.Id);

                    report(new GraphStep(
                        GraphStepKind.Update,
                        $"Открытие соседа {neighbor.Label}",
                        $"По ребру {currentLabel} → {neighbor.Label} (вес {w}) открываем новую вершину {neighbor.Label}, d = {Graph.FormatWeight(distance[neighbor.Id])}. Добавляем {neighbor.Label} в конец очереди.",
                        BuildSnapshot(currentId, edge.Id, EdgeVisualState.Inspecting)));
                }
                else
                {
                    report(new GraphStep(
                        GraphStepKind.Inspect,
                        $"Проверка ребра {currentLabel} → {neighbor.Label}",
                        $"Сосед {neighbor.Label} (ребро весом {w}) уже был обнаружен ранее — пропускаем, чтобы избежать повторного обхода.",
                        BuildSnapshot(currentId, edge.Id, EdgeVisualState.Rejected)));
                }
            }
        }

        var unreachable = graph.Nodes.Count - order.Count;
        var pathStr = string.Join(" → ", order.Select(graph.LabelOf));
        var unreachableNote = unreachable > 0 ? $" Недостижимых вершин: {unreachable}." : "";

        report(new GraphStep(
            GraphStepKind.Complete,
            "Обход в ширину завершён",
            $"Порядок BFS: {pathStr}. Суммарный вес рёбер дерева обхода: {Graph.FormatWeight(treeWeight)}.{unreachableNote}",
            BuildSnapshot()));

        return new TraversalResult(order, treeEdges, treeWeight, unreachable);
    }

    public static TraversalResult RunDfs(
        Graph graph,
        int startNodeId,
        Action<GraphStep> report,
        CancellationToken token = default)
    {
        if (graph.FindNode(startNodeId) is null)
            throw new ArgumentException("Начальная вершина не найдена в графе.");

        var visited = new HashSet<int>();
        var inStack = new HashSet<int>();
        var order = new List<int>();
        var treeEdges = new List<int>();
        var distance = new Dictionary<int, double> { [startNodeId] = 0 };
        var orderNumber = new Dictionary<int, int>();
        var callStack = new List<int>();
        var treeWeight = 0d;

        GraphSnapshot BuildSnapshot(int? currentId = null, int? inspectingEdgeId = null, EdgeVisualState? inspectState = null)
        {
            var nodeStates = new Dictionary<int, NodeVisualState>();
            var nodeBadges = new Dictionary<int, string>();
            foreach (var node in graph.Nodes)
            {
                if (node.Id == currentId)
                    nodeStates[node.Id] = NodeVisualState.Current;
                else if (inStack.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Frontier;
                else if (visited.Contains(node.Id))
                    nodeStates[node.Id] = NodeVisualState.Visited;
                else
                    nodeStates[node.Id] = NodeVisualState.Default;

                if (orderNumber.TryGetValue(node.Id, out var num))
                    nodeBadges[node.Id] = $"#{num} · d={Graph.FormatWeight(distance[node.Id])}";
            }

            var edgeStates = new Dictionary<int, EdgeVisualState>();
            foreach (var edge in graph.Edges)
            {
                if (inspectingEdgeId == edge.Id && inspectState is { } st)
                    edgeStates[edge.Id] = st;
                else if (treeEdges.Contains(edge.Id))
                    edgeStates[edge.Id] = EdgeVisualState.Traversed;
                else
                    edgeStates[edge.Id] = EdgeVisualState.Default;
            }

            var stackItems = callStack.Count == 0
                ? (IReadOnlyList<string>)["(пусто)"]
                : callStack.Select(id => graph.LabelOf(id)).ToArray();

            return new GraphSnapshot(
                nodeStates,
                nodeBadges,
                edgeStates,
                AuxiliaryTitle: "Стек вызовов DFS (LIFO)",
                AuxiliaryItems: stackItems,
                MetricLabel: "Посещено / вес дерева",
                MetricValue: $"{order.Count} из {graph.Nodes.Count} · Σ={Graph.FormatWeight(treeWeight)}");
        }

        token.ThrowIfCancellationRequested();
        report(new GraphStep(
            GraphStepKind.Start,
            "Инициализация DFS",
            $"Начинаем обход в глубину (DFS) из вершины {graph.LabelOf(startNodeId)}.",
            BuildSnapshot()));

        void Explore(int currentId)
        {
            token.ThrowIfCancellationRequested();
            var currentLabel = graph.LabelOf(currentId);
            visited.Add(currentId);
            inStack.Add(currentId);
            callStack.Add(currentId);
            order.Add(currentId);
            orderNumber[currentId] = order.Count;

            report(new GraphStep(
                GraphStepKind.Visit,
                $"Вход в вершину {currentLabel}",
                $"Помещаем вершину {currentLabel} в стек и отмечаем её как посещённую (#{order.Count}, накопленный вес пути d = {Graph.FormatWeight(distance[currentId])}).",
                BuildSnapshot(currentId)));

            foreach (var (edge, neighbor) in graph.OutgoingEdges(currentId))
            {
                token.ThrowIfCancellationRequested();
                var w = Graph.FormatWeight(edge.Weight);
                if (!visited.Contains(neighbor.Id))
                {
                    distance[neighbor.Id] = distance[currentId] + edge.Weight;
                    treeEdges.Add(edge.Id);
                    treeWeight += edge.Weight;

                    report(new GraphStep(
                        GraphStepKind.Update,
                        $"Переход вглубь: {currentLabel} → {neighbor.Label}",
                        $"Идём по ребру {currentLabel} → {neighbor.Label} (вес {w}) к непосещённой вершине {neighbor.Label}.",
                        BuildSnapshot(currentId, edge.Id, EdgeVisualState.Inspecting)));

                    Explore(neighbor.Id);
                }
                else
                {
                    report(new GraphStep(
                        GraphStepKind.Inspect,
                        $"Пропуск соседа {neighbor.Label}",
                        $"Вершина {neighbor.Label} по ребру весом {w} уже посещена — остаёмся в {currentLabel}.",
                        BuildSnapshot(currentId, edge.Id, EdgeVisualState.Rejected)));
                }
            }

            callStack.RemoveAt(callStack.Count - 1);
            inStack.Remove(currentId);

            if (callStack.Count > 0)
            {
                var parentLabel = graph.LabelOf(callStack[^1]);
                report(new GraphStep(
                    GraphStepKind.Phase,
                    $"Возврат из {currentLabel}",
                    $"Все соседи вершины {currentLabel} обработаны. Снимаем {currentLabel} со стека и возвращаемся к {parentLabel}.",
                    BuildSnapshot(callStack[^1])));
            }
        }

        Explore(startNodeId);

        var unreachable = graph.Nodes.Count - order.Count;
        var pathStr = string.Join(" → ", order.Select(graph.LabelOf));
        var unreachableNote = unreachable > 0 ? $" Недостижимых вершин: {unreachable}." : "";

        report(new GraphStep(
            GraphStepKind.Complete,
            "Обход в глубину завершён",
            $"Порядок DFS: {pathStr}. Суммарный вес рёбер дерева обхода: {Graph.FormatWeight(treeWeight)}.{unreachableNote}",
            BuildSnapshot()));

        return new TraversalResult(order, treeEdges, treeWeight, unreachable);
    }
}
