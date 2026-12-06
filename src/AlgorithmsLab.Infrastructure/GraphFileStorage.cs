using System.Globalization;
using System.Text;
using System.Text.Json;
using AlgorithmsLab.Application;
using AlgorithmsLab.Domain;

namespace AlgorithmsLab.Infrastructure;

public sealed class GraphFileStorage : IGraphStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public Graph Load(string path, bool? forceDirected = null)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Файл графа не найден.", path);

        var ext = Path.GetExtension(path);
        return string.Equals(ext, ".json", StringComparison.OrdinalIgnoreCase)
            ? LoadJson(path, forceDirected)
            : LoadCsv(path, forceDirected);
    }

    public void Save(string path, Graph graph)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var ext = Path.GetExtension(path);
        if (string.Equals(ext, ".json", StringComparison.OrdinalIgnoreCase))
            SaveJson(path, graph);
        else
            SaveAdjacencyCsv(path, graph);
    }

    public void ExportIncidenceCsv(string path, Graph graph)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var matrix = graph.ToIncidenceMatrix();
        var sb = new StringBuilder();
        sb.Append(';');
        sb.AppendLine(string.Join(';', matrix.NodeLabels.Select(EscapeCsv)));

        for (var r = 0; r < matrix.EdgeLabels.Length; r++)
        {
            sb.Append(EscapeCsv(matrix.EdgeLabels[r]));
            for (var c = 0; c < matrix.NodeLabels.Length; c++)
            {
                sb.Append(';');
                sb.Append(Graph.FormatWeight(matrix.Values[r, c]));
            }
            sb.AppendLine();
        }

        File.WriteAllText(path, sb.ToString(), Utf8Bom);
    }

    private static void SaveAdjacencyCsv(string path, Graph graph)
    {
        var matrix = graph.ToAdjacencyMatrix();
        var sb = new StringBuilder();
        sb.Append(';');
        sb.AppendLine(string.Join(';', matrix.Labels.Select(EscapeCsv)));

        for (var i = 0; i < matrix.Labels.Length; i++)
        {
            sb.Append(EscapeCsv(matrix.Labels[i]));
            for (var j = 0; j < matrix.Labels.Length; j++)
            {
                sb.Append(';');
                sb.Append(Graph.FormatWeight(matrix.Weights[i, j]));
            }
            sb.AppendLine();
        }

        File.WriteAllText(path, sb.ToString(), Utf8Bom);
    }

    private static Graph LoadCsv(string path, bool? forceDirected)
    {
        var lines = File.ReadAllLines(path, Encoding.UTF8)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.StartsWith('#'))
            .ToArray();

        if (lines.Length == 0)
            throw new FormatException("CSV-файл пуст.");

        var delimiter = DetectDelimiter(lines[0]);
        var rows = lines.Select(line => SplitCsvLine(line, delimiter)).ToArray();

        // Проверяем, является ли первая строка заголовком с именами вершин.
        var hasHeader = rows.Length >= 2 &&
                        (string.IsNullOrEmpty(rows[0][0]) || !TryParseNumber(rows[0][0], out _));

        string[] labels;
        double[,] weights;

        if (hasHeader)
        {
            var n = rows[0].Length - 1;
            if (n <= 0 || rows.Length - 1 != n)
                throw new FormatException($"Ожидалась квадратная матрица смежности с заголовками, найдено строк: {rows.Length - 1}, столбцов: {n}.");

            labels = new string[n];
            for (var i = 0; i < n; i++)
                labels[i] = string.IsNullOrWhiteSpace(rows[0][i + 1]) ? $"V{i + 1}" : rows[0][i + 1].Trim();

            weights = new double[n, n];
            for (var i = 0; i < n; i++)
            {
                var row = rows[i + 1];
                if (row.Length < n + 1)
                    throw new FormatException($"В строке {i + 2} недостаточно столбцов (ожидалось {n + 1}, найдено {row.Length}).");

                if (!string.IsNullOrWhiteSpace(row[0]))
                    labels[i] = row[0].Trim();

                for (var j = 0; j < n; j++)
                {
                    if (!TryParseNumber(row[j + 1], out var val))
                        throw new FormatException($"Некорректный вес «{row[j + 1]}» в ячейке [{labels[i]}, {labels[j]}].");
                    weights[i, j] = val;
                }
            }
        }
        else
        {
            var n = rows.Length;
            labels = Enumerable.Range(0, n).Select(i => i < 26 ? ((char)('A' + i)).ToString() : $"V{i + 1}").ToArray();
            weights = new double[n, n];
            for (var i = 0; i < n; i++)
            {
                if (rows[i].Length != n)
                    throw new FormatException($"Ожидалась квадратная матрица {n}×{n}, но в строке {i + 1} найдено {rows[i].Length} значений.");

                for (var j = 0; j < n; j++)
                {
                    if (!TryParseNumber(rows[i][j], out var val))
                        throw new FormatException($"Некорректный вес «{rows[i][j]}» в строке {i + 1}, столбце {j + 1}.");
                    weights[i, j] = val;
                }
            }
        }

        return Graph.FromAdjacencyMatrix(labels, weights, forceDirected);
    }

    private static void SaveJson(string path, Graph graph)
    {
        var dto = new GraphDto
        {
            IsDirected = graph.IsDirected,
            Nodes = graph.Nodes.Select(n => new NodeDto { Id = n.Id, Label = n.Label, X = Math.Round(n.X, 4), Y = Math.Round(n.Y, 4) }).ToList(),
            Edges = graph.Edges.Select(e => new EdgeDto { From = e.FromId, To = e.ToId, Weight = e.Weight }).ToList()
        };

        File.WriteAllText(path, JsonSerializer.Serialize(dto, JsonOptions), Utf8Bom);
    }

    private static Graph LoadJson(string path, bool? forceDirected)
    {
        var json = File.ReadAllText(path, Encoding.UTF8);
        var dto = JsonSerializer.Deserialize<GraphDto>(json, JsonOptions)
            ?? throw new FormatException("Не удалось разобрать JSON-файл графа.");

        var graph = new Graph(forceDirected ?? dto.IsDirected);
        var idMap = new Dictionary<int, int>();

        for (var i = 0; i < dto.Nodes.Count; i++)
        {
            var n = dto.Nodes[i];
            var added = graph.AddNode(n.Label, n.X, n.Y);
            idMap[n.Id] = added.Id;
        }

        foreach (var e in dto.Edges)
        {
            if (idMap.TryGetValue(e.From, out var from) && idMap.TryGetValue(e.To, out var to))
                graph.AddOrUpdateEdge(from, to, e.Weight);
        }

        return graph;
    }

    private static char DetectDelimiter(string line)
    {
        var semicolons = line.Count(c => c == ';');
        var commas = line.Count(c => c == ',');
        var tabs = line.Count(c => c == '\t');
        if (tabs >= semicolons && tabs >= commas && tabs > 0)
            return '\t';
        if (semicolons >= commas && semicolons > 0)
            return ';';
        return ',';
    }

    private static string[] SplitCsvLine(string line, char delimiter)
    {
        var cells = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == delimiter && !inQuotes)
            {
                cells.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        cells.Add(current.ToString().Trim());
        return cells.ToArray();
    }

    private static bool TryParseNumber(string raw, out double value)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-" || raw == "∞")
        {
            value = 0;
            return raw == "-" || string.IsNullOrWhiteSpace(raw);
        }

        var normalized = raw.Trim().Replace(',', '.');
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(';') || value.Contains(',') || value.Contains('"'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private sealed class GraphDto
    {
        public bool IsDirected { get; set; }
        public List<NodeDto> Nodes { get; set; } = [];
        public List<EdgeDto> Edges { get; set; } = [];
    }

    private sealed class NodeDto
    {
        public int Id { get; set; }
        public string Label { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
    }

    private sealed class EdgeDto
    {
        public int From { get; set; }
        public int To { get; set; }
        public double Weight { get; set; }
    }
}
