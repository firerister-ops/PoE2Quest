using Vec = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // Arena proximity is a navigation hint. Only a live, identified enemy can
    // take over the route, and a fight never awards an item or a rescue.
    private sealed record Encounter(string Name, string Key, string Hint, string? Arena = null,
        string? Drop = null);

    private static readonly Dictionary<string, Encounter> Encounters = new()
    {
        ["G1_2"] = new("UrchinHagBoss", "fight/beira", "Победите Бейру", "beira", "CroneDrop"),
        ["G1_6"] = new(Druid, "fight/druid", "Победите Гнилого друида"),
        ["G1_7"] = new("BitterGuyBoss", "fight/lachlann", "Победите Лахланна", "lachlann", "RingOfTheCount"),
        ["G1_13_2"] = new("GuillotineExecutioner", "fight/executioner", "Победите Палача"),
        ["G2_1"] = new("RathbreakerBoss", "fight/rath", "Победите Бурголома"),
        ["G2_4_3"] = new("ForsakenSon", "fight/azarian", "Победите Азариана", "keth", "EssenceOfTheWaterGod"),
        ["G3_5"] = new("ChimeraWetlandsBoss", "fight/chimera", "Победите Химеру → заберите ультиматум", Drop: "UltimatumKeyQuest"),
        ["G3_6_1"] = new("BlackJaw", "fight/blackjaw", "Победите Blackjaw", "blackjaw", "SoulCoreConsumable"),
        ["G3_14"] = new("ViperNapuatzi", "fight/viper", "Победите Вайпер"),
        ["G4_8b"] = new("TwilightOrderGuardBoss", "fight/torvian", "Победите Торвиана", "arastas"),
        ["G4_10"] = new("TwilightOrderOverlord", "fight/benedictus", "Победите Бенедиктуса", "benedictus"),
        ["G5_13"] = new("EssiePaulius_Paulius", "fight/paulius", "Победите Паулиуса"),
        ["G5_14"] = new("TwilightOrderHighPriestBoss", "fight/nero", "Победите Нерона", "nero"),
        ["G5_15"] = new("TwilightOrderTenderizer", "fight/magnus", "Победите Магнуса", "sicarius"),
        ["G6_2"] = new("AsalaDreamBoss", "fight/asala", "Победите Асалу", "sekhema"),
        ["G6_4"] = new("TavakaiDreamBoss", "fight/tavakai", "Победите Тавакая", "chieftain"),
        ["G6_3"] = new("DreamDoryani", "fight/doryani", "Победите Дориани", "dream")
    };
    private const string RathDown = "rathDefeated", CaravanOpen = "arduraOpen";
    private bool CanBoard => _passed.Contains(CaravanOpen) || _visited.Contains("G2_town");
    private bool AfterRath => _area == "G2_1" && (_passed.Contains(RathDown) || CanBoard);
    private const string Druid = "FungusBehemoth";
    private string? _druidArena;
    internal static bool IsDruid(string metadata) => NameMatches(metadata, Druid);
    private const string Rector = "HeadmasteroftheNine";
    private const string Fighting = "local/fighting", Defeated = "local/defeated";
    private Encounter? _encounter;
    private const string LeitisNpc = "ExecutionerFemaleNPC";
    private const string PrisonerLever = "TortureDevice";
    private const string LeitisRescued = "leitisRescued";
    private bool AfterExecutioner => _area == "G1_13_2" &&
        (_legs.Contains(Defeated) || Known(LeitisRescued));
    internal static bool IsLeitis(string metadata) => NameMatches(metadata, LeitisNpc);

    private bool WantsEncounter(string metadata) => _encounter is { } fight &&
        (NameMatches(metadata, fight.Name)
            || _area == "G5_13" && NameMatches(metadata, Rector));

    private void BeginFight()
    {
        _legs.Add(Fighting);
        _legs.Remove(Defeated);
    }

    // A distant full-life spawn may be behind a door. Keep the door or
    // arena until the route would otherwise take us past that enemy.
    private static bool LeadsPastFight(string? key) => key is "water" or "aggorat"
        or "excavation" or "terraces" or "square" or "cocoon1" or "cocoon2" or "cocoon3";

    private bool FightingGoal(Vec player, IReadOnlyList<Dot> entities, out Goal? goal)
    {
        goal = null;
        if (_encounter is not { } fight || AfterExecutioner || AfterRath ||
            _area == "G3_5" && Known("UltimatumKeyQuest") ||
            fight.Drop != null && CoveredByPassive(fight.Drop)) return false;
        Dot? alive = null, rector = null;
        bool dead = false, started = _legs.Contains(Fighting);
        var after = Rescue;
        bool advanced = fight.Drop != null && _held.Contains(fight.Drop) ||
            _area == "G1_7" && RequirementKnown("lachlann");
        foreach (var e in entities)
        {
            if (after != null && NameMatches(e.Metadata, after) ||
                fight.Drop != null && IsCampaignItem(e.Metadata) && NameMatches(e.Metadata, fight.Drop))
                advanced = true;
            if (!e.HasLife) continue;
            if (!NameMatches(e.Metadata, fight.Name))
            {
                if (_area == "G5_13" && e.HpCur > 0 && e.HpCur < e.HpMax && e.Grid != Vec.Zero &&
                    NameMatches(e.Metadata, Rector)) rector = e;
                continue;
            }
            if (e.HpCur == 0) { dead = true; continue; }
            // The Chimera has three simultaneous bodies. A dead one must
            // never override a live one, regardless of enumeration order.
            if (e.HpCur > 0 && e.Grid != Vec.Zero && (alive == null || e.Id < alive.Value.Id)) alive = e;
        }

        if (alive is { } boss)
        {
            // The cemetery boss can be streamed before the two tombs are cleared.
            if (_area == "G1_7" && !started && boss.HpCur == boss.HpMax && (!Known("draven") || !Known("asinia")))
                return false;
            if (_area == "G3_5" && !ChaosOpened && !started && boss.HpCur == boss.HpMax)
                return false;
            if (_area == "G3_6_1" && !started && boss.HpCur == boss.HpMax &&
                !Used(Closest(BossSocket, player))) return false;
            // A streamed full-life Executioner must not displace Renly's tools.
            if (_area == "G1_13_2" && !started && boss.HpCur == boss.HpMax &&
                !RequirementKnown("CraftingBenchTools")) return false;
            // The optional Grim Tangle arena locks on activation. A dormant
            // full-life druid must not divert the waypoint or cemetery route.
            if (fight.Name == Druid && !started && boss.HpCur == boss.HpMax && boss.CanTarget != true)
                return false;
            // As in VisibleGoal, leave distant, undamaged spawns behind their approach leg.
            goal = new(new(_area, _area, TravelStage, [], fight.Key, "entity", fight.Name, fight.Hint),
                "e:" + boss.Id, boss.Grid, boss.Id);
            if (!started && boss.HpCur == boss.HpMax && Vec.DistanceSquared(player, boss.Grid) > 184 * 184)
                return _area == "G4_10"; // Approach the actual spawn without locking combat from afar.
            BeginFight();
            return true;
        }
        if (dead || advanced)
        {
            _druidArena = null;
            _legs.Remove(Fighting);
            _legs.Add(Defeated);
            // All three Rathbreaker bodies share life. A live one wins above.
            if (_area == "G2_1" && dead) _passed.Add(RathDown);
            if (_area == "G4_10" && dead) _passed.Add("benedictus");
            if (fight.Arena != null) _reached.Add(fight.Arena);
            return false;
        }
        if (started)
        {
            // Persist only the pending fight. Coordinates and IDs expire on Enter.
            // A re-used ID must not redirect the line while the boss is absent.
            if (_current is { } last && last.Rule.Key == fight.Key)
                goal = last with { Id = "last/" + fight.Key, EntityId = 0 };
            return true;
        }
        // The ceremony does not prove a separate mandatory kill.
        if (rector is { } target)
            goal = Signal(target, "fight/rector", "Победите ректора");
        return goal != null;
    }
}
