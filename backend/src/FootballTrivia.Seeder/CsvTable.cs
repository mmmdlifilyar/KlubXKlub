using Microsoft.VisualBasic.FileIO;
using System.IO.Compression;

namespace FootballTrivia.Seeder;

internal sealed class CsvTable : IDisposable
{
    private readonly TextFieldParser _parser;
    private readonly Stream _stream;
    private readonly Dictionary<string, int> _columns;

    public CsvTable(string path)
    {
        var file = File.OpenRead(path);
        _stream = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
            ? new GZipStream(file, CompressionMode.Decompress)
            : file;
        _parser = new TextFieldParser(_stream, System.Text.Encoding.UTF8, detectEncoding: true)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        _parser.SetDelimiters(",");
        var headers = _parser.ReadFields() ?? throw new InvalidDataException($"CSV header missing: {path}");
        _columns = headers.Select((name, index) => (Key: Normalize(name), index))
            .ToDictionary(x => x.Key, x => x.index, StringComparer.OrdinalIgnoreCase);
    }

    public IEnumerable<string?[]> ReadRows()
    {
        while (!_parser.EndOfData)
            yield return _parser.ReadFields() ?? [];
    }

    public string? Value(string?[] row, params string[] aliases)
    {
        foreach (var alias in aliases)
            if (_columns.TryGetValue(Normalize(alias), out var index) && index < row.Length)
                return string.IsNullOrWhiteSpace(row[index]) ? null : row[index]!.Trim();
        return null;
    }

    public void Require(params string[] aliases)
    {
        if (!aliases.Any(alias => _columns.ContainsKey(Normalize(alias))))
            throw new InvalidDataException($"Required CSV column missing (accepted: {string.Join(", ", aliases)}).");
    }

    private static string Normalize(string value) => value.Trim().TrimStart('\uFEFF').ToLowerInvariant();
    public void Dispose()
    {
        _parser.Dispose();
        _stream.Dispose();
    }
}
