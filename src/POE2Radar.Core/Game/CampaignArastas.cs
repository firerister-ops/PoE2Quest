using Vec = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private static bool Ambusher(string metadata) =>
        NameMatches(metadata, "TwilightOrderOfficer_ChurchAmbush") ||
        NameMatches(metadata, "TwilightOrderSoldier_ChurchAmbush") ||
        NameMatches(metadata, "TwilightOrderSorcererChurchAmbush");

    private bool ChurchGoal(Vec player, IReadOnlyList<Dot> entities, out Goal? goal, out string? hint)
    {
        goal = null;
        hint = null;
        if (Known("arastas") || _passed.Contains("churchCleared") || _legs.Contains(Defeated)) return false;

        Anchor? Seen(string name)
        {
            foreach (var a in _anchors.Values)
                if (a.Name == name) return a;
            return null;
        }

        Dot? field = null, enemy = null;
        bool deadAmbusher = false;
        foreach (var e in entities)
        {
            if (e.Grid == Vec.Zero) continue;
            if (!e.IsAlive)
            {
                if (Ambusher(e.Metadata)) deadAmbusher = true;
                continue;
            }
            if (NameMatches(e.Metadata, "TwilightOrderBarrierSegment") && e.CanTarget != false &&
                (e.HasLife || e.CanTarget == true || _step?.Order == 34))
            {
                if (field == null || Vec.DistanceSquared(e.Grid, player) < Vec.DistanceSquared(field.Value.Grid, player))
                    field = e;
            }
            else if (Ambusher(e.Metadata) && e.HasLife && !e.IsFriendly &&
                (enemy == null || Vec.DistanceSquared(e.Grid, player) < Vec.DistanceSquared(enemy.Value.Grid, player)))
                enemy = e;
        }

        var front = Seen("ChurchFrontDoor");
        var cleric = Seen("ClericArastas") ?? Seen("TwilightOrderIsland");
        var door = Seen("ChurchForceFieldDoor");
        int step = _step?.Order ?? (_passed.Contains("followPreacher") ? 32 : 31);
        if (_legs.Contains("local/ambushDown") && enemy == null && _step == null) return false;
        if (_legs.Contains("local/churchAmbush"))
        {
            if (_step == null && enemy == null && field == null && deadAmbusher)
            {
                _legs.Add("local/ambushDown");
                return false;
            }
            step = 35;
        }
        if (step < 35 && field != null) step = 34;
        else if (enemy != null && _step?.Order != 34) step = 35;
        string key;
        Anchor? target;
        switch (step)
        {
            case 35:
                _legs.Remove("local/ambushDown");
                _legs.Add("local/churchAmbush");
                key = "churchAmbush";
                hint = "Отбейте засаду";
                if (enemy is { } soldier) goal = Signal(soldier, key, hint);
                return true;
            case 34:
                key = "churchField";
                hint = "Разрушьте силовое поле";
                if (field is { } segment)
                {
                    goal = Signal(segment, key, hint);
                    return true;
                }
                target = door ?? front;
                break;
            case 33:
                key = "churchOutside";
                hint = "Выясните, что происходит снаружи";
                target = door ?? front;
                break;
            case 32:
                // Approaching the preacher is not proof of a conversation.
                // Follow his changing position until the church entrance is in reach.
                if (front != null && (cleric == null || Vec.Distance(player, cleric.Value.Grid) <= 23))
                {
                    key = "churchDoor";
                    hint = "Войдите в церковь";
                    target = front;
                }
                else
                {
                    key = "followPreacher";
                    hint = "Следуйте за проповедником";
                    target = cleric ?? front;
                }
                break;
            default:
                if (_area == "G4_8b" && _step == null && cleric == null && front == null && door == null && Seen("ChurchBackDoor") == null)
                    return false;
                key = "arastasCleric";
                hint = "Поговорите с Лорандисом";
                target = cleric ?? front;
                break;
        }
        if (target is { } a)
            goal = new(new(_area, _area, TravelStage, [], key, "entity", a.Name, hint),
                "e:" + a.Id, a.Grid, a.Id);
        else if (step <= 32 && Seen("ChurchBackDoor") is { } back)
        {
            // Both recorded phases use the same church layout. From the ship
            // only the rear door streams in. Replace the approach as soon as
            // the front door or preacher becomes visible.
            goal = new(new(_area, _area, TravelStage, [], key, "entity", "", hint),
                "church:approach", back.Grid - new Vec(4, 182));
        }
        return true;
    }
}
