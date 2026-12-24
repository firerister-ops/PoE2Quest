using System.IO;
using System.Reflection;
using System.Text.Json;
using POE2Radar.Core.Game;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;
using V = System.Numerics.Vector2;

// Only the current visit owns these coordinates. Observations contain object deltas.
internal sealed class RecordedScene(CampaignGuide guide, string area)
{
    private readonly Dictionary<uint, string> _metadata = [];
    private readonly Dictionary<uint, Dot> _points = [];
    private readonly Dictionary<string, Dot> _objects = [];
    public List<Mark> Marks { get; } = [];
    public Dot[] Entities { get; private set; } = [];

    public static string Text(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) ? value.ToString() : "";

    public static V Position(JsonElement obj) =>
        new(obj.GetProperty("x").GetSingle(), obj.GetProperty("y").GetSingle());

    public void Observe(JsonElement frame)
    {
        if (frame.TryGetProperty("missingPointOfInterestIds", out var missing))
            foreach (var id in missing.EnumerateArray()) _points.Remove(id.GetUInt32());
        if (frame.TryGetProperty("missingHandles", out var removed))
            foreach (var handle in removed.EnumerateArray()) _objects.Remove(handle.GetString()!);

        if (frame.TryGetProperty("pointsOfInterest", out var points))
        foreach (var point in points.EnumerateArray())
        {
            uint id = point.GetProperty("EntityId").GetUInt32();
            var name = Text(point, "Metadata");
            if (id >= 0x40000000 || !guide.WantsEntity(name)) continue;
            _metadata[id] = name;
            if (Text(point, "ObservedInFrame") != "True") { _points.Remove(id); continue; }
            var p = point.GetProperty("Position");
            var grid = new V(p.GetProperty("X").GetSingle(), p.GetProperty("Y").GetSingle());
            _points[id] = new(id, 0, grid, default, default, name, 0, 0, true, 0, default, false,
                Text(point, "IsCompleted") == "True")
            {
                CanTarget = Text(point, "CanTarget") switch { "True" => true, "False" => false, _ => null }
            };
        }

        if (frame.TryGetProperty("objects", out var objects))
        foreach (var obj in objects.EnumerateArray())
        {
            var handle = Text(obj, "handle");
            _objects.Remove(handle);
            if (!obj.TryGetProperty("entityId", out var raw) || !raw.TryGetUInt32(out uint id) ||
                id >= 0x40000000) continue;
            var name = Text(obj, "metadata");
            if (name.Length == 0) name = _metadata.GetValueOrDefault(id, "");
            if (name == "Metadata/MiscellaneousObjects/WorldItem")
            {
                name = Text(obj, "itemMetadata");
                if (!CampaignGuide.IsCampaignItem(name)) continue;
            }
            if (!guide.WantsEntity(name)) continue;
            int.TryParse(Text(obj, "life"), out var hp);
            int.TryParse(Text(obj, "maximumLife"), out var max);
            _objects[handle] = new(id, 0, Position(obj), default, default, name, hp, max, true, 0, default,
                Text(obj, "opened") == "True", Text(obj, "iconComplete") == "True");
        }
        var active = new Dictionary<uint, Dot>(_points);
        foreach (var obj in _objects.Values) active[obj.Id] = obj;
        Entities = active.Values.ToArray();
    }

    // Reuse the radar's private clustering code without exposing another product API.
    private static readonly Func<List<(int x, int y)>, int, List<List<(int x, int y)>>> Cluster =
        typeof(Poe2Live).GetMethod("ClusterTiles", BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate<Func<List<(int,int)>, int, List<List<(int,int)>>>>();

    public void Tiles(JsonElement frame)
    {
        if (!frame.TryGetProperty("tileCells", out var cells)) return;
        Marks.Clear();
        var paths = frame.GetProperty("tileNames").EnumerateArray()
            .ToDictionary(t => t.GetProperty("id").GetInt32(), t => Text(t, "name"));
        foreach (var group in cells.EnumerateArray().Where(t => t.TryGetProperty("tdt", out _))
                     .GroupBy(t => t.GetProperty("tdt").GetInt32()))
        {
            if (!paths.TryGetValue(group.Key, out var path)) continue;
            var label = CustomLandmarkData.TryMatch(area, path);
            if (label == null && !guide.WantsTile(path)) continue;
            var points = group.Select(t => (t.GetProperty("col").GetInt32(), t.GetProperty("row").GetInt32())).ToList();
            foreach (var cluster in Cluster(points, 2))
            {
                var center = new V((float)(cluster.Average(c => c.x) * 23), (float)(cluster.Average(c => c.y) * 23));
                var name = Path.GetFileNameWithoutExtension(path);
                Marks.Add(new(name, path, center, cluster.Count, label)
                {
                    Footprint = Poe2Live.TileFootprint.FromCells(cluster),
                    RiverTiles = area == "G1_1" && name == "EncampmentFront_01" ? cluster : null
                });
            }
        }
    }
}
