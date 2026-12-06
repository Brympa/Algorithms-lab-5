using AlgorithmsLab.Application;
using AlgorithmsLab.Domain;
using AlgorithmsLab.Infrastructure;

var passed = 0;
var failed = 0;

void Test(string name, Action body)
{
    try
    {
        body();
        Console.WriteLine($"[PASS] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        failed++;
    }
}

void Assert(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

void AssertNear(double actual, double expected, string message)
{
    if (Math.Abs(actual - expected) > 1e-6)
        throw new Exception($"{message} (expected {expected}, got {actual})");
}

var storage = new GraphFileStorage();
var workflows = new GraphWorkflows();

Test("Spec example adjacency and incidence matrices match docx diagram", () =>
{
    var g = GraphPresets.CreateSpecExample();
    var adj = g.ToAdjacencyMatrix();
    Assert(adj.Labels.SequenceEqual(["a", "b", "c", "d"]), "Labels mismatch");
    double[,] expectedAdj =
    {
        { 2, 5, 0, 8 },
        { 0, 0, 7, 9 },
        { 0, 0, 0, 4 },
        { 0, 0, 3, 0 }
    };
    for (var i = 0; i < 4; i++)
        for (var j = 0; j < 4; j++)
            AssertNear(adj.Weights[i, j], expectedAdj[i, j], $"Adj[{i},{j}]");

    var inc = g.ToIncidenceMatrix();
    Assert(inc.EdgeLabels.Length == 7, "Expected 7 edges in incidence matrix");
    AssertNear(inc.Values[0, 0], 2, "(a,a) -> a");
    AssertNear(inc.Values[1, 1], 5, "(a,b) -> b");
    AssertNear(inc.Values[2, 3], 8, "(a,d) -> d");
    AssertNear(inc.Values[6, 2], 3, "(d,c) -> c");
});

Test("CSV and JSON save/load round-trip preserves graph", () =>
{
    var tmp = Path.Combine(Path.GetTempPath(), $"alg-lab5-test-{Guid.NewGuid():N}");
    Directory.CreateDirectory(tmp);
    try
    {
        var original = GraphPresets.CreateSpecExample();
        var csvPath = Path.Combine(tmp, "spec.csv");
        var jsonPath = Path.Combine(tmp, "spec.json");
        var incPath = Path.Combine(tmp, "spec-inc.csv");

        storage.Save(csvPath, original);
        storage.Save(jsonPath, original);
        storage.ExportIncidenceCsv(incPath, original);

        var fromCsv = storage.Load(csvPath);
        Assert(fromCsv.IsDirected, "Asymmetric CSV should auto-detect as directed");
        Assert(fromCsv.Nodes.Count == 4 && fromCsv.Edges.Count == 7, "CSV node/edge count mismatch");

        var fromJson = storage.Load(jsonPath);
        Assert(fromJson.IsDirected, "JSON directed flag mismatch");
        Assert(fromJson.Nodes.Count == 4 && fromJson.Edges.Count == 7, "JSON node/edge count mismatch");
        AssertNear(fromJson.Nodes[0].X, original.Nodes[0].X, "JSON X coord");
        Assert(File.ReadAllLines(incPath).Length == 8, "Incidence CSV line count");
    }
    finally
    {
        Directory.Delete(tmp, recursive: true);
    }
});

Test("BFS and DFS visit all reachable nodes and emit complete steps", () =>
{
    var g = GraphPresets.CreateTraversalDemo();
    var bfsSteps = new List<GraphStep>();
    var bfs = workflows.RunTraversal(g, g.Nodes[0].Id, TraversalMethod.Bfs, bfsSteps.Add);
    Assert(bfs.VisitOrder.Count == 7, "BFS should visit all 7 nodes");
    Assert(bfs.UnreachableCount == 0, "BFS unreachable count should be 0");
    Assert(bfsSteps[0].Kind == GraphStepKind.Start && bfsSteps[^1].Kind == GraphStepKind.Complete, "BFS start/complete steps");

    var dfsSteps = new List<GraphStep>();
    var dfs = workflows.RunTraversal(g, g.Nodes[0].Id, TraversalMethod.Dfs, dfsSteps.Add);
    Assert(dfs.VisitOrder.Count == 7, "DFS should visit all 7 nodes");
    Assert(dfs.UnreachableCount == 0, "DFS unreachable count should be 0");
    Assert(dfsSteps[0].Kind == GraphStepKind.Start && dfsSteps[^1].Kind == GraphStepKind.Complete, "DFS start/complete steps");
});

Test("Max Flow on CLRS transport network equals 23 and satisfies conservation + min-cut", () =>
{
    var g = GraphPresets.CreateTransportNetworkDemo();
    var s = g.FindNodeByLabel("S")!.Id;
    var t = g.FindNodeByLabel("T")!.Id;
    var steps = new List<GraphStep>();
    var res = workflows.RunMaxFlow(g, s, t, steps.Add);

    AssertNear(res.MaxFlow, 23, "CLRS max flow");
    Assert(steps[^1].Kind == GraphStepKind.Complete, "Expected Complete step");

    // Проверяем ограничения пропускной способности и закон сохранения потока.
    foreach (var e in g.Edges)
    {
        var f = res.EdgeFlows[e.Id];
        Assert(f >= -1e-9 && f <= e.Weight + 1e-9, $"Flow {f} out of bounds [0, {e.Weight}]");
    }

    foreach (var node in g.Nodes)
    {
        if (node.Id == s || node.Id == t)
            continue;
        var inflow = g.Edges.Where(e => e.ToId == node.Id).Sum(e => res.EdgeFlows[e.Id]);
        var outflow = g.Edges.Where(e => e.FromId == node.Id).Sum(e => res.EdgeFlows[e.Id]);
        AssertNear(inflow, outflow, $"Flow conservation at {node.Label}");
    }

    // Проверяем теорему Форда–Фалкерсона (макс. поток == мин. разрез).
    var cutSet = new HashSet<int>(res.SourceCutNodeIds);
    var cutCap = g.Edges.Where(e => cutSet.Contains(e.FromId) && !cutSet.Contains(e.ToId)).Sum(e => e.Weight);
    AssertNear(cutCap, res.MaxFlow, "Min-cut capacity must equal max flow");
});

Test("Max Flow handles reverse residual edge pushback", () =>
{
    var g = new Graph(isDirected: true);
    var s = g.AddNode("S", 0.1, 0.5);
    var a = g.AddNode("A", 0.5, 0.2);
    var b = g.AddNode("B", 0.5, 0.8);
    var t = g.AddNode("T", 0.9, 0.5);
    g.AddOrUpdateEdge(s.Id, a.Id, 10);
    g.AddOrUpdateEdge(s.Id, b.Id, 10);
    g.AddOrUpdateEdge(a.Id, b.Id, 1);
    g.AddOrUpdateEdge(a.Id, t.Id, 10);
    g.AddOrUpdateEdge(b.Id, t.Id, 10);

    var res = workflows.RunMaxFlow(g, s.Id, t.Id, _ => { });
    AssertNear(res.MaxFlow, 20, "Diamond max flow");
});

Test("Max Flow on 20 random transport networks satisfies min-cut theorem", () =>
{
    for (var i = 0; i < 20; i++)
    {
        var g = GraphPresets.GenerateRandomGraph(7, directed: true, transportNetwork: true);
        var s = g.FindNodeByLabel("S")!.Id;
        var t = g.FindNodeByLabel("T")!.Id;
        var res = workflows.RunMaxFlow(g, s, t, _ => { });
        var cutSet = new HashSet<int>(res.SourceCutNodeIds);
        var cutCap = g.Edges.Where(e => cutSet.Contains(e.FromId) && !cutSet.Contains(e.ToId)).Sum(e => e.Weight);
        AssertNear(cutCap, res.MaxFlow, $"Random network #{i} min-cut");
    }
});

Test("Prim and Kruskal match on demo MST (weight 39) and 20 random graphs", () =>
{
    var demo = GraphPresets.CreateMstDemo();
    var prim = workflows.RunMst(demo, demo.Nodes[0].Id, MstMethod.Prim, _ => { });
    var kruskal = workflows.RunMst(demo, demo.Nodes[0].Id, MstMethod.Kruskal, _ => { });

    Assert(prim.IsConnected && kruskal.IsConnected, "Demo graph is connected");
    AssertNear(prim.TotalWeight, 39, "Prim demo MST weight");
    AssertNear(kruskal.TotalWeight, 39, "Kruskal demo MST weight");
    Assert(prim.SpanningTree.Edges.Count == 6 && kruskal.SpanningTree.Edges.Count == 6, "MST edge count");

    for (var i = 0; i < 20; i++)
    {
        var g = GraphPresets.GenerateRandomGraph(8, directed: false);
        var p = workflows.RunMst(g, g.Nodes[0].Id, MstMethod.Prim, _ => { });
        var k = workflows.RunMst(g, g.Nodes[0].Id, MstMethod.Kruskal, _ => { });
        AssertNear(p.TotalWeight, k.TotalWeight, $"Random MST #{i} Prim vs Kruskal");
    }
});

Test("Prim and Kruskal handle disconnected graphs as spanning forest", () =>
{
    var g = new Graph(isDirected: false);
    var a = g.AddNode("A", 0.2, 0.2);
    var b = g.AddNode("B", 0.4, 0.2);
    var c = g.AddNode("C", 0.7, 0.8);
    var d = g.AddNode("D", 0.9, 0.8);
    g.AddOrUpdateEdge(a.Id, b.Id, 3);
    g.AddOrUpdateEdge(c.Id, d.Id, 4);

    var p = workflows.RunMst(g, a.Id, MstMethod.Prim, _ => { });
    var k = workflows.RunMst(g, a.Id, MstMethod.Kruskal, _ => { });
    Assert(!p.IsConnected && !k.IsConnected, "Should report disconnected");
    AssertNear(p.TotalWeight, 7, "Prim forest weight");
    AssertNear(k.TotalWeight, 7, "Kruskal forest weight");
});

Test("Dijkstra and Bellman-Ford match on demo and 20 random non-negative graphs", () =>
{
    var demo = GraphPresets.CreateShortestPathDemo();
    var start = demo.FindNodeByLabel("A")!.Id;
    var target = demo.FindNodeByLabel("G")!.Id;
    var dRes = workflows.RunShortestPath(demo, start, target, ShortestPathMethod.Dijkstra, _ => { });
    var bfRes = workflows.RunShortestPath(demo, start, target, ShortestPathMethod.BellmanFord, _ => { });

    Assert(dRes.Reachable && bfRes.Reachable, "G must be reachable from A");
    AssertNear(dRes.Distance, 15, "Dijkstra demo distance");
    AssertNear(bfRes.Distance, 15, "Bellman-Ford demo distance");

    for (var i = 0; i < 20; i++)
    {
        var g = GraphPresets.GenerateRandomGraph(8, directed: i % 2 == 0);
        var s = g.Nodes[0].Id;
        var t = g.Nodes[^1].Id;
        var d = workflows.RunShortestPath(g, s, t, ShortestPathMethod.Dijkstra, _ => { });
        var b = workflows.RunShortestPath(g, s, t, ShortestPathMethod.BellmanFord, _ => { });
        Assert(d.Reachable == b.Reachable, $"Reachability mismatch on random #{i}");
        if (d.Reachable)
            AssertNear(d.Distance, b.Distance, $"Distance mismatch on random #{i}");
    }
});

Test("Bellman-Ford handles negative weights and detects negative cycles", () =>
{
    var neg = GraphPresets.CreateNegativeWeightDemo();
    var s = neg.FindNodeByLabel("S")!.Id;
    var t = neg.FindNodeByLabel("T")!.Id;

    var threwOnDijkstra = false;
    try
    {
        workflows.RunShortestPath(neg, s, t, ShortestPathMethod.Dijkstra, _ => { });
    }
    catch (InvalidOperationException)
    {
        threwOnDijkstra = true;
    }
    Assert(threwOnDijkstra, "Dijkstra must reject negative edge weights");

    var bf = workflows.RunShortestPath(neg, s, t, ShortestPathMethod.BellmanFord, _ => { });
    Assert(bf.Reachable && !bf.HasNegativeCycle, "Negative weight demo has valid shortest path");
    AssertNear(bf.Distance, 0, "S->B(7)->C(-3)->A(-2)->D(-4)->T(2) = 0");

    // Граф с отрицательным циклом.
    var cyc = new Graph(isDirected: true);
    var n1 = cyc.AddNode("A", 0.2, 0.5);
    var n2 = cyc.AddNode("B", 0.5, 0.2);
    var n3 = cyc.AddNode("C", 0.8, 0.5);
    cyc.AddOrUpdateEdge(n1.Id, n2.Id, 2);
    cyc.AddOrUpdateEdge(n2.Id, n3.Id, -5);
    cyc.AddOrUpdateEdge(n3.Id, n2.Id, 1);

    var cycRes = workflows.RunShortestPath(cyc, n1.Id, n3.Id, ShortestPathMethod.BellmanFord, _ => { });
    Assert(cycRes.HasNegativeCycle, "Bellman-Ford must detect negative cycle");
});

Console.WriteLine($"\nSummary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
