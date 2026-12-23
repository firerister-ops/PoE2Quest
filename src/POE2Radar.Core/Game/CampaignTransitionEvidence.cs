using System.Security.Cryptography;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private Poe2Live.TerrainData? _transitionTerrain;
    private IReadOnlyList<Poe2Live.Landmark>? _transitionMarks;
    private Vec? _transitionEvidence;
    private string? _transitionRule;
    private Poe2Live.TileFootprint[] _transitionFootprints = [];

    private bool TryResolveRecordedTransition(Rule rule, IReadOnlyList<Poe2Live.Landmark> marks,
        Poe2Live.TerrainData? terrain, out Goal? goal, out string? search)
    {
        goal = null;
        search = null;
        if (!TransitionEvidence.TryGet(_area, rule.Key, out var sample) ||
            (terrain == null && rule.Key != "journey")) return false;
        if (!ReferenceEquals(_transitionTerrain, terrain) || !ReferenceEquals(_transitionMarks, marks) ||
            _transitionRule != rule.Key)
        {
            _transitionTerrain = terrain;
            _transitionMarks = marks;
            _transitionRule = rule.Key;
            _transitionFootprints = marks.Where(m => TileMatches(rule, m) && m.Footprint.HasValue)
                .Select(m => m.Footprint!.Value).ToArray();
            _transitionEvidence = terrain == null ? null : sample.Resolve(terrain, _transitionFootprints);
        }
        if (_transitionFootprints.Length == 0) return false;

        var exits = _anchors.Values.Where(a => a.Name == "AreaTransition_Animate" &&
                _transitionFootprints.Any(f => f.Contains(a.Grid)) &&
                (_transitionEvidence is not { } recorded || Vec.DistanceSquared(a.Grid, recorded) <= 23 * 23))
            .Take(2).ToArray();
        var leg = rule with { Stage = TravelStage, Selector = "entity", Match = "AreaTransition_Animate",
            Hint = sample.Hint };
        if (exits.Length == 1)
            goal = new(leg, "e:" + exits[0].Id, exits[0].Grid, exits[0].Id);
        else if (_transitionEvidence is { } position)
            goal = new(leg, $"gate:{rule.Key}:{(int)position.X},{(int)position.Y}", position);
        // Unknown cliff layout: retain the tile approach until the real gate streams in.
        if (goal == null && rule.Key == "journey") return false;
        if (goal == null) search = sample.Search;
        return true;
    }
}

internal readonly record struct TransitionEvidence(int Width, int Height, int GateX, int GateY,
    string Signature, string Hint, string Search)
{
    // PoeScope visit #42: actual exit (369,778) on the 9x6 tile group at (207,690).
    // Fingerprints cover just the local binary clearance masks. Gate coordinates
    // are relative to the footprint, so translated and rotated placements can match.
    private static readonly Dictionary<(string Area, string Rule), TransitionEvidence> Samples = new()
    {
        [("G1_11", "farm")] = new(207, 138, 162, 88,
            "F344EAB7D8E9696B39CC6D26D24EEA5BED22E82A2B6936EF94F5C2DFA2785CED",
            "Переход на фермы Огама", "Найдите переход на фермы Огама"),
        // Kedge Bay: exit (2976,1447) on the 18x6 cliff starting at (2622,1380).
        [("G4_2_1", "journey")] = new(414, 138, 354, 67,
            "DCD3485FE29A911E7208A6530082F1E438EBF59EC1C0A47F255DD7765C58FE61",
            "Journey’s End · Dark Mists", "")
    };

    internal static bool TryGet(string area, string rule, out TransitionEvidence sample) =>
        Samples.TryGetValue((area, rule), out sample);

    internal Vec? Resolve(Poe2Live.TerrainData terrain, IReadOnlyList<Poe2Live.TileFootprint> footprints)
    {
        Vec? match = null;
        var normalized = new byte[Width * Height];
        foreach (var f in footprints)
        {
            if (f.Left < 0 || f.Top < 0 || f.Left + f.Width > terrain.Width || f.Top + f.Height > terrain.Height)
                continue;
            for (int turns = 0; turns < 4; turns++)
            {
                bool odd = (turns & 1) != 0;
                if (f.Width != (odd ? Height : Width) || f.Height != (odd ? Width : Height)) continue;
                for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    var (rx, ry) = Rotate(x, y, turns);
                    normalized[y * Width + x] = terrain.Walkable[(f.Top + ry) * terrain.Width + f.Left + rx];
                }
                if (Convert.ToHexString(SHA256.HashData(normalized)) != Signature) continue;
                var (gx, gy) = Rotate(GateX, GateY, turns);
                var point = new Vec(f.Left + gx, f.Top + gy);
                if (match is { } previous && point != previous) return null;
                match = point;
            }
        }
        return match;
    }

    private (int X, int Y) Rotate(int x, int y, int turns) => turns switch
    {
        1 => (Height - 1 - y, x),
        2 => (Width - 1 - x, Height - 1 - y),
        3 => (y, Width - 1 - x),
        _ => (x, y)
    };
}
