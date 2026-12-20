using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private const string TreeHint = "Вставьте шипы в три древние руны";
    private bool TreePending => _area == "G1_4" && Known("spikes") && !Known("tree");

    internal static bool IsTreeStake(string metadata) =>
        NameMatches(metadata, "TreeOfSoulsNailStake1") || NameMatches(metadata, "TreeOfSoulsNailStake2") ||
        NameMatches(metadata, "TreeOfSoulsNailStake3");

    private void ObserveTreeStep(string quest, string objective)
    {
        if (quest == "Secrets in the Dark" && objective is
            "Stab the Rune Spikes into the Tree of Souls" or "Use the Rune Spikes" or "Use the Last Rune Spike")
        {
            _passed.Add("spikes");
            _passed.Remove("tree");
        }
        else if ((quest, objective) is ("Secrets in the Dark", "Speak to Una" or "Meet Una in Clearfell" or "Quest Complete")
            or ("The Mysterious Shade", "Find the Grim Tangle" or "Travel to the Grim Tangle" or "Travel through the Grim Tangle"))
        {
            _passed.Add("spikes");
            _passed.Add("tree");
        }
        else return;
        SaveProgress();
    }

    private Goal? TreeGoal(Vec player, IReadOnlyList<Poe2Live.Landmark> marks, IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        var rule = _rules.Single(r => r.Key == "tree");
        bool sawStake = false;
        Poe2Live.EntityDot? nearest = null;
        foreach (var e in entities)
        {
            if (!IsTreeStake(e.Metadata)) continue;
            sawStake = true;
            if (e.CanTarget != true || e.Grid == Vec.Zero) continue;
            if (nearest is not { } other || Vec.DistanceSquared(e.Grid, player) < Vec.DistanceSquared(other.Grid, player))
                nearest = e;
        }
        if (nearest is { } rune)
            return new(rule with { Key = Path.GetFileName(rune.Metadata), Selector = "entity", Stage = TravelStage },
                "e:" + rune.Id, rune.Grid, rune.Id);

        if (sawStake) return null;

        // A missing entity snapshot is not a completed interaction.
        foreach (var mark in marks)
            if (TileMatches(rule, mark))
            {
                var approach = new Goal(rule, "t:" + mark.Key, mark.Center);
                return Arrived(approach, player) ? null : approach;
            }
        return null;
    }
}
