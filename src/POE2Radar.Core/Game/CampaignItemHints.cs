namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private const string RuneSearch = "Ищите ржавые обелиски · соберите 3 руны";

    // A source is useful before a drop exists. It has no position and must never
    // enter the goal queue. Use character history, not just the current bag.
    public string? ItemHint => !IsCampaign || _suppressed || CampaignFinished ? null : _area switch
    {
        "G1_2" => Missing("CroneDrop", "Голова волка · Бейра"),
        "G1_5" when !Known("spikes") && !Known("tree") && _step?.Key != "returnRunes" &&
            (!Known("RunedArtifact1") || !Known("RunedArtifact2") || !Known("RunedArtifact3")) =>
            Known("rust") ? "Заберите руну у Ржавого короля" : RuneSearch,
        "G1_7" when !Known("G1_11") && _step?.Key != "returnRing" =>
            Missing("RingOfTheCount", "Кольцо графа · Лахланн"),
        "G1_8" => Missing("GraveyardKey2", "Ключ · Дрейвен"),
        "G1_9" => Missing("GraveyardKey1", "Ключ · Азиния"),
        "G1_11" => Missing("CrowbellSkillBook", "Книга +2 · Crowbell"),
        "G1_12" => Missing("SpiritDraught1", "Череп +30 духа · Король в тумане после трёх ритуалов"),
        "G1_13_1" => Missing("Lute", "Лютня Уны · ищите в доме Уны"),
        "G1_13_2" => Missing("CraftingBenchTools", "Инструменты Ренли · ищите в мастерской"),
        "G1_15" => Missing("ManorGargoyleDrop", "Награда +20 HP · Candlemass"),
        "G2_2" => Missing("SanctumKeyQuest", "Барья · Балбала"),
        "G2_5_2" => CombineHints(
            Missing("MedallionHyenaClan", "Реликвия клана Солнца · убивайте гиен"),
            Missing("MastodonTusks", "Бивни мастодонта · Иктаб и Экбаб")),
        "G2_4_1" => CombineHints(
            Missing("MedallionSerpentClan", "Реликвия клана Кабалы · убивайте монстров по пути"),
            Missing("SerpentClanCasterBossDrop", "Книга +2 · Кабала")),
        "G2_4_3" when _step?.Key != "returnWater" => Missing("EssenceOfTheWaterGod", "Эссенция бога воды · у богини после Азариана"),
        "G2_8" when FindLetter => "Прощальное письмо · ищите тело солдата у основания башни",
        "G3_3" => Missing("QuadrillaSkillBook", "Книга +2 · Silverfist"),
        "G3_4" when !Known("SnakeLadyPotionConsumable") =>
            Missing("SnakeLadyPotion", "Яд для Серви · ищите в сундуке"),
        "G3_5" => Missing("UltimatumKeyQuest", "Ультиматум · Химера"),
        "G3_6_1" => Missing("SoulCoreConsumable", "Награда +10% сопротивления огню · Blackjaw"),
        "G3_6_2" when _step?.Key != "returnCore" => Missing("VaalSoulGem", "Большое ядро душ · Зикоатль"),
        "G3_7" => Missing("SpiritDraught2", "Череп +30 духа · Игнагдук"),
        "G3_11" when _step?.Key != "returnIdol" => Missing("ZigguratDoorKey", "Храмовый идол · Королева скверны"),
        "G3_14" when !RewardObserved("sacrifice") =>
            Missing("SacrificialHeart", "Ищите жертвенное сердце · для алтаря в Аггорате"),
        "G3_16" when Known("SacrificialHeart") =>
            Missing("AggoratDagger", "Жертвенный кинжал · у алтаря"),
        "G4_2_2" when !Known("VerisiumSpikes") && !Known("CaptainRothBoss") =>
            Missing("Verisium", "Подберите веризий после боя"),
        "G4_3_1" when !Known("KaomTotem") => Missing("GreatWhiteOneDrop", "Плавник · Белая акула"),
        "G4_4_2" => Missing("BlankTattoo4", "Серебряная монета · Яма"),
        "G4_5_1" when !Known("chapel") => Missing("PrisonKey", "Ключ от часовни · убивайте монстров по пути"),
        "G5_4" => Missing("DwarvenPipeBossSkillBook", "Книга +2 · Армандо"),
        "G5_8_2" when _step?.Key is not ("useSkull" or "cryptReturn") => Missing("SpiritDraught3", "Череп +40 духа · босс склепа"),
        "G5_11" when _step is not { Order: >= 42 } &&
            (!Known("bust1") || !Known("bust2") || !Known("bust3") || !Known("bust4")) =>
            "Бюсты Доминуса · ищите по два на каждом этаже",
        _ => null
    };

    private string? Missing(string item, string hint) =>
        RequirementKnown(item) || (BookSource is { } source && source.Item == item && RewardObserved(source.Key))
            ? null : hint;

    private static string? CombineHints(string? first, string? second) =>
        first == null ? second : second == null ? first : first + "   |   " + second;
}
