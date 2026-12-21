namespace POE2Radar.Core.Game;

/// <summary>A null area denotes the HUD portal button. Otherwise match a visible WorldArea code.</summary>
public readonly record struct CampaignCue(string? Area, string Label);

public sealed partial class CampaignGuide
{
    private (string Code, string Name) CaravanDestination()
    {
        if (Known("torgul")) return ("G2_12", "Дредноут");
        if (Known("ruby")) return ("G2_8", "Дешар");
        if (Known("water")) return ("G2_6", "Долина титанов");
        if (Known("tusks")) return ("G2_4_1", "Кет");
        if (Known("tower")) return ("G2_5_1", "Земли мастодонтов");
        if (Known("rudja")) return ("G2_2", "Путь предателя");
        if (_origin == "G2_1" && !Known("G2_3a") && !Known("G2_10_1")) return ("G2_3a", "Ворота Халани");
        return ("G2_10_1", "Каменоломня Маудун");
    }

    public CampaignCue? TravelCue()
    {
        if (!IsCampaign || _suppressed) return null;
        static CampaignCue Map(string code, string name) => new(code, "Сюда · " + name);
        static CampaignCue Home(string reason) => new(null, "В город · " + reason);

        // Menu destinations follow the selected leg. Never pick an arbitrary open map node.
        var key = _current?.Rule.Key;
        if (key == "resumeWaypoint" && ReturnWaypoint(_origin) is { } zone) return Map(_origin, zone);
        if (key == "caravanMap")
        {
            var destination = CaravanDestination();
            return Map(destination.Code, destination.Name);
        }
        if (key is "captain" or "ship" or "islandCaptain")
        {
            if (Known("benedictus")) return Map("G4_11_1b", "Нгакану");
            if (!Known("G4_2_2")) return Map("G4_2_1", "Кедж-Бей");
            if (!Known("G4_4_3")) return Map("G4_4_1", "Око Хинекоры");
            if (!Known("siren")) return Map("G4_3_1", "Вакапану");
            if (!Known("prisoner")) return Map("G4_5_1", "Тюрьма");
            if (!Known("shrike")) return Map("G4_7", "Остров Шрайк");
            return Map(Known("G4_8a") ? "G4_8b" : "G4_8a", "Арастас");
        }
        if (key != null) return key switch
        {
            "grelwood" => Map("G1_4", "Грелвуд"),
            "hunting" => Map("G1_11", "Охотничьи угодья"),
            "backKeth" => Map("G2_4_1", "Кет"),
            "chaosReturn" => Map("G3_town", "Зиккурат"),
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
            "G2_1" when AfterRath && !CanBoard => Home("Зарка"),
            "G2_10_2" when _passed.Contains("rudja") && !Known("G2_2") => Home("Рису"),
            "G2_5_2" when _held.Contains("MedallionHyenaClan") && _held.Contains("MedallionSerpentClan")
                && Known("MastodonTusks") => Home(Known("water") ? "Долина титанов" : "Кет"),
            "G2_5_2" when _held.Contains("MastodonTusks") && !Known("G2_4_1") => Home("карта каравана"),
            "G2_4_3" when _held.Contains("EssenceOfTheWaterGod") => Home("Зарка"),
            "G3_4" when _held.Contains("SnakeLadyPotion") && !Known("servi") => Home("Серви"),
            "G3_6_2" when _held.Contains("VaalSoulGem") && !Known("G3_2_2") => Home("путь к каналам"),
            "G3_11" when _held.Contains("ZigguratDoorKey") => Home("Альва"),
            "G4_3_2" when _passed.Contains("siren") => Home("Кингсмарш"),
            "G4_11_2" when _passed.Contains("tribe") => Home("Ориат"),
            "G4_2_2" when _held.Contains("Verisium") && !Known("VerisiumSpikes") => Home("Данниг"),
            "G4_2_2" when _passed.Contains("JourneyEndAfflictionDemonBoss") && !Known("tujen") && !Known("BlindBeastSkillBook") => Home("Туджен"),
            _ => null
        };
    }
}
