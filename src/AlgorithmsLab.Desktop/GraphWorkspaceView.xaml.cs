using System.Globalization;
using System.IO;
using IoPath = System.IO.Path;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using AlgorithmsLab.Application;
using AlgorithmsLab.Domain;
using AlgorithmsLab.Infrastructure;
using Microsoft.Win32;

namespace AlgorithmsLab.Desktop;

public enum GraphTaskMode
{
    Traversal,
    MaxFlow,
    Mst,
    ShortestPath
}

public partial class GraphWorkspaceView : UserControl
{
    private readonly GraphWorkflows workflows = new();
    private readonly IGraphStorage storage = new GraphFileStorage();

    private GraphTaskMode mode;
    private Graph graph = new();
    private Graph? lastSpanningTree;
    private bool initialized;
    private bool syncingUi;

    public GraphWorkspaceView()
    {
        InitializeComponent();
        Canvas.GraphModified += OnGraphModified;
        Canvas.SelectionChanged += OnSelectionChanged;
        Canvas.QuickEditRequested += OnQuickEditRequested;
        MatrixView.AdjacencyApplied += OnMatrixApplied;
        MatrixView.ExportRequested += OnMatrixExportRequested;
        MatrixView.ErrorOccurred += msg => Playback.ShowStatus(msg, error: true);
    }

    public void Configure(GraphTaskMode taskMode)
    {
        mode = taskMode;
        initialized = false;

        switch (mode)
        {
            case GraphTaskMode.Traversal:
                TitleText.Text = "Редактор графов и обходы";
                SubtitleText.Text = "Добавляйте, перемещайте и редактируйте вершины, рёбра и матрицы. Наблюдайте пошаговый обход в ширину (BFS) и глубину (DFS).";
                MethodBox.ItemsSource = new MethodChoice[]
                {
                    new("BFS · в ширину", "Обход в ширину (BFS)", "O(V + E)",
                        "Просматривает вершины по уровням удалённости с помощью очереди (FIFO), отмечая порядок и вес дерева обхода.",
                        TraversalMethod.Bfs),
                    new("DFS · в глубину", "Обход в глубину (DFS)", "O(V + E)",
                        "Углубляется по ветвям графа с помощью стека вызовов (LIFO), возвращаясь назад при достижении тупика.",
                        TraversalMethod.Dfs)
                };
                StartNodeLabel.Text = "Старт";
                TargetNodeGroup.Visibility = Visibility.Collapsed;
                DirectedGroup.Visibility = Visibility.Visible;
                AltPresetButton.Visibility = Visibility.Visible;
                AltPresetButton.Content = "Из ТЗ (a–d)";
                Canvas.ShowFlowFormat = false;
                NewWeightLabel.Text = "Вес:";
                SetGraph(GraphPresets.CreateTraversalDemo());
                break;

            case GraphTaskMode.MaxFlow:
                TitleText.Text = "Транспортная сеть · Макс. поток";
                SubtitleText.Text = "Редактируйте узлы и пропускные способности дуг. Алгоритм Эдмондса–Карпа пошагово находит увеличивающие пути и максимальный поток.";
                MethodBox.ItemsSource = new MethodChoice[]
                {
                    new("Эдмондс–Карп (BFS)", "Максимальный поток · Эдмондс–Карп", "O(V · E²)",
                        "Реализация алгоритма Форда–Фалкерсона: на каждом шаге BFS ищет кратчайший увеличивающий путь в остаточной сети и проталкивает поток Δ.",
                        null)
                };
                StartNodeLabel.Text = "Исток (S)";
                TargetNodeLabel.Text = "Сток (T)";
                TargetNodeGroup.Visibility = Visibility.Visible;
                DirectedGroup.Visibility = Visibility.Collapsed;
                Canvas.ShowFlowFormat = true;
                NewWeightLabel.Text = "Проп. сп.:";
                NewEdgeWeightBox.Text = "10";
                Canvas.DefaultEdgeWeight = 10;
                SetGraph(GraphPresets.CreateTransportNetworkDemo());
                break;

            case GraphTaskMode.Mst:
                TitleText.Text = "Минимальное остовное дерево";
                SubtitleText.Text = "Постройте минимальный остов взвешенного графа алгоритмами Прима или Крускала и сохраните граф или остовное дерево в файл.";
                MethodBox.ItemsSource = new MethodChoice[]
                {
                    new("Алгоритм Прима", "МОД · Алгоритм Прима", "O(E log V)",
                        "Выращивает остов из стартовой вершины, на каждом шаге присоединяя минимальное ребро, выходящее из текущего дерева.",
                        MstMethod.Prim),
                    new("Алгоритм Крускала", "МОД · Алгоритм Крускала", "O(E log E)",
                        "Сортирует все рёбра по весу и последовательно добавляет те, которые соединяют разные компоненты связности без образования цикла.",
                        MstMethod.Kruskal)
                };
                StartNodeLabel.Text = "Старт";
                TargetNodeGroup.Visibility = Visibility.Collapsed;
                DirectedGroup.Visibility = Visibility.Collapsed;
                SaveMstButton.Visibility = Visibility.Visible;
                Canvas.ShowFlowFormat = false;
                NewWeightLabel.Text = "Вес:";
                SetGraph(GraphPresets.CreateMstDemo());
                break;

            case GraphTaskMode.ShortestPath:
                TitleText.Text = "Поиск кратчайшего пути";
                SubtitleText.Text = "Выберите начальную и конечную вершины графа и проследите пошаговую релаксацию расстояний алгоритмами Дейкстры и Беллмана–Форда.";
                MethodBox.ItemsSource = new MethodChoice[]
                {
                    new("Алгоритм Дейкстры", "Кратчайший путь · Дейкстра", "O((V + E) log V)",
                        "На каждом шаге фиксирует непосещённую вершину с минимальной оценкой расстояния и релаксирует исходящие из неё рёбра (веса ≥ 0).",
                        ShortestPathMethod.Dijkstra),
                    new("Беллман–Форд", "Кратчайший путь · Беллман–Форд", "O(V · E)",
                        "Выполняет до V−1 проходов релаксации всех рёбер. Поддерживает отрицательные веса и обнаруживает отрицательные циклы.",
                        ShortestPathMethod.BellmanFord)
                };
                StartNodeLabel.Text = "Откуда";
                TargetNodeLabel.Text = "Куда";
                TargetNodeGroup.Visibility = Visibility.Visible;
                DirectedGroup.Visibility = Visibility.Visible;
                AltPresetButton.Visibility = Visibility.Visible;
                AltPresetButton.Content = "Отриц. веса";
                Canvas.ShowFlowFormat = false;
                NewWeightLabel.Text = "Вес:";
                SetGraph(GraphPresets.CreateShortestPathDemo());
                break;
        }

        BuildLegend();
        initialized = true;
        MethodBox.SelectedIndex = 0;
        UpdateMethodBanner();
    }

    public void SetCompact(bool compact)
    {
        TitleText.FontSize = compact ? 22 : 28;
        TitleText.LineHeight = compact ? 27 : 34;
        SubtitleText.FontSize = compact ? 12 : 13.5;
        SubtitleText.Margin = compact ? new Thickness(0, 3, 0, 9) : new Thickness(0, 4, 0, 12);
        InputsCard.Padding = compact ? new Thickness(12, 10, 12, 10) : new Thickness(15, 12, 15, 12);
        InputsCard.Margin = compact ? new Thickness(0, 0, 0, 10) : new Thickness(0, 0, 0, 12);
        ChartCard.Padding = compact ? new Thickness(12) : new Thickness(16);
        CanvasHost.Height = compact ? 250 : 320;
        SplitGapColumn.Width = new GridLength(compact ? 10 : 15);
        PlaybackColumn.Width = new GridLength(compact ? 236 : 288);
        Playback.SetCompact(compact);
    }

    public void RefreshTheme()
    {
        Canvas.RefreshTheme();
        BuildLegend();
    }

    public Task CloseAsync() => Playback.CloseAsync();

    private void SetGraph(Graph newGraph)
    {
        if (mode == GraphTaskMode.MaxFlow)
            newGraph.SetDirected(true);
        else if (mode == GraphTaskMode.Mst)
            newGraph.SetDirected(false);

        graph = newGraph;
        lastSpanningTree = null;
        SaveMstButton.IsEnabled = false;
        Playback.ClearHistory();
        Canvas.SetGraph(graph);

        syncingUi = true;
        try
        {
            DirectedCheck.IsChecked = graph.IsDirected;
            RefreshNodeSelectors(preferDefaults: true);
        }
        finally
        {
            syncingUi = false;
        }

        RefreshActiveMatrix();
        ResetLiveInfo();
    }

    private void RefreshNodeSelectors(bool preferDefaults = false)
    {
        var prevStart = (StartNodeBox.SelectedItem as GraphNode)?.Id;
        var prevTarget = (TargetNodeBox.SelectedItem as GraphNode)?.Id;

        StartNodeBox.ItemsSource = null;
        StartNodeBox.ItemsSource = graph.Nodes;
        TargetNodeBox.ItemsSource = null;
        TargetNodeBox.ItemsSource = graph.Nodes;

        if (graph.Nodes.Count == 0)
            return;

        if (preferDefaults && mode == GraphTaskMode.MaxFlow)
        {
            var s = graph.FindNodeByLabel("S") ?? graph.Nodes[0];
            var t = graph.FindNodeByLabel("T") ?? graph.Nodes[^1];
            StartNodeBox.SelectedItem = s;
            TargetNodeBox.SelectedItem = t;
            return;
        }

        StartNodeBox.SelectedItem = graph.Nodes.FirstOrDefault(n => n.Id == prevStart) ?? graph.Nodes[0];
        TargetNodeBox.SelectedItem = graph.Nodes.FirstOrDefault(n => n.Id == prevTarget) ?? graph.Nodes[^1];
    }

    private void BuildLegend()
    {
        LegendPanel.Children.Clear();

        (string ResourceKey, string Label)[] items = mode switch
        {
            GraphTaskMode.Traversal =>
            [
                ("Compare", "Текущая вершина / проверка"),
                ("Change", "В очереди / стеке"),
                ("Bar", "Посещено / дерево обхода"),
                ("EdgeDim", "Пропущенное ребро")
            ],
            GraphTaskMode.MaxFlow =>
            [
                ("Accent", "Исток (S) / S-разрез"),
                ("Pivot", "Сток (T) / обратная дуга"),
                ("Change", "Увеличивающий путь"),
                ("Saturated", "Насыщенная дуга (f = C)"),
                ("Bar", "Частично загружена")
            ],
            GraphTaskMode.Mst =>
            [
                ("Compare", "Рассматриваемое ребро"),
                ("Accent", "Включено в остов"),
                ("EdgeDim", "Отклонено (цикл / лишнее)")
            ],
            GraphTaskMode.ShortestPath =>
            [
                ("Compare", "Текущая вершина / релаксация"),
                ("Change", "В очереди оценок"),
                ("Accent", "Кратчайший путь"),
                ("Bar", "Дерево кратчайших путей"),
                ("Pivot", "Целевая вершина")
            ],
            _ => []
        };

        foreach (var (res, label) in items)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 4) };
            var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            dot.SetResourceReference(Shape.FillProperty, res);
            var text = new TextBlock { Text = label, FontSize = 11 };
            text.Style = (Style)FindResource("MutedText");
            sp.Children.Add(dot);
            sp.Children.Add(text);
            LegendPanel.Children.Add(sp);
        }
    }

    private void MethodChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized)
            return;

        UpdateMethodBanner();
        Playback.ClearHistory();
        Canvas.ClearSnapshot();
        ResetLiveInfo();
    }

    private void UpdateMethodBanner()
    {
        if (MethodBox.SelectedItem is not MethodChoice choice)
            return;

        ChartTitle.Text = choice.Title;
        ComplexityText.Text = choice.Complexity;
        StageText.Text = "Как работает алгоритм";
        ExplanationText.Text = choice.Explanation;

        if (mode == GraphTaskMode.Mst)
        {
            var isPrim = choice.Tag is MstMethod.Prim;
            StartNodeGroup.Visibility = isPrim ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void EndpointChanged(object sender, SelectionChangedEventArgs e)
    {
        if (syncingUi || !initialized)
            return;

        Playback.ClearHistory();
        Canvas.ClearSnapshot();
        ResetLiveInfo();
    }

    private void DirectedToggled(object sender, RoutedEventArgs e)
    {
        if (syncingUi)
            return;

        graph.SetDirected(DirectedCheck.IsChecked == true);
        Canvas.ClearSnapshot();
        Canvas.InvalidateVisual();
        Playback.ClearHistory();
        RefreshActiveMatrix();
        UpdateSelectionBar();
        Playback.ShowStatus(graph.IsDirected ? "Режим: ориентированный граф" : "Режим: неориентированный граф");
    }

    private void ToolChanged(object sender, RoutedEventArgs e)
    {
        if (Canvas is null)
            return;

        Canvas.Tool = sender == ToolAddNode ? GraphEditorTool.AddNode
            : sender == ToolAddEdge ? GraphEditorTool.AddEdge
            : sender == ToolDelete ? GraphEditorTool.Delete
            : GraphEditorTool.Select;
    }

    private void ViewModeChanged(object sender, RoutedEventArgs e)
    {
        if (Canvas is null || MatrixView is null)
            return;

        var showCanvas = ViewCanvasRadio.IsChecked == true;
        Canvas.Visibility = showCanvas ? Visibility.Visible : Visibility.Collapsed;
        EditorToolbar.Visibility = showCanvas ? Visibility.Visible : Visibility.Collapsed;
        MatrixView.Visibility = showCanvas ? Visibility.Collapsed : Visibility.Visible;

        if (!showCanvas)
            RefreshActiveMatrix();
    }

    private void RefreshActiveMatrix()
    {
        if (ViewCanvasRadio.IsChecked == true)
            return;

        var incidence = ViewIncRadio.IsChecked == true;
        MatrixView.Bind(graph, incidence, canEdit: !Playback.IsRunning);
    }

    private void NewEdgeWeightChanged(object sender, TextChangedEventArgs e)
    {
        if (Canvas is null)
            return;

        var raw = NewEdgeWeightBox.Text.Trim().Replace(',', '.');
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            Canvas.DefaultEdgeWeight = val;
    }

    private void OnGraphModified()
    {
        lastSpanningTree = null;
        SaveMstButton.IsEnabled = false;
        Playback.ClearHistory();
        syncingUi = true;
        try
        {
            RefreshNodeSelectors();
        }
        finally
        {
            syncingUi = false;
        }
        RefreshActiveMatrix();
        UpdateSelectionBar();
        ResetLiveInfo();
    }

    private void OnSelectionChanged(int? nodeId, int? edgeId) => UpdateSelectionBar();

    private void OnQuickEditRequested(int? nodeId, int? edgeId)
    {
        UpdateSelectionBar();
        SelectionValueBox.Focus();
        SelectionValueBox.SelectAll();
    }

    private void UpdateSelectionBar()
    {
        if (Canvas.SelectedNodeId is { } nid && graph.FindNode(nid) is { } node)
        {
            SelectionBar.Visibility = Visibility.Visible;
            SelectionTitle.Text = $"Вершина «{node.Label}» · метка:";
            SelectionValueBox.Text = node.Label;
            ReverseEdgeBtn.Visibility = Visibility.Collapsed;
            return;
        }

        if (Canvas.SelectedEdgeId is { } eid && graph.Edges.FirstOrDefault(e => e.Id == eid) is { } edge)
        {
            var arrow = graph.IsDirected ? "→" : "—";
            SelectionBar.Visibility = Visibility.Visible;
            SelectionTitle.Text = mode == GraphTaskMode.MaxFlow
                ? $"Дуга {graph.LabelOf(edge.FromId)}{arrow}{graph.LabelOf(edge.ToId)} · проп. сп.:"
                : $"Ребро {graph.LabelOf(edge.FromId)}{arrow}{graph.LabelOf(edge.ToId)} · вес:";
            SelectionValueBox.Text = Graph.FormatWeight(edge.Weight);
            ReverseEdgeBtn.Visibility = graph.IsDirected && edge.FromId != edge.ToId ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        SelectionBar.Visibility = Visibility.Collapsed;
    }

    private void SelectionValueKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplySelectionClick(sender, e);
            e.Handled = true;
        }
    }

    private void ApplySelectionClick(object sender, RoutedEventArgs e)
    {
        if (Canvas.SelectedNodeId is { } nid && graph.FindNode(nid) is { } node)
        {
            var label = SelectionValueBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(label))
            {
                Playback.ShowStatus("Имя вершины не может быть пустым.", error: true);
                return;
            }
            if (graph.Nodes.Any(n => n.Id != nid && string.Equals(n.Label, label, StringComparison.OrdinalIgnoreCase)))
            {
                Playback.ShowStatus($"Вершина с именем «{label}» уже существует.", error: true);
                return;
            }

            node.Label = label;
            Canvas.InvalidateVisual();
            OnGraphModified();
            Playback.ShowStatus($"Вершина переименована в «{label}»");
            return;
        }

        if (Canvas.SelectedEdgeId is { } eid && graph.Edges.FirstOrDefault(x => x.Id == eid) is { } edge)
        {
            var raw = SelectionValueBox.Text.Trim().Replace(',', '.');
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var weight))
            {
                Playback.ShowStatus("Введите корректное числовое значение веса.", error: true);
                return;
            }
            if (mode == GraphTaskMode.MaxFlow && weight <= 0)
            {
                Playback.ShowStatus("Пропускная способность должна быть > 0.", error: true);
                return;
            }

            edge.Weight = weight;
            Canvas.InvalidateVisual();
            OnGraphModified();
            Playback.ShowStatus($"Вес ребра обновлён: {Graph.FormatWeight(weight)}");
        }
    }

    private void ReverseEdgeClick(object sender, RoutedEventArgs e)
    {
        if (Canvas.SelectedEdgeId is not { } eid || graph.Edges.FirstOrDefault(x => x.Id == eid) is not { } edge)
            return;
        if (graph.FindReverseEdge(edge) is not null)
        {
            Playback.ShowStatus("Встречная дуга уже существует.", error: true);
            return;
        }

        (edge.FromId, edge.ToId) = (edge.ToId, edge.FromId);
        Canvas.InvalidateVisual();
        OnGraphModified();
        Playback.ShowStatus("Направление дуги изменено");
    }

    private void DeleteSelectedClick(object sender, RoutedEventArgs e)
    {
        if (Canvas.SelectedNodeId is { } nid)
        {
            graph.RemoveNode(nid);
            Canvas.SelectNone();
            OnGraphModified();
            Playback.ShowStatus("Вершина удалена");
        }
        else if (Canvas.SelectedEdgeId is { } eid)
        {
            graph.RemoveEdge(eid);
            Canvas.SelectNone();
            OnGraphModified();
            Playback.ShowStatus("Ребро удалено");
        }
    }

    private void AutoLayoutClick(object sender, RoutedEventArgs e)
    {
        if (mode == GraphTaskMode.MaxFlow)
        {
            var s = (StartNodeBox.SelectedItem as GraphNode)?.Id;
            var t = (TargetNodeBox.SelectedItem as GraphNode)?.Id;
            graph.ApplyLayeredLayout(s, t);
        }
        else
        {
            graph.ApplyCircleLayout();
        }
        Canvas.InvalidateVisual();
        Playback.ShowStatus("Вершины графа упорядочены");
    }

    private void ClearGraphClick(object sender, RoutedEventArgs e)
    {
        var empty = new Graph(isDirected: mode == GraphTaskMode.MaxFlow || graph.IsDirected);
        SetGraph(empty);
        Playback.ShowStatus("Холст очищен — добавьте новые вершины и рёбра");
    }

    private void OnMatrixApplied()
    {
        Canvas.ClearSnapshot();
        Canvas.InvalidateVisual();
        Playback.ClearHistory();
        lastSpanningTree = null;
        SaveMstButton.IsEnabled = false;
        Playback.ShowStatus($"Матрица применена · вершин {graph.Nodes.Count}, рёбер {graph.Edges.Count}");
    }

    private void OnMatrixExportRequested(bool incidence)
    {
        var dialog = new SaveFileDialog
        {
            Title = incidence ? "Экспорт матрицы инцидентности" : "Экспорт матрицы смежности",
            Filter = "CSV таблица (*.csv)|*.csv",
            FileName = incidence ? "incidence-matrix.csv" : "adjacency-matrix.csv"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            if (incidence)
                storage.ExportIncidenceCsv(dialog.FileName, graph);
            else
                storage.Save(dialog.FileName, graph);

            Playback.ShowStatus($"Матрица сохранена: {IoPath.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            Playback.ShowStatus(ex.Message, error: true);
        }
    }

    private void LoadPresetClick(object sender, RoutedEventArgs e)
    {
        var preset = mode switch
        {
            GraphTaskMode.Traversal => GraphPresets.CreateTraversalDemo(),
            GraphTaskMode.MaxFlow => GraphPresets.CreateTransportNetworkDemo(),
            GraphTaskMode.Mst => GraphPresets.CreateMstDemo(),
            GraphTaskMode.ShortestPath => GraphPresets.CreateShortestPathDemo(),
            _ => GraphPresets.CreateTraversalDemo()
        };
        SetGraph(preset);
        Playback.ShowStatus("Загружен демонстрационный граф");
    }

    private void LoadAltPresetClick(object sender, RoutedEventArgs e)
    {
        if (mode == GraphTaskMode.Traversal)
        {
            SetGraph(GraphPresets.CreateSpecExample());
            Playback.ShowStatus("Загружен пример графа из ТЗ (a, b, c, d)");
        }
        else if (mode == GraphTaskMode.ShortestPath)
        {
            SetGraph(GraphPresets.CreateNegativeWeightDemo());
            MethodBox.SelectedIndex = 1; // Переключаем на Беллмана–Форда!
            Playback.ShowStatus("Загружен граф с отрицательными весами (Беллман–Форд)");
        }
    }

    private void GenerateRandomClick(object sender, RoutedEventArgs e)
    {
        var count = mode == GraphTaskMode.MaxFlow ? 6 : 7;
        var generated = GraphPresets.GenerateRandomGraph(
            count,
            directed: mode == GraphTaskMode.MaxFlow || graph.IsDirected,
            transportNetwork: mode == GraphTaskMode.MaxFlow);
        SetGraph(generated);
        Playback.ShowStatus($"Сгенерирован случайный граф · вершин {generated.Nodes.Count}, рёбер {generated.Edges.Count}");
    }

    private void OpenFileClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Загрузить граф из файла",
            Filter = "Файлы графов (*.csv;*.json)|*.csv;*.json|CSV матрица смежности (*.csv)|*.csv|JSON граф (*.json)|*.json"
        };

        var examplesDir = IoPath.Combine(AppContext.BaseDirectory, "Examples");
        if (Directory.Exists(examplesDir))
            dialog.InitialDirectory = examplesDir;

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            bool? forceDirected = mode switch
            {
                GraphTaskMode.MaxFlow => true,
                GraphTaskMode.Mst => false,
                _ => null
            };
            var loaded = storage.Load(dialog.FileName, forceDirected);
            if (mode == GraphTaskMode.MaxFlow && IoPath.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                var s = loaded.FindNodeByLabel("S")?.Id ?? loaded.Nodes.FirstOrDefault()?.Id;
                var t = loaded.FindNodeByLabel("T")?.Id ?? loaded.Nodes.LastOrDefault()?.Id;
                loaded.ApplyLayeredLayout(s, t);
            }

            SetGraph(loaded);
            Playback.ShowStatus($"Загружен файл {IoPath.GetFileName(dialog.FileName)} · вершин {loaded.Nodes.Count}, рёбер {loaded.Edges.Count}");
        }
        catch (Exception ex)
        {
            Playback.ShowStatus(ex.Message, error: true);
        }
    }

    private void SaveFileClick(object sender, RoutedEventArgs e)
    {
        var defaultName = mode switch
        {
            GraphTaskMode.MaxFlow => "transport-network.json",
            GraphTaskMode.Mst => "graph-mst.json",
            GraphTaskMode.ShortestPath => "graph-path.json",
            _ => "graph.json"
        };

        var dialog = new SaveFileDialog
        {
            Title = "Сохранить граф в файл",
            Filter = "JSON граф с координатами (*.json)|*.json|CSV матрица смежности (*.csv)|*.csv",
            FileName = defaultName
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            storage.Save(dialog.FileName, graph);
            Playback.ShowStatus($"Граф сохранён: {IoPath.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            Playback.ShowStatus(ex.Message, error: true);
        }
    }

    private void SaveMstClick(object sender, RoutedEventArgs e)
    {
        if (lastSpanningTree is null)
            return;

        var dialog = new SaveFileDialog
        {
            Title = "Сохранить минимальное остовное дерево",
            Filter = "JSON остов с координатами (*.json)|*.json|CSV матрица смежности (*.csv)|*.csv",
            FileName = "spanning-tree.json"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            storage.Save(dialog.FileName, lastSpanningTree);
            Playback.ShowStatus($"Остовное дерево сохранено: {IoPath.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            Playback.ShowStatus(ex.Message, error: true);
        }
    }

    private async void StartAlgorithm(object sender, RoutedEventArgs e)
    {
        if (graph.Nodes.Count == 0)
        {
            Playback.ShowStatus("Добавьте хотя бы одну вершину графа.", error: true);
            return;
        }

        // При запуске переключаемся на холст, чтобы сразу видеть визуализацию.
        if (ViewCanvasRadio.IsChecked != true)
            ViewCanvasRadio.IsChecked = true;

        var choice = MethodBox.SelectedItem as MethodChoice;
        var startId = (StartNodeBox.SelectedItem as GraphNode)?.Id ?? graph.Nodes[0].Id;
        var targetId = (TargetNodeBox.SelectedItem as GraphNode)?.Id ?? graph.Nodes[^1].Id;
        var workingGraph = graph.Clone();

        SetEditingEnabled(false);
        Canvas.SelectNone();
        try
        {
            await Playback.RunAsync<object?>((report, token) =>
            {
                void Emit(GraphStep step)
                {
                    report(step, () => ApplyStepVisual(step));
                }

                switch (mode)
                {
                    case GraphTaskMode.Traversal:
                        var tMethod = choice?.Tag is TraversalMethod tm ? tm : TraversalMethod.Bfs;
                        return workflows.RunTraversal(workingGraph, startId, tMethod, Emit, token);

                    case GraphTaskMode.MaxFlow:
                        return workflows.RunMaxFlow(workingGraph, startId, targetId, Emit, token);

                    case GraphTaskMode.Mst:
                        var mMethod = choice?.Tag is MstMethod mm ? mm : MstMethod.Prim;
                        return workflows.RunMst(workingGraph, startId, mMethod, Emit, token);

                    case GraphTaskMode.ShortestPath:
                        var sMethod = choice?.Tag is ShortestPathMethod sm ? sm : ShortestPathMethod.Dijkstra;
                        return workflows.RunShortestPath(workingGraph, startId, targetId, sMethod, Emit, token);

                    default:
                        return null;
                }
            },
            completed: result =>
            {
                if (result is MstResult mst)
                {
                    lastSpanningTree = mst.SpanningTree;
                    SaveMstButton.IsEnabled = true;
                }
            });
        }
        finally
        {
            SetEditingEnabled(true);
            RefreshActiveMatrix();
        }
    }

    private void ApplyStepVisual(GraphStep step)
    {
        Canvas.ApplySnapshot(step.Snapshot);
        StageText.Text = step.Stage;
        ExplanationText.Text = step.Message;
        AuxTitle.Text = string.IsNullOrWhiteSpace(step.Snapshot.AuxiliaryTitle)
            ? "Состояние алгоритма"
            : step.Snapshot.AuxiliaryTitle;
        AuxItems.ItemsSource = step.Snapshot.AuxiliaryItems ?? ["—"];
        MetricLabel.Text = step.Snapshot.MetricLabel;
        MetricValue.Text = string.IsNullOrWhiteSpace(step.Snapshot.MetricValue) ? "—" : step.Snapshot.MetricValue;
    }

    private void ResetLiveInfo()
    {
        UpdateMethodBanner();
        AuxTitle.Text = "Структура данных";
        AuxItems.ItemsSource = new[] { $"Вершин: {graph.Nodes.Count}", $"Рёбер: {graph.Edges.Count}" };
        MetricLabel.Text = mode switch
        {
            GraphTaskMode.MaxFlow => "Максимальный поток",
            GraphTaskMode.Mst => "Вес остова",
            GraphTaskMode.ShortestPath => "Длина пути",
            _ => "Посещено"
        };
        MetricValue.Text = "—";
    }

    private void SetEditingEnabled(bool enabled)
    {
        InputsContainer.IsEnabled = enabled;
        EditorToolbar.IsEnabled = enabled;
        Canvas.IsEditable = enabled;
    }

    private sealed record MethodChoice(string Name, string Title, string Complexity, string Explanation, object? Tag)
    {
        public override string ToString() => Name;
    }
}
