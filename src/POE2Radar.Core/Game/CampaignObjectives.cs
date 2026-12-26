using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // Display in the existing objective field. A hint without a measured target has no route ID.
    public string? ObjectiveText { get; private set; }
    private readonly HashSet<string> _held = new();
    private bool _townBagRead;

    // A town visit temporarily takes precedence over the tracker. Neither
    // reaching the NPC nor an inventory change by itself grants a reward.
    private Goal? TownHandIn(Vec player, IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        if (!_townBagRead || _held.Count == 0) return null;
        // Act4Totem was already active on entering Kingsmarch, before talking
        // to Kaimana. A real fin in the current bag takes priority over that flag.
        if (_area == "G4_town" && _passed.Contains("tribe") && _held.Contains("GreatWhiteOneDrop") &&
            !_held.Contains("KaomTotem"))
        {
            var fin = _rules.Single(r => r.Key == "kaimana");
            foreach (var npc in _anchors.Values)
                if (npc.Name == fin.Match)
                    return new(fin, "e:" + npc.Id, npc.Grid, npc.Id);
            // Recorded Kingsmarch position, until the NPC streams in from the docks.
            return new(fin, "town/kaimana", new Vec(786.5f,1406.5f));
        }
        Goal? best = null;
        float distance = float.PositiveInfinity;
        foreach (var rule in _rules)
        {
            if (rule.HandIn == null || !rule.HandIn.Any(_held.Contains) || RewardObserved(rule.Key) ||
                !rule.Needs.All(Eligible)) continue;
            foreach (var npc in entities)
            {
                if (npc.Id == 0 || npc.Grid == default || !Matches(rule, npc)) continue;
                float d = Vec.DistanceSquared(player, npc.Grid);
                if (d >= distance) continue;
                best = new(rule, "e:" + npc.Id, npc.Grid, npc.Id);
                distance = d;
            }
            if (_current?.Rule == rule && best == null) best = _current;
        }
        return best;
    }

    // Inventory history survives consumption, hand-in and login. A unique item
    // retires the fight, never a reward grant or a subsequent interaction.
    private void RestoreBossProgress()
    {
        if (_items.Contains("GraveyardKey2")) _passed.Add("draven");
        if (_items.Contains("GraveyardKey1")) _passed.Add("asinia");
        if (_items.Contains("CrowbellSkillBook")) _passed.Add("crowbell");
        if (_items.Contains("QuadrillaSkillBook")) _passed.Add("silver");
        if (_items.Contains("SpiritDraught1")) _passed.Add("mists");
        if (_items.Contains("RunedArtifact1") && _items.Contains("RunedArtifact2") && _items.Contains("RunedArtifact3"))
            _passed.Add("rust");
        if (_items.Contains("ZigguratDoorKey")) _passed.Add("queen");
        if (_items.Contains("Verisium") || _items.Contains("VerisiumSpikes")) _passed.Add("CaptainRothBoss");
        if (_items.Contains("Tattoo1") && _items.Contains("Tattoo2") && _items.Contains("Tattoo3"))
            _passed.Add("totems");
        if (_items.Contains("BlankTattoo4"))
        {
            _passed.Add("totems");
            _passed.Add("yama");
        }
    }

    public void ObserveItems(IEnumerable<string> items)
    {
        if (!_inArea) return;
        var previous = BookSource is { } source && _held.Contains(source.Item) ? source.Item : null;
        bool hadSpikes = _area == "G1_4" && _held.Contains("Spikes");
        int before = HeldCores();
        _held.Clear();
        _held.UnionWith(items);
        // History survives an update between receiving the reward and using it.
        // Only a complete inventory read can confirm that it has left the bag.
        if (_items.Contains("Tattoo4") && !_held.Contains("Tattoo4"))
            _passed.Add("usedTattoo4");
        if (_area is "G3_6_1" or "G3_6_2")
        {
            foreach (var item in _held) _coreDrops.Remove(item);
            if (_coreBagRead) _coreChange += HeldCores() - before;
            _coreBagRead = true;
        }
        _townBagRead = _area.EndsWith("_town", StringComparison.Ordinal);
        if (previous != null && !_held.Contains(previous)) ObserveItemChange(previous);
        if (_area == "G4_4_2") ObserveTrialPickup();
        _items.UnionWith(_held);
        RestoreBossProgress();
        if (Boss is { } boss && _passed.Contains(boss.Key)) _fighting = false;
        if (_area == "G4_4_2" && Known("BlankTattoo4"))
        {
            if (_current?.Rule.Key.StartsWith("totems/", StringComparison.Ordinal) == true) _current = null;
            _nearby = null;
        }
        if (_area == "G1_12" && Known("SpiritDraught1")) _nearby = null;
        if (_held.Contains("Spikes"))
        {
            _passed.Add("spikes");
            _passed.Remove("tree");
        }
        // Only a change between complete bag snapshots in this zone can show consumption.
        else if (hadSpikes) _passed.Add("tree");
        // The heart can leave the bag before the dagger appears. Retire only
        // the direction after seeing both items and then neither, never grant +2.
        if (_area == "G3_16" && _items.Contains("SacrificialHeart") && _items.Contains("AggoratDagger"))
        {
            if (_held.Contains("SacrificialHeart") || _held.Contains("AggoratDagger"))
            {
                if (_reached.Remove("sacrifice") && _current?.Rule.Key == "chambers") _current = null;
            }
            else
            {
                _reached.Add("sacrifice");
                if (_nearby?.Rule.Key is "dagger" or "sacrifice") _nearby = null;
            }
        }
        if (_area == "G4_5_1")
        {
            if (_held.Contains("PrisonKey")) _legs.Add("local/key");
            else if (_legs.Remove("local/key")) _legs.Add("local/unlocked");
        }
        if (_area == "G2_6" && Known("MedallionHyenaClan") && Known("MedallionSerpentClan") &&
            !_held.Contains("MedallionHyenaClan") && !_held.Contains("MedallionSerpentClan"))
        {
            _reached.Add("relics");
            if (_current?.Rule.Key == "relics") _legs.Add("local/choose");
        }
        if (_held.Contains("CroneDrop")) _reached.Add("beira");
        if (_held.Contains("SoulCoreConsumable")) _reached.Add("blackjaw");
        if (_held.Contains("MastodonTusks")) _passed.Add("tusks");
        if (_held.Contains("EssenceOfTheWaterGod")) _passed.UnionWith(["keth", "water"]);
        if (_held.Contains("VaalSoulGem")) _passed.UnionWith(["core", "sanctum", "barrens"]);
        for (int i = 1; i <= 4; i++)
            if (_held.Contains("DominusBust" + i)) _passed.Add("bust" + i);
        if (_current is { } goal && !goal.Rule.Needs.All(Eligible)) _current = null;
        SaveProgress();
    }

    private string? Describe(Rule? rule)
    {
        var hint = rule?.Hint ?? AreaHint(rule?.Key);
        if (_area == "G3_16" && !RewardObserved("sacrifice") && Known("SacrificialHeart") &&
            _held.Contains("AggoratDagger") && rule?.Key is "sacrifice" or "dagger" or null)
            hint = _held.Contains("SacrificialHeart")
                ? "Положите сердце на алтарь"
                : "Разрежьте сердце жертвенным кинжалом";
        string? use = null;
        foreach (var item in _held)
        {
            if (item != "KaomTotem" && CoveredByPassive(item)) continue;
            use = item switch
            {
                "ManorGargoyleDrop" => "Применить награду +20 HP",
                "CroneDrop" => "Применить награду · +10% холода",
                "SoulCoreConsumable" => "Применить награду · +10% огня",
                "SerpentClanCasterBossDrop" or "CrowbellSkillBook" or
                "FinalLetterSkillBook" or "QuadrillaSkillBook" or "BlindBeastSkillBook" or "DwarvenPipeBossSkillBook" or
                "CyclopsBossSkillBook" or "BeastKilledSkillBook" => "Использовать книгу +2",
                "SnakeLadyPotionConsumable" => "Выпить снадобье Серви",
                "SpiritDraught1" or "SpiritDraught2" => "Разбить череп +30 духа",
                "SpiritDraught3" => "Разбить череп +40 духа",
                "KaomTotem" => "Применить урок Каома",
                _ => null
            };
            if (use != null) break;
        }
        return use == null ? hint : hint == null ? use : use + " · " + hint;
    }

    public string LandmarkLabel(Poe2Live.Landmark mark)
    {
        if (OriathFeature(_area, mark.Name) == "grandArena") return "Вход в Великую арену · Вероника";
        if (OriathFeature(_area, mark.Name) == "thrax") return "Тракс · Великая арена";
        if (!string.IsNullOrWhiteSpace(mark.CuratedName) && mark.CuratedName != mark.Name &&
            !mark.CuratedName.StartsWith("Metadata/", StringComparison.OrdinalIgnoreCase)) return mark.CuratedName;
        var rule = _rules.FirstOrDefault(r => TileMatches(r, mark));
        if (rule?.Hint is { Length: > 0 } hint) return hint;
        if (rule != null)
        {
            string? label = rule.Key switch
            {
                "hallowed" => "Освящённый погост",
                "gardens" => "Сады Сесилии",
                "estates" => "Павшие усадьбы",
                "templar" => "Особняк Верховного жреца",
                "dining" => "Столовая",
                "cradle" => "Колыбель Девяти",
                "procession" => "Шественная зала",
                "terraces" => "Террасы знати",
                "square" => "Сквер Спасителя",
                _ => null
            };
            if (label != null) return label;
            if (rule.Destination != rule.Area && ZoneGuide.Shared.Area(rule.Destination) is { Name.Length: > 0 } destination)
                return destination.Name;
        }
        return mark.Name.Contains("Transition", StringComparison.OrdinalIgnoreCase) ||
            mark.Name.Contains("Exit", StringComparison.OrdinalIgnoreCase) ? "Переход" : "Ориентир";
    }

    private const string KopecAscent = "Поднимитесь на следующий этаж";

    private string? AreaHint(string? key) => _area switch
    {
        "G1_1" => "Войти в Клирфелл",
        "G1_town" when _origin == "G1_9" && _legs.Contains("viaPortal") && !Known("asinia") =>
            "Вернуться через портал в гробницу Азинии",
        "G1_town" when _origin == "G1_5" && ResumeFromTown => "Вернуться в The Red Vale · соберите 3 руны",
        "G1_town" when Known("count") => "Незнакомец → акт II",
        "G1_town" when (_townBagRead ? _held.Contains("Lute") : RequirementKnown("Lute")) && !Known("una") && !RewardObserved("una") => "Уна · отдать лютню → книга +2",
        "G1_town" when Known("rust") && !Known("tree") => "Ренли → Уна → дерево в Грелвуде",
        "G1_town" when Known("G1_15") => "После Графа → Незнакомец → акт II",
        "G1_town" when Known("G1_13_1") => "Огам → деревня → поместье",
        "G1_town" when Known("mists") => "Охотничьи угодья → фермы Огама",
        "G1_town" when Known("G1_11") => "Охотничьи угодья → Freythorn · +30 духа",
        "G1_town" when Known("draven") && !Known("asinia") => "Кладбище → гробница Азинии → ворота",
        "G1_town" when Known("asinia") && !Known("draven") => "Кладбище → мавзолей Дрейвена → ворота",
        "G1_town" when Known("G1_7") => "Кладбище → мавзолей и гробница → ворота",
        "G1_town" when Known("tree") => "Грелвуд → Мрачная чаща",
        "G1_4" when WaypointDetour => !Known("grelwoodWaypoint")
            ? "Путевая точка у Дерева душ" : "Войти в The Grim Tangle за путевой точкой",
        "G1_6" when WaypointDetour => !Known("tangleWaypoint")
            ? "Путевая точка The Grim Tangle" : "Вернуться в Грелвуд → The Red Vale",
        "G1_town" when EarlyGrelwood && !Known("tangleWaypoint") => "Грелвуд → путевые точки → The Red Vale",
        "G1_town" when Known("G1_4") => "Грелвуд → Красная долина → Ржавый король",
        "G1_town" => "Выйти в Clearfell",
        "G1_5" when Known("rust") => "Забрать шипы → Ренли в лагере",
        "G1_5" when key == null => "Найти квестовые объекты → Ржавый король",
        "G1_7" when RequirementKnown("lachlann") => "Выйти в Охотничьи угодья",
        "G1_8" when Known("draven") => "Выход из мавзолея → кладбище",
        "G1_9" when Known("asinia") => "Выход из гробницы → кладбище",
        "G1_8" or "G1_9" when key == null => "Победить босса и вернуться через выход",
        "G1_12" when Known("SpiritDraught1") => "В Охотничьи угодья → фермы Огама",
        "G1_12" when Known("mists") => "Подберите череп +30 духа",
        "G1_12" => "Найдите алтарь Короля в Туманах",
        "G1_13_2" when AfterExecutioner => Known(LeitisRescued)
            ? "Выход к валам поместья Огама" : "Освободите Лейтис · рычаг на помосте",
        "G1_13_2" when key == null && !RequirementKnown("CraftingBenchTools") => "Найдите мастерскую Ренли · заберите инструменты",
        "G2_1" when CanBoard => "Взойдите на караван Ардура",
        "G2_1" when AfterRath => "Вернитесь через портал к Зарке",
        "G2_1" => "Победите Бурголома",
        "G2_town" when Known("G3_1") && !LetterRewardPending => null,
        "G2_town" => Caravan(),
        "G2_3a" when Known("risuTalked") => "Вернитесь в караван → " + PassageName,
        "G2_3a" when Known("risuReady") => "Вернитесь в караван → Рису",
        "G2_3a" => "Вернуться в караван → каменоломня Маудун",
        "G2_10_2" when Known("risuReady") => "Вернитесь с Рису в караван",
        "G2_10_2" when key == null => "Руджа → освободить Рису → караван",
        "G2_3" when _passed.Contains("tower") => "Войдите в проход и дойдите до песчаной бури",
        "G2_3" when key == null => "Ворота Халани · победить босса у башни → проход к буре",
        "G2_7" when Known("titanDown") || Known("ruby") => "Забрать огненный рубин → караван",
        "G2_7" when key == null => "Залмарат → забрать огненный рубин",
        "G2_5_2" when !RewardObserved("relics") && Known("MedallionHyenaClan") && Known("MedallionSerpentClan") && Known("MastodonTusks") =>
            Known("water") ? "Обе реликвии → алтарь в Долине титанов" : "Вернуться в Кет · затем обе реликвии на алтарь",
        "G2_5_2" when Known("MedallionHyenaClan") => Known("MastodonTusks") ? "Караван → Кет" : "Бивни мастодонта",
        "G2_5_2" when Known("MastodonTusks") && !Known("G2_4_1") => "Караван → Кет · проверить реликвию солнечного клана",
        "G2_5_2" when Known("MastodonTusks") => "Найти реликвию солнечного клана",
        "G2_5_2" => "Бивни и реликвия солнечного клана",
        "G2_4_1" when Known("MedallionSerpentClan") => "Затерянный город",
        "G2_4_1" => "Взять реликвию Кабалы → Затерянный город",
        "G2_6" when !RewardObserved("relics") && _legs.Contains("local/choose") && key != "grotto" => "Проверить выбор бонуса на алтаре → печати",
        "G2_6" when !Known("relics") => "Печати · обе реликвии на алтарь",
        "G2_8" when key == "mourning" || !FindLetter => "Путь скорби",
        "G2_8" => "Найдите тело солдата в Дешаре",
        "G2_12" when _passed.Contains("jamanra") => "Вернитесь в караван к Скрытному",
        "G2_9_2" when _passed.Contains("torgul") => "Вернитесь к Асале",
        "G2_9_2" when !Known("sisters") => "Сёстры Гарухан +10% молнии → Торгул",
        "G3_town" when Known("doryani") => "Дориани → врата в акт IV",
        "G3_12" when !Known("kopec") => KopecAscent,
        "G3_town" when Known("kopec") => "Временной портал → Утзаал",
        "G3_town" when Known("ZigguratDoorKey") || Known("queen") => "Идол → Альва → храм Копек",
        "G3_2_2" when Known("drain") => "В город → спуск в Затопленный город",
        "G3_town" when Known("drain") => "Спуститесь по лестнице в Затопленный город",
        "G3_town" when ReturningFromBog => CanalWaypointHint,
        "G3_town" when CoreWaypoint => CoreWaypointHint,
        "G3_town" when Known("sanctum") => "Большое ядро → каналы Матлана",
        "G3_town" when _origin == "G3_6_1" => "Вернуться в Машинариум Джиквани",
        "G3_town" when _origin == "G3_4" && !VenomCollected => "Вернуться в склепы за ядом для Серви",
        "G3_town" when Known("G3_6_2") => "Вернуться за большим ядром в святилище",
        "G3_town" => "Руины в джунглях → Заражённые пустоши",
        "G3_2_1" when Known("sanctum") => "Вернуться в руины к каналам Матлана",
        "G3_3" when key == "barrens" && !Known("silver") && !Known("QuadrillaSkillBook") => "Silverfist · книга +2 → пустоши",
        "G3_4" when VenomCollected => "Быстрый выход за телом → Руины в джунглях",
        "G3_4" => "Забрать яд из сундука для Серви",
        "G3_6_1" when !Known("blackjaw") => "Ядра для дверей · лишнее → Blackjaw",
        "G3_6_2" when !Known("sanctum") => "Два генератора → Зикоатль → большое ядро",
        "G3_16" when !Known("sacrifice") && !RewardObserved("sacrifice") => "Сердце и кинжал → жертвенный алтарь +2",
        "G3_17" when key == "doryani" => "Победите Дориани",
        "G4_town" when !Known("G_Endgame_Town") => Kingsmarch(),
        "G4_1_1" or "G4_1_2" => "Кингсмарш → " + Kingsmarch(),
        "G4_2_1" when Known("G4_2_2") => Kingsmarch(),
        "G4_3_2" when _passed.Contains("siren") => "Вернуться в Кингсмарш",
        "G4_3_2" when key == null => "Сирена → вернуться в Кингсмарш",
        "G4_4_1" when Known("navali") && Known("G4_4_3") => Kingsmarch(),
        "G4_11_2" when Known("tribe") => "После боя → Кингсмарш → Ориат",
        "G4_2_2" when Known("BlindBeastSkillBook") || Known("tujen") => Kingsmarch(),
        "G4_2_2" when Known("JourneyEndAfflictionDemonBoss") => "Туджен · забрать и применить книгу +2",
        "G4_2_2" when _held.Contains("Verisium") && !Known("VerisiumSpikes") => "Данниг → шипы из веризия",
        "G4_2_2" when Known("CaptainRothBoss") && !Known("Verisium") && !Known("VerisiumSpikes") => VerisiumPickup,
        "G4_2_2" => "Dark Mists → Омнифобия → Туджен",
        "G4_4_1" when !Known("navali") => "Дар Навали +5% маны → Залы мёртвых",
        "G4_4_2" when Known("BlankTattoo4") => "Испытание предков → Навали",
        "G4_4_2" when CoveredByPassive("totems") => "Яма → испытание предков",
        "G4_4_2" => "Три татуировки → Яма → испытание предков",
        "G4_4_3" => "Завершить испытание → применить татуировку +2",
        "G4_5_1" when !RewardObserved("chapel") && _legs.Contains("local/unlocked") && !_legs.Contains("local/statue") =>
            "Проверить статую Богини правосудия · +30%",
        "G4_5_1" or "G4_5_2" when !Known("PrisonKey") && !Known("chapel") => "Ключ от часовни → Богиня правосудия +30%",
        "G4_8a" => "Поговорите с Лорандисом",
        "G4_8b" => Known("arastas") ? "Отправляйтесь на Раскопки" : "Победите Торвиана",
        "G4_10" => _passed.Contains("benedictus") ? ForgeHint : "Победите Бенедиктуса",
        "G5_1" when key == "odyg" => "Победите Одига",
        "G5_town" => Hideaway(),
        "G5_2" => "Пройти трущобы к цистернам",
        "G5_3_1" when !RewardObserved("vial") => "Уничтожить гнёзда на колесе → Elwynian · +5% HP",
        "G5_5" when !Known("G5_6") => "Большая арена → Тракс → Вероника",
        "G5_5" => "Пантеон → храм Иннокентия",
        "G5_6" => "Тракс → забрать Веронику для Cedrus",
        "G5_8_2" when !RewardObserved("blight") => "Сердце → босс → разбить череп +40 духа",
        "G5_4" when !RewardObserved("armando") => "Армандо → использовать книгу +2",
        "G5_12" when key == "cradle" => "Войдите в Колыбель Девяти",
        "G5_9" when key == "estates" => "Войдите в Павшие усадьбы",
        "G5_11" when key == "dining" => "Установить четыре бюста → Сиро",
        "G5_11" when key == null => "Найти бюсты · осталось " + Enumerable.Range(1,4).Count(i => !Known("bust" + i)),
        "G6_town" when Known("G6_6_1") => "Вернуться к Зверю через портал или путевую точку",
        "G6_town" when _legs.Contains("dreamMentor") => "Выход в Corrupted Expanse",
        "G6_town" => "Незнакомец → Corrupted Expanse",
        "G6_1" when key == "asala" => "Войдите в сон Асалы",
        "G6_1" when key == "thaumaturge" => "Войдите в сон Дориани",
        "G6_1" when key == "tavakai" => "Войдите в сон Тавакая",
        "G6_1" when key == "oriana" => "Войдите в сон Орианы",
        "G6_2" when key == "sekhema" => "Найдите Асалу",
        "G6_3" when key == "dream" => "Найдите Дориани",
        "G6_4" when key == "chieftain" => "Найдите Тавакая",
        "G6_2" or "G6_3" or "G6_4" when key == null || _legs.Contains(Defeated) => "Открыть кокон → поговорить → вернуться",
        "G6_2" or "G6_3" or "G6_4" when key?.StartsWith("cocoon") == true => "Победить босса → открыть кокон → поговорить",
        "G6_5" when _passed.Contains("fractured") => "Ориана · проверить награду +2 перед выходом",
        "G6_5" => "Ориана · проверить бой и книгу +2",
        "G6_6_1" when _origin == "G6_5" => "Проверить +2 за Ориану → к Зверю",
        "G6_6_2" when FinalBookPending && _passed.Contains("beast") => "Убежище Зиккурата → Дориани · книга +2",
        "G6_6_2" when FinalBookPending && Known("beast") => "После Зверя → убежище Зиккурата → Дориани",
        "G_Endgame_Town" when Known("G6_6_2") && FinalBookPending => "Дориани · взять и использовать книгу +2",
        _ => null
    };

    private string Caravan()
    {
        if (AwaitingHorn) return "Зарка → рог Вастири → песчаная буря";
        if (_step?.Key is "exitMawdun" or "exitTraitor") return "Выйдите из каравана → " + CaravanDestination().Name;
        var next = Known("jamanra") ? "Незнакомец → Асала → акт III"
            : Known("torgul") ? "Дредноут"
            : Known("ruby") ? "Зарка → рог → Дешар"
            : Known("water") ? "Зарка → Долина титанов"
            : Known("tusks") ? "Кет"
            : Known("tower") ? "Земли мастодонтов"
            : Known("rudja") ? "Карта пустыни → " + CaravanDestination().Name
            : "Асала → каменоломня Маудун";
        return Known("G2_8") && !Known("G2_12") ? "Письмо → Шамбрин · книга +2 → " + next : next;
    }

    private string Kingsmarch()
    {
        if (Known("tribe")) return (_townBagRead ? _held.Contains("GreatWhiteOneDrop") : RequirementKnown("GreatWhiteOneDrop")) && !Known("kaimana") && !Known("KaomTotem")
            ? "Каймана · обменять плавник → Ориат" : "Отплыть в Ориат";
        if (Known("benedictus")) return "Нгакану → Сердце племени";
        if (!Known("G4_2_2")) return "Kedge Bay → Journey’s End · Dark Mists";
        if (DarkMistsPending) return "Вернуться в Journey’s End → Dark Mists → Туджен";
        var island = IslandDestination();
        if (!Known("tujen") && !Known("BlindBeastSkillBook")) return "Туджен · книга +2 → " + island.Name;
        return island.Code switch
        {
            "G4_1_1" => "Остров Рода → Вулканические норы",
            "G4_3_1" => "Вакапану · акула и сирена",
            "G4_5_1" => "Тюрьма → одиночное заключение",
            "G4_4_1" => "Око Хинекоры → испытание предков",
            "G4_8a" or "G4_8b" => "Арастас → раскопки",
            _ => island.Name
        };
    }

    private string? Hideaway()
    {
        if (ResumeFromTown && _legs.Contains("viaPortal")) return null;
        // A recording may start beyond the missing Cisterns and Grand Arena segment.
        // Remind on a natural return, without claiming either reward or targeting an NPC.
        bool late = _visited.Overlaps(["G5_7", "G5_8_1", "G5_8_2", "G5_9", "G5_10", "G5_11",
            "G5_12", "G5_13", "G5_14", "G5_15", "G5_16"]);
        bool needVial = !RewardObserved("vial") && !_passed.Contains("vial") && !Known("supplyClosed");
        bool needBook = !_passed.Contains("veronica") && !RewardObserved("veronica");
        if (late && needVial && needBook && !Known("G5_3_1") && !Known("G5_6"))
            return "Проверить колесо в цистернах · флакон +5% HP и книгу +2 за Веронику";
        bool life = Known("G5_3_1") && needVial;
        bool book = (_townBagRead ? _held.Contains("CyclopsBossDrop") : Known("G5_6")) && needBook;
        if (life && book) return "Elwynian · флакон +5% HP → Cedrus · книга +2";
        if (life) return "Elwynian → выпить Mysterious Vial · +5% HP";
        if (book) return "Вероника → Cedrus → использовать книгу +2";
        if (late && needVial && !Known("G5_3_1")) return "Проверить колесо в цистернах · флакон +5% HP";
        if (late && needBook && !Known("G5_6")) return "Проверить Веронику · книга +2 у Cedrus";
        return !late && !Known("G5_2") ? "Cedrus → трущобы Теополиса" : null;
    }
}
