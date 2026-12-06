using AlgorithmsLab.Domain;

namespace AlgorithmsLab.Application;

public static class GraphPresets
{
    /// <summary>
    /// Граф из иллюстрации к заданию 1 (вершины a, b, c, d с петлёй и встречными дугами).
    /// </summary>
    public static Graph CreateSpecExample()
    {
        var g = new Graph(isDirected: true);
        var a = g.AddNode("a", 0.22, 0.24);
        var b = g.AddNode("b", 0.78, 0.24);
        var c = g.AddNode("c", 0.78, 0.76);
        var d = g.AddNode("d", 0.22, 0.76);

        g.AddOrUpdateEdge(a.Id, a.Id, 2);
        g.AddOrUpdateEdge(a.Id, b.Id, 5);
        g.AddOrUpdateEdge(a.Id, d.Id, 8);
        g.AddOrUpdateEdge(b.Id, c.Id, 7);
        g.AddOrUpdateEdge(b.Id, d.Id, 9);
        g.AddOrUpdateEdge(c.Id, d.Id, 4);
        g.AddOrUpdateEdge(d.Id, c.Id, 3);
        return g;
    }

    public static Graph CreateTraversalDemo()
    {
        var g = new Graph(isDirected: false);
        var a = g.AddNode("A", 0.14, 0.50);
        var b = g.AddNode("B", 0.34, 0.20);
        var c = g.AddNode("C", 0.34, 0.80);
        var d = g.AddNode("D", 0.58, 0.20);
        var e = g.AddNode("E", 0.58, 0.80);
        var f = g.AddNode("F", 0.78, 0.42);
        var h = g.AddNode("G", 0.86, 0.76);

        g.AddOrUpdateEdge(a.Id, b.Id, 4);
        g.AddOrUpdateEdge(a.Id, c.Id, 3);
        g.AddOrUpdateEdge(b.Id, c.Id, 2);
        g.AddOrUpdateEdge(b.Id, d.Id, 5);
        g.AddOrUpdateEdge(c.Id, e.Id, 6);
        g.AddOrUpdateEdge(d.Id, e.Id, 3);
        g.AddOrUpdateEdge(d.Id, f.Id, 4);
        g.AddOrUpdateEdge(e.Id, f.Id, 2);
        g.AddOrUpdateEdge(e.Id, h.Id, 5);
        g.AddOrUpdateEdge(f.Id, h.Id, 3);
        return g;
    }

    /// <summary>
    /// Классическая транспортная сеть (Кормен): исток S, сток T, максимальный поток = 23.
    /// </summary>
    public static Graph CreateTransportNetworkDemo()
    {
        var g = new Graph(isDirected: true);
        var s = g.AddNode("S", 0.11, 0.50);
        var a = g.AddNode("A", 0.37, 0.22);
        var b = g.AddNode("B", 0.37, 0.78);
        var c = g.AddNode("C", 0.65, 0.22);
        var d = g.AddNode("D", 0.65, 0.78);
        var t = g.AddNode("T", 0.89, 0.50);

        g.AddOrUpdateEdge(s.Id, a.Id, 16);
        g.AddOrUpdateEdge(s.Id, b.Id, 13);
        g.AddOrUpdateEdge(a.Id, b.Id, 10);
        g.AddOrUpdateEdge(b.Id, a.Id, 4);
        g.AddOrUpdateEdge(a.Id, c.Id, 12);
        g.AddOrUpdateEdge(b.Id, d.Id, 14);
        g.AddOrUpdateEdge(c.Id, b.Id, 9);
        g.AddOrUpdateEdge(d.Id, c.Id, 7);
        g.AddOrUpdateEdge(c.Id, t.Id, 20);
        g.AddOrUpdateEdge(d.Id, t.Id, 4);
        return g;
    }

    /// <summary>
    /// Классический взвешенный граф из 7 вершин (МОД = 39).
    /// </summary>
    public static Graph CreateMstDemo()
    {
        var g = new Graph(isDirected: false);
        var a = g.AddNode("A", 0.15, 0.30);
        var b = g.AddNode("B", 0.42, 0.17);
        var c = g.AddNode("C", 0.74, 0.22);
        var d = g.AddNode("D", 0.22, 0.72);
        var e = g.AddNode("E", 0.52, 0.52);
        var f = g.AddNode("F", 0.56, 0.84);
        var h = g.AddNode("G", 0.85, 0.68);

        g.AddOrUpdateEdge(a.Id, b.Id, 7);
        g.AddOrUpdateEdge(a.Id, d.Id, 5);
        g.AddOrUpdateEdge(b.Id, c.Id, 8);
        g.AddOrUpdateEdge(b.Id, d.Id, 9);
        g.AddOrUpdateEdge(b.Id, e.Id, 7);
        g.AddOrUpdateEdge(c.Id, e.Id, 5);
        g.AddOrUpdateEdge(d.Id, e.Id, 15);
        g.AddOrUpdateEdge(d.Id, f.Id, 6);
        g.AddOrUpdateEdge(e.Id, f.Id, 8);
        g.AddOrUpdateEdge(e.Id, h.Id, 9);
        g.AddOrUpdateEdge(f.Id, h.Id, 11);
        return g;
    }

    public static Graph CreateShortestPathDemo()
    {
        var g = new Graph(isDirected: true);
        var a = g.AddNode("A", 0.11, 0.50);
        var b = g.AddNode("B", 0.33, 0.22);
        var c = g.AddNode("C", 0.33, 0.78);
        var d = g.AddNode("D", 0.56, 0.28);
        var e = g.AddNode("E", 0.56, 0.76);
        var f = g.AddNode("F", 0.76, 0.44);
        var h = g.AddNode("G", 0.90, 0.64);

        g.AddOrUpdateEdge(a.Id, b.Id, 4);
        g.AddOrUpdateEdge(a.Id, c.Id, 2);
        g.AddOrUpdateEdge(b.Id, c.Id, 1);
        g.AddOrUpdateEdge(c.Id, b.Id, 1);
        g.AddOrUpdateEdge(b.Id, d.Id, 5);
        g.AddOrUpdateEdge(c.Id, d.Id, 8);
        g.AddOrUpdateEdge(c.Id, e.Id, 10);
        g.AddOrUpdateEdge(d.Id, e.Id, 2);
        g.AddOrUpdateEdge(d.Id, f.Id, 6);
        g.AddOrUpdateEdge(e.Id, f.Id, 3);
        g.AddOrUpdateEdge(e.Id, h.Id, 5);
        g.AddOrUpdateEdge(f.Id, h.Id, 2);
        return g;
    }

    public static Graph CreateNegativeWeightDemo()
    {
        var g = new Graph(isDirected: true);
        var s = g.AddNode("S", 0.12, 0.50);
        var a = g.AddNode("A", 0.38, 0.22);
        var b = g.AddNode("B", 0.38, 0.78);
        var c = g.AddNode("C", 0.66, 0.22);
        var d = g.AddNode("D", 0.66, 0.78);
        var t = g.AddNode("T", 0.89, 0.50);

        g.AddOrUpdateEdge(s.Id, a.Id, 6);
        g.AddOrUpdateEdge(s.Id, b.Id, 7);
        g.AddOrUpdateEdge(a.Id, c.Id, 5);
        g.AddOrUpdateEdge(a.Id, d.Id, -4);
        g.AddOrUpdateEdge(b.Id, c.Id, -3);
        g.AddOrUpdateEdge(b.Id, d.Id, 9);
        g.AddOrUpdateEdge(c.Id, a.Id, -2);
        g.AddOrUpdateEdge(d.Id, c.Id, 7);
        g.AddOrUpdateEdge(c.Id, t.Id, 4);
        g.AddOrUpdateEdge(d.Id, t.Id, 2);
        return g;
    }

    public static Graph GenerateRandomGraph(int nodeCount, bool directed, bool transportNetwork = false)
    {
        nodeCount = Math.Clamp(nodeCount, 4, 12);
        var random = Random.Shared;

        if (transportNetwork)
        {
            var g = new Graph(isDirected: true);
            var nodes = new List<GraphNode>(nodeCount);
            nodes.Add(g.AddNode("S", 0.10, 0.50));
            for (var i = 1; i < nodeCount - 1; i++)
                nodes.Add(g.AddNode(((char)('A' + i - 1)).ToString(), 0.5, 0.5));
            nodes.Add(g.AddNode("T", 0.90, 0.50));

            // Строим слоистую транспортную сеть без обратных циклов к истоку.
            var layers = Math.Max(2, (nodeCount - 2 + 1) / 2);
            var byLayer = new List<List<GraphNode>> { new() { nodes[0] } };
            for (var l = 0; l < layers; l++)
                byLayer.Add([]);
            for (var i = 1; i < nodeCount - 1; i++)
                byLayer[1 + (i - 1) % layers].Add(nodes[i]);
            byLayer.Add([nodes[^1]]);

            for (var l = 0; l < byLayer.Count - 1; l++)
            {
                var current = byLayer[l];
                var next = byLayer[l + 1];
                foreach (var u in current)
                {
                    var target = next[random.Next(next.Count)];
                    g.AddOrUpdateEdge(u.Id, target.Id, random.Next(4, 21));
                    if (next.Count > 1 && random.NextDouble() < 0.65)
                    {
                        var other = next[random.Next(next.Count)];
                        if (other.Id != target.Id)
                            g.AddOrUpdateEdge(u.Id, other.Id, random.Next(3, 18));
                    }
                }
                // Гарантируем входящую дугу для каждой вершины следующего слоя.
                foreach (var v in next)
                {
                    if (!g.Edges.Any(e => e.ToId == v.Id))
                    {
                        var u = current[random.Next(current.Count)];
                        g.AddOrUpdateEdge(u.Id, v.Id, random.Next(4, 19));
                    }
                }
            }

            // Позиционируем по слоям.
            for (var l = 0; l < byLayer.Count; l++)
            {
                var x = 0.10 + 0.80 * l / (byLayer.Count - 1);
                var col = byLayer[l];
                for (var r = 0; r < col.Count; r++)
                {
                    var y = col.Count == 1 ? 0.50 : 0.20 + 0.60 * r / (col.Count - 1);
                    col[r].X = x;
                    col[r].Y = y;
                }
            }

            return g;
        }

        var graph = new Graph(directed);
        for (var i = 0; i < nodeCount; i++)
            graph.AddNode(((char)('A' + i)).ToString(), 0.5, 0.5);
        graph.ApplyCircleLayout();

        // Остовное дерево гарантирует связность.
        for (var i = 1; i < nodeCount; i++)
        {
            var parent = random.Next(i);
            graph.AddOrUpdateEdge(graph.Nodes[parent].Id, graph.Nodes[i].Id, random.Next(1, 16));
        }

        // Дополнительные рёбра для нетривиальной структуры.
        var extraEdges = Math.Max(2, nodeCount / 2 + 1);
        for (var attempt = 0; attempt < extraEdges * 4 && graph.Edges.Count < nodeCount - 1 + extraEdges; attempt++)
        {
            var u = graph.Nodes[random.Next(nodeCount)].Id;
            var v = graph.Nodes[random.Next(nodeCount)].Id;
            if (u == v || graph.FindEdge(u, v) is not null)
                continue;
            graph.AddOrUpdateEdge(u, v, random.Next(1, 18));
        }

        return graph;
    }
}
