using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private static readonly string[] TrialItems = ["BlankTattoo1", "BlankTattoo2", "BlankTattoo3"];
    private const string ActiveTrial = "local/activeTrial/";
    private IReadOnlyList<Poe2Live.Landmark>? _trialMarks;
    private Poe2Live.Landmark[] _trialDoors = [];

    // Tattoo numbers are not tile ordinals. Credit the arena that produced the item.
    private void ObserveTrialPickup()
    {
        if (!TrialItems.Any(item => _held.Contains(item) && !_items.Contains(item))) return;
        for (int i = 0; i < 3; i++)
            if (_legs.Contains(ActiveTrial + i))
            {
                _passed.Add(TrialKey(i));
                // Retain the last arena for the exchange, including across a helper restart.
                if (!TrialItems.All(item => _items.Contains(item) || _held.Contains(item)))
                    _legs.Remove(ActiveTrial + i);
            }
    }

    private Goal? TotemGoal(Vec player, IReadOnlyList<Poe2Live.Landmark> marks, Goal? drop)
    {
        if (_passed.Contains("totems") || CoveredByPassive("totems")) return drop;
        if (!ReferenceEquals(_trialMarks, marks))
        {
            _trialMarks = marks;
            _trialDoors = marks.Where(m => m.CuratedName == "3 Test Areas")
                .OrderBy(m => m.Center.X).ThenBy(m => m.Center.Y).ToArray();
        }
        var trials = _trialDoors;
        if (trials.Length != 3) return drop;
        int Nearest(Vec point) => Enumerable.Range(0, 3).MinBy(i => Vec.DistanceSquared(point, trials[i].Center));
        bool tattoo = drop != null && TrialItems.Any(name => drop.Rule.Key == "pickup/" + name);
        if (!tattoo && _current is { Rule.Selector: "entity" } active &&
            active.Rule.Key.StartsWith("totems/", StringComparison.Ordinal) && !Known(active.Rule.Key))
            return drop ?? active;

        // Older versions counted doors on approach. Reopen excess visits,
        // starting at the player's arena, without erasing confirmed pickups.
        int excess = Enumerable.Range(0, 3).Count(i => Known(TrialKey(i))) - TrialItems.Count(_items.Contains);
        if (excess > 0)
            foreach (var i in Enumerable.Range(0, 3).OrderBy(i => Vec.DistanceSquared(player, trials[i].Center)))
                if (_reached.Remove(TrialKey(i)) && --excess == 0) break;
        _reached.Remove("totems");
        bool exchange = TrialItems.All(_items.Contains);
        int index = Enumerable.Range(0, 3).FirstOrDefault(i => _legs.Contains(ActiveTrial + i), -1);
        if (exchange)
        {
            if (index < 0) index = Nearest(player);
        }
        else if (tattoo) index = Nearest(drop!.Grid);
        else if (index < 0 || Known(TrialKey(index)))
            index = Enumerable.Range(0, 3).Where(i => !Known(TrialKey(i)))
                .OrderBy(i => Vec.DistanceSquared(player, trials[i].Center)).FirstOrDefault(Nearest(player));
        for (int i = 0; i < 3; i++)
            if (i != index) _legs.Remove(ActiveTrial + i);
        _legs.Add(ActiveTrial + index);
        if (drop != null) return drop;

        var tile = trials[index];
        var key = exchange ? "tattooHandIn" : TrialKey(index);
        var hint = exchange ? "Поговорите с тотемом и сдайте татуировки" : "Пройдите испытание у тотема";
        foreach (var a in _anchors.Values)
            if (a.Name == "ArenaTotem" && Nearest(a.Grid) == index)
                return new(new(_area, _area, TravelStage, [], key, "entity", a.Name, hint),
                    "e:" + a.Id, a.Grid, a.Id);
        return new(new(_area, _area, TravelStage, [], key, "label", "3 Test Areas", hint),
            "t:" + tile.Key, tile.Center);
    }
}
