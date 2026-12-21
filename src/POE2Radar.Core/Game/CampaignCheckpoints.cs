using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public readonly record struct CampaignCheckpoint(uint Id, bool IsWaypoint, float X, float Y, int ApproachX, int ApproachY);

public sealed partial class CampaignGuide
{
    private readonly Dictionary<string, CheckpointVisit> _checkpointVisits = new(StringComparer.Ordinal);

    private bool CanUseCheckpoints => IsCampaign && _instance != 0 && !_area.EndsWith("_town", StringComparison.Ordinal);

    public IReadOnlyList<CampaignCheckpoint> Checkpoints =>
        CanUseCheckpoints && _checkpointVisits.TryGetValue(_area, out var visit) && visit.Instance == _instance
            ? visit.Points : [];

    internal static bool CheckpointKind(string metadata, out bool waypoint)
    {
        waypoint = false;
        if (!metadata.StartsWith("Metadata/MiscellaneousObjects/", StringComparison.Ordinal)) return false;
        if (NameMatches(metadata, "Waypoint") || NameMatches(metadata, "Waypoint_LongActivationRadius") ||
            NameMatches(metadata, "WaypointTimePresent") || NameMatches(metadata, "WaypointTimePast"))
            return waypoint = true;
        return NameMatches(metadata, "Checkpoint") || NameMatches(metadata, "CheckpointRadius60") ||
            NameMatches(metadata, "CheckpointBoss") || NameMatches(metadata, "CheckpointBoss_Rustking") ||
            NameMatches(metadata, "CheckpointBoss_Blackjaw") || NameMatches(metadata, "Checkpoint_DominusBusts") ||
            NameMatches(metadata, "CheckpointTutorial");
    }

    /// <summary>Game checkpoints activate on approach. Seeing a POI from far away supplies only coordinates.</summary>
    public void ObserveCheckpointApproaches(Vec player, IReadOnlyList<Dot> entities, Poe2Live.TerrainData terrain)
    {
        if (!CanUseCheckpoints || _suppressed || player == Vec.Zero) return;
        int x = (int)player.X, y = (int)player.Y;
        if (x < 0 || y < 0 || x >= terrain.Width || y >= terrain.Height ||
            terrain.Walkable[y * terrain.Width + x] == 0) return;
        var previous = Checkpoints;
        var points = previous;
        foreach (var e in entities)
        {
            if (!e.Poi || e.CanTarget != true || !CheckpointKind(e.Metadata, out var waypoint) || e.Grid == Vec.Zero ||
                Vec.DistanceSquared(e.Grid, player) > 23 * 23 || points.Any(p => p.Id == e.Id))
                continue;
            // Keep the walkable contact position. The object's own grid cell may be blocked.
            points = [.. points, new CampaignCheckpoint(e.Id, waypoint, e.Grid.X, e.Grid.Y, x, y)];
        }
        if (!ReferenceEquals(previous, points))
            _checkpointVisits[_area] = new(_area, _instance, points.ToArray());
    }
}

internal sealed record CheckpointVisit(string Area, uint Instance, CampaignCheckpoint[] Points);
internal sealed record CheckpointProgress(long GameSession, CheckpointVisit[] Visits);
