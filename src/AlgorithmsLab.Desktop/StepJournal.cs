using AlgorithmsLab.Domain;

namespace AlgorithmsLab.Desktop;

internal sealed class StepJournal
{
    public const int PageSize = 6;
    private readonly List<LogLine> lines = [];
    private readonly object gate = new();

    public int Append(GraphStep step)
    {
        lock (gate)
        {
            var number = lines.Count + 1;
            lines.Add(new LogLine(number, step.Kind, step.Message));
            return number;
        }
    }

    public (int Page, int PageCount, LogLine[] Lines) Read(int requestedPage, int? maxCount = null)
    {
        lock (gate)
        {
            var effectiveCount = maxCount is { } limit ? Math.Min(lines.Count, limit) : lines.Count;
            if (effectiveCount <= 0)
                return (0, 0, []);

            var pageCount = (effectiveCount + PageSize - 1) / PageSize;
            var page = Math.Clamp(requestedPage, 0, pageCount - 1);
            var start = page * PageSize;
            var length = Math.Min(PageSize, effectiveCount - start);
            var slice = new LogLine[length];
            for (var i = 0; i < length; i++)
                slice[i] = lines[start + i];

            return (page, pageCount, slice);
        }
    }
}

internal sealed record LogLine(int Index, GraphStepKind Kind, string Message)
{
    public string Number => Index.ToString("D3");
    public string Category => Kind switch
    {
        GraphStepKind.Start => "СТАРТ",
        GraphStepKind.Visit => "ВИЗИТ",
        GraphStepKind.Inspect => "ПРОВЕРКА",
        GraphStepKind.Update => "ОБНОВЛЕНИЕ",
        GraphStepKind.Augment => "ПОТОК",
        GraphStepKind.Select => "ВЫБОР",
        GraphStepKind.Reject => "ОТКЛОНЕНО",
        GraphStepKind.Path => "ПУТЬ",
        GraphStepKind.Phase => "ЭТАП",
        GraphStepKind.Complete => "ГОТОВО",
        _ => ""
    };
}
