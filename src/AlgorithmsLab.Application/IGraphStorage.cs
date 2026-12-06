using AlgorithmsLab.Domain;

namespace AlgorithmsLab.Application;

public interface IGraphStorage
{
    Graph Load(string path, bool? forceDirected = null);
    void Save(string path, Graph graph);
    void ExportIncidenceCsv(string path, Graph graph);
}
