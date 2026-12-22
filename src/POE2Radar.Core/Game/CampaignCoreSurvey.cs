using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

internal sealed record CoreSurvey(long Session, uint Instance, string Area, int[] Tiles, string[] Empty);

public sealed partial class CampaignGuide
{
    // Only search hints use this state. A later real item or checkpoint still
    // wins even if its room was previously searched without finding anything.
    private CoreSurvey? _survey;
    private readonly HashSet<int> _seenFloor = [];
    private readonly HashSet<string> _emptyRooms = [];
    private readonly Dictionary<CampaignSearchArea, Dictionary<int, Vec>> _floorByRoom = [];
    private CampaignSearchArea[] _remaining = [];

    private void EnterCoreMap()
    {
        _remaining = [];
        _floorByRoom.Clear();
        _seenFloor.Clear();
        _emptyRooms.Clear();
        if (_survey is { } saved && saved.Area == _area && saved.Session == _gameSession &&
            saved.Instance == _instance && _instance != 0)
        {
            _seenFloor.UnionWith(saved.Tiles);
            _emptyRooms.UnionWith(saved.Empty);
        }
    }

    private void RetireEmptyRooms(Vec player, IReadOnlyList<Poe2Live.EntityDot> entities, Poe2Live.TerrainData? terrain)
    {
        if (SearchAreas.Count == 0) return;
        // A missing entity snapshot during a load says nothing about a room.
        bool observed = entities.Any(e => e.Grid != Vec.Zero && (_area == "G3_6_1"
            ? NameMatches(e.Metadata, EntranceSocket) : NameMatches(e.Metadata, Generator)));
        bool changed = false;
        foreach (var room in SearchAreas)
        {
            var key = RoomKey(room);
            if (!observed || _emptyRooms.Contains(key)) continue;
            if (room.Radius <= 3 * WorkshopCell)
            {
                if (Vec.Distance(player, room.Center) > 2 * WorkshopCell) continue;
            }
            else
            {
                if (terrain == null) continue;
                if (!_floorByRoom.TryGetValue(room, out var floor))
                    _floorByRoom[room] = floor = SearchFloor(room, terrain);
                if (floor.Count == 0) continue;
                bool complete = true;
                foreach (var (index, center) in floor)
                {
                    if (_seenFloor.Contains(index)) continue;
                    if (Vec.DistanceSquared(player, center) <= 92 * 92)
                        changed |= _seenFloor.Add(index);
                    else complete = false;
                }
                if (!complete) continue;
            }
            changed |= _emptyRooms.Add(key);
        }
        if (changed) _survey = new(_gameSession, _instance, _area, _seenFloor.ToArray(), _emptyRooms.ToArray());
        var visible = SearchAreas.Where(r => !_emptyRooms.Contains(RoomKey(r)));
        if (!_remaining.SequenceEqual(visible)) _remaining = visible.ToArray();
        SearchAreas = _remaining;
    }

    // Only walkable parts of a wing count, not walls or the central corridor
    // inside its outline. Each 23-cell tile is retired within four tiles of
    // its centre, inside the shortest recorded ground-item discovery range.
    private Dictionary<int, Vec> SearchFloor(CampaignSearchArea room, Poe2Live.TerrainData terrain)
    {
        Dictionary<int, Vec> floor = [];
        var socket = _area == "G3_6_2" ? Closest(Generator, room.Center) : default;
        var other = _anchors.Values.FirstOrDefault(a => a.Name == Generator && a.Grid != socket.Grid);
        int x0 = Math.Max(0, (int)(room.Center.X - room.Radius));
        int y0 = Math.Max(0, (int)(room.Center.Y - room.Radius));
        int x1 = Math.Min(terrain.Width - 1, (int)(room.Center.X + room.Radius));
        int y1 = Math.Min(terrain.Height - 1, (int)(room.Center.Y + room.Radius));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            if (terrain.Walkable[y * terrain.Width + x] == 0) continue;
            Vec p = new(x,y);
            if (Vec.DistanceSquared(p, room.Center) > room.Radius * room.Radius) continue;
            if (other.Id != 0 && Vec.Dot(p - socket.Grid, socket.Grid - other.Grid) <= 0) continue;
            int col = x / 23, row = y / 23;
            floor.TryAdd((row << 16) | col, new(col * 23 + 11, row * 23 + 11));
        }
        return floor;
    }
}
