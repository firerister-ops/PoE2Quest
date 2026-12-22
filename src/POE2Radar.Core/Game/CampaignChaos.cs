using Vec = System.Numerics.Vector2;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // Visiting the lobby alone does not establish a waypoint approach.
    // Entering an actual trial is sufficient to stop suggesting the detour.
    private bool ChaosOpened => Known("chaosWaypoint") || Known("G3_10");

    private string ChaosHint => _area == "G3_10_Airlock"
        ? ChaosOpened ? "Вернитесь в Химерные топи" : "Подойдите к путевой точке Храма Хаоса"
        : ChaosOpened ? "Победите Химеру → заберите ультиматум" : "Найдите вход в Храм Хаоса";

    private Goal? ChaosGoal(Vec player, IReadOnlyList<Mark> marks, Goal? combat)
    {
        Goal Fixed(Anchor a, string key) =>
            new(new(_area, _area, TravelStage, [], key, "entity", a.Name, ChaosHint), "e:" + a.Id, a.Grid, a.Id);
        Goal Tile(Mark m, string key) =>
            new(new(_area, _area, TravelStage, [], key, "tile", m.Name, ChaosHint), "t:" + m.Key, m.Center);

        if (_area == "G3_10_Airlock")
        {
            if (!ChaosOpened)
            {
                if (_anchors.Values.FirstOrDefault(a => a.Name == "Waypoint") is not { Id: > 0 } wp) return null;
                if (Vec.DistanceSquared(player, wp.Grid) > Near * Near) return Fixed(wp, "chaosWaypoint");
                _reached.Add("chaosWaypoint");
            }
            // Visit 118: only the animated return gate, never DoorUltimatum.
            var exit = _anchors.Values.FirstOrDefault(a => a.Name == "AreaTransition_Animate");
            return exit.Id == 0 ? null : Fixed(exit, "chaosReturn");
        }

        if (!ChaosOpened)
        {
            if (_anchors.Values.FirstOrDefault(a => a.Name == "ChaosTempleTransition") is { Id: > 0 } gate)
                return Fixed(gate, "chaosDetour");
            return UniqueTile(marks, "ChimeralJungle_to_ChaosTemple") is { } temple ? Tile(temple, "chaosDetour") : null;
        }
        if (combat != null) return combat;
        // Visit 119 and the live layout share this wall on the near side
        // of Deadly Nest. The transition beyond it is only a sector fallback.
        if (UniqueTile(marks, "Observatory_Entrance_01") is not { } nest) return null;
        var approach = UniqueTile(marks, "JungleWall_Cv_01");
        return Tile(approach is { } wall && Vec.Distance(wall.Center, nest.Center) <= 7 * 23 ? wall : nest,
            "chimeraApproach");
    }
}
