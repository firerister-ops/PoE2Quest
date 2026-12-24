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
        bool deadAmbusher = false, barrierPresent = false;
        foreach (var e in entities)
        {
            if (e.Grid == Vec.Zero) continue;
            if (NameMatches(e.Metadata, "ClericArastas") || NameMatches(e.Metadata, "TwilightOrderIsland"))
            {
                if (e.CanTarget == true) _legs.Add("local/preacherReady");
                if (e.IconComplete || e.CanTarget == false && _legs.Contains("local/preacherReady") &&
                    Vec.DistanceSquared(player, e.Grid) <= 23 * 23)
                    _passed.Add("followPreacher");
                continue;
            }
            if (!e.IsAlive)
            {
                if (Ambusher(e.Metadata)) deadAmbusher = true;
                continue;
            }
            bool barrier = NameMatches(e.Metadata, "TwilightOrderBarrierSegment");
            if (barrier) barrierPresent = true;
            if (barrier && e.CanTarget != false &&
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
        var rear = Seen("ChurchBackDoor");
        int step = Math.Max(_step?.Order ?? 31, _passed.Contains("followPreacher") ? 32 : 31);
        if (_legs.Contains("local/ambushDown") && enemy == null && _step == null) return false;
        // The guards spawn outside while the player is still in the nave.
        // Route back through the front door before selecting a combat target.
        var threshold = front?.Grid ?? (rear?.Grid - new Vec(4, 182));
        if (threshold is { } entry)
        {
            var axis = (rear?.Grid ?? entry + new Vec(4,182)) - entry;
            if (axis.LengthSquared() > 0)
            {
                var inward = Vec.Normalize(axis);
                float depth = Vec.Dot(player - entry, inward);
                bool inside = depth > 8 && depth < axis.Length() + 10 &&
                    MathF.Abs(Vec.Dot(player - entry, new Vec(-inward.Y, inward.X))) < 70;
                if (inside && step == 31)
                {
                    _legs.Add("local/churchEntered");
                    step = 32;
                }
                if (step >= 33 || enemy != null || barrierPresent)
                    _legs.Add("local/churchReturn");
                if (_legs.Contains("local/churchReturn") && inside && !_legs.Contains("local/churchExited"))
                {
                    hint = "Выйдите из церкви";
                    goal = new(new(_area, _area, TravelStage, [], "churchOutside", "entity", "", hint),
                        "church:outside", door?.Grid ?? entry - inward * 16);
                    return true;
                }
                if (_legs.Contains("local/churchReturn") && depth <= 8)
                    _legs.Add("local/churchExited");
                if (_legs.Contains("local/churchReturn")) step = Math.Max(33, step);
                else if (step == 32 || _legs.Contains("local/churchEntered"))
                {
                    hint = "Войдите в церковь";
                    goal = new(new(_area, _area, TravelStage, [], "churchDoor", "entity", "", hint),
                        "church:inside", entry + axis * 0.64f);
                    return true;
                }
            }
        }
        if (_legs.Contains("local/churchAmbush"))
        {
            if (_step == null && enemy == null && field == null && deadAmbusher)
            {
                _legs.Add("local/ambushDown");
                return false;
            }
            if (_step?.Order != 34) step = 35;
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
                hint = "Выйдите из церкви";
                target = door ?? front;
                break;
            case 32:
                key = "churchDoor";
                hint = "Войдите в церковь";
                target = front ?? door;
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
        else if (step == 31 && rear is { } back)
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
