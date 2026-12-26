namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private static readonly Dictionary<ushort, string> PassiveKeys = new()
    {
        [34570] = "beira",
        [46213] = "mists",
        [17386] = "candlemass",
        [22820] = "relics",
        [49308] = "sisters",
        [52660] = "servi",
        [49123] = "blackjaw",
        [14354] = "witch",
        [61963] = "kaimana",
        [9654] = "navali",
        [30762] = "tattoo1",
        [61559] = "tattoo2",
        [7855] = "tattoo3",
        [64768] = "chapel",
        [48343] = "vial",
        [55625] = "blight",
        [44745] = "vorana",
        [7753] = "uhtred",
        [57906] = "medved",
    };

    private bool CampaignStoryFinished => _passed.Contains("beast") && Known("G_Endgame_Town");
    public bool CampaignFinished => CampaignStoryFinished && RewardObserved("campaignWeaponSetPoints");
    public bool NeedsCampaignCompletionCheck => CampaignStoryFinished && !CampaignFinished;

    public void ObserveWeaponSetTotal(int total)
    {
        if (total is < 24 or > 25 || !NeedsCampaignCompletionCheck) return;
        RecordReward("campaignWeaponSetPoints");
        SaveProgress();
    }

    // Save positive observations in the existing character/league profile.
    // A reward is neither a physical inventory entry nor proof of a later dialogue.
    public void ObserveCampaignRewards(IReadOnlyDictionary<ushort, bool>? snapshot)
    {
        if (!IsCampaign || snapshot == null || snapshot.Count != PassiveKeys.Count ||
            !PassiveKeys.Keys.All(snapshot.ContainsKey)) return;
        bool changed = false;
        foreach (var (id, key) in PassiveKeys)
        {
            if (!snapshot[id] || RewardObserved(key)) continue;
            RecordReward(key);
            changed = true;
        }
        if (!changed) return;
        if (_current != null && CoveredByPassive(_current.Rule.Key)) _current = null;
        if (_nearby != null && CoveredByPassive(_nearby.Rule.Key)) _nearby = null;
        SaveProgress();
    }

    private bool CoveredByPassive(string key) => key switch
    {
        "beira" or "CroneDrop" => RewardObserved("beira"),
        "mists" or "SpiritDraught1" => RewardObserved("mists"),
        "candlemass" or "ManorGargoyleDrop" => RewardObserved("candlemass"),
        "relics" or "MedallionHyenaClan" or "MedallionSerpentClan" => RewardObserved("relics"),
        "sisters" => RewardObserved("sisters"),
        "venomDoor" or "venom" or "servi" or "SnakeLadyPotion" or "SnakeLadyPotionConsumable" => RewardObserved("servi"),
        "blackjaw" or "SoulCoreConsumable" => RewardObserved("blackjaw"),
        "bog" or "witch" or "SpiritDraught2" => RewardObserved("witch"),
        "shark" or "kaimana" or "GreatWhiteOneDrop" or "KaomTotem" => RewardObserved("kaimana"),
        "navali" => RewardObserved("navali"),
        // Tile ordinal does not identify a tattoo. Only retire all three together.
        "totems" => RewardObserved("tattoo1") && RewardObserved("tattoo2") && RewardObserved("tattoo3"),
        "chapel" or "PrisonKey" => RewardObserved("chapel"),
        "vial" => RewardObserved("vial"),
        "crypt" or "blight" or "SpiritDraught3" => RewardObserved("blight"),
        _ => false
    };
}
