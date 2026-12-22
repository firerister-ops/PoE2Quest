using System.Collections;
using Vec = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private Poe2Live.TerrainData? _dreadTerrain;
    private BitArray? _dreadFloor;

    private Goal? DreadnoughtGoal(Vec player, IReadOnlyList<Mark> marks,
        IReadOnlyList<Dot> entities, Poe2Live.TerrainData? terrain)
    {
        const string hint = "Победите Джаманру";
        var first = UniqueTile(marks, "DreadnoughtArena_03");
        var final = UniqueTile(marks, "DreadnoughtArena");
        if (terrain != null)
        {
            int start = Cell(player, terrain.Width, terrain.Height);
            if (start < 0 || terrain.Walkable[start] == 0) return null;
            if (!ReferenceEquals(_dreadTerrain, terrain) || _dreadFloor == null || !_dreadFloor[start])
            {
                _dreadTerrain = terrain;
                _dreadFloor = ConnectedFloor(terrain, start);
            }
        }

        bool Reachable(Vec point) => terrain != null && Cell(point, terrain.Width, terrain.Height) is int cell
            && cell >= 0 && _dreadFloor![cell];
        bool InFinal(Vec point) => final is { } tile && (tile.Footprint?.Contains(point) ??
            Vec.DistanceSquared(point, tile.Center) <= 253 * 253);

        // The moving deck and the sand arena are separate components of one area.
        // Old replays have no terrain. Use the actual final arena footprint there.
        bool second = terrain != null ? final is { } end && Reachable(end.Center) : InFinal(player);
        bool corpse = false;
        foreach (var e in entities)
        {
            if (!e.HasLife || e.Grid == Vec.Zero || !NameMatches(e.Metadata, "PerennialKing")) continue;
            if (!e.IsAlive)
            {
                if (second && InFinal(e.Grid)) corpse = true;
                continue;
            }
            if (terrain != null ? !Reachable(e.Grid) : InFinal(e.Grid) != second) continue;
            if (e.HpCur < e.HpMax || Vec.DistanceSquared(e.Grid, player) <= 184 * 184)
                return Signal(e, "jamanra", hint);
        }
        if (corpse)
        {
            _passed.Add("jamanra");
            return null;
        }
        var arena = second ? final : first;
        if (arena is not { } target || terrain != null && !Reachable(target.Center)) return null;
        return new(new(_area, _area, TravelStage, [], "jamanra", "tile", target.Name, hint),
            "t:" + target.Key, target.Center);
    }
}
