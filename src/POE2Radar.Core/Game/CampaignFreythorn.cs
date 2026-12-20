using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private const string Freythorn = "G1_12";
    private const string RitualAltar = "CanopyRitualAltar";
    private const string BossAltar = "CanopyBossRitualAltar";
    private readonly Dictionary<uint, Dot> _freythornAltars = [];
    private readonly HashSet<uint> _freythornCompleted = [];
    private readonly long _gameSession;
    private uint _freythornInstance;

    private string? FreythornSearchHint => !Known("mists") && _current == null && _freythornCompleted.Count < 3
        ? $"Ищите ритуальные алтари · {_freythornCompleted.Count}/3" : null;

    private Goal? FreythornGoal(Vec player, IReadOnlyList<Mark> marks, IReadOnlyList<Dot> entities)
    {
        if (VisibleGoal(player, entities) is { } drop)
        {
            _passed.Add("mists");
            return drop;
        }
        if (Known("SpiritDraught1"))
        {
            var exit = _rules.Single(r => r.Key == "freythornExit");
            var gates = marks.Where(mark => TileMatches(exit, mark)).Take(2).ToArray();
            if (gates.Length != 1) return null;
            var gate = new Goal(exit, "t:" + gates[0].Key, gates[0].Center);
            return RefineExit(player, gate) ?? gate;
        }
        if (Known("mists")) return null;

        var king = entities.Where(e => e.HasLife && e.Grid != Vec.Zero &&
            (NameMatches(e.Metadata, "VoodooKingBoss3") || NameMatches(e.Metadata, "VoodooKingBoss2") && e.IsAlive))
            .OrderByDescending(e => NameMatches(e.Metadata, "VoodooKingBoss3")).FirstOrDefault();
        if (king.Id != 0)
        {
            if (king.IsAlive) return Signal(king, "mists", "Победите Короля в Туманах");
            _passed.Add("mists");
            return null;
        }

        foreach (var altar in entities.Where(e => e.Grid != Vec.Zero &&
                     (NameMatches(e.Metadata, RitualAltar) || NameMatches(e.Metadata, BossAltar))))
        {
            _freythornAltars[altar.Id] = altar;
            if (NameMatches(altar.Metadata, RitualAltar) && altar.IconComplete)
                _freythornCompleted.Add(altar.Id);
        }

        if (_freythornCompleted.Count < 3)
        {
            var next = _freythornAltars.Values.Where(e => NameMatches(e.Metadata, RitualAltar)
                && !_freythornCompleted.Contains(e.Id))
                .OrderBy(e => Vec.DistanceSquared(e.Grid, player)).FirstOrDefault();
            return next.Id == 0 ? null : FixedAltar(next, "freythornRitual",
                $"Завершите ритуал · {_freythornCompleted.Count}/3");
        }

        var final = _freythornAltars.Values.FirstOrDefault(e => NameMatches(e.Metadata, BossAltar));
        if (final.Id != 0) return FixedAltar(final, "mists", "Алтарь Короля в Туманах");
        var rule = _rules.Single(r => r.Key == "mists");
        foreach (var mark in marks)
            if (TileMatches(rule, mark)) return new(rule, "t:" + mark.Key, mark.Center);
        return null;
    }

    private Goal FixedAltar(Dot altar, string key, string hint)
    {
        var signal = Signal(altar, key, hint);
        return signal with { Rule = signal.Rule with { Selector = "entity" } };
    }
}
