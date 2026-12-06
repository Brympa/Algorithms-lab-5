using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AlgorithmsLab.Domain;

namespace AlgorithmsLab.Desktop;

public enum GraphEditorTool
{
    Select,
    AddNode,
    AddEdge,
    Delete
}

public sealed class GraphCanvas : FrameworkElement
{
    private const double NodeRadius = 20;
    private const double CanvasPadding = 32;

    private static readonly Typeface NodeFont = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface BadgeFont = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface SmallBadgeFont = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);

    private Graph graph = new();
    private GraphSnapshot snapshot = GraphSnapshot.Empty;
    private GraphEditorTool tool = GraphEditorTool.Select;
    private bool isEditable = true;
    private bool showFlowFormat;
    private double defaultEdgeWeight = 5;

    private int? selectedNodeId;
    private int? selectedEdgeId;
    private int? hoveredNodeId;
    private int? hoveredEdgeId;
    private int? draggingNodeId;
    private int? pendingEdgeFromId;
    private Point pointerPosition;
    private bool draggedMoved;

    public event Action? GraphModified;
    public event Action<int?, int?>? SelectionChanged;
    public event Action<int?, int?>? QuickEditRequested;

    public GraphCanvas()
    {
        Focusable = true;
        ClipToBounds = true;
    }

    public Graph Graph => graph;
    public int? SelectedNodeId => selectedNodeId;
    public int? SelectedEdgeId => selectedEdgeId;

    public GraphEditorTool Tool
    {
        get => tool;
        set
        {
            tool = value;
            pendingEdgeFromId = null;
            Cursor = value switch
            {
                GraphEditorTool.AddNode => Cursors.Cross,
                GraphEditorTool.AddEdge => Cursors.Cross,
                GraphEditorTool.Delete => Cursors.Hand,
                _ => Cursors.Arrow
            };
            InvalidateVisual();
        }
    }

    public bool IsEditable
    {
        get => isEditable;
        set
        {
            isEditable = value;
            if (!value)
            {
                draggingNodeId = null;
                pendingEdgeFromId = null;
            }
            InvalidateVisual();
        }
    }

    public bool ShowFlowFormat
    {
        get => showFlowFormat;
        set
        {
            showFlowFormat = value;
            InvalidateVisual();
        }
    }

    public double DefaultEdgeWeight
    {
        get => defaultEdgeWeight;
        set => defaultEdgeWeight = value;
    }

    public void SetGraph(Graph newGraph, bool clearSelection = true)
    {
        graph = newGraph;
        snapshot = GraphSnapshot.Empty;
        pendingEdgeFromId = null;
        draggingNodeId = null;
        if (clearSelection)
        {
            selectedNodeId = null;
            selectedEdgeId = null;
            SelectionChanged?.Invoke(null, null);
        }
        InvalidateVisual();
    }

    public void ApplySnapshot(GraphSnapshot newSnapshot)
    {
        snapshot = newSnapshot;
        InvalidateVisual();
    }

    public void ClearSnapshot()
    {
        snapshot = GraphSnapshot.Empty;
        InvalidateVisual();
    }

    public void SelectNone()
    {
        selectedNodeId = null;
        selectedEdgeId = null;
        pendingEdgeFromId = null;
        SelectionChanged?.Invoke(null, null);
        InvalidateVisual();
    }

    public void RefreshTheme() => InvalidateVisual();

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();

        if (!isEditable)
            return;

        if (e.ChangedButton == MouseButton.Right)
        {
            pendingEdgeFromId = null;
            InvalidateVisual();
            return;
        }

        if (e.ChangedButton != MouseButton.Left)
            return;

        var pos = e.GetPosition(this);
        pointerPosition = pos;
        var hitNode = HitTestNode(pos);
        var hitEdge = hitNode is null ? HitTestEdge(pos) : null;

        if (e.ClickCount == 2 && tool == GraphEditorTool.Select)
        {
            if (hitNode is not null)
            {
                SetSelection(hitNode.Id, null);
                QuickEditRequested?.Invoke(hitNode.Id, null);
                return;
            }
            if (hitEdge is not null)
            {
                SetSelection(null, hitEdge.Id);
                QuickEditRequested?.Invoke(null, hitEdge.Id);
                return;
            }

            // Двойной щелчок по пустому полю — быстрое добавление вершины.
            var (nx, ny) = ToNormalized(pos);
            var added = graph.AddNode(graph.NextAutoLabel(), nx, ny);
            ClearSnapshot();
            SetSelection(added.Id, null);
            GraphModified?.Invoke();
            return;
        }

        switch (tool)
        {
            case GraphEditorTool.Select:
                if (hitNode is not null)
                {
                    SetSelection(hitNode.Id, null);
                    draggingNodeId = hitNode.Id;
                    draggedMoved = false;
                    CaptureMouse();
                }
                else if (hitEdge is not null)
                {
                    SetSelection(null, hitEdge.Id);
                }
                else
                {
                    SetSelection(null, null);
                }
                break;

            case GraphEditorTool.AddNode:
                if (hitNode is null)
                {
                    var (nx, ny) = ToNormalized(pos);
                    var added = graph.AddNode(graph.NextAutoLabel(), nx, ny);
                    ClearSnapshot();
                    SetSelection(added.Id, null);
                    GraphModified?.Invoke();
                }
                else
                {
                    SetSelection(hitNode.Id, null);
                }
                break;

            case GraphEditorTool.AddEdge:
                if (hitNode is not null)
                {
                    if (pendingEdgeFromId is null)
                    {
                        pendingEdgeFromId = hitNode.Id;
                        SetSelection(hitNode.Id, null);
                    }
                    else
                    {
                        var edge = graph.AddOrUpdateEdge(pendingEdgeFromId.Value, hitNode.Id, defaultEdgeWeight);
                        pendingEdgeFromId = null;
                        ClearSnapshot();
                        SetSelection(null, edge.Id);
                        GraphModified?.Invoke();
                    }
                }
                else
                {
                    pendingEdgeFromId = null;
                    InvalidateVisual();
                }
                break;

            case GraphEditorTool.Delete:
                if (hitNode is not null)
                {
                    graph.RemoveNode(hitNode.Id);
                    ClearSnapshot();
                    SetSelection(null, null);
                    GraphModified?.Invoke();
                }
                else if (hitEdge is not null)
                {
                    graph.RemoveEdge(hitEdge.Id);
                    ClearSnapshot();
                    SetSelection(null, null);
                    GraphModified?.Invoke();
                }
                break;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);
        pointerPosition = pos;

        if (!isEditable)
            return;

        if (draggingNodeId is { } dragId && e.LeftButton == MouseButtonState.Pressed)
        {
            var node = graph.FindNode(dragId);
            if (node is not null)
            {
                var (nx, ny) = ToNormalized(pos);
                node.X = nx;
                node.Y = ny;
                draggedMoved = true;
                InvalidateVisual();
            }
            return;
        }

        if (pendingEdgeFromId is not null)
        {
            hoveredNodeId = HitTestNode(pos)?.Id;
            hoveredEdgeId = null;
            InvalidateVisual();
            return;
        }

        var nextNode = HitTestNode(pos)?.Id;
        var nextEdge = nextNode is null ? HitTestEdge(pos)?.Id : null;
        if (nextNode != hoveredNodeId || nextEdge != hoveredEdgeId)
        {
            hoveredNodeId = nextNode;
            hoveredEdgeId = nextEdge;
            InvalidateVisual();
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (draggingNodeId is not null)
        {
            draggingNodeId = null;
            ReleaseMouseCapture();
            if (draggedMoved)
                InvalidateVisual();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (hoveredNodeId is not null || hoveredEdgeId is not null)
        {
            hoveredNodeId = null;
            hoveredEdgeId = null;
            InvalidateVisual();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!isEditable)
            return;

        if (e.Key == Key.Escape)
        {
            pendingEdgeFromId = null;
            InvalidateVisual();
        }
        else if (e.Key == Key.Delete)
        {
            if (selectedNodeId is { } nid)
            {
                graph.RemoveNode(nid);
                ClearSnapshot();
                SetSelection(null, null);
                GraphModified?.Invoke();
            }
            else if (selectedEdgeId is { } eid)
            {
                graph.RemoveEdge(eid);
                ClearSnapshot();
                SetSelection(null, null);
                GraphModified?.Invoke();
            }
        }
    }

    private void SetSelection(int? nodeId, int? edgeId)
    {
        selectedNodeId = nodeId;
        selectedEdgeId = edgeId;
        SelectionChanged?.Invoke(nodeId, edgeId);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth < 40 || ActualHeight < 40)
            return;

        // Прозрачный фон для перехвата всех событий мыши.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));

        DrawGridDots(dc);

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // 1. Рисуем все рёбра.
        foreach (var edge in graph.Edges)
            DrawEdge(dc, edge, dpi);

        // 2. Превью добавляемого ребра.
        if (pendingEdgeFromId is { } fromId && graph.FindNode(fromId) is { } startNode)
        {
            var p1 = ToScreen(startNode);
            var previewPen = new Pen(Theme.BrushFor("Accent"), 2)
            {
                DashStyle = DashStyles.Dash,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            dc.DrawLine(previewPen, p1, pointerPosition);
        }

        // 3. Рисуем вершины и подписи поверх рёбер.
        foreach (var node in graph.Nodes)
            DrawNode(dc, node, dpi);

        // 4. Подсказка, если граф пустой.
        if (graph.Nodes.Count == 0)
        {
            var hint = new FormattedText(
                "Двойной щелчок или инструмент «+ Вершина», чтобы добавить узел",
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight, NodeFont, 13,
                Theme.BrushFor("Muted"), dpi);
            dc.DrawText(hint, new Point((ActualWidth - hint.Width) / 2, (ActualHeight - hint.Height) / 2));
        }
    }

    private void DrawGridDots(DrawingContext dc)
    {
        var dotBrush = Theme.BrushFor("CanvasDot");
        const double step = 24;
        for (var x = step; x < ActualWidth - 8; x += step)
        {
            for (var y = step; y < ActualHeight - 8; y += step)
                dc.DrawRectangle(dotBrush, null, new Rect(x - 0.8, y - 0.8, 1.6, 1.6));
        }
    }

    private void DrawEdge(DrawingContext dc, GraphEdge edge, double dpi)
    {
        var from = graph.FindNode(edge.FromId);
        var to = graph.FindNode(edge.ToId);
        if (from is null || to is null)
            return;

        var visualState = snapshot.EdgeStates.TryGetValue(edge.Id, out var st)
            ? st
            : EdgeVisualState.Default;

        var isSelected = selectedEdgeId == edge.Id;
        var isHovered = hoveredEdgeId == edge.Id;

        var (strokeBrush, thickness, dash) = ResolveEdgeStyle(visualState, isSelected, isHovered);
        var pen = new Pen(strokeBrush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            DashStyle = dash
        };

        var p1 = ToScreen(from);
        var p2 = ToScreen(to);
        Point labelCenter;

        if (edge.FromId == edge.ToId)
        {
            // Петля над вершиной.
            var loopRadius = 19.0;
            var center = new Point(p1.X, p1.Y - NodeRadius - loopRadius + 4);
            dc.DrawEllipse(null, pen, center, loopRadius, loopRadius);

            if (graph.IsDirected)
            {
                var arrowTip = new Point(p1.X + 10, p1.Y - NodeRadius - 1);
                var arrowDir = new Vector(-0.55, 0.85);
                DrawArrowHead(dc, arrowTip, arrowDir, strokeBrush, 8.5);
            }

            labelCenter = new Point(center.X, center.Y - loopRadius - 9);
        }
        else
        {
            var hasReverse = graph.FindReverseEdge(edge) is not null;
            if (hasReverse)
            {
                var ctrl = GetCurveControlPoint(p1, p2, 34);
                var startPt = TrimAlongCurveStart(p1, ctrl, p2, NodeRadius + 1);
                var endPt = TrimAlongCurveEnd(p1, ctrl, p2, NodeRadius + (graph.IsDirected ? 3 : 1));

                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(startPt, isFilled: false, isClosed: false);
                    ctx.QuadraticBezierTo(ctrl, endPt, isStroked: true, isSmoothJoin: true);
                }
                geo.Freeze();
                dc.DrawGeometry(null, pen, geo);

                if (graph.IsDirected)
                {
                    var tangent = p2 - ctrl;
                    DrawArrowHead(dc, endPt, tangent, strokeBrush, 10);
                }

                labelCenter = EvalQuadBezier(p1, ctrl, p2, 0.5);
            }
            else
            {
                var dir = p2 - p1;
                var len = dir.Length;
                if (len < 1)
                    return;

                var unit = dir / len;
                var startPt = p1 + unit * (NodeRadius + 1);
                var endPt = p2 - unit * (NodeRadius + (graph.IsDirected ? 3 : 1));

                dc.DrawLine(pen, startPt, endPt);
                if (graph.IsDirected)
                    DrawArrowHead(dc, endPt, unit, strokeBrush, 10);

                labelCenter = new Point((startPt.X + endPt.X) / 2, (startPt.Y + endPt.Y) / 2);
            }
        }

        DrawEdgeBadge(dc, edge, visualState, isSelected, labelCenter, strokeBrush, dpi);
    }

    private void DrawEdgeBadge(
        DrawingContext dc,
        GraphEdge edge,
        EdgeVisualState state,
        bool isSelected,
        Point center,
        Brush accentBrush,
        double dpi)
    {
        string text;
        if (snapshot.EdgeFlows is { } flows && flows.TryGetValue(edge.Id, out var flow))
            text = $"{Graph.FormatWeight(flow)}/{Graph.FormatWeight(edge.Weight)}";
        else if (showFlowFormat)
            text = $"0/{Graph.FormatWeight(edge.Weight)}";
        else
            text = Graph.FormatWeight(edge.Weight);

        var textBrush = state switch
        {
            EdgeVisualState.Default when !isSelected => Theme.BrushFor("Text"),
            EdgeVisualState.Rejected => Theme.BrushFor("Subtle"),
            _ => accentBrush
        };

        var formatted = new FormattedText(
            text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, BadgeFont, 11.5, textBrush, dpi);

        var padX = 6.0;
        var padY = 2.5;
        var rect = new Rect(
            center.X - formatted.Width / 2 - padX,
            center.Y - formatted.Height / 2 - padY,
            formatted.Width + padX * 2,
            formatted.Height + padY * 2);

        var bg = state switch
        {
            EdgeVisualState.Augmenting => Theme.BrushFor("ChangePanel"),
            EdgeVisualState.BackwardAugment => Theme.BrushFor("PivotPanel"),
            EdgeVisualState.Inspecting => Theme.BrushFor("ComparePanel"),
            EdgeVisualState.InTree or EdgeVisualState.ShortestPath => Theme.BrushFor("AccentPanel"),
            _ => Theme.BrushFor("Card")
        };

        var borderBrush = isSelected || state != EdgeVisualState.Default
            ? accentBrush
            : Theme.BrushFor("Border");

        dc.DrawRoundedRectangle(bg, new Pen(borderBrush, isSelected ? 1.6 : 1), rect, 5, 5);
        dc.DrawText(formatted, new Point(center.X - formatted.Width / 2, center.Y - formatted.Height / 2));
    }

    private void DrawNode(DrawingContext dc, GraphNode node, double dpi)
    {
        var center = ToScreen(node);
        var state = snapshot.NodeStates.TryGetValue(node.Id, out var st)
            ? st
            : NodeVisualState.Default;

        var isSelected = selectedNodeId == node.Id || pendingEdgeFromId == node.Id;
        var isHovered = hoveredNodeId == node.Id;

        var (fill, border, textBrush, showHalo) = ResolveNodeStyle(state, isSelected, isHovered);

        if (showHalo || isSelected)
        {
            var haloBrush = border.Clone();
            haloBrush.Opacity = isSelected ? 0.28 : 0.22;
            dc.DrawEllipse(haloBrush, null, center, NodeRadius + 6, NodeRadius + 6);
        }

        dc.DrawEllipse(fill, new Pen(border, isSelected || state != NodeVisualState.Default ? 2.4 : 1.7), center, NodeRadius, NodeRadius);

        var fontSize = node.Label.Length <= 2 ? 14.5 : node.Label.Length <= 4 ? 12.5 : 10.5;
        var labelText = new FormattedText(
            node.Label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, NodeFont, fontSize, textBrush, dpi);
        dc.DrawText(labelText, new Point(center.X - labelText.Width / 2, center.Y - labelText.Height / 2));

        // Всплывающая метка состояния над вершиной (например, d=7, #2, Исток (S), C1).
        if (snapshot.NodeBadges.TryGetValue(node.Id, out var badge) && !string.IsNullOrWhiteSpace(badge))
        {
            var badgeText = new FormattedText(
                badge, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, SmallBadgeFont, 10.5,
                state == NodeVisualState.Default ? Theme.BrushFor("Muted") : border, dpi);

            var padX = 5.5;
            var padY = 2.0;
            var bx = center.X - badgeText.Width / 2 - padX;
            var by = center.Y - NodeRadius - badgeText.Height - padY * 2 - 5;
            if (by < 4)
                by = center.Y + NodeRadius + 5;

            var rect = new Rect(bx, by, badgeText.Width + padX * 2, badgeText.Height + padY * 2);
            dc.DrawRoundedRectangle(Theme.BrushFor("Card"), new Pen(Theme.BrushFor("Border"), 1), rect, 4, 4);
            dc.DrawText(badgeText, new Point(bx + padX, by + padY));
        }
    }

    private (Brush Stroke, double Thickness, DashStyle Dash) ResolveEdgeStyle(EdgeVisualState state, bool selected, bool hovered)
    {
        if (selected)
            return (Theme.BrushFor("Accent"), 3.0, DashStyles.Solid);

        return state switch
        {
            EdgeVisualState.Inspecting => (Theme.BrushFor("Compare"), 3.2, DashStyles.Solid),
            EdgeVisualState.Augmenting => (Theme.BrushFor("Change"), 3.6, DashStyles.Solid),
            EdgeVisualState.BackwardAugment => (Theme.BrushFor("Pivot"), 3.4, DashStyles.Dash),
            EdgeVisualState.Saturated => (Theme.BrushFor("Saturated"), 2.8, DashStyles.Solid),
            EdgeVisualState.InTree => (Theme.BrushFor("Accent"), 3.4, DashStyles.Solid),
            EdgeVisualState.ShortestPath => (Theme.BrushFor("Accent"), 3.8, DashStyles.Solid),
            EdgeVisualState.Traversed => (Theme.BrushFor("Bar"), 2.6, DashStyles.Solid),
            EdgeVisualState.Rejected => (Theme.BrushFor("EdgeDim"), 1.6, DashStyles.Dash),
            _ => (hovered ? Theme.BrushFor("Text") : Theme.BrushFor("EdgeDefault"), hovered ? 2.4 : 1.9, DashStyles.Solid)
        };
    }

    private (Brush Fill, Brush Border, Brush Text, bool Halo) ResolveNodeStyle(NodeVisualState state, bool selected, bool hovered)
    {
        return state switch
        {
            NodeVisualState.Current => (Theme.BrushFor("ComparePanel"), Theme.BrushFor("Compare"), Theme.BrushFor("Compare"), true),
            NodeVisualState.Frontier => (Theme.BrushFor("ChangePanel"), Theme.BrushFor("Change"), Theme.BrushFor("Change"), false),
            NodeVisualState.Visited => (Theme.BrushFor("AccentPanel"), Theme.BrushFor("Bar"), Theme.BrushFor("Text"), false),
            NodeVisualState.InTree => (Theme.BrushFor("AccentPanel"), Theme.BrushFor("Accent"), Theme.BrushFor("Accent"), false),
            NodeVisualState.Path => (Theme.BrushFor("Accent"), Theme.BrushFor("Accent"), Theme.BrushFor("OnAccent"), true),
            NodeVisualState.Source => (Theme.BrushFor("AccentPanel"), Theme.BrushFor("Accent"), Theme.BrushFor("Accent"), true),
            NodeVisualState.Target => (Theme.BrushFor("PivotPanel"), Theme.BrushFor("Pivot"), Theme.BrushFor("Pivot"), true),
            NodeVisualState.MinCutSource => (Theme.BrushFor("AccentPanel"), Theme.BrushFor("Accent"), Theme.BrushFor("Accent"), false),
            NodeVisualState.MinCutSink => (Theme.BrushFor("PivotPanel"), Theme.BrushFor("Pivot"), Theme.BrushFor("Pivot"), false),
            _ => (
                hovered || selected ? Theme.BrushFor("Hover") : Theme.BrushFor("NodeFill"),
                selected ? Theme.BrushFor("Accent") : hovered ? Theme.BrushFor("Bar") : Theme.BrushFor("Border"),
                Theme.BrushFor("Text"),
                false)
        };
    }

    private static void DrawArrowHead(DrawingContext dc, Point tip, Vector direction, Brush brush, double size)
    {
        if (direction.Length < 1e-6)
            return;
        direction.Normalize();
        var perp = new Vector(-direction.Y, direction.X);
        var back = tip - direction * size;
        var left = back + perp * (size * 0.44);
        var right = back - perp * (size * 0.44);

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(tip, isFilled: true, isClosed: true);
            ctx.LineTo(left, isStroked: false, isSmoothJoin: false);
            ctx.LineTo(right, isStroked: false, isSmoothJoin: false);
        }
        geo.Freeze();
        dc.DrawGeometry(brush, null, geo);
    }

    private Point ToScreen(GraphNode node)
    {
        var usableW = Math.Max(1, ActualWidth - CanvasPadding * 2);
        var usableH = Math.Max(1, ActualHeight - CanvasPadding * 2);
        return new Point(CanvasPadding + node.X * usableW, CanvasPadding + node.Y * usableH);
    }

    private (double X, double Y) ToNormalized(Point p)
    {
        var usableW = Math.Max(1, ActualWidth - CanvasPadding * 2);
        var usableH = Math.Max(1, ActualHeight - CanvasPadding * 2);
        var nx = Math.Clamp((p.X - CanvasPadding) / usableW, 0.04, 0.96);
        var ny = Math.Clamp((p.Y - CanvasPadding) / usableH, 0.06, 0.94);
        return (nx, ny);
    }

    private GraphNode? HitTestNode(Point p)
    {
        for (var i = graph.Nodes.Count - 1; i >= 0; i--)
        {
            var node = graph.Nodes[i];
            var center = ToScreen(node);
            if ((p - center).Length <= NodeRadius + 5)
                return node;
        }
        return null;
    }

    private GraphEdge? HitTestEdge(Point p)
    {
        const double threshold = 11;
        GraphEdge? best = null;
        var bestDist = double.MaxValue;

        foreach (var edge in graph.Edges)
        {
            var from = graph.FindNode(edge.FromId);
            var to = graph.FindNode(edge.ToId);
            if (from is null || to is null)
                continue;

            var p1 = ToScreen(from);
            var p2 = ToScreen(to);
            double dist;

            if (edge.FromId == edge.ToId)
            {
                var center = new Point(p1.X, p1.Y - NodeRadius - 15);
                var badgeCenter = new Point(center.X, center.Y - 28);
                dist = Math.Min(Math.Abs((p - center).Length - 19), (p - badgeCenter).Length);
            }
            else if (graph.FindReverseEdge(edge) is not null)
            {
                var ctrl = GetCurveControlPoint(p1, p2, 34);
                dist = DistanceToQuadBezier(p, p1, ctrl, p2);
            }
            else
            {
                dist = DistanceToSegment(p, p1, p2);
            }

            if (dist <= threshold && dist < bestDist)
            {
                bestDist = dist;
                best = edge;
            }
        }

        return best;
    }

    private static Point GetCurveControlPoint(Point p1, Point p2, double offset)
    {
        var mid = new Point((p1.X + p2.X) / 2, (p1.Y + p2.Y) / 2);
        var dir = p2 - p1;
        if (dir.Length < 1)
            return mid;
        dir.Normalize();
        var normal = new Vector(-dir.Y, dir.X);
        return mid + normal * offset;
    }

    private static Point EvalQuadBezier(Point p0, Point p1, Point p2, double t)
    {
        var u = 1 - t;
        return new Point(
            u * u * p0.X + 2 * u * t * p1.X + t * t * p2.X,
            u * u * p0.Y + 2 * u * t * p1.Y + t * t * p2.Y);
    }

    private static Point TrimAlongCurveStart(Point p0, Point ctrl, Point p2, double radius)
    {
        for (var i = 1; i <= 32; i++)
        {
            var pt = EvalQuadBezier(p0, ctrl, p2, i / 32.0);
            if ((pt - p0).Length >= radius)
                return pt;
        }
        return p0;
    }

    private static Point TrimAlongCurveEnd(Point p0, Point ctrl, Point p2, double radius)
    {
        for (var i = 31; i >= 0; i--)
        {
            var pt = EvalQuadBezier(p0, ctrl, p2, i / 32.0);
            if ((pt - p2).Length >= radius)
                return pt;
        }
        return p2;
    }

    private static double DistanceToSegment(Point p, Point a, Point b)
    {
        var ab = b - a;
        var lenSq = ab.LengthSquared;
        if (lenSq < 1e-6)
            return (p - a).Length;
        var t = Math.Clamp(((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / lenSq, 0, 1);
        var proj = new Point(a.X + t * ab.X, a.Y + t * ab.Y);
        return (p - proj).Length;
    }

    private static double DistanceToQuadBezier(Point p, Point p0, Point p1, Point p2)
    {
        var min = double.MaxValue;
        var prev = p0;
        for (var i = 1; i <= 16; i++)
        {
            var cur = EvalQuadBezier(p0, p1, p2, i / 16.0);
            min = Math.Min(min, DistanceToSegment(p, prev, cur));
            prev = cur;
        }
        return min;
    }
}
