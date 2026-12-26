namespace POE2Radar.Core.Game;

/// <summary>A null area denotes the HUD portal button. Otherwise match a visible WorldArea code.</summary>
public readonly record struct CampaignCue(string? Area, string Label, bool Expedition = false);

public sealed partial class CampaignGuide
{
    internal bool InCaravan => _area == "G2_town";
    private string? _departure;

    public void ObserveCaravanExit(IEnumerable<string> labels)
    {
        _departure = null;
        if (_area != "G2_town") return;
        var (code, name) = CaravanDestination();
        var english = ZoneGuide.Shared.Area(code)?.Name;
        if (labels.Any(label => label == english || label == name)) _departure = code;
    }

    private bool AwaitingHorn => Known("ruby") && !Known("desharOpen") && !Known("G2_8")
        && !Known("torgul") && !Known("G2_12");

    private const string PassageName = "Тропа изменницы";

    // In recordings without tracker text, Risu in the caravan is evidence of
    // rescue. Rudja's death alone is not. Do not infer the town dialogue.
    private bool RisuRescued => Known("risuReady") || Known("G2_2") || Known("closedGates")
        || (_area == "G2_town" && Known("rudja") && _anchors.Values.Any(a => a.Name is "RisuCouncil" or "RisuCaravan"));

    private (string Code, string Name) CaravanDestination()
    {
        if (_step?.Key is "firstMap" or "toMawdun" or "exitMawdun") return ("G2_10_1", "Каменоломня Маудун");
        if (_step?.Key is "toHalani" or "townRisu" or "townAsala" or "toTraitor" or "exitTraitor")
            return ("G2_2", PassageName);
        if (Known("torgul")) return ("G2_12", "Дредноут");
        if (Known("ruby")) return ("G2_8", "Дешар");
        if (Known("water")) return ("G2_6", "Долина титанов");
        if (Known("tusks")) return ("G2_4_1", "Кет");
        if (Known("tower")) return ("G2_5_1", "Земли мастодонтов");
        if (RisuRescued) return ("G2_2", PassageName);
        return ("G2_10_1", "Каменоломня Маудун");
    }

    private (string Code, string Name) IslandDestination()
    {
        if (Known("tribe")) return ("G5_1", "Ориат");
        if (Known("benedictus")) return ("G4_11_1b", "Нгакану");
        if (Known("arastasOpen") && (Known("G4_4_3") || Known("G4_8a")))
            return (Known("G4_8a") ? "G4_8b" : "G4_8a", "Арастас");
        if (!Known("G4_2_2")) return ("G4_2_1", "Кедж-Бей");
        if (!Known("GoblinGiantBoss")) return ("G4_1_1", "Остров Рода");
        if (!Known("siren")) return ("G4_3_1", "Вакапану");
        if (!Known("prisoner")) return ("G4_5_1", "Тюрьма");
        if (!Known("shrike")) return ("G4_7", "Остров Шрайк");
        if (!Known("G4_4_3")) return ("G4_4_1", "Око Хинекоры");
        return (Known("G4_8a") ? "G4_8b" : "G4_8a", "Арастас");
    }

    private bool IslandComplete => _area switch
    {
        "G4_1_1" or "G4_1_2" => Known("GoblinGiantBoss"),
        "G4_3_1" or "G4_3_2" => Known("siren"),
        "G4_4_3" => _passed.Contains("usedTattoo4") && !_held.Contains("Tattoo4"),
        "G4_5_1" or "G4_5_2" => Known("prisoner"),
        "G4_7" => Known("shrike"),
        _ => false
    };

    public bool CanReturnToShip => IsCampaign && !_suppressed && !CampaignFinished && IslandComplete &&
        ObjectiveKey is not ("freeMatiki" or "islandCaptain" or "islandTalk" or "islandWitness") &&
        ObjectiveKey?.StartsWith("pickup/", StringComparison.Ordinal) != true;

    public CampaignCue? TravelCue()
    {
        if (!IsCampaign || _suppressed || CampaignFinished || _current?.Rule.HandIn != null) return null;
        static CampaignCue Map(string code, string name) => new(code, "Сюда · " + name);
        static CampaignCue Home(string reason) => new(null, "В город · " + reason);
        if (TownJourneyDestination() is { } townJourney) return Map(townJourney, ArenaOnwardName(townJourney));
        if (_area == "G2_town" && _townBagRead && RecoverLetter) return Map("G2_8", "Дешар · письмо для Шамбрин");
        if (ReturnLetterFromDeshar) return Map("G2_town", "Караван Ардуры · Шамбрин");
        if (Rescue != null && ActiveStage?.Key is "returnTavakai" or "rescued")
            return Map("G6_1", "Искажённые просторы");
        if (_area == "G6_6_2" && ActiveStage?.Key == "beastExit")
            return Map("G_Endgame_Town", "Убежище Зиккурата");

        // The two Halani nodes share a label. Only G2_3s moves the caravan to the storm.
        if (_current?.Rule.Key == "freeMatiki") return null;
        if (_current?.Rule.Key == "islandCaptain")
        {
            var next = IslandDestination();
            return Map(next.Code, "Сюда · " + next.Name) with { Expedition = true };
        }
        if (ActiveStage is { Key: "sandstorm" })
            return new("G2_3s", "Сюда · Песчаная буря", Expedition: true);
        if ((_area == "G5_5" || ActiveStage == null) && VeronicaWaypoint() is { } veronicaStop)
            return Map(veronicaStop, VeronicaWaypointName(veronicaStop));
        if (_legs.Contains(ArenaTownTransfer) && ArenaOnwardWaypoint() is { } transfer)
        {
            if (_area == "G5_6") return new(null, ArenaPortalHint(transfer));
            if (_area == "G5_town") return Map(transfer, ArenaOnwardName(transfer));
        }
        if ((_area == "G5_6" && ActiveStage?.Key == "returnVeronica" && _current?.Rule.Key != "arenaExitLift" ||
            _current?.Rule.Key == "afterVeronicaWaypoint") &&
            ArenaOnwardWaypoint() is { } arenaOnward)
            return Map(arenaOnward, ArenaOnwardName(arenaOnward));
        if (ActiveStage is { } stage) return stage.Home is { } reason ? Home(reason) : null;

        // Menu destinations follow the selected leg. Never pick an arbitrary open map node.
        var key = _current?.Rule.Key;
        if (_area == "G3_2_2" && Known("drain")) return Home("спуск в Затопленный город");
        if (ReturningFromBog && key is null or "canalWaypoint")
            return Map("G3_2_2", "Каналы Матлана");
        if (CoreWaypoint && key is null or "ruinsWaypoint")
            return Map("G3_3", "Руины в джунглях");
        if (_current is { Rule.Key: "returnWaypoint" } jump && ReturnWaypoint(jump.Rule.Destination) is { } destinationName)
            return Map(jump.Rule.Destination, destinationName);
        if (key == "resumeWaypoint" && ReturnWaypoint(_origin) is { } zone) return Map(_origin, zone);
        if (key == "caravanMap")
        {
            var destination = CaravanDestination();
            return Map(destination.Code, destination.Name) with { Expedition = true };
        }
        // Opening Rhodri's sailing map can leave "Speak to Rhodri" pinned.
        // The dock objective stays on the captain while the map points to Ngakanu.
        if (_step?.Key is "introMakoru" or "mapMakoru") return null;
        if (key is "captain" or "ship")
        {
            var island = IslandDestination();
            return Map(island.Code, island.Name) with { Expedition = true };
        }
        if (key != null) return key switch
        {
            "grelwood" => Map("G1_4", "Грелвуд"),
            "hunting" => Map("G1_11", "Охотничьи угодья"),
            "backKeth" => Map("G2_4_1", "Кет"),
            "canalWaypoint" => Map("G3_2_2", "Каналы Матлана"),
            "journeyWaypoint" => Map("G4_2_2", "Journey’s End"),
            "tombsWaypoint" => Map("G5_8_1", "Священные гробницы"),
            "beastWaypoint" => Map("G6_6_1", "Владения Зверя"),
            _ => null
        };

        // A selected arena or a missing landmark is never a reason to create a portal.
        return _area switch
        {
            "G1_5" when _passed.Contains("rust") && !Known("spikes") => Home("Ренли"),
            "G1_15" when _passed.Contains("count") => Home("Незнакомец"),
            "G2_12" when _passed.Contains("jamanra") => Home("Скрытный"),
            "G2_9_2" when _passed.Contains("torgul") => Home("Асала"),
            "G2_1" when AfterRath && !CanBoard => Home("Зарка"),
            "G2_5_2" when _held.Contains("MedallionHyenaClan") && _held.Contains("MedallionSerpentClan")
                && Known("MastodonTusks") => Home(Known("water") ? "Долина титанов" : "Кет"),
            "G2_5_2" when _held.Contains("MastodonTusks") && !Known("G2_4_1") => Home("карта каравана"),
            "G2_4_3" when _held.Contains("EssenceOfTheWaterGod") => Home("Зарка"),
            "G3_7" when Known("SpiritDraught2") && Known("G3_2_2") && !Known("drain") => Home("к путевой точке"),
            "G3_6_2" when Known("VaalSoulGem") && !Known("G3_2_2") => Home("к путевой точке"),
            "G3_11" when _held.Contains("ZigguratDoorKey") => Home("Альва"),
            "G4_3_2" when _passed.Contains("siren") => Home("Кингсмарш"),
            "G4_11_2" when _passed.Contains("tribe") => Home("Кингсмарш"),
            "G4_2_2" when _held.Contains("Verisium") && !Known("VerisiumSpikes") => Home("Данниг"),
            "G4_2_2" when _passed.Contains("JourneyEndAfflictionDemonBoss") && !Known("tujen") && !Known("BlindBeastSkillBook") => Home("Туджен"),
            _ => null
        };
    }
}
