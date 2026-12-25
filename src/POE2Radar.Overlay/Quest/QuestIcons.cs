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
        if (key?.StartsWith("totems/", StringComparison.Ordinal) == true) return QuestIcon.Totem;
        if (key?.StartsWith("local/bust/", StringComparison.Ordinal) == true) return QuestIcon.Checkpoint;
        return key switch
        {
            "southExit" or "tangleEntrance" or "backToGrelwood" or "manorAfterLeitis" => QuestIcon.Exit,
            "ardura" or "caravanReturn" or "warrens" or "warrensDoor" => QuestIcon.Exit,
            "churchDoor" or "expanse" or "townCenter" or "epilogueExit" => QuestIcon.Exit,
            "towerExit" or "venomExit" or "chaosReturn" or "chaosDetour" => QuestIcon.Exit,
            "ruinsWaypoint" or "resumeWaypoint" or "grelwoodWaypoint" or "tangleWaypoint" or "veronicaWaypoint"
                or "arenaOnwardWaypoint" or "afterVeronicaWaypoint" => QuestIcon.Waypoint,
            "journeyPortal" => QuestIcon.Portal,
            "arenaExitLift" or "tavakaiDeck" => QuestIcon.Up,
            "arenaOnwardExit" => QuestIcon.Exit,
            "grelwood" or "hunting" or "backKeth" or "canalWaypoint" => QuestIcon.Waypoint,
            "journeyWaypoint" or "tombsWaypoint" or "beastWaypoint" or "matlanWaypoint" => QuestIcon.Waypoint,
            "chaosWaypoint" => QuestIcon.Waypoint,
            "speakLeitis" or "spikeSmith" or "spikeUna" or "vastiriZarka" => QuestIcon.Talk,
            "caravanMentor" or "actThree" or "zarka" or "asalaCamp" => QuestIcon.Talk,
            "hornZarka" or "caravanRisu" or "pastDoryani" or "presentDoryani" => QuestIcon.Talk,
            "navaliTrial" or "arastasCleric" or "dreamMentor" or "exploreDream" or "epilogueDoryani" => QuestIcon.Talk,
            "rustBoss" or "zalmarath" or "miller" or "chimeraApproach" => QuestIcon.Boss,
            "navali" => QuestIcon.Quest,
            "introCedrus" or "followCedrus" or "introHooded" or "templeSummon" or "templeFollow" or "estatesSummon"
                or "estatesCedrus" or "estateElwynian" or "cradleSummon" or "cradleCedrus" or "squareMentor" => QuestIcon.Talk,
            "fightMagnus" or "fightNero" or "fightLumerius" or "vermin" or "thrax" or "findThrax" or "squareApproach" => QuestIcon.Boss,
            "slums" or "findCistern" or "cistern" or "findPlaza" or "afterVermin" or "plaza" or "findPantheon"
                or "pantheon" or "templeApproach" or "estatesGate" or "estatesApproach" or "enterEstate" or "cradleExplore"
                or "cradleArena" or "enterTerraces" or "afterNero" or "findSeaGate" or "denReturn" => QuestIcon.Exit,
            "takeVeronica" or "seaSpeech" => QuestIcon.Quest,
            "grandArena" or "enterGrandArena" => QuestIcon.Exit,
            "plazaSummon" or "plazaCedrus" => QuestIcon.Talk,
            "rustChest" => QuestIcon.Chest,
            "freeLeitis" or "finalLever" or "waterLever" => QuestIcon.Lever,
            "sandstorm" or "caravanMap" => QuestIcon.Map,
            "local/upstairs" => QuestIcon.Up,
            "local/downstairs" => QuestIcon.Down,
            "freythornRitual" => QuestIcon.Altar,
            "smallCore" => QuestIcon.SmallCore,
            "kopec" when label?.Contains("Поднимитесь") == true => QuestIcon.Up,
            "freeRisu" when label?.StartsWith("Поговорите") == true => QuestIcon.Talk,
            "mists" when label?.Contains("Победите") == true => QuestIcon.Boss,
            "sacrifice" when label?.Contains("Разрежьте") == true => QuestIcon.Dagger,
            "townRisu" or "townAsala" => label?.Contains("Поговорите") == true ? QuestIcon.Talk : QuestIcon.Exit,
            "toHalani" or "toTraitor" => label?.Contains("карту") == true ? QuestIcon.Map : QuestIcon.Exit,
            "core" when label?.Contains("генератора") == true => QuestIcon.Generator,
            "river" or "woods" or "spikes" or "cemetery" or "huntingExit" or "mausoleumExit" or "tombExit"
                or "farm" or "freythorn" or "village" or "manor" or "mine" or "gates" or "pits" or "lost"
                or "shrines" or "grotto" or "mourning" or "spires" or "ziggurat" or "barrens" or "waterways"
                or "venomDoor" or "wetlands" or "backToRuins" or "bog" or "machine" or "sanctum" or "apex"
                or "chambers" or "caverns" or "excavation" or "hallowed" or "gardens" or "crypt" or "estates"
                or "templar" or "dining" or "cradle" or "den" or "procession" or "terraces" or "square"
                or "asala" or "thaumaturge" or "tavakai" or "oriana" or "domain" or "nexus" or "freythornExit"
                or "journey" or "halls" or "toCaravan" or "returnRisu"
                or "enterGrotto" or "afterTorGul" or "matlanCity" or "drownedCity"
                or "openKopec" or "toUtzaal" or "leaveSite" or "returnTribe"
                or "enterHideaway" or "enterTombs" or "undercroft" or "toProcession" or "enterSquare"
                or "siegeEnd" or "enterExpanse" or "rescued" or "returnTavakai" or "enterDomain" or "enterNexus" or "beastExit" => QuestIcon.Exit,
            "rust" or "block" or "keth" or "ruby" or "fractured" or "tower" or "doryani" or "core"
                or "arastas" or "benedictus" or "tribe" or "odyg" or "phanos" or "nero" or "sicarius"
                or "lumerius" or "sekhema" or "dream" or "chieftain" or "beast" or "mausoleum" or "tomb"
                or "lachlann" or "rath" or "gate" or "cryptBoss" => QuestIcon.Boss,
            "tusks" => QuestIcon.Tusks,
            "water" or "kaimana" or "runeRenly" or "shambrin" or "servi" or "veronica"
                or "returnWater" or "afterJamanra" or "leaveCaravan" or "rogCharter" or "introMakoru"
                or "returnVial" or "collectVial" or "summonElwynian" or "cryptReturn" or "listenOriana"
                or "islandTalk" or "caravanShrine" or "excavatedSite" or "finalMentor"
                or "cradleMentor" or "introMentor" or "expanseExplore" or "expanseTalk" or "expanseReturn"
                or "expanseOriana" or "talkRescue" or "speakOriana" => QuestIcon.Talk,
            "findOriana" or "locateNexusBeast" or "beastApproach" or "fightBeast" => QuestIcon.Boss,
            "nexusPassage" => QuestIcon.Exit,
            "relics" or "sisters" or "justice" => QuestIcon.Altar,
            "prison" => QuestIcon.Down,
            "chapel" or "chapelDoor" => QuestIcon.ChapelKey,
            "returnRing" or "returnRunes" or "returnRuby" or "returnIdol" => QuestIcon.HandIn,
            "freeWater" or "waitWater" => QuestIcon.Water,
            "takeRuby" => QuestIcon.Item,
            "firstMap" => QuestIcon.Map,
            "exitMawdun" or "venomSector" => QuestIcon.Search,
            "recreateHorn" or "horn" => QuestIcon.Horn,
            "activateMatlan" or "drain" => QuestIcon.Lever,
            "toKingsmarch" or "nextIsland" or "sail" or "islands" or "toArastas" or "toNgakanu" => QuestIcon.Ship,
            "islandWitness" or "searchEnd" or "witnessMentor" or "otherSupply" or "supplyEnd" or "ceremony"
                or "transference" or "witnessOriana" or "beastWitness" => QuestIcon.Quest,
            "freeCedrus" => QuestIcon.Rescue,
            "talkCedrus" => QuestIcon.Talk,
            "reachHideaway" => QuestIcon.Boss,
            "afterOdyg" => QuestIcon.Exit,
            "nests" or "cryptSwarm" or "churchAmbush" => QuestIcon.Fight,
            "churchOutside" => QuestIcon.Exit,
            "churchField" => QuestIcon.Seal,
            "followPreacher" => QuestIcon.Quest,
            "reachSarcophagus" or "sarcophagus" => QuestIcon.Chest,
            "kopecStairs" => QuestIcon.Up,
            "captainRoom" or "captainFight" => QuestIcon.Boss,
            "kinArena" or "goblinArena" or "siren" or "prisoner" or "shrike" => QuestIcon.Boss,
            "ship" or "islandMakoru" => QuestIcon.Ship,
            "captain" or "islandCaptain" => QuestIcon.Talk,
            "darkMists" or "shark" or "yama" or "blight" or "blightCore" or "armando" or "armandoRoom" => QuestIcon.Boss,
            "tujenSummon" or "tujen" => QuestIcon.Talk,
            "captainPortal" => QuestIcon.Portal,
            "verisium" or "mapDannig" or "runeDannig" => QuestIcon.Talk,
            "lowerStairs" or "lowerDoor" or "pastStairs" or "pastLanding" or "manorStairs" => QuestIcon.Down,
            "elevator" or "manorElevator" => QuestIcon.Lift,
            "toPast" or "timePortal" or "kopecPortal" or "gateway" or "presentPortal" => QuestIcon.Gateway,
            "returnPortal" or "ancestorPortal" => QuestIcon.Portal,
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
            "heart" => QuestIcon.Exit, // Heart of the Tribe. The item is pickup/SacrificialHeart.
            "eyePassage" => QuestIcon.Exit,
            "dagger" => QuestIcon.Dagger,
            "ringUna" => QuestIcon.Ring,
            "useHorn" => QuestIcon.Horn,
            "venom" => QuestIcon.Poison,
            "spearServi" => QuestIcon.Spear,
            "hammerOswald" => QuestIcon.Hammer,
            "pearlRog" => QuestIcon.Pearl,
            "bust1" or "bust2" or "bust3" or "bust4" or "placeBusts" => QuestIcon.Bust,
            "totems" => QuestIcon.Totem,
            "tattooHandIn" => QuestIcon.Talk,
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
        "BlankTattoo1" or "BlankTattoo2" or "BlankTattoo3" => QuestIcon.Item,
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
        if (label == "Passageway") return QuestIcon.Exit;
        var landmark = label switch
        {
            "Mud Burrow" or "The Grelwood" or "The Grim Tangle" or "The Red Vale" or "Clearfell"
                or "Cemetery of the Eternals" or "Mausoleum of the Praetor" or "Tomb of the Consort"
                or "Freythorn" or "Ogham Farmlands Or Deadend" or "Hunting Grounds" or "Ogham Village"
                or "Ogham Farmlands" or "Oghams Manor" or "Entrance" or "The Manor Ramparts"
                or "Prison of the Disgraced (Djinn Barya)" or "The Halani Gates" or "The Ardura Caravan"
                or "Infested Tower" or "Traitor's Passage" or "The Lost City" or "Buried Shrines" or "Keth"
                or "The Vestibule" or "The Bone Pits" or "Lightless Passage" or "Mastodon Badlands"
                or "Blackrib Pit" or "The Titan Grotto" or "Valley of the Titans" or "Path of Mourning"
                or "The Spires of Deshar" or "Deshar" or "Mawdun Mine" or "Mawdun Quarry"
                or "Dreadnought Vanguard" or "The Dreadnought" or "Ziggurat Encampment" or "Mini Town"
                or "Chimeral Wetlands" or "Jungle Ruins" or "The Azak Bog" or "Larva Hollow"
                or "The Matlan Waterways" or "The Venom Crypts" or "Infested Barrens" or "The Temple of Chaos"
                or "Jiquani's Sanctum" or "Transition" or "Apex of Filth" or "The Molten Vault"
                or "The Drowned City" or "Aggorat" or "Town" or "The Black Chambers" or "Utzaal"
                or "Volcanic Warrens" or "Isle of Kin" or "Journey's end" or "Kedge Bay" or "Singing Caverns"
                or "Whakapanu Island" or "Hall of the dead" or "Heart of the Tribe" or "Forest 1 of 2"
                or "Farmlands" or "Holten" or "Blackwood" or "Holton Estate" or "Woven" or "Holten Estate"
                or "Pools of Khatal" or "Galai Gates" or "Forge Entrance" or "The Galai Gates" or "Torbik"
                or "Exit" or "Saitwaste Entrance" or "Gates end" or "Glade" or "Kriar Village"
                or "Ashen Forest" or "Coves" or "Ravine" or "Smallalley Ccst" or "Lowerledge X Karui"
                or "Kalguur town?" => QuestIcon.Exit,
            "To Devourer " or "The King in the Mists (30 Spirit + Spirit Gem Level 4)"
                or "Executioner's Block" or "Throne of the Wolf" or "Raiders Cliffs" or "Kabala (+2 Passive)"
                or "The Heart of Keth" or "Dais of Reckoning" or "Munitions Bunker" or "Monkeee (Passive)"
                or "Mektul, The Forgemaster (Reforging Bench)" or "Cauldron Keeper" => QuestIcon.Boss,
            "The Moving Bramble (Skill Gem Level 2)" or "Areagne's Hut (Support Gem Level 1 and Flasks)"
                or "Den of the Druid (Support Gem Level 1)" or "Crop Circle (Skill Gem Level 4)"
                or "Gallows (Support Gem Level 1)" or "Fossilised Memorial (Support Gem Level 1)"
                or "Forgotten Corpses" or "Orok Campfire (Lesser Jeweller's Orb)" or "Narag's Hut"
                or "Quest close - passive effects" or "Deadly Nest" or "The Oubliette (10% Fire Res)"
                or "Stair Place" or "Voltaxic spire" or "Egg Room" or "Warden office" or "Stones of serle"
                or "Forge" or "Beacon" or "Stairs" or "Crystal" => QuestIcon.Quest,
            "Forgotten Riches" or "Embattled Trove (Support Gem Level 1)" or "Looted Vault"
                or "Shifting Vases (Support Gem Level 1)" or "Loot - SHIP EXPLODES" or "Armoury"
                or "Bell - Currency" or "Bell (Rewards)" or "2 Seal locations - Loot" or "Guarenteed unique?" => QuestIcon.Chest,
            "Unknown 2" => QuestIcon.Search,
            "Elemental Offering (Res Ring)" or "Medallion" or "Sisters of Garukhan (10% Lightning Res)"
                or "Shrine - No loot?" or "Pay respects at end" or "Pillars - Buff choice" => QuestIcon.Altar,
            "The Water Goddess" or "Troubled Camp (WEAPONS vendor)" or "Troubled Camp(ARMOUR VENDOR)"
                or "Medicine lady" or "Soul Ferryman - Sells runes" => QuestIcon.Talk,
            "Rare Fight" or "Rhoa - No reward?" or "Rare - Good rewards" or "Rares" or "Crab Rare" => QuestIcon.Fight,
            "Lesser jewellers orb" => QuestIcon.Item,
            "3 Test Areas" => QuestIcon.Trial,
            "Dungeon entrance down" => QuestIcon.Down,
            "Flask buff - Need key" => QuestIcon.ChapelKey,
            _ => (QuestIcon?)null
        };
        if (landmark.HasValue) return landmark.Value;
        if (label is "Скрытный" or "The Hooded One" or "Hooded One") return QuestIcon.Talk;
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
        if (Has("войдите") || Has("перейдите") || Has("выход") || Has("transition")) return QuestIcon.Exit;
        return QuestIcon.Quest;
    }
}
