using Vec = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    internal const string WorldItem = "Metadata/MiscellaneousObjects/WorldItem";
    private const string QuestPrefix = "Metadata/Items/QuestItems/";
    // Both trial keys sit outside Gallows. The act in the asset path can also differ
    // from the act in which the item actually drops (both later spirit rewards).
    public static bool IsCampaignItem(string path) =>
        path.StartsWith(QuestPrefix + "Gallows/", StringComparison.Ordinal) ||
        path is QuestPrefix + "SoulCores/RuneBlankQuest" or QuestPrefix + "SoulCores/RuneBlankQuestConquerors"
            or QuestPrefix + "SoulCores/GreaterRuneBlankQuest" ||
        path == QuestPrefix + "Sanctum/SanctumKeyQuest" ||
        path == QuestPrefix + "UltimatumKeyQuest";

    private static readonly Dictionary<string, Dictionary<string, string>> Drops = new()
    {
        ["G1_2"] = new() { ["CroneDrop"] = "голову волка · +10% холода" },
        ["G1_5"] = new() { ["RunedArtifact1"] = "артефакт", ["RunedArtifact2"] = "артефакт", ["RunedArtifact3"] = "артефакт" },
        ["G1_8"] = new() { ["GraveyardKey2"] = "ключ Дрейвена" },
        ["G1_9"] = new() { ["GraveyardKey1"] = "ключ Азинии" },
        ["G1_11"] = new() { ["CrowbellSkillBook"] = "книгу Crowbell · +2" },
        ["G1_12"] = new() { ["SpiritDraught1"] = "череп · +30 духа" },
        ["G1_13_1"] = new() { ["Lute"] = "лютню Уны" },
        ["G1_13_2"] = new() { ["CraftingBenchTools"] = "инструменты Ренли" },
        ["G1_15"] = new() { ["ManorGargoyleDrop"] = "награду · +20 HP" },
        ["G2_2"] = new() { ["SanctumKeyQuest"] = "барью Балбалы" },
        ["G2_5_2"] = new() { ["MastodonTusks"] = "бивни", ["MedallionHyenaClan"] = "реликвию клана Солнца" },
        ["G2_4_1"] = new() { ["SerpentClanCasterBossDrop"] = "награду Кабалы · +2", ["MedallionSerpentClan"] = "реликвию клана Кабалы" },
        ["G2_4_3"] = new() { ["EssenceOfTheWaterGod"] = "эссенцию бога воды" },
        ["G2_8"] = new() { ["SuicideNote"] = "прощальное письмо для Шамбрин" },
        ["G3_3"] = new() { ["QuadrillaSkillBook"] = "книгу Silverfist · +2" },
        ["G3_5"] = new() { ["UltimatumKeyQuest"] = "ультиматум Химеры" },
        ["G3_6_1"] = new() { ["VaalKeyGem"] = "малое ядро душ", ["VaalKeyGem2"] = "малое ядро душ",
            ["VaalKeyGem3"] = "малое ядро душ", ["VaalKeyGem4"] = "малое ядро душ", ["VaalKeyGem5"] = "малое ядро душ",
            ["SoulCoreConsumable"] = "награду Blackjaw · +10% огня" },
        ["G3_6_2"] = new() { ["VaalKeyGemMedium"] = "ядро душ", ["VaalKeyGemMedium2"] = "ядро душ",
            ["VaalKeyGemMedium3"] = "ядро душ", ["VaalKeyGemMedium4"] = "ядро душ", ["VaalSoulGem"] = "большое ядро" },
        ["G3_7"] = new() { ["SpiritDraught2"] = "череп · +30 духа" },
        ["G3_11"] = new() { ["ZigguratDoorKey"] = "ключ Зиккурата" },
        ["G3_14"] = new() { ["SacrificialHeart"] = "жертвенное сердце" },
        ["G3_16"] = new() { ["AggoratDagger"] = "жертвенный кинжал" },
        ["G4_2_2"] = new() { ["Verisium"] = "веризий для Даннига" },
        ["G4_3_1"] = new() { ["GreatWhiteOneDrop"] = "плавник для Кайманы" },
        ["G4_4_2"] = new()
        {
            ["BlankTattoo1"] = "татуировку", ["BlankTattoo2"] = "татуировку",
            ["BlankTattoo3"] = "татуировку", ["BlankTattoo4"] = "серебряную монету"
        },
        ["G4_5_1"] = new() { ["PrisonKey"] = "ключ от часовни" },
        ["G5_8_2"] = new() { ["SpiritDraught3"] = "череп · +40 духа" },
        ["G5_11"] = new() { ["DominusBust1"] = "бюст", ["DominusBust2"] = "бюст", ["DominusBust3"] = "бюст", ["DominusBust4"] = "бюст" },
        ["G5_6"] = new() { ["CyclopsBossDrop"] = "Веронику" },
        ["G5_4"] = new() { ["DwarvenPipeBossSkillBook"] = "книгу Армандо · +2" }
    };

    private Dictionary<string, string>? _drops;
    private Goal? _crowbellPosition;
    private Goal Signal(Dot e, string key, string hint) =>
        new(new(_area, _area, TravelStage, [], key, "live", e.Metadata, hint), "e:" + e.Id, e.Grid, e.Id);

    // Re-evaluate visible drops and moving bosses on every frame. In particular,
    // a ground item's position must never enter the fixed-object cache.
    private Goal? VisibleGoal(Vec player, IReadOnlyList<Dot> entities, IReadOnlyList<Mark>? marks = null)
    {
        if (_drops != null)
        {
            Goal? drop = null;
            float best = float.PositiveInfinity;
            var estateStairs = _area == "G5_11" && marks != null ? EstateStairs(marks) : null;
            foreach (var e in entities)
            {
                if (e.Grid == Vec.Zero || !IsCampaignItem(e.Metadata)) continue;
                var item = Path.GetFileName(e.Metadata);
                if (!_drops.TryGetValue(item, out var label) || _held.Contains(item) || CoveredByPassive(item)) continue;
                if (estateStairs is { } stairs && OnUpperEstateFloor(player, stairs) != OnUpperEstateFloor(e.Grid, stairs))
                    continue;
                // Spare cores must never displace a socket, boss, exit or reward.
                if (item.StartsWith("VaalKeyGem", StringComparison.Ordinal)) continue;
                if (item is "QuadrillaSkillBook" or "SpiritDraught2" && Known(item)) continue;
                if (item == "SuicideNote" && !FindLetter) continue;
                if (item is "CraftingBenchTools" or "SanctumKeyQuest" or "UltimatumKeyQuest" && RequirementKnown(item)) continue;
                if (BookSource is { } source && source.Item == item && RewardObserved(source.Key)) continue;
                float distance = Vec.DistanceSquared(e.Grid, player);
                if (distance >= best) continue;
                best = distance;
                drop = Signal(e, "pickup/" + item, item == "Verisium" ? VerisiumPickup : "Подобрать " + label);
            }
            // A unique drop retires the arena even before the next bag snapshot.
            if (drop?.Rule.Key == "pickup/QuadrillaSkillBook") _passed.Add("silver");
            if (drop?.Rule.Key == "pickup/Verisium") _passed.Add("CaptainRothBoss");
            if (drop?.Rule.Key == "pickup/SerpentClanCasterBossDrop") _reached.Add("kabala");
            if (drop?.Rule.Key == "pickup/SanctumKeyQuest") _passed.Add("balbala");
            if (drop?.Rule.Key == "pickup/CrowbellSkillBook") _passed.Add("crowbell");
            if (drop?.Rule.Key == "pickup/ManorGargoyleDrop") _reached.Add("candlemass");
            if (drop != null) return drop;
        }
        if (_fighting && Boss is { } boss && !_passed.Contains(boss.Key) && !CoveredByPassive(boss.Key))
        {
            string? hint = boss.Key switch
            {
                "crowbell" => "Crowbell → книга +2",
                "balbala" => "Балбала → забрать барью",
                "kabala" => "Кабала → награда +2",
                "silver" => "Победите Сильверфиста · книга +2",
                "shark" => "Белая акула → плавник",
                "fractured" => "Ориана → проверить награду +2",
                _ => null
            };
            if (hint != null)
                foreach (var e in entities)
                    // Full-life bosses may be streamed a thousand cells away,
                    // well before the player takes their branch.
                    if (e.HasLife && e.IsAlive && e.Grid != Vec.Zero && NameMatches(e.Metadata, boss.Name) &&
                        (e.HpCur < e.HpMax || Vec.DistanceSquared(e.Grid, player) <= 184 * 184 ||
                         boss.Key == "silver" && !Known("sanctum") && !RewardObserved("silver")))
                    {
                        var live = Signal(e, boss.Key, hint);
                        if (boss.Key == "crowbell")
                            _crowbellPosition = new(live.Rule with { Selector = "entity" }, "crowbell:position", e.Grid);
                        return live;
                    }
            if (boss.Key == "crowbell") return _crowbellPosition;
        }
        return null;
    }

    private static Mark? UniqueTile(IReadOnlyList<Mark> marks, string name)
    {
        Mark? result = null;
        foreach (var m in marks)
            if (Path.GetFileNameWithoutExtension(m.Path).Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                if (result != null) return null;
                result = m;
            }
        return result;
    }

    private const string MillerHint = "Убейте Миллера";
    private bool MillerCleared => _legs.Contains("local/millerDown") || _legs.Contains("local/millerExit");

    // The gate is already streamed while the Miller is alive. Neither it nor
    // reaching the camp proves a kill. Never carry a moving target across visits.
    private Goal? MillerGoal(IReadOnlyList<Mark> marks, IReadOnlyList<Dot> entities)
    {
        foreach (var e in entities)
        {
            if (!NameMatches(e.Metadata, Miller) || !e.HasLife) continue;
            if (e.HpCur == 0)
            {
                _legs.Add("local/millerDown");
                return null;
            }
            if (!e.IsAlive) continue;
            _legs.Remove("local/millerDown");
            _legs.Remove("local/millerExit");
            if (e.Grid != Vec.Zero) return Signal(e, "miller", MillerHint);
        }
        if (MillerCleared) return null;

        // Both captured visits start the boss at (1314,305) on this exact
        // 6 x 12 footprint. Never project that spawn onto an unknown layout.
        Vec point;
        if (_current is { Rule.Key: "miller" } last) point = last.Grid;
        else if (UniqueTile(marks, "EncampmentFront_01")?.RiverTiles is { Count: 72 } tiles &&
                 tiles.All(t => t.X is >= 57 and <= 62 && t.Y is >= 6 and <= 17))
            point = new(1314, 305);
        else return null;
        return new(new(_area, _area, TravelStage, [], "miller", "entity", Miller, MillerHint),
            "miller:position", point);
    }

    // The ruins also use Tri_06 at the trader. The boss stands on a 6x6
    // End_02 cluster, beside a doubled End_03_feature and a Tri_06 junction.
    private static Mark? SilverfistArena(IReadOnlyList<Mark> marks)
    {
        Mark? arena = null;
        foreach (var m in marks)
        {
            if (m.Name != "RuinedThinwall_End_02" || m.TileCount != 36) continue;
            if (!marks.Any(x => x.Name == "RuinedThinwall_End_03_feature" && x.TileCount == 18 &&
                    Vec.DistanceSquared(m.Center, x.Center) <= 5 * 23 * (5 * 23)) ||
                !marks.Any(x => x.Name == "RuinedThinwall_Tri_06" &&
                    Vec.DistanceSquared(m.Center, x.Center) <= 5 * 23 * (5 * 23))) continue;
            if (arena != null) return null;
            arena = m;
        }
        return arena;
    }

    private bool VenomCollected => Known("SnakeLadyPotion") || Known("SnakeLadyPotionConsumable");

    private Poe2Live.TerrainData? _venomTerrain;
    private System.Collections.BitArray? _venomFloor;

    // The clearance mask can cut the short passage behind the body in two.
    // Aim at its near lip until the player reaches the exit's component.
    private Goal VenomApproach(Goal exit, Vec player, Poe2Live.TerrainData terrain)
    {
        int start = Cell(player, terrain.Width, terrain.Height);
        int end = Cell(exit.Grid, terrain.Width, terrain.Height);
        if (start < 0 || end < 0 || terrain.Walkable[start] == 0) return exit;
        if (!ReferenceEquals(_venomTerrain, terrain) || _venomFloor == null || !_venomFloor[start])
        {
            _venomTerrain = terrain;
            _venomFloor = ConnectedFloor(terrain, start);
        }
        if (_venomFloor[end]) return exit;
        const int radius = 4 * 23;
        var bounds = new Poe2Live.TileFootprint((int)exit.Grid.X - radius, (int)exit.Grid.Y - radius,
            radius * 2 + 1, radius * 2 + 1);
        if (FloorApproach(terrain, _venomFloor, bounds, exit.Grid) is not { } edge ||
            Vec.DistanceSquared(edge, exit.Grid) > radius * radius) return exit;
        return new(exit.Rule with { Selector = "entity" }, "venomApproach:" + exit.Id, edge);
    }

    private Goal? LocalGoal(Vec player, IReadOnlyList<Mark> marks)
    {
        Goal Fixed(Anchor a, string key, string hint) =>
            new(new(_area, _area, TravelStage, [], key, "entity", a.Name, hint), "e:" + a.Id, a.Grid, a.Id);
        Goal Sector(Mark m, string key, string hint) =>
            new(new(_area, _area, TravelStage, [], key, "tile", m.Name, hint), "t:" + m.Key, m.Center);

        switch (_area)
        {
            case "G2_3" when _passed.Contains("tower") && UniqueTile(marks, "boss_arena") is { } tower:
                // Asala follows the player on BOTH sides of the passage. Even
                // dev.29 saves with local/across must use the current position.
                if (Vec.Distance(player, tower.Center) > 184)
                {
                    _legs.Remove("atTower");
                    if (UniqueTile(marks, "CliffBorderOuter_Transition") is not { } canyon ||
                        Vec.Distance(player, canyon.Center) >= Vec.Distance(player, tower.Center)) break;
                    // Visit 67: three long track sections from the far door.
                    // The middle section leads to the checkpoint at the storm.
                    var tracks = marks.Where(m => Path.GetFileNameWithoutExtension(m.Path) == "GatesSubcanyonTracks_Long_1")
                        .OrderBy(m => Vec.DistanceSquared(canyon.Center, m.Center)).ToArray();
                    if (tracks.Length != 3) break;
                    const string storm = "Дойдите до песчаной бури";
                    var checkpoint = _anchors.Values.FirstOrDefault(a => a.Name == "Checkpoint" &&
                        Vec.Distance(a.Grid, tracks[1].Center) <= 138);
                    if (checkpoint.Id != 0) return Fixed(checkpoint, "storm", storm);
                    return Sector(tracks[1], "storm", storm);
                }
                _legs.Add("atTower");
                var exits = _anchors.Values.Where(a => a.Name == "AreaTransition_Animate" &&
                    Vec.Distance(a.Grid, tower.Center) <= 92).Take(2).ToArray();
                if (exits.Length == 1) return Fixed(exits[0], "towerExit", "Войдите в проход → к песчаной буре");
                break;
            case "G2_6" when !RewardObserved("relics") && Known("MedallionHyenaClan") && Known("MedallionSerpentClan") &&
                (_held.Contains("MedallionHyenaClan") || _held.Contains("MedallionSerpentClan")):
                const string insert = "Вставить реликвии → выбрать бонус";
                if (_anchors.Values.FirstOrDefault(a => a.Name == "MedallionUI") is { Id: > 0 } altar)
                    return Fixed(altar, "relics", insert);
                foreach (var m in marks)
                    if (m.CuratedName == "Medallion") return Sector(m, "relics", insert);
                break;
            case "G3_3" when !Known("silver") && !RewardObserved("silver") && !Known("sanctum"):
                if (SilverfistArena(marks) is { } arena)
                    return Sector(arena, "silver", "Победите Сильверфиста · книга +2");
                break;
            case "G3_4" when VenomCollected:
                // The ordinary entrance also uses AreaTransition_Animate. Only the
                // short exit belongs to the Machinarium tile behind the quest body.
                const string back = "Быстрый выход за телом → Руины в джунглях";
                if (UniqueTile(marks, "Machinarium_Entrance_01") is { } shortcut)
                {
                    var exit = _anchors.Values.FirstOrDefault(a => a.Name == "AreaTransition_Animate" &&
                        Vec.Distance(a.Grid, shortcut.Center) <= 46);
                    return exit.Id != 0 ? Fixed(exit, "venomExit", back) : Sector(shortcut, "venomExit", back);
                }
                if (_anchors.Values.FirstOrDefault(a => a.Name == "SnakeLadyPotionChest") is { Id: > 0 } body &&
                    _anchors.Values.FirstOrDefault(a => a.Name == "AreaTransition_Animate" &&
                        Vec.Distance(a.Grid, body.Grid) <= 115) is { Id: > 0 } adjacent)
                    return Fixed(adjacent, "venomExit", back);
                break;
            case "G3_4" when !Known("venom"):
                if (_anchors.Values.FirstOrDefault(a => a.Name == "SnakeLadyPotionChest") is { Id: > 0 } chest)
                    return Fixed(chest, "venom", "Забрать яд из сундука для Серви");
                if (UniqueTile(marks, "Machinarium_Entrance_01") is { } sector && Vec.Distance(player, sector.Center) > Near)
                    return Sector(sector, "venomSector", "Возможный сектор сундука · искать яд для Серви");
                break;
            case "G3_2_2" when !Known("drain"):
                return WaterwayLeg(player, marks);
            case "G4_5_1" when !RewardObserved("chapel") && _held.Contains("PrisonKey"):
                const string unlock = "Открыть дверь часовни → Богиня правосудия";
                if (_anchors.Values.FirstOrDefault(a => a.Name == "JusticeDoorLocked") is { Id: > 0 } door)
                    return Fixed(door, "chapelDoor", unlock);
                foreach (var m in marks)
                    if (m.CuratedName == "Flask buff - Need key") return Sector(m, "chapel", unlock);
                break;
            case "G4_5_1" when !RewardObserved("chapel") && _legs.Contains("local/unlocked") && !_legs.Contains("local/statue"):
                if (_anchors.Values.FirstOrDefault(a => a.Name == "GoddessOfJusticeUI") is { Id: > 0 } statue)
                {
                    if (Vec.Distance(player, statue.Grid) > Near)
                        return Fixed(statue, "justice", "Богиня правосудия · выбрать бонус +30%");
                    _legs.Add("local/statue");
                }
                break;
        }
        return null;
    }
}
