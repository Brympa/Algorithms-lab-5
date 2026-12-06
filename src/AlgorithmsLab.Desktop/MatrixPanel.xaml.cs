using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using AlgorithmsLab.Domain;

namespace AlgorithmsLab.Desktop;

public partial class MatrixPanel : UserControl
{
    private DataTable? currentTable;
    private Graph? boundGraph;
    private bool showingIncidence;
    private bool editable = true;

    public event Action? AdjacencyApplied;
    public event Action<bool>? ExportRequested;
    public event Action<string>? ErrorOccurred;

    public MatrixPanel() => InitializeComponent();

    public void Bind(Graph graph, bool incidence, bool canEdit)
    {
        boundGraph = graph;
        showingIncidence = incidence;
        editable = canEdit && !incidence;

        MatrixGrid.Columns.Clear();
        MatrixGrid.ItemsSource = null;
        currentTable = new DataTable();

        if (incidence)
            BindIncidence(graph);
        else
            BindAdjacency(graph);

        MatrixGrid.IsReadOnly = !editable;
        ApplyButton.Visibility = editable ? Visibility.Visible : Visibility.Collapsed;
        MatrixGrid.Items.Refresh();
    }

    private void BindAdjacency(Graph graph)
    {
        var matrix = graph.ToAdjacencyMatrix();
        var table = currentTable!;
        table.Columns.Add("Вершина");

        MatrixGrid.Columns.Add(new DataGridTextColumn
        {
            Header = " ",
            Binding = new Binding("[0]"),
            IsReadOnly = true,
            Width = new DataGridLength(56)
        });

        for (var j = 0; j < matrix.Labels.Length; j++)
        {
            var colName = $"C{j}";
            table.Columns.Add(colName);
            MatrixGrid.Columns.Add(new DataGridTextColumn
            {
                Header = matrix.Labels[j],
                Binding = new Binding($"[{j + 1}]"),
                IsReadOnly = !editable,
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                MinWidth = 48
            });
        }

        for (var i = 0; i < matrix.Labels.Length; i++)
        {
            var row = table.NewRow();
            row[0] = matrix.Labels[i];
            for (var j = 0; j < matrix.Labels.Length; j++)
                row[j + 1] = Graph.FormatWeight(matrix.Weights[i, j]);
            table.Rows.Add(row);
        }

        MatrixGrid.ItemsSource = table.DefaultView;
        HintText.Text = editable
            ? "Измените веса в ячейках (0 = нет ребра) и нажмите «Применить матрицу»."
            : "Матрица смежности (только просмотр во время работы алгоритма).";
    }

    private void BindIncidence(Graph graph)
    {
        var matrix = graph.ToIncidenceMatrix();
        var table = currentTable!;
        table.Columns.Add("Ребро");

        MatrixGrid.Columns.Add(new DataGridTextColumn
        {
            Header = graph.IsDirected ? "Дуга" : "Ребро",
            Binding = new Binding("[0]"),
            IsReadOnly = true,
            Width = new DataGridLength(96)
        });

        for (var j = 0; j < matrix.NodeLabels.Length; j++)
        {
            table.Columns.Add($"N{j}");
            MatrixGrid.Columns.Add(new DataGridTextColumn
            {
                Header = matrix.NodeLabels[j],
                Binding = new Binding($"[{j + 1}]"),
                IsReadOnly = true,
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                MinWidth = 48
            });
        }

        for (var r = 0; r < matrix.EdgeLabels.Length; r++)
        {
            var row = table.NewRow();
            row[0] = matrix.EdgeLabels[r];
            for (var c = 0; c < matrix.NodeLabels.Length; c++)
                row[c + 1] = Graph.FormatWeight(matrix.Values[r, c]);
            table.Rows.Add(row);
        }

        MatrixGrid.ItemsSource = table.DefaultView;
        HintText.Text = graph.IsDirected
            ? "Матрица инцидентности орграфа: в строке (u, v) вес указан в столбце вершины назначения v."
            : "Матрица инцидентности неориентированного графа: вес ребра {u, v} указан в столбцах u и v.";
    }

    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        if (boundGraph is null || currentTable is null || showingIncidence || !editable)
            return;

        MatrixGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        MatrixGrid.CommitEdit(DataGridEditingUnit.Row, true);

        var n = boundGraph.Nodes.Count;
        if (currentTable.Rows.Count != n)
            return;

        var parsed = new double[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                var raw = (currentTable.Rows[i][j + 1]?.ToString() ?? "0").Trim().Replace(',', '.');
                if (string.IsNullOrEmpty(raw))
                    raw = "0";
                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
                {
                    ErrorOccurred?.Invoke($"Некорректное число «{raw}» в ячейке [{boundGraph.Nodes[i].Label}, {boundGraph.Nodes[j].Label}].");
                    return;
                }
                parsed[i, j] = val;
            }
        }

        // Обновляем рёбра графа с сохранением позиций вершин!
        boundGraph.Edges.Clear();
        if (boundGraph.IsDirected)
        {
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    if (Math.Abs(parsed[i, j]) > 1e-9)
                        boundGraph.AddOrUpdateEdge(boundGraph.Nodes[i].Id, boundGraph.Nodes[j].Id, parsed[i, j]);
                }
            }
        }
        else
        {
            for (var i = 0; i < n; i++)
            {
                for (var j = i; j < n; j++)
                {
                    var w = Math.Abs(parsed[i, j]) > 1e-9 ? parsed[i, j] : parsed[j, i];
                    if (Math.Abs(w) > 1e-9)
                        boundGraph.AddOrUpdateEdge(boundGraph.Nodes[i].Id, boundGraph.Nodes[j].Id, w);
                }
            }
        }

        BindAdjacency(boundGraph);
        AdjacencyApplied?.Invoke();
    }

    private void ExportClick(object sender, RoutedEventArgs e) =>
        ExportRequested?.Invoke(showingIncidence);
}
