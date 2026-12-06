using System.Globalization;

namespace AlgorithmsLab.Domain;

public sealed class GraphNode
{
    public int Id { get; }
    public string Label { get; set; }
    public double X { get; set; }
    public double Y { get; set; }

    public GraphNode(int id, string label, double x, double y)
    {
        Id = id;
        Label = label;
        X = Math.Clamp(x, 0.05, 0.95);
        Y = Math.Clamp(y, 0.07, 0.93);
    }

    public GraphNode Clone() => new(Id, Label, X, Y);

    public override string ToString() => Label;
}

public sealed class GraphEdge
{
    public int Id { get; }
    public int FromId { get; set; }
    public int ToId { get; set; }
    public double Weight { get; set; }

    public GraphEdge(int id, int fromId, int toId, double weight)
    {
        Id = id;
        FromId = fromId;
        ToId = toId;
        Weight = weight;
    }

    public GraphEdge Clone() => new(Id, FromId, ToId, Weight);
}

public sealed record AdjacencyMatrix(string[] Labels, double[,] Weights);

public sealed record IncidenceMatrix(string[] EdgeLabels, string[] NodeLabels, double[,] Values, bool IsDirected);

public sealed class Graph
{
    private int nextNodeId = 1;
    private int nextEdgeId = 1;

    public bool IsDirected { get; set; }
    public List<GraphNode> Nodes { get; } = [];
    public List<GraphEdge> Edges { get; } = [];

    public Graph(bool isDirected = false)
    {
        IsDirected = isDirected;
    }

    public GraphNode AddNode(string label, double x, double y)
    {
        var clean = string.IsNullOrWhiteSpace(label) ? NextAutoLabel() : label.Trim();
        var node = new GraphNode(nextNodeId++, clean, x, y);
        Nodes.Add(node);
        return node;
    }

    internal GraphNode AddNodeWithId(int id, string label, double x, double y)
    {
        nextNodeId = Math.Max(nextNodeId, id + 1);
        var node = new GraphNode(id, label.Trim(), x, y);
        Nodes.Add(node);
        return node;
    }

    public bool RemoveNode(int nodeId)
    {
        var index = Nodes.FindIndex(n => n.Id == nodeId);
        if (index < 0)
            return false;

        Nodes.RemoveAt(index);
        Edges.RemoveAll(e => e.FromId == nodeId || e.ToId == nodeId);
        return true;
    }

    public GraphEdge AddOrUpdateEdge(int fromId, int toId, double weight)
    {
        if (FindNode(fromId) is null || FindNode(toId) is null)
            throw new ArgumentException("Одна из вершин ребра не найдена в графе.");

        var existing = FindEdge(fromId, toId);
        if (existing is not null)
        {
            existing.Weight = weight;
            return existing;
        }

        var edge = new GraphEdge(nextEdgeId++, fromId, toId, weight);
        Edges.Add(edge);
        return edge;
    }

    internal GraphEdge AddEdgeWithId(int id, int fromId, int toId, double weight)
    {
        nextEdgeId = Math.Max(nextEdgeId, id + 1);
        var edge = new GraphEdge(id, fromId, toId, weight);
        Edges.Add(edge);
        return edge;
    }

    public bool RemoveEdge(int edgeId)
    {
        var index = Edges.FindIndex(e => e.Id == edgeId);
        if (index < 0)
            return false;

        Edges.RemoveAt(index);
        return true;
    }

    public GraphNode? FindNode(int id) => Nodes.FirstOrDefault(n => n.Id == id);

    public GraphNode? FindNodeByLabel(string label) =>
        Nodes.FirstOrDefault(n => string.Equals(n.Label, label, StringComparison.OrdinalIgnoreCase));

    public GraphEdge? FindEdge(int fromId, int toId)
    {
        if (IsDirected)
            return Edges.FirstOrDefault(e => e.FromId == fromId && e.ToId == toId);

        return Edges.FirstOrDefault(e =>
            (e.FromId == fromId && e.ToId == toId) ||
            (e.FromId == toId && e.ToId == fromId));
    }

    public GraphEdge? FindReverseEdge(GraphEdge edge)
    {
        if (!IsDirected || edge.FromId == edge.ToId)
            return null;

        return Edges.FirstOrDefault(e => e.Id != edge.Id && e.FromId == edge.ToId && e.ToId == edge.FromId);
    }

    public string LabelOf(int nodeId) => FindNode(nodeId)?.Label ?? $"#{nodeId}";

    public IReadOnlyList<(GraphEdge Edge, GraphNode Neighbor)> OutgoingEdges(int nodeId)
    {
        var result = new List<(GraphEdge Edge, GraphNode Neighbor)>();
        foreach (var edge in Edges)
        {
            if (IsDirected)
            {
                if (edge.FromId == nodeId && FindNode(edge.ToId) is { } target)
                    result.Add((edge, target));
            }
            else
            {
                if (edge.FromId == nodeId && FindNode(edge.ToId) is { } toNode)
                    result.Add((edge, toNode));
                else if (edge.ToId == nodeId && edge.FromId != edge.ToId && FindNode(edge.FromId) is { } fromNode)
                    result.Add((edge, fromNode));
            }
        }

        result.Sort((a, b) => string.Compare(a.Neighbor.Label, b.Neighbor.Label, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    public void SetDirected(bool directed)
    {
        if (IsDirected == directed)
            return;

        IsDirected = directed;
        if (!directed)
        {
            // При переходе к неориентированному графу объединяем встречные дуги.
            var seen = new HashSet<(int, int)>();
            var unique = new List<GraphEdge>();
            foreach (var edge in Edges)
            {
                var key = (Math.Min(edge.FromId, edge.ToId), Math.Max(edge.FromId, edge.ToId));
                if (seen.Add(key))
                    unique.Add(edge);
            }

            Edges.Clear();
            Edges.AddRange(unique);
        }
    }

    public string NextAutoLabel()
    {
        var used = new HashSet<string>(Nodes.Select(n => n.Label), StringComparer.OrdinalIgnoreCase);
        for (var c = 'A'; c <= 'Z'; c++)
        {
            var candidate = c.ToString();
            if (!used.Contains(candidate))
                return candidate;
        }

        for (var i = 1; ; i++)
        {
            var candidate = $"V{i}";
            if (!used.Contains(candidate))
                return candidate;
        }
    }

    public AdjacencyMatrix ToAdjacencyMatrix()
    {
        var n = Nodes.Count;
        var labels = Nodes.Select(node => node.Label).ToArray();
        var indexById = new Dictionary<int, int>(n);
        for (var i = 0; i < n; i++)
            indexById[Nodes[i].Id] = i;

        var weights = new double[n, n];
        foreach (var edge in Edges)
        {
            if (!indexById.TryGetValue(edge.FromId, out var from) ||
                !indexById.TryGetValue(edge.ToId, out var to))
                continue;

            weights[from, to] = edge.Weight;
            if (!IsDirected)
                weights[to, from] = edge.Weight;
        }

        return new AdjacencyMatrix(labels, weights);
    }

    public IncidenceMatrix ToIncidenceMatrix()
    {
        var n = Nodes.Count;
        var m = Edges.Count;
        var nodeLabels = Nodes.Select(node => node.Label).ToArray();
        var edgeLabels = new string[m];
        var indexById = new Dictionary<int, int>(n);
        for (var i = 0; i < n; i++)
            indexById[Nodes[i].Id] = i;

        var values = new double[m, n];
        for (var r = 0; r < m; r++)
        {
            var edge = Edges[r];
            var fromLabel = LabelOf(edge.FromId);
            var toLabel = LabelOf(edge.ToId);
            edgeLabels[r] = IsDirected ? $"({fromLabel}, {toLabel})" : $"{{{fromLabel}, {toLabel}}}";

            if (!indexById.TryGetValue(edge.FromId, out var from) ||
                !indexById.TryGetValue(edge.ToId, out var to))
                continue;

            if (IsDirected)
            {
                // Соответствует матрице инцидентности из задания: вес указывается в столбце вершины назначения.
                values[r, to] = edge.Weight;
            }
            else
            {
                values[r, from] = edge.Weight;
                values[r, to] = edge.Weight;
            }
        }

        return new IncidenceMatrix(edgeLabels, nodeLabels, values, IsDirected);
    }

    public static Graph FromAdjacencyMatrix(string[] labels, double[,] weights, bool? forceDirected = null)
    {
        var n = labels.Length;
        if (weights.GetLength(0) != n || weights.GetLength(1) != n)
            throw new FormatException("Матрица смежности должна быть квадратной.");

        var directed = forceDirected ?? !IsSymmetric(weights, n);
        var graph = new Graph(directed);

        for (var i = 0; i < n; i++)
        {
            var (x, y) = CirclePosition(i, n);
            var label = string.IsNullOrWhiteSpace(labels[i]) ? $"V{i + 1}" : labels[i].Trim();
            graph.AddNode(label, x, y);
        }

        for (var i = 0; i < n; i++)
        {
            var startJ = directed ? 0 : i;
            for (var j = startJ; j < n; j++)
            {
                var w = weights[i, j];
                if (Math.Abs(w) > 1e-9)
                    graph.AddOrUpdateEdge(graph.Nodes[i].Id, graph.Nodes[j].Id, w);
            }
        }

        return graph;
    }

    public void ApplyCircleLayout()
    {
        var n = Nodes.Count;
        for (var i = 0; i < n; i++)
        {
            var (x, y) = CirclePosition(i, n);
            Nodes[i].X = x;
            Nodes[i].Y = y;
        }
    }

    public void ApplyLayeredLayout(int? sourceId = null, int? sinkId = null)
    {
        var n = Nodes.Count;
        if (n == 0)
            return;
        if (n == 1)
        {
            Nodes[0].X = 0.5;
            Nodes[0].Y = 0.5;
            return;
        }

        var startId = sourceId ?? Nodes[0].Id;
        var layer = new Dictionary<int, int> { [startId] = 0 };
        var queue = new Queue<int>();
        queue.Enqueue(startId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var nextLayer = layer[current] + 1;
            foreach (var (_, neighbor) in OutgoingEdges(current))
            {
                if (!layer.ContainsKey(neighbor.Id))
                {
                    layer[neighbor.Id] = nextLayer;
                    queue.Enqueue(neighbor.Id);
                }
            }
        }

        var maxLayer = layer.Count > 0 ? layer.Values.Max() : 0;
        foreach (var node in Nodes)
        {
            if (!layer.ContainsKey(node.Id))
                layer[node.Id] = maxLayer + 1;
        }

        if (sinkId is { } sink && layer.ContainsKey(sink))
        {
            var deepest = layer.Values.Max();
            var othersInDeepest = layer.Count(kv => kv.Key != sink && kv.Value == deepest);
            layer[sink] = othersInDeepest > 0 ? deepest + 1 : deepest;
        }

        var grouped = Nodes
            .GroupBy(node => layer[node.Id])
            .OrderBy(g => g.Key)
            .ToList();

        var cols = grouped.Count;
        for (var c = 0; c < cols; c++)
        {
            var x = cols == 1 ? 0.5 : 0.12 + 0.76 * c / (cols - 1);
            var colNodes = grouped[c].ToList();
            var rows = colNodes.Count;
            for (var r = 0; r < rows; r++)
            {
                var y = rows == 1 ? 0.5 : 0.18 + 0.64 * r / (rows - 1);
                colNodes[r].X = x;
                colNodes[r].Y = y;
            }
        }
    }

    public Graph Clone()
    {
        var copy = new Graph(IsDirected)
        {
            nextNodeId = nextNodeId,
            nextEdgeId = nextEdgeId
        };

        foreach (var node in Nodes)
            copy.Nodes.Add(node.Clone());
        foreach (var edge in Edges)
            copy.Edges.Add(edge.Clone());

        return copy;
    }

    public static string FormatWeight(double value)
    {
        if (double.IsPositiveInfinity(value))
            return "∞";
        if (double.IsNegativeInfinity(value))
            return "-∞";

        var rounded = Math.Round(value, 2);
        return Math.Abs(rounded - Math.Truncate(rounded)) < 1e-9
            ? ((long)Math.Truncate(rounded)).ToString(CultureInfo.InvariantCulture)
            : rounded.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static bool IsSymmetric(double[,] matrix, int n)
    {
        for (var i = 0; i < n; i++)
        {
            for (var j = i + 1; j < n; j++)
            {
                if (Math.Abs(matrix[i, j] - matrix[j, i]) > 1e-9)
                    return false;
            }
        }

        return true;
    }

    private static (double X, double Y) CirclePosition(int index, int total)
    {
        if (total <= 1)
            return (0.5, 0.5);

        var angle = -Math.PI / 2 + 2 * Math.PI * index / total;
        var rx = total <= 4 ? 0.30 : 0.36;
        var ry = total <= 4 ? 0.32 : 0.37;
        return (0.5 + rx * Math.Cos(angle), 0.5 + ry * Math.Sin(angle));
    }
}
