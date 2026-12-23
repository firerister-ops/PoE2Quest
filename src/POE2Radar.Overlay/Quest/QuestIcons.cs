namespace POE2Radar.Overlay;

// Row order in the two embedded sheets. Shared rewards use the same glyph.
internal enum QuestIcon
{
    Exit, Up, Down, Lift, Ship,
    Portal, Gateway, Waypoint, Checkpoint, Map,
    Talk, Quest, HandIn, Rescue, Cocoon,
    Boss, Fight, Item, Chest, Book,
    Lever, Altar, Seal, Generator, Search,

    Wolf, Rune, GraveKey, Spirit, Lute, Tools,
    Life, Barya, Tusks, Sun, Serpent, Water,
    Letter, Trial, SmallCore, MediumCore, LargeCore, Idol,
    Heart, Dagger, Ore, Fin, Coin, ChapelKey,
    Ring, Horn, Poison, Spear, Hammer, Pearl,
    Bust, Totem, Vial, Roots, Fire, Cage
}

internal static class QuestIcons
{
    public static QuestIcon Resolve(string? key, string? label)
    {
        if (key?.StartsWith("pickup/", StringComparison.Ordinal) == true)
            return Item(key[7..]);
        if (key?.StartsWith("fight/", StringComparison.Ordinal) == true) return QuestIcon.Boss;
        return key switch
        {
            "kopecStairs" => QuestIcon.Up,
            "captainRoom" or "captainFight" => QuestIcon.Boss,
            "kinArena" or "goblinArena" or "siren" or "prisoner" or "shrike" => QuestIcon.Boss,
            "ship" => QuestIcon.Ship,
            "captain" or "islandCaptain" => QuestIcon.Talk,
            "darkMists" or "shark" or "yama" or "blight" or "blightCore" or "armando" or "armandoRoom" => QuestIcon.Boss,
            "tujenSummon" or "tujen" => QuestIcon.Talk,
            "captainPortal" => QuestIcon.Portal,
            "verisium" or "mapDannig" or "runeDannig" => QuestIcon.Talk,
            "lowerStairs" or "lowerDoor" or "pastStairs" or "pastLanding" or "manorStairs" => QuestIcon.Down,
            "elevator" or "manorElevator" => QuestIcon.Lift,
            "toPast" or "timePortal" or "kopecPortal" or "gateway" or "presentPortal" => QuestIcon.Gateway,
            "returnPortal" => QuestIcon.Portal,
            "summonAlva" or "idolAlva" or "kopecAlva" or "campDoryani" or "renly" or "una" => QuestIcon.Talk,
            "rescueAlva" or "leitisRescued" => QuestIcon.Rescue,
            "freeRisu" or "freeMatiki" => QuestIcon.Cage,
            "openCocoon" or "cocoon1" or "cocoon2" or "cocoon3" => QuestIcon.Cocoon,
            "lever" or "waterControl" => QuestIcon.Lever,
            "kopecRitual" or "sacrifice" or "mists" => QuestIcon.Altar,
            "seal1" or "seal2" or "seal3" or "activeSeals" => QuestIcon.Seal,
            "generator" or "generators" => QuestIcon.Generator,
            "kopec" or "queen" or "count" or "draven" or "asinia" or "crowbell" or "rudja" or "jamanra"
                or "torgul" or "balbala" or "beira" or "kabala" or "witch" or "blackjaw" or "silver"
                or "fightOdyg" or "fightSiro" or "fightOriana" or "zicoatl" or "candlemass" => QuestIcon.Boss,
            "takeIdol" => QuestIcon.Idol,
            "takeWater" => QuestIcon.Water,
            "takeCore" or "reachCore" => QuestIcon.LargeCore,
            "takeSkull" or "useSkull" => QuestIcon.Spirit,
            "lute" => QuestIcon.Lute,
            "tools" => QuestIcon.Tools,
            "letter" => QuestIcon.Letter,
            "heart" => QuestIcon.Heart,
            "dagger" => QuestIcon.Dagger,
            "ringUna" => QuestIcon.Ring,
            "useHorn" => QuestIcon.Horn,
            "venom" => QuestIcon.Poison,
            "spearServi" => QuestIcon.Spear,
            "hammerOswald" => QuestIcon.Hammer,
            "pearlRog" => QuestIcon.Pearl,
            "bust1" or "bust2" or "bust3" or "bust4" or "placeBusts" => QuestIcon.Bust,
            "totems" => QuestIcon.Totem,
            "vial" or "drinkVial" => QuestIcon.Vial,
            "roots" or "tree" => QuestIcon.Roots,
            "finalBook" => QuestIcon.Book,
            "aggorat" or "toAggorat" or "utzaal" or "enterKopec" or "kopecDoor" or "cityEntrance" => QuestIcon.Exit,
            _ => FromLabel(label)
        };
    }

    private static QuestIcon Item(string name) => name switch
    {
        "CroneDrop" => QuestIcon.Wolf,
        "RunedArtifact1" or "RunedArtifact2" or "RunedArtifact3" => QuestIcon.Rune,
        "GraveyardKey1" or "GraveyardKey2" => QuestIcon.GraveKey,
        "SpiritDraught1" or "SpiritDraught2" or "SpiritDraught3" => QuestIcon.Spirit,
        "Lute" => QuestIcon.Lute,
        "CraftingBenchTools" => QuestIcon.Tools,
        "ManorGargoyleDrop" => QuestIcon.Life,
        "SanctumKeyQuest" => QuestIcon.Barya,
        "MastodonTusks" => QuestIcon.Tusks,
        "MedallionHyenaClan" => QuestIcon.Sun,
        "MedallionSerpentClan" => QuestIcon.Serpent,
        "EssenceOfTheWaterGod" => QuestIcon.Water,
        "SuicideNote" => QuestIcon.Letter,
        "UltimatumKeyQuest" => QuestIcon.Trial,
        "VaalSoulGem" => QuestIcon.LargeCore,
        "ZigguratDoorKey" => QuestIcon.Idol,
        "SacrificialHeart" => QuestIcon.Heart,
        "AggoratDagger" => QuestIcon.Dagger,
        "Verisium" => QuestIcon.Ore,
        "GreatWhiteOneDrop" => QuestIcon.Fin,
        "BlankTattoo4" => QuestIcon.Coin,
        "PrisonKey" => QuestIcon.ChapelKey,
        "SoulCoreConsumable" => QuestIcon.Fire,
        "SerpentClanCasterBossDrop" or "CrowbellSkillBook" or "QuadrillaSkillBook" or "DwarvenPipeBossSkillBook" => QuestIcon.Book,
        _ when name.StartsWith("VaalKeyGemMedium", StringComparison.Ordinal) => QuestIcon.MediumCore,
        _ when name.StartsWith("VaalKeyGem", StringComparison.Ordinal) => QuestIcon.SmallCore,
        _ => QuestIcon.Item
    };

    private static QuestIcon FromLabel(string? label)
    {
        if (label == null) return QuestIcon.Quest;
        if (label is "Boat") return QuestIcon.Ship;
        if (label is "Idol 1") return QuestIcon.Idol;
        if (label == "Подберите веризий для Даннига") return QuestIcon.Ore;
        if (label == "Dark Mists → Омнифобия → Туджен") return QuestIcon.Boss;
        if (label.StartsWith("Данниг ", StringComparison.Ordinal) ||
            label.StartsWith("Туджен ", StringComparison.Ordinal)) return QuestIcon.Talk;
        if (label is "Seal" or "Ancient Seal") return QuestIcon.Seal;
        if (label is "Generator") return QuestIcon.Generator;
        if (label is "Arena" or "Asinia" or "Queen of Filth" or "The Faridun Throne") return QuestIcon.Boss;
        if (label is "Quest - Humming Pearl") return QuestIcon.Pearl;
        if (label is "Quest - Map piece" or "Quest - Treasure map?") return QuestIcon.Map;
        bool Has(string word) => label.Contains(word, StringComparison.OrdinalIgnoreCase);
        if (Has("Sacrificial Dagger")) return QuestIcon.Dagger;
        if (Has("Renly's Tools")) return QuestIcon.Tools;
        if (Has("Una's Lute")) return QuestIcon.Lute;
        if (Has("Ritual")) return QuestIcon.Fire;
        if (Has("Arena") || Has("Crowbell") || Has("Ignagduk") || Has("Beira") || Has("Candlemass")) return QuestIcon.Boss;
        if (Has("Waypoint") || Has("путев")) return QuestIcon.Waypoint;
        if (Has("Checkpoint") || Has("чекпоинт")) return QuestIcon.Checkpoint;
        if (Has("Stairs Up") || Has("поднимитесь")) return QuestIcon.Up;
        if (Has("Stairs Down") || Has("спуститесь")) return QuestIcon.Down;
        if (Has("корабл") || Has("отплы") || Has("sail")) return QuestIcon.Ship;
        if (Has("портал") || Has("portal")) return QuestIcon.Portal;
        if (Has("поговор") || Has("NPC")) return QuestIcon.Talk;
        if (Has("отдай") || Has("передай")) return QuestIcon.HandIn;
        if (Has("рычаг") || Has("lever")) return QuestIcon.Lever;
        if (Has("генератор")) return QuestIcon.Generator;
        if (Has("малое ядро")) return QuestIcon.SmallCore;
        if (Has("большое ядро")) return QuestIcon.LargeCore;
        if (Has("ядро")) return QuestIcon.MediumCore;
        if (Has("победит") || Has("boss")) return QuestIcon.Boss;
        if (Has("убейте")) return QuestIcon.Fight;
        if (Has("сундук") || Has("chest")) return QuestIcon.Chest;
        if (Has("алтар") || Has("altar")) return QuestIcon.Altar;
        if (Has("карту") || Has("карта")) return QuestIcon.Map;
        if (Has("найдите") || Has("ищите")) return QuestIcon.Search;
        return QuestIcon.Exit;
    }
}
