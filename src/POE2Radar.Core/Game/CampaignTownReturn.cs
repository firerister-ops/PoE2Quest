namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private static bool IsTownWaypoint(string metadata) => NameMatches(metadata, "Waypoint") ||
        NameMatches(metadata, "WaypointTimePresent") || NameMatches(metadata, "WaypointTimePast");

    // An interrupted visit resumes in the same zone. Completed legs, town hand-ins,
    // act entrances and scripted transfers keep their existing onward directions.
    private bool ResumeFromTown => _area.EndsWith("_town", StringComparison.Ordinal)
        && CampaignArea(_origin) && !_origin.EndsWith("_town", StringComparison.OrdinalIgnoreCase)
        && _origin[1] == _area[1] && UnfinishedArea(_origin);

    private bool UnfinishedArea(string area) => area switch
        {
            "G1_1" or "G2_1" or "G2_3a" or "G3_1" or "G3_10_Airlock" or "G5_1" => false,
            "G1_5" => !Known("rust") && !Known("spikes"),
            "G1_8" => !Known("draven") && !Known("GraveyardKey2"),
            "G1_9" => !Known("asinia") && !Known("GraveyardKey1"),
            "G1_12" => !Known("mists") && !Known("SpiritDraught1"),
            "G1_13_2" => !Known("CraftingBenchTools") && !Known("G1_14"),
            "G1_15" => !Known("count"),
            "G2_3" => _legs.Contains("returnGate") || !Known("tower"),
            "G2_10_2" => !RisuRescued,
            "G2_5_2" => !Known("MastodonTusks"),
            "G2_4_3" => !Known("EssenceOfTheWaterGod") && !Known("water"),
            "G2_7" => !Known("ruby"),
            "G2_8" => LetterRewardPending || !Known("G2_9_1") && !Known("jamanra"),
            "G2_9_2" => !Known("torgul"),
            "G2_12" => !Known("jamanra"),
            "G2_13" or "G3_10" => false,
            "G3_4" => !VenomCollected,
            "G3_6_1" => !Known("sanctum"),
            "G3_6_2" => !Known("VaalSoulGem") && !_passed.Contains("core"),
            "G3_7" => !Known("SpiritDraught2") && !Known("witch"),
            "G3_2_2" => !Known("drain"),
            "G3_11" => !Known("ZigguratDoorKey") && !Known("queen"),
            "G3_12" => !Known("kopec"),
            "G3_17" => !Known("doryani"),
            "G4_1_2" => !Known("GoblinGiantBoss"),
            "G4_2_1" => !Known("G4_2_2"),
            "G4_2_2" => !DarkMistsPending && !Known("JourneyEndAfflictionDemonBoss") &&
                !Known("BlindBeastSkillBook") && !Known("tujen"),
            "G4_3_1" or "G4_3_2" => !Known("siren"),
            "G4_4_1" or "G4_4_3" => !Known("G4_4_3") || !Known("navali"),
            "G4_5_1" or "G4_5_2" => !Known("prisoner"),
            "G4_7" => !Known("shrike"),
            "G4_8a" => !Known("G4_8b") && !_legs.Contains("leftChurch"),
            "G4_10" => !Known("benedictus"),
            "G4_11_1b" or "G4_11_2" => !Known("tribe"),
            "G5_8_2" => !Known("SpiritDraught3") && !Known("blight"),
            "G5_16" => !Known("lumerius"),
            "G6_2" => !Known("asala"),
            "G6_3" => !Known("thaumaturge"),
            "G6_4" => !Known("tavakai"),
            "G6_6_2" => !Known("beast"),
            _ => true
        };

    // The embedded world-area list predates the last two acts. These are the
    // campaign destinations, not a claim that the character unlocked them.
    private static string? ReturnWaypoint(string area) => area switch
    {
        "G5_2" => "Трущобы Теополиса",
        "G5_3_1" => "The Cisterns",
        "G5_4" => "Den of Pleasure",
        "G5_5" => "Plaza of Patrons",
        "G5_6" => "The Grand Arena",
        "G5_7" => "Eternal Pantheon",
        "G5_8_1" => "The Hallowed Tombs",
        "G5_8_2" => "Blighted Crypt",
        "G5_9" => "Gardens of Cecilia",
        "G5_10" => "Fallen Estates",
        "G5_11" => "Estate of the High Templar",
        "G5_12" => "The Undercroft",
        "G5_13" => "Cradle of the Nine",
        "G5_14" => "The Procession Hall",
        "G5_15" => "Noble Terraces",
        "G5_16" => "Square of the Saviour",
        "G6_1" => "Corrupted Expanse",
        "G6_2" => "Asala's Dream",
        "G6_3" => "Doryani's Dream",
        "G6_4" => "Tavakai's Dream",
        "G6_5" => "Oriana's Dream",
        "G6_6_1" => "Domain of the Beast",
        "G6_6_2" => "Nexus of Nightmare",
        _ => ZoneGuide.Shared.Area(area) is { Waypoint: true } zone ? zone.Name : null
    };

    public string? SearchHint => !IsCampaign || _suppressed || CampaignFinished ? null :
        _area == Freythorn ? FreythornSearchHint :
        TreePending ? TreeHint :
        _area == "G1_5" && _current == null && _nearby == null ? ItemHint : null;
}
