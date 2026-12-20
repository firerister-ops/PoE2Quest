using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // A tile identifies the correct branch. A nearby observed transition gives the exact end.
    private Goal? RefineExit(Vec player, Goal selected)
    {
        if (selected.Rule.Selector == "entity") return null;
        var name = selected.Rule.Key == "den" ? "AreaTransition_Animate_Toggleable" : "AreaTransition_Animate";
        var matches = _anchors.Values.Where(a => a.Name == name && Vec.Distance(a.Grid, selected.Grid) <= 6 * 23)
            .OrderBy(a => Vec.DistanceSquared(a.Grid, selected.Grid)).Take(2).ToArray();
        if (matches.Length != 1) return null;
        // Freythorn round trips can span the whole zone once the gate is identified.
        if (selected.Rule.Key is not ("freythorn" or "freythornExit") &&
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
        return best;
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

    private Goal? WaterwayLeg(Vec player)
    {
        // The sequence is local to this encounter. Only use levers that actually loaded.
        // On parallel channels the closest lever can be on the far side of a wall.
        Anchor? best = null;
        foreach (var name in _travelNames)
        {
            if (!name.StartsWith("WaterLevelLever", StringComparison.Ordinal)) continue;
            foreach (var lever in _anchors.Values)
            {
                if (lever.Name != name) continue;
                float d = Vec.Distance(player, lever.Grid);
                if (name == "WaterLevelLever_FinalLever")
                {
                    if (d <= 23) _reached.Add("drain");
                    return Lever(lever);
                }
                var visited = "local/lever/" + lever.Id;
                if (d <= Near) _legs.Add(visited);
                if (best == null && d <= 30 * 23 && !_legs.Contains(visited)) best = lever;
            }
        }
        if (best is not { } target) return null;
        return Lever(target);
    }

    private Goal Lever(Anchor target)
    {
        bool end = target.Name == "WaterLevelLever_FinalLever";
        return new(new(_area, _area, TravelStage, [], end ? "finalLever" : "waterLever", "entity",
            target.Name, end ? "Последний рычаг · спустить воду" : "Рычаг · открыть путь по каналам"),
            "e:" + target.Id, target.Grid, target.Id);
    }
}
