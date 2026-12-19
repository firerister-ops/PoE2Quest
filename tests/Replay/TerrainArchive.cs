using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using POE2Radar.Core.Game;

internal sealed class TerrainArchive
{
    internal sealed record Entry(Guid VisitId, string AreaScope, DateTimeOffset Utc,
        int Width, int Height, string Hash, string File);

    private readonly string _directory;
    private readonly ILookup<(Guid, string), Entry> _index;
    private string? _loaded;
    private Poe2Live.TerrainData? _grid;

    public TerrainArchive(string run)
    {
        _directory = Path.Combine(run, "terrain");
        var index = Path.Combine(_directory, "index.jsonl");
        IEnumerable<string> lines = File.Exists(index) ? File.ReadLines(index) : [];
        _index = lines.Select(line => JsonSerializer.Deserialize<Entry>(line, JsonSerializerOptions.Web)
                ?? throw new InvalidDataException(index))
            .OrderBy(e => e.Utc).ToLookup(e => (e.VisitId, e.AreaScope));
    }

    public Entry? At(Guid visit, string scope, DateTimeOffset utc) =>
        _index[(visit, scope)].LastOrDefault(e => e.Utc <= utc);

    public Poe2Live.TerrainData Read(Entry entry)
    {
        var (w, h) = (entry.Width, entry.Height);
        if (w <= 0 || h <= 0 || entry.Hash is not { Length: 64 } || !entry.Hash.All(Uri.IsHexDigit) ||
            entry.File != $"{w}x{h}-{entry.Hash}.bin.gz")
            throw new InvalidDataException($"Invalid terrain index for {entry.VisitId}");
        if (_loaded == entry.File) return _grid!;

        using var file = File.OpenRead(Path.Combine(_directory, entry.File));
        using var zip = new GZipStream(file, CompressionMode.Decompress);
        var cells = new byte[checked(w*h)];
        zip.ReadExactly(cells);
        if (zip.ReadByte() != -1 || Convert.ToHexString(SHA256.HashData(cells)) != entry.Hash)
            throw new InvalidDataException($"Wrong length or digest for {entry.File}");
        // PoeScope stores clearance. Radar treats every nonzero nibble as walkable.
        for (int i = 0; i < cells.Length; i++)
            cells[i] = cells[i] == 0 ? (byte)0 : (byte)1;
        _loaded = entry.File;
        return _grid = new(cells, w, h);
    }
}
