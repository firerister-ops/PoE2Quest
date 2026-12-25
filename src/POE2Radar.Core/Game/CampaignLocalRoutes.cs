using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // Some cross-area rules are bosses or hand-ins. Only destination landmarks
    // should be replaced by an animated transition in the same footprint.
    private static bool DestinationTile(string key) => key is
        "woods" or "spikes" or "roots" or "cemetery" or "draven" or "asinia" or "village" or "manor"
        or "mine" or "gates" or "pits" or "lost" or "shrines" or "grotto" or "mourning" or "spires"
        or "ziggurat" or "barrens" or "waterways" or "wetlands" or "machine" or "sanctum" or "apex"
        or "aggorat" or "chambers" or "caverns" or "prison" or "excavation" or "heart" or "hallowed"
        or "gardens" or "estates" or "procession" or "terraces" or "domain" or "nexus"
        or "asala" or "thaumaturge" or "tavakai" or "oriana";

    private Goal? TileExit(Goal selected, IReadOnlyList<Poe2Live.Landmark> marks)
    {
        if (selected.Rule.Selector == "entity") return null;
        foreach (var m in marks)
        {
            if (m.Center != selected.Grid || m.Footprint is not { } bounds || !TileMatches(selected.Rule, m)) continue;
            Anchor? gate = null;
            foreach (var a in _anchors.Values)
            {
                if (a.Name != "AreaTransition_Animate" || !bounds.Contains(a.Grid)) continue;
                if (gate != null) return null;
                gate = a;
            }
            if (gate is { } exit)
                return new(selected.Rule with { Stage = TravelStage, Selector = "entity", Match = exit.Name },
                    "e:" + exit.Id, exit.Grid, exit.Id);
        }
        return null;
    }

    // A tile identifies the correct branch. A nearby observed transition gives the exact end.
    private Goal? RefineExit(Vec player, Goal selected)
    {
        if (selected.Rule.Selector == "entity") return null;
        var name = selected.Rule.Key == "den" ? "AreaTransition_Animate_Toggleable" : "AreaTransition_Animate";
        var matches = _anchors.Values.Where(a => a.Name == name && Vec.Distance(a.Grid, selected.Grid) <= 6 * 23)
            .OrderBy(a => Vec.DistanceSquared(a.Grid, selected.Grid)).Take(2).ToArray();
        if (matches.Length != 1) return null;
        // Freythorn round trips can span the whole zone once the gate is identified.
        if (selected.Rule.Key is not ("freythorn" or "freythornExit" or "excavation") &&
            Vec.Distance(player, matches[0].Grid) > 10 * 23) return null;
        var exit = matches[0];
        return new(selected.Rule with { Stage = TravelStage, Selector = "entity", Match = exit.Name },
            "e:" + exit.Id, exit.Grid, exit.Id);
    }

    private Goal? ApproachedDream(Vec player, IReadOnlyList<Poe2Live.Landmark> marks)
    {
        if (_current?.Rule.Key == "mentor") return null;
        Goal? best = null;
        float limit = 10 * 23;
        foreach (var rule in _rules)
        {
            if (rule.Key is not ("asala" or "tavakai" or "thaumaturge") || Done(rule)) continue;
            foreach (var m in marks)
            {
                if (!TileMatches(rule, m)) continue;
                float distance = Vec.Distance(player, m.Center);
                if (distance > limit || !_anchors.Values.Any(a => a.Name == "AreaTransition_Animate" &&
                        Vec.Distance(a.Grid, m.Center) < 5 * 23)) continue;
                limit = distance;
                best = new(rule, "t:" + m.Key, m.Center);
            }
        }
        return best == null ? null : TileExit(best, marks) ?? best;
    }

    private bool OnwardEvidence(Vec player, Poe2Live.Landmark exit, IReadOnlyList<Poe2Live.Landmark> marks)
    {
        if (_area == "G5_7")
        {
            // A late capture can start in the Pantheon group beyond the Phanos detour.
            if (_anchors.Values.Any(a => a.Name == "CedrusPantheon" && Vec.Distance(player, a.Grid) <= 69) &&
                _anchors.Values.Any(a => a.Name == "InnocenceTemple" && Vec.Distance(player, a.Grid) <= 92))
                _legs.Add("local/pantheon");
            return _legs.Contains("local/pantheon");
        }
        if (_area != "G5_15") return false;
        // A generated arena can be behind the arrival transition. Follow a player who
        // has passed it toward the lookout, without recording a kill.
        foreach (var m in marks)
            if (Path.GetFileNameWithoutExtension(m.Path) == "DomesOverlook_Arena" &&
                Vec.Distance(player, exit.Center) + 92 < Vec.Distance(player, m.Center))
                return true;
        return false;
    }

    public bool WaterwayPlateReached { get; private set; }

    private Goal? WaterwayLeg(Vec player, IReadOnlyList<Poe2Live.Landmark> marks)
    {
        const string waypoint = "local/matlanWaypoint";
        const string toWaypoint = "Путевая точка каналов Матлана";
        const string detour = "Болото · Игнагдук и череп +30 духа";
        if (_localWaypoint is { } pad && Vec.Distance(player, pad.Grid) <= 23)
            _legs.Add(waypoint);

        // Only loaded plates participate. A later contact supersedes earlier channels,
        // including visits saved before A2 and L3 were recognized.
        Anchor? next = null;
        bool atJunction = _legs.Contains(waypoint);
        bool crossedL1 = false, crossedF3 = false;
        foreach (var name in _travelNames)
        {
            if (!name.StartsWith("WaterLevelLever", StringComparison.Ordinal)) continue;
            foreach (var lever in _anchors.Values)
            {
                if (lever.Name != name) continue;
                float d = Vec.Distance(player, lever.Grid);
                if (name == "WaterLevelLever_FinalLever") return Lever(lever);
                bool last = name == "WaterLevelLeverF3";
                if (atJunction && !last) continue;
                var visited = "local/lever/" + lever.Id;
                if (d <= Near && _legs.Add(visited)) WaterwayPlateReached = true;
                if (_legs.Contains(visited))
                {
                    next = null;
                    if (name == "WaterLevelLeverL1") crossedL1 = true;
                    if (last) crossedF3 = true;
                }
                else if (next == null && d <= 30 * 23) next = lever;
            }
        }

        if (crossedF3) return null;
        if (!Known("SpiritDraught2") && UniqueTile(marks, "EntranceBog_02") is { } bog &&
            (atJunction || !Known("G3_7") && Vec.Distance(player, bog.Center) <= 138))
        {
            var gate = _anchors.Values.FirstOrDefault(a => a.Name == "AreaTransition_Animate" &&
                Vec.Distance(a.Grid, bog.Center) <= 46);
            if (gate.Id > 0)
                return new(new(_area, "G3_7", TravelStage, [], "bog", "entity", gate.Name, detour),
                    "e:" + gate.Id, gate.Grid, gate.Id);
            return new(new(_area, "G3_7", TravelStage, [], "bog", "tile", bog.Name, detour),
                "t:" + bog.Key, bog.Center);
        }
        if (!atJunction && (crossedL1 || next is null or { Name: "WaterLevelLeverF3" }))
        {
            if (_localWaypoint is { } wp)
                return new(new(_area, _area, TravelStage, [], "matlanWaypoint", "entity", wp.Name, toWaypoint),
                    "e:" + wp.Id, wp.Grid, wp.Id);
            // The approach is shared by both layouts. It is not evidence of activation.
            if (crossedL1 && UniqueTile(marks, "WaterWays_to_CarverBog") is { } approach)
                return new(new(_area, _area, TravelStage, [], "matlanWaypoint", "tile", approach.Name, toWaypoint),
                    "t:" + approach.Key, approach.Center);
        }
        return next is { } target ? Lever(target) : null;
    }

    private Goal Lever(Anchor target)
    {
        bool end = target.Name == "WaterLevelLever_FinalLever";
        return new(new(_area, _area, TravelStage, [], end ? "finalLever" : "waterLever", "entity",
            target.Name, end ? "Спустите воду рычагом → вернитесь в город" : "Встаньте на нажимную плиту"),
            "e:" + target.Id, target.Grid, target.Id);
    }
}
