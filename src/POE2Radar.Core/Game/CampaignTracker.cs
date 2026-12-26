using Vec = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // Match a whole visible instruction within one quest and area. Order is local
    // to that pair. A repeated title like "Speak to Asala" is not global evidence.
    private sealed record Step(string Quest, int Order, string En, string? Ru, string Key,
        string? Hint = null, string? Actors = null, string? Tile = null, string? Advance = null, string? Home = null)
    {
        public string[] Names { get; } = Actors?.Split('|') ?? [];
    }

    private const string Trail = "The Trail of Corruption", Crown = "A Crown of Stone",
        Vaal = "Legacy of the Vaal", Search = "The Search", Siege = "The Siege of Oriath",
        Supply = "Restoring the Supply", Edge = "The Edge of Oblivion", Blighted = "The Blighted";

    private static readonly Dictionary<string, string> QuestTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["След Порчи"] = Trail, ["Каменная жемчужина"] = Crown, ["Наследие ваал"] = Vaal,
        ["Поиски"] = Search, ["Осада Ориата"] = Siege, ["Возобновление снабжения"] = Supply,
        ["Дорогая Вероника"] = "Dear Veronica",
        ["Заражённые"] = Blighted, ["Граница забвения"] = Edge, ["Тайны в темноте"] = "Secrets in the Dark",
        ["Загадочная тень"] = "The Mysterious Shade", ["Дорога в Клирфелл"] = "Reaching Clearfell",
        ["Город Семи вод"] = "The City of Seven Waters", ["Спасение Сехемы"] = "Saving the Sekhema",
        ["Спасение вождя"] = "Saving the Chieftain", ["Спасение волшебника"] = "Saving the Thaumaturge",
        ["Дань традиции"] = "Tradition's Toll",
        ["Плата за проезд"] = "Earning Passage"
    };

    private static Step[] Island(string cleared, string? mentor = null) =>
    [
        new(Search, 1, "Witness The Hooded One", "Наблюдайте за Скрытным", "islandWitness",
            "Дождитесь, пока Скрытный заберёт фрагмент", mentor, Advance: cleared),
        new(Search, 2, "Speak to the Hooded One", "Поговорите со Скрытным", "islandTalk",
            "Поговорите со Скрытным", mentor, Advance: cleared),
        new(Search, 3, "Explore the Islands", "Обследуйте острова", "nextIsland",
            "Вернитесь в Кингсмарш за следующим островом", Home: "Кингсмарш"),
        new(Search, 4, "Speak to Makoru in Kingsmarch", "Поговорите с Макору в Кингсмарше", "islandMakoru",
            "Вернитесь на корабль", Home: "Макору")
    ];

    private static Step[] Dream(string title, string name, string ru, string arena, string cocoon, string npc, string branch) =>
    [
        new(title, 2, "Explore " + name + "'s Dream", "Исследуйте сон", "exploreDream", "Найдите Скрытного", "HoodedMentorCocoon"),
        new(title, 3, "Speak to the Hooded One", "Поговорите со Скрытным", "dreamMentor", "Поговорите со Скрытным", "HoodedMentorCocoon"),
        new(title, 4, "Find a way to free " + name, null, "findDreamer"),
        new(title, 7, "Open the Cocoon", "Вскройте кокон", "openCocoon", "Вскройте кокон", Tile: cocoon, Advance: arena),
        branch == "tavakai"
            ? new(title, 8, "Speak to " + name, ru, "returnTavakai", "Вернитесь в Искажённые просторы", Tile: cocoon)
            : new(title, 8, "Speak to " + name, ru, "talkRescue", ru, npc, cocoon, arena),
        new(title, 9, "Quest Complete", "Задание выполнено", "rescued", "Вернитесь в Искажённые просторы", Tile: cocoon, Advance: branch)
    ];

    // A kill is enough to look for the prisoner, never to send the player home.
    private static readonly Step RescueRisu = new(Trail, 11, "Question the Faridun Defector",
        "Поговорите с отступницей", "freeRisu", "Освободите Рису и поговорите с ней", Advance: "rudja");

    // Live English tracker appends the NPC to the short reference instruction.
    private const string StormZarka = "Return to the Caravan and speak to Zarka";

    // Keep the tracker keys for dev.28 saves. Since 0.5.0 freeing Risu opens
    // Traitor's Passage without a visit to the closed Halani Gates. The Asala
    // instruction here proves the caravan conversation with Risu is over.
    private static readonly Step[] RisuCaravanSteps =
    [
        new(Trail, 13, "Use the Desert Map to travel to the Halani Gates", "Откройте карту пустыни и отправляйтесь к Воротам Халани", "toHalani", Advance: "rudja"),
        new(Trail, 14, "Talk to Risu about the closed Gates", "Поговорите с Рису о закрытых Воротах",
            "townRisu", "Поговорите с Рису о воротах", "RisuCouncil|RisuCaravan"),
        new(Trail, 15, "Talk to Asala about Risu's information", "Поговорите с Асалой о предоставленных Рису сведениях",
            "townAsala"),
        new(Trail, 16, "Use the Desert Map to travel to Traitor's Passage", "Откройте карту пустыни и отправляйтесь к Тропе изменницы",
            "toTraitor", Advance: "rudja"),
    ];

    private static Step CaravanReturn(Step step, bool portal)
    {
        var stop = step.Key is "toHalani" or "townRisu" ? "Рису" : PassageName;
        return new(step.Quest, step.Order, step.En, step.Ru, step.Key, "Вернитесь в караван → " + stop,
            Home: portal ? stop : null);
    }

    private const string ForgeHint = "Пройдите по мосту в дальнюю комнату";
    private static readonly Step[] ArastasSteps =
    [
        new(Search, 31, "Ask someone about the Weapon", "Спросите кого-нибудь об Оружии", "arastasCleric"),
        new(Search, 32, "Follow the Preacher", "Следуйте за проповедником", "followPreacher"),
        new(Search, 33, "Investigate the commotion", "Выйдите на шум", "churchOutside"),
        new(Search, 34, "Destroy the forcefield", "Уничтожьте силовое поле", "churchField"),
        new(Search, 35, "Survive the ambush", "Переживите засаду", "churchAmbush"),
        new(Search, 36, "Search for a way to reforge the Weapon", "Найдите способ перековать Оружие", "reforge"),
        new(Search, 37, "Defeat Torvian, Hand of the Saviour", "Победите Торвиана Длань Спасителя", "fightTorvian"),
        new(Search, 38, "Enter the Excavation", "Войдите на раскопки", "enterExcavation", Advance: "arastas")
    ];

    private static readonly Step HarbourRescue = new(Siege, 4, "Free the Stranded Man",
        "Освободите распятого мужчину", "freeCedrus", "Освободите Седруса", "Cedrus");

    private static readonly Dictionary<string, Step[]> Stages = new()
    {
        ["G4_8a"] = ArastasSteps,
        ["G4_8b"] = ArastasSteps,
        ["G1_7"] = [
            new("The Mysterious Shade", 10, "Bring Count Lachlann's Ring to Una", "Отнесите Уне кольцо графа Лакланна",
                "returnRing", Advance: "lachlann")],
        ["G1_5"] = [
            new("Secrets in the Dark", 20, "Bring the Runes to Renly", "Отнесите руны Ренли", "returnRunes",
                "Вернитесь к Ренли с рунами", Advance: "rust", Home: "Ренли")],
        ["G2_1"] = [
            new("Earning Passage", 5, "Speak to Zarka", "Поговорите с Заркой", "toZarka", Advance: RathDown),
            new("Earning Passage", 6, "Enter the Ardura Caravan", "Взойдите на караван Ардура", "toCaravan", Advance: CaravanOpen)],
        ["G2_10_2"] = [
            RescueRisu,
            new(Trail, 12, "Return to the Caravan with the Defector", "Вернитесь к каравану вместе с отступницей",
                "returnRisu", "Вернитесь с Рису в караван", Advance: "rudja", Home: "Рису"),
            .. RisuCaravanSteps.Select(s => CaravanReturn(s, portal: true))],
        ["G2_3a"] = [.. RisuCaravanSteps.Select(s => CaravanReturn(s, portal: false))],
        ["G2_3"] = [
            new(Trail, 23, "Return to the Caravan", "Вернитесь к каравану", "stormReturn",
                "Вернитесь в караван и поговорите с Заркой", Advance: "tower", Home: "Зарка")],
        ["G2_4_3"] = [
            new("The City of Seven Waters", 6, "Talk to the Water Goddess", "Поговорите с богиней воды",
                "talkWater", "Поговорите с богиней воды", "WaterGoddessUnnamed", "water", "keth"),
            new("The City of Seven Waters", 7, "End the Water Goddess' suffering", "Прекратите страдания богини воды",
                "freeWater", "Прекратите страдания богини воды", "WaterGoddessUnnamed", "water", "keth"),
            new("The City of Seven Waters", 8, "Witness the Water Goddess being put to rest", "Присутствуйте в момент упокоения богини воды",
                "waitWater", "Дождитесь упокоения богини воды", Advance: "keth"),
            new("The City of Seven Waters", 9, "Pick up the Essence of Water", "Подберите сущность воды",
                "takeWater", "Подберите сущность воды", Tile: "water", Advance: "keth"),
            new("The City of Seven Waters", 10, "Talk to Zarka", "Поговорите с Заркой", "returnWater",
                "Вернитесь к Зарке", Advance: "water", Home: "Зарка")],
        ["G2_6"] = [
            new(Crown, 3, "Find and activate additional Ancient Seals", "Найдите и активируйте дополнительные Древние печати",
                "activeSeals", "Активируйте оставшиеся древние печати"),
            new(Crown, 4, "Enter the Titan Grotto at the Clasped Entry", "Войдите в Грот Титанов через Сцепленный вход",
                "enterGrotto", "Войдите в Грот Титанов", Tile: "grotto")],
        ["G2_7"] = [
            new(Crown, 7, "Pick up the Flame Ruby", "Подберите Пламенный рубин", "takeRuby", "Подберите пламенный рубин", Advance: "titanDown"),
            new(Crown, 8, "Take the Flame Ruby to town", "Отнесите Пламенный рубин в лагерь", "returnRuby",
                "Отнесите рубин в караван", Advance: "ruby", Home: "Зарка")],
        ["G2_9_2"] = [
            new(Trail, 36, "Speak to Asala", "Поговорите с Асалой", "afterTorGul",
                "Вернитесь в караван к Асале", Advance: "torgul", Home: "Асала")],
        ["G2_12"] = [
            new(Trail, 40, "Speak to the Hooded One in the Shrine to the Northwest",
                "Поговорите со Скрытным в святилище к северо-западу", "afterJamanra",
                "К Скрытному в святилище на северо-западе каравана", Advance: "jamanra", Home: "Скрытный")],
        ["G2_town"] = [
            new(Trail, 3, "Consult with Asala", "Посоветуйтесь с Асалой", "consultAsala", "Поговорите с Асалой", "MarakethMatriarchWalk|MarakethMatriarchCouncil"),
            new(Trail, 4, "Investigate areas of Corruption", "Обследуйте места присутствия Порчи", "firstMap"),
            new(Trail, 5, "Talk to Asala", "Поговорите с Асалой", "closedAsala", "Поговорите с Асалой у закрытых ворот", "MarakethMatriarchCouncil|MarakethMatriarchWalk"),
            new(Trail, 6, "Use the Desert Map to travel to Mawdun Quarry", "Откройте карту пустыни и отправляйтесь к Каменоломне Маудун", "toMawdun"),
            new(Trail, 7, "Explore the area", "Осмотрите область", "exitMawdun"),
            .. RisuCaravanSteps,
            new(Trail, 17, "Ascend Traitor's Passage", "Поднимитесь по Тропе изменницы", "exitTraitor"),
            new(Trail, 23, StormZarka, null, "stormZarka", "Поговорите с Заркой", "MarakethMystic", Advance: "tower"),
            new(Trail, 24, "Speak to Asala", "Поговорите с Асалой", "afterStormFight", "Поговорите с Асалой", "MarakethMatriarchCouncil|MarakethMatriarchWalk", Advance: "tower"),
            new(Trail, 25, "Recreate the Horn of the Vastiri", null, "recreateHorn", Advance: "tower"),
            new(Trail, 26, "Take the Horn of the Vastiri", "Заберите Рог Вастири", "horn", "Заберите Рог Вастири у Зарки", "MarakethMystic"),
            new(Trail, 27, "Use the Desert Map to return to the Sandstorm", "Откройте карту пустыни и вернитесь к песчаной буре", "sandstorm", "Карта каравана → песчаная буря"),
            new(Trail, 28, "Use the Horn of the Vastiri", "Используйте Рог Вастири", "useHorn", "Используйте Рог Вастири"),
            new(Trail, 29, "Speak to Asala", "Поговорите с Асалой", "afterHorn", "Поговорите с Асалой", "MarakethMatriarchCouncil|MarakethMatriarchWalk"),
            new(Trail, 30, "Use the Desert Map to travel to Deshar", "Откройте карту пустыни и отправляйтесь в Дешар", "toDeshar", Advance: "ruby"),
            new(Trail, 36, "Speak to Asala", "Поговорите с Асалой", "beforeDreadnought", "Поговорите с Асалой о Дредноуте", "MarakethMatriarchCouncil|MarakethMatriarchWalk", Advance: "torgul"),
            new(Trail, 37, "Use the Desert Map to travel to the Dreadnought", "Откройте карту пустыни и отправляйтесь к Дредноуту",
                "toDreadnought", Advance: "torgul"),
            new(Trail, 40, "Speak to the Hooded One in the Shrine to the Northwest", "Поговорите со Скрытным в святилище к северо-западу",
                "caravanShrine", "Поговорите со Скрытным на северо-западе", "HoodedMentorReveal", Advance: "jamanra"),
            new(Trail, 41, "Head down a ramp northwest of the Caravan's midpoint", "Спуститесь по пандусу с северо-западной стороны от центра каравана",
                "caravanRamp", "Спуститесь по пандусу на северо-западе", Advance: "jamanra"),
            new(Trail, 42, "Talk to Asala to travel south to the Sandswept Marsh", "Поговорите с Асалой для отправления на юг в занесённое песком болото",
                "leaveCaravan", "Асала → акт III", "MarakethMatriarchCouncil", Advance: "jamanra")],
        ["G3_2_2"] = [
            new(Vaal, 30, "Activate The Matlan Waterways", "Активируйте Водотоки Матлан", "activateMatlan"),
            new(Vaal, 31, "Talk to Alva", "Поговорите с Альвой", "matlanDrained", Advance: "drain"),
            new(Vaal, 32, "Enter The Drowned City", "Войдите в Затопленный город", "matlanCity", Advance: "drain")],
        ["G3_6_2"] = [
            new(Vaal, 24, "Activate two Generators", "Включите два генератора", "generators", "Включите оба генератора"),
            new(Vaal, 25, "Retrieve the Large Soul Core", "Заберите большое Ядро душ", "reachCore", "Найдите большое ядро душ", Tile: "core"),
            new(Vaal, 26, "Defeat Zicoatl", "Победите Цикоатля", "zicoatl", "Победите Зикоатля", Tile: "core"),
            new(Vaal, 27, "Pick up the Large Soul Core", "Подберите большое Ядро душ", "takeCore", "Подберите большое ядро душ"),
            new(Vaal, 28, "Return to Jungle Ruins", "Вернитесь на Развалины в джунглях", "returnCore",
                "В город → путевая точка → Руины в джунглях", Advance: "core", Home: "к путевой точке")],
        ["G3_11"] = [
            new(Vaal, 37, "Pick up the Temple Door Idol", "Подберите храмового идола", "takeIdol", "Подберите храмового идола", Advance: "queen"),
            new(Vaal, 38, "Return to Alva with the Temple Door Idol", "Вернитесь к Альве с храмовым идолом", "returnIdol",
                "Вернитесь к Альве с идолом", Advance: "queen", Home: "Альва")],
        ["G3_12"] = [
            new(Vaal, 43, "Summon Alva", "Позовите Альву", "summonAlva", "Позовите Альву", "SummonAlva", Advance: "kopec"),
            new(Vaal, 44, "Complete the Ritual", "Завершите ритуал", "kopecRitual", "Завершите ритуал", "AlvaZiggurat", Advance: "kopec"),
            new(Vaal, 45, "Speak to Alva", "Поговорите с Альвой", "kopecAlva", "Поговорите с Альвой", "AlvaZiggurat", Advance: "kopec"),
            new(Vaal, 46, "Ride the Elevator", "Воспользуйтесь подъёмником", "elevator", "Воспользуйтесь подъёмником", Advance: "kopec"),
            new(Vaal, 47, "Enter the Time Portal", "Войдите во временной портал", "kopecPortal", "Войдите во временной портал", Advance: "kopec")],
        ["G3_14"] = [
            new(Vaal, 51, "Rescue Alva", "Спасите Альву", "rescueAlva", "Освободите Альву",
                "AlvaSunkenCityPast", Tile: "aggorat"),
            new(Vaal, 52, "Enter Aggorat", "Войдите в Аггорат", "toAggorat")],
        ["G3_17"] = [
            new(Vaal, 56, "Speak to Doryani in Ziggurat Encampment", "Поговорите с Дориани в Лагере на зиккурате",
                "returnDoryani", "Вернитесь в лагерь и поговорите с Дориани", Advance: "doryani", Home: "Дориани")],
        ["G3_town"] = [
            new(Vaal, 31, "Talk to Alva", "Поговорите с Альвой", "lowerStairs", Advance: "drain"),
            new(Vaal, 32, "Enter The Drowned City", "Войдите в Затопленный город", "drownedCity", Advance: "drain"),
            new(Vaal, 39, "Open the door to the Temple of Kopec", "Откройте дверь в Храм Копека", "openKopec", "Откройте храм Копека", "LowerDoorTransition", Advance: "queen"),
            new(Vaal, 40, "Enter the Temple of Kopec", "Войдите в Храм Копека", "enterKopec", "Войдите в храм Копека", "LowerDoorTransition", Advance: "queen"),
            new(Vaal, 47, "Enter the Time Portal", "Войдите во временной портал", "toPast", "Войдите во временной портал", "TimePortal", Advance: "kopec"),
            new(Vaal, 48, "Enter Utzaal in the past", "Войдите в Утцааль прошлого", "toUtzaal", Advance: "kopec"),
            new(Vaal, 56, "Speak to Doryani in Ziggurat Encampment", "Поговорите с Дориани в Лагере на зиккурате",
                "campDoryani", "Поговорите с Дориани", "DoryaniZigguratEndgameSequence|DoryaniZigguratEncampment", Advance: "doryani"),
            new(Vaal, 57, "Use the Gateway", "Используйте Врата", "gateway", "Используйте врата", "TimePortalPast|TimePortal", Advance: "doryani"),
            new(Vaal, 60, "Speak to Doryani", "Поговорите с Дориани", "presentTalk", "Поговорите с Дориани", "DoryaniZigguratEncampment", Advance: "doryani"),
            new(Vaal, 61, "Speak to Alva", "Поговорите с Альвой", "presentAlva", "Поговорите с Альвой"),
            new(Vaal, 62, "Travel to Kingsmarch", null, "toKingsmarch", "Отправляйтесь в Кингсмарш")],
        ["G4_3_2"] = Island("siren"),
        ["G4_5_2"] = Island("prisoner", "HoodedMentorSolitaryConfinementSummon"),
        ["G4_7"] = Island("shrike", "HoodedMentorShrikeIslandSummon"),
        ["G4_1_2"] = Island("GoblinGiantBoss"),
        ["G4_town"] = [
            new(Search, 1, "Talk to Doryani", "Поговорите с Дориани", "introDoryani", "Поговорите с Дориани", "DoryaniTownKingsmarchIntro|DoryaniTown"),
            new(Search, 2, "Meet up with Alva", "Встретьтесь с Альвой", "meetAlva", "Найдите Альву", "AlvaKingsmarchIntroOverBridge"),
            new(Search, 3, "Talk to Alva", "Поговорите с Альвой", "introAlva", "Поговорите с Альвой", "AlvaKingsmarchIntroOverBridge"),
            new(Search, 4, "Take the Boat Charter from Rog", "Заберите Подорожную грамоту у Рога", "rogCharter", "Получите грамоту у Рога", "RogKingsmarchIntro|Rog"),
            new(Search, 5, "Talk to Makoru", null, "introMakoru"),
            new(Search, 6, "Set Sail", "Отправляйтесь в плавание", "sail"),
            new(Search, 7, "Explore the Islands", "Обследуйте острова", "islands"),
            new(Search, 28, "Speak to Makoru", "Поговорите с Макору", "mapMakoru"),
            new(Search, 30, "Travel to Arastas", "Отправляйтесь в Арастас", "toArastas"),
            new(Search, 44, "Speak to Rhodri", "Поговорите с Родри", "talkRhodri", Advance: "benedictus"),
            new(Search, 49, "Pursue Tavakai to Ngakanu", "Преследуйте Тавакаи на Нгакану", "toNgakanu", Advance: "benedictus"),
            new(Search, 56, "Speak to the Hooded One", "Поговорите со Скрытным", "finalMentor",
                "Поговорите со Скрытным", "HoodedMentorKingsmarch"),
            new(Search, 57, "Speak to Makoru", "Поговорите с Макору", "toOriath", Advance: "tribe"),
            new(Search, 58, "Quest Complete", "Задание выполнено", "searchEnd", Advance: "tribe")],
        ["G4_10"] = [
            new(Search, 42, "Enter the Excavated Site", "Войдите на участок раскопок", "excavatedSite",
                ForgeHint, "HoodedMentorDigsite|PrecursorEntranceDoor", Advance: "benedictus"),
            new(Search, 43, "Return to Kingsmarch", "Вернитесь в Кингсмарш", "leaveSite",
                "Вернитесь в Кингсмарш", Advance: "benedictus", Home: "Кингсмарш")],
        ["G4_11_2"] = [
            new(Search, 54, "Witness the Hooded One", "Наблюдайте за Скрытным", "witnessMentor",
                "Дождитесь окончания сцены со Скрытным", Advance: "tribe"),
            new(Search, 55, "Return to Kingsmarch", "Вернитесь в Кингсмарш", "returnTribe",
                "Вернитесь в Кингсмарш", Advance: "tribe", Home: "Кингсмарш")],
        ["G5_1"] = [
            HarbourRescue,
            new(Siege, 5, "Speak to Cedrus", "Поговорите с Седрусом", "talkCedrus", "Поговорите с Седрусом", "Cedrus"),
            new(Siege, 6, "Reach Cedrus' Hideaway", "Доберитесь до Укрытия Седруса", "reachHideaway",
                "Победите Одига", Tile: "odyg"),
            new(Siege, 7, "Defeat Odyg, the Watch Sergeant", "Убейте Одига – сержанта дозора", "fightOdyg", "Победите Одига", Tile: "odyg"),
            new(Siege, 8, "Reach Cedrus' Hideaway", "Доберитесь до Укрытия Седруса", "afterOdyg", "Доберитесь до укрытия Седруса", Advance: "odyg"),
            new(Siege, 9, "Enter the Hideaway", "Войдите в Укрытие", "enterHideaway", "Войдите в укрытие Седруса", Advance: "odyg")],
        ["G5_2"] = [
            new(Siege, 14, "Find the entrance to the Cisterns", "Найдите вход в Водохранилища", "findCistern", "Найдите вход в водохранилища"),
            new(Siege, 15, "Enter the Cisterns", "Войдите в Водохранилища", "cistern", "Войдите в водохранилища")],
        ["G5_5"] = [
            new("Dear Veronica", 1, "Summon Cedrus", "Позовите Седруса", "plazaSummon", "Позовите Седруса", "SummonAlly"),
            new("Dear Veronica", 2, "Speak to Cedrus", "Поговорите с Седрусом", "plazaCedrus", "Поговорите с Седрусом", "CedrusPlaza|CedrusPlazaOfPatrons"),
            new("Dear Veronica", 3, "Locate the Grand Arena", "Найдите Великую арену", "grandArena", "Найдите Великую арену"),
            new("Dear Veronica", 4, "Enter the Grand Arena", "Войдите на Великую арену", "enterGrandArena", "Войдите на Великую арену"),
            new(Siege, 20, "Find the entrance to the Eternal Pantheon", "Найдите вход в Вечный Пантеон", "findPantheon", "Найдите вход в Вечный пантеон"),
            new(Siege, 21, "Enter the Eternal Pantheon", "Войдите в Вечный Пантеон", "pantheon", "Войдите в Вечный пантеон")],
        ["G5_6"] = [
            new("Dear Veronica", 5, "Locate Thrax, Cyclops of Trarthus", "Найдите Тракса – Циклопа Тератны", "findThrax", "Найдите Тракса", "CyclopsBoss_|CyclopsBoss"),
            new("Dear Veronica", 6, "Defeat Thrax, Cyclops of Trarthus", "Победите Тракса – Циклопа Тератны", "thrax", "Победите Тракса", "CyclopsBoss_|CyclopsBoss"),
            new("Dear Veronica", 7, "Pick up Veronica", "Подберите Веронику", "takeVeronica", "Подберите Веронику"),
            new("Dear Veronica", 8, "Speak to Cedrus", "Поговорите с Седрусом", "returnVeronica",
                "Продолжите сюжет")],
        ["G5_3_1"] = [
            new(Siege, 16, "Find the entrance to the Plaza of Patrons", "Найдите вход на Площадь покровителей", "findPlaza", "Найдите проход на площадь Покровителей"),
            new(Siege, 17, "Defeat the Vermin Lord", "Победите Повелителя грызунов", "vermin", "Победите Повелителя грызунов", "RatKing"),
            new(Siege, 18, "Find the entrance to the Plaza of Patrons", "Найдите вход на Площадь покровителей", "afterVermin", "Найдите проход на площадь Покровителей"),
            new(Siege, 19, "Enter the Plaza of Patrons", "Войдите на Площадь покровителей", "plaza", "Войдите на площадь Покровителей"),
            new(Supply, 4, "Explore the Cisterns", "Осмотрите Водохранилища", "findWheel", "Найдите водяное колесо"),
            new(Supply, 5, "Search for the blockage", "Найдите причину засора", "findBlockage", "Найдите засор у водяного колеса"),
            new(Supply, 6, "Destroy the Roach Nests", "Уничтожьте тараканьи гнёзда", "nests", "Уничтожьте гнёзда на колесе", "SewerCockroachNest"),
            new(Supply, 7, "Speak to Elwynian", "Поговорите с Эльвиниен", "returnVial",
                null)],
        ["G5_town"] = [
            new(Siege, 10, "Follow Cedrus", "Следуйте за Седрусом", "followCedrus", "Следуйте за Седрусом", "CedrusTownIntro"),
            new(Siege, 11, "Speak to Cedrus", "Поговорите с Седрусом", "introCedrus", "Поговорите с Седрусом", "CedrusTownIntro"),
            new(Siege, 12, "Speak to the Hooded One", "Поговорите со Скрытным", "introHooded", "Поговорите со Скрытным", "HoodedMentorTownIntro"),
            new(Siege, 13, "Enter the Slums of Theopolis", "Войдите в Трущобы Теополиса", "slums", "Войдите в Трущобы Теополиса"),
            new(Supply, 7, "Speak to Elwynian", "Поговорите с Эльвиниен", "talkVial", "Поговорите с Эльвиниен", "Elwynian|ElwynianTownIntro"),
            new(Supply, 8, "Take the Reward from Elwynian", "Заберите награду у Эльвиниен", "collectVial", "Заберите награду у Эльвиниен", "Elwynian|ElwynianTownIntro"),
            new(Supply, 9, "Use the Molten One's Gift", "Используйте Дар Расплавленного", "otherSupply", "Используйте Дар Расплавленного"),
            new(Supply, 11, "Drink the Mysterious Vial", "Испейте из Загадочного флакона", "drinkVial", "Выпейте загадочный флакон · +5% HP"),
            new(Supply, 12, "Quest Complete", "Задание выполнено", "supplyEnd", Advance: "supplyClosed")],
        ["G5_7"] = [
            new(Siege, 22, "Find the Temple of Innocence", "Найдите Храм Невинности", "templeApproach", "Найдите храм Невинности", "SummonAlly"),
            new(Siege, 23, "Summon Cedrus and Hooded One", "Позовите Седруса", "templeSummon", "Позовите Седруса", "SummonAlly"),
            new(Siege, 24, "Follow Cedrus and Hooded One", "Следуйте за Седрусом и Скрытным", "templeFollow", "Следуйте за Седрусом и Скрытным", "CedrusPantheon|HoodedMentorPantheon"),
            new(Siege, 25, "Speak to Innocence", "Поговорите с Невинностью", "innocence", "Поговорите с Невинностью", "InnocenceTemple"),
            new(Siege, 26, "Enter the Hallowed Tombs", "Войдите на Освящённый погост", "enterTombs", "Войдите на Освящённый погост", Tile: "hallowed")],
        ["G5_8_2"] = [
            new(Blighted, 4, "Summon Elwynian", "Позовите Эльвиниен", "summonElwynian", "Позовите Эльвиниен в крипте", "SummonAlly"),
            new(Blighted, 5, "Speak to Elwynian", "Поговорите с Эльвиниен", "cryptTalk", "Поговорите с Эльвиниен в крипте", "ElwynianBlightedCryptSummon"),
            new(Blighted, 6, "Find the Source of the Blight", "Найдите источник заражения", "cryptSource"),
            new(Blighted, 7, "Defeat the swarming Blighted monsters", "Победите наступающих заражённых монстров", "cryptSwarm"),
            new(Blighted, 8, "Defeat the Blighted Revulsion", "Победите Раздутое омерзение", "cryptBoss"),
            new(Blighted, 10, "Pick up the Gemcrust Skull", "Подберите Череп с кристальной коркой", "takeSkull", "Подберите череп"),
            new(Blighted, 11, "Consume the Gemcrust Skull", "Поглотите Череп с кристальной коркой", "useSkull", "Разбейте череп · +40 духа"),
            new(Blighted, 12, "Speak to Elwynian", "Поговорите с Эльвиниен", "cryptReturn", "Вернитесь на Освящённый погост", Advance: "blight")],
        ["G5_10"] = [
            new(Siege, 31, "Reach the Gate", "Доберитесь до ворот", "estatesGate", "Доберитесь до ворот", "SummonAlly"),
            new(Siege, 32, "Summon Cedrus and Elwynian", "Позовите Седруса", "estatesSummon", "Позовите Седруса и Эльвиниен", "SummonAlly"),
            new(Siege, 33, "Speak to Cedrus", "Поговорите с Седрусом", "estatesCedrus", "Поговорите с Седрусом", "CedrusEstates"),
            new(Siege, 34, "Reach the High Templar's Estate", "Доберитесь до Особняка Верховного жреца", "estatesApproach", "Найдите особняк Верховного жреца", Tile: "templar"),
            new(Siege, 35, "Enter the Estate of the High Templar", "Войдите в Особняк Верховного жреца", "enterEstate", "Войдите в особняк Верховного жреца", Tile: "templar")],
        ["G5_11"] = [
            new(Siege, 36, "Speak to Elwynian", "Поговорите с Эльвиниен", "estateElwynian", "Поговорите с Эльвиниен", "ElwynianDominusSummon"),
            new(Siege, 37, "Search the Estate for Busts", "Найдите бюсты в особняке", "searchBusts"),
            new(Siege, 41, "Meet Elwynian in the Dining Room", "Встретьтесь с Эльвиниен в столовой", "meetDining",
                "Найдите Эльвиниен в столовой", "ElwynianDominusBossArena", "dining"),
            new(Siege, 42, "Place the Busts on the Plinths", "Поместите бюсты на постаменты", "placeBusts",
                "Установите бюсты на постаменты", "KeySocket1|KeySocket2|KeySocket3|KeySocket4", "dining"),
            new(Siege, 43, "Defeat Siro, the Tortured Beast", "Победите Сайро – истерзанного зверя", "fightSiro", "Победите Сайро", "GemlingBoss", Tile: "dining"),
            new(Siege, 44, "Enter the Undercroft", "Войдите в Подполье", "undercroft", "Войдите в Подполье")],
        ["G5_13"] = [
            new(Siege, 47, "Explore the Cradle of the Nine", "Обследуйте Колыбель Девяти", "cradleExplore", "Исследуйте Колыбель Девяти", "SummonAlly"),
            new(Siege, 48, "Summon Cedrus", "Позовите Седруса", "cradleSummon", "Позовите Седруса", "SummonAlly"),
            new(Siege, 49, "Speak to Cedrus", "Поговорите с Седрусом", "cradleCedrus", "Поговорите с Седрусом", "CedrusCradleOfTheNine"),
            new(Siege, 50, "Explore the Cradle of the Nine", "Обследуйте Колыбель Девяти", "cradleArena", "Найдите зал церемонии", "AreaTransition_Arena"),
            new(Siege, 51, "Witness the Choosing Ceremony", "Наблюдайте за церемонией Выбора", "ceremony", "Дождитесь окончания церемонии"),
            new(Siege, 52, "Reach the Sarcophagus", "Доберитесь до саркофага", "reachSarcophagus", "Подойдите к саркофагу", "CradleSarcophagus"),
            new(Siege, 53, "Speak to Essie", "Поговорите с Эсси", "essie", "Поговорите с Эсси", "EssiePaulius_Essie"),
            new(Siege, 54, "Defeat Paulius, Protector of the Nine", "Победите Паулиуса – Защитника Девяти", "paulius"),
            new(Siege, 55, "Investigate the Ancient Sarcophagus", "Осмотрите древний саркофаг", "sarcophagus", "Осмотрите саркофаг", "CradleSarcophagus"),
            new(Siege, 56, "Speak to Innocence", "Поговорите с Невинностью", "cradleTalk", "Поговорите с Невинностью", "InnocenceCradle"),
            new(Siege, 57, "Witness the Transference", "Наблюдайте за перемещением", "transference", "Дождитесь окончания переноса"),
            new(Siege, 58, "Speak to the Hooded One", "Поговорите со Скрытным", "cradleMentor", "Поговорите со Скрытным", "HoodedMentorCradle"),
            new(Siege, 59, "Speak to Innocence", "Поговорите с Невинностью", "finalInnocence", "Поговорите с Невинностью", "InnocenceCradle"),
            new(Siege, 60, "Enter the Procession Hall", "Войдите в Шественную залу", "toProcession", "Войдите в Шественную залу", Tile: "procession")],
        ["G5_14"] = [
            new(Siege, 62, "Defeat Nero, Pontifex of Utopia", "Победите Нерона – понтифика Утопии", "fightNero", "Победите Нерона", "TwilightOrderHighPriestBoss"),
            new(Siege, 63, "Explore the Procession Hall", "Осмотрите Шественную залу", "afterNero", "Найдите выход на Террасы знати", Tile: "terraces"),
            new(Siege, 64, "Enter the Noble Terraces", "Войдите на Террасы знати", "enterTerraces", "Войдите на Террасы знати", Tile: "terraces")],
        ["G5_15"] = [
            new(Siege, 65, "Find the Sea Gate", "Найдите морские ворота", "findSeaGate", "Найдите морские ворота", Tile: "square"),
            new(Siege, 66, "Witness Lumerius' Speech", "Послушайте речь Люмерия", "seaSpeech", "Послушайте речь Люмерия", Tile: "square"),
            new(Siege, 67, "Defeat Magnus, Gavel of the Saviour", "Победите Магнуса – Молот Спасителя", "fightMagnus", "Победите Магнуса", "TwilightOrderTenderizer"),
            new(Siege, 68, "Open the Sea Gate", "Откройте морские ворота", "openSeaGate", "Откройте морские ворота рычагом", Tile: "square"),
            new(Siege, 69, "Enter the Square of the Saviour", "Войдите в Сквер Спасителя", "enterSquare",
                "Пройдите на площадь Спасителя", Tile: "square", Advance: "sicarius")],
        ["G5_16"] = [
            new(Siege, 70, "Speak to the Hooded One", "Поговорите со Скрытным", "squareMentor", "Поговорите со Скрытным", "HoodedMentorSquare"),
            new(Siege, 71, "Reach the Beast", "Доберитесь до Зверя", "squareApproach", "Доберитесь до Зверя", Tile: "lumerius"),
            new(Siege, 72, "Defeat Lumerius, the Saviour", "Победите Люмерия – Спасителя", "fightLumerius", "Победите Люмерия", "LumeriusBoss"),
            new(Siege, 73, "Witness Oriana and the Beast", "Наблюдайте за Орианой и Зверем", "witnessOriana",
                "Дождитесь окончания сцены с Орианой и Зверем", Advance: "lumerius"),
            new(Siege, 74, "Quest Complete", "Задание выполнено", "siegeEnd", "Переход в акт VI", Advance: "lumerius")],
        ["G6_town"] = [
            new(Edge, 1, "Speak to the Hooded One", "Поговорите со Скрытным", "introMentor",
                "Поговорите со Скрытным", "HoodedMentorAct6TownStart"),
            new(Edge, 2, "Enter the Corrupted Expanse", null, "enterExpanse")],
        ["G6_1"] = [
            new(Edge, 3, "Explore the Corrupted Expanse", "Исследуйте Искажённые просторы", "expanseExplore", "Найдите Скрытного в Искажённых просторах"),
            new(Edge, 4, "Speak to the Hooded One", "Поговорите со Скрытным", "expanseTalk", "Поговорите со Скрытным"),
            new(Edge, 5, "Find a way to access Oriana's Dream", null, "expanseDreams"),
            new(Edge, 11, "Return to the Hooded One", "Вернитесь к Скрытному", "expanseReturn", "Вернитесь к Скрытному"),
            new(Edge, 12, "Speak to the Hooded One", "Поговорите со Скрытным", "expanseOriana", "Поговорите со Скрытным"),
            new(Edge, 13, "Enter Oriana's Dream", "Войдите в сон Орианы", "enterOriana", "Войдите в сон Орианы", Tile: "oriana")],
        ["G6_2"] = Dream("Saving the Sekhema", "Asala", "Поговорите с Асалой", "sekhema", "cocoon1", "AsalaDreamRescue", "asala"),
        ["G6_3"] = Dream("Saving the Thaumaturge", "Doryani", "Поговорите с Дориани", "dream", "cocoon2", "DoryaniDreamRescue", "thaumaturge"),
        ["G6_4"] = Dream("Saving the Chieftain", "Tavakai", "Поговорите с Тавакаи", "chieftain", "cocoon3", "TavakaiDreamRescue", "tavakai"),
        ["G6_5"] = [
            new(Edge, 14, "Find Oriana", "Найдите Ориану", "findOriana", "Найдите Ориану", Tile: "fractured"),
            new(Edge, 15, "Speak to Oriana", "Поговорите с Орианой", "speakOriana", "Поговорите с Орианой", Tile: "fractured"),
            new(Edge, 16, "Listen to Oriana", "Выслушайте Ориану", "listenOriana", "Выслушайте Ориану", Tile: "fractured"),
            new(Edge, 17, "Defeat Oriana, the Fractured", null, "fightOriana", "Победите Ориану", "CountessDreamBoss", "fractured"),
            new(Edge, 17, "Locate the Beast", "Найдите Зверя", "findBeast", "Найдите Зверя в этом сне", Tile: "fractured"),
            new(Edge, 18, "Enter the Domain of the Beast", "Войдите на Территорию Зверя", "enterDomain",
                "Войдите во Владения Зверя · проверьте книгу +2", Tile: "domain", Advance: "fractured")],
        ["G6_6_1"] = [
            new(Edge, 20, "Enter the Nexus of Nightmare", "Войдите в Средоточие кошмара", "enterNexus", "Войдите в Нексус", Tile: "nexus")],
        ["G6_6_2"] = [
            new(Edge, 21, "Locate the Beast", "Найдите Зверя", "locateNexusBeast", "Найдите Зверя", Tile: "beast"),
            new(Edge, 22, "Defeat the Beast", "Победите Зверя", "fightBeast", "Победите Зверя", Tile: "beast"),
            new(Edge, 23, "Witness the Hooded One", "Наблюдайте за Скрытным", "beastWitness",
                "Дождитесь окончания сцены со Скрытным", Advance: "beast"),
            new(Edge, 24, "Speak to Doryani", "Поговорите с Дориани", "beastDoryani",
                "Поговорите с Дориани", "DoryaniEndgameTransition", Advance: "beast"),
            new(Edge, 26, "Travel to the Ziggurat Refuge", "Отправляйтесь в Убежище в зиккурате", "beastExit",
                "Отправляйтесь в убежище Зиккурата", "AreaTransitionEndgameTown", Advance: "beast")]
    };

    private Step? _step;
    private const string StagePrefix = "tracker-stage/";

    // Only the stage identity survives a reload. Actor IDs and tile coordinates
    // are always resolved in the new scene. Enter clears legs on area changes.
    private void RememberStage(Step s)
    {
        _legs.Add(StagePrefix + s.Key);
        if (_area == "G6_4" && s.Key is "returnTavakai" or "rescued")
            _passed.UnionWith(["chieftain", "cocoon3", "tavakai"]);
        if (s.Key is "firstMap" or "toMawdun" or "exitMawdun" or "toHalani" or "townAsala" or "toTraitor" or "exitTraitor" or "toDreadnought" or "toDeshar")
            _legs.UnionWith(["asalaCamp", "zarka"]);
        if (s.Key is "townAsala" or "toTraitor" or "exitTraitor") _passed.Add("risuTalked");
    }

    private void RestoreStage()
    {
        if (_area == "G6_4" && _legs.Remove(StagePrefix + "talkRescue"))
            _legs.Add(StagePrefix + "returnTavakai");
        _step = Stages.GetValueOrDefault(_area)?.FirstOrDefault(s => _legs.Contains(StagePrefix + s.Key));
        if (_step != null) RememberStage(_step);
    }

    private bool ObserveStage(string title, string objective)
    {
        if (!Stages.TryGetValue(_area, out var choices)) return false;
        if (_area == "G6_town" && title == Edge && objective == "Travel to Corrupted Expanse")
            objective = "Enter the Corrupted Expanse";
        if (_area == "G5_town" && title == Siege && objective is "Travel to Slums of Theopolis" or "Travel to the Slums of Theopolis" or "Отправляйтесь в Трущобы Теополиса")
            objective = "Enter the Slums of Theopolis";
        if (_area == "G5_3_1" && title == Supply)
            objective = objective switch
            {
                "Travel to The Hideaway" or "Travel to the Hideaway" or "Отправляйтесь в Укрытие" => "Speak to Elwynian",
                "Destroy the Roach Nests on the Waterwheel" => "Destroy the Roach Nests",
                _ => objective
            };
        if (_area == "G5_11" && title == Siege && objective.Length > 6 &&
            objective[^6..] is " (0/4)" or " (1/4)" or " (2/4)" or " (3/4)" or " (4/4)" &&
            objective[..^6] is "Search the Estate for Busts" or "Найдите бюсты в особняке")
            objective = objective[..^6];
        if (choices == ArastasSteps)
            objective = objective.TrimEnd('.') switch
            {
                "Speak to Missionary Lorandis" => ArastasSteps[0].En,
                "Enter the church" or "Enter the Church" or "Войдите в церковь" => ArastasSteps[1].En,
                "Investigate the commotion outside the church" or "Посмотрите, что за шум снаружи церкви" => ArastasSteps[2].En,
                "Attack and destroy the forcefield" or "Атакуйте и уничтожьте силовое поле" => ArastasSteps[3].En,
                "Победите Торвиана, Длань Спасителя" => ArastasSteps[6].En,
                var text => text
            };
        // The reference and the live English tracker describe the same step differently.
        if (_area == "G2_10_2" && objective.Equals("Talk to the Defector", StringComparison.OrdinalIgnoreCase))
            objective = RescueRisu.En;
        if (_area == "G6_4" && title == "Saving the Chieftain" &&
            objective is "Travel to Corrupted Expanse" or "Return to the Corrupted Expanse")
            objective = "Speak to Tavakai";
        if (Rescue != null && choices[0].Quest.Equals(title, StringComparison.OrdinalIgnoreCase) &&
            (objective.StartsWith("Defeat ", StringComparison.OrdinalIgnoreCase) ||
             objective.StartsWith("Найдите способ освободить ", StringComparison.OrdinalIgnoreCase)))
            objective = choices.First(s => s.Key == "findDreamer").En;
        foreach (var s in choices)
        {
            if (!string.Equals(title, s.Quest, StringComparison.OrdinalIgnoreCase) ||
                !(string.Equals(objective, s.En, StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(objective, s.Ru, StringComparison.OrdinalIgnoreCase) ||
                  MatchesPin(s.Key, objective))) continue;
            // Siege steps 6 and 8 have identical tracker text in both languages.
            if (s.Key == "reachHideaway" && (_step?.Key == "fightOdyg" || _passed.Contains("odyg"))) continue;
            if (s.Key == "findPlaza" && _step?.Key == "vermin" || s.Key == "cradleExplore" && _step?.Key == "cradleCedrus") continue;
            if (s.Key == "afterNero" && _step?.Key != "fightNero" && !_legs.Contains(Defeated)) continue;
            if (_area == "G5_5" && (s.Quest == "Dear Veronica" && !VeronicaPending ||
                s.Quest == Siege && _step?.Quest == "Dear Veronica" && VeronicaPending)) return true;
            if (_area == "G5_3_1" && s.Quest == Supply && (s.Key == "returnVial" || _passed.Contains("cisternWheelCleared")))
            {
                if (_passed.Add("cisternWheelCleared"))
                {
                    if (_step is { Quest: Supply } wheel)
                    {
                        _legs.Remove(StagePrefix + wheel.Key);
                        _step = null;
                    }
                    SaveProgress();
                }
                return true;
            }
            if (_area == "G5_3_1" && (s.Quest == Supply && _step?.Key is "vermin" or "plaza" ||
                s.Key == "findPlaza" && _step?.Key is "findWheel" or "findBlockage" or "nests")) return true;
            if (s.Key is "toHalani" or "townRisu" && (Known("risuTalked") || Known("G2_2"))) return true;
            // The same Asala instruction occurs before and after the horn and Tor Gul.
            if (s.Key is "closedAsala" or "afterStormFight" or "afterHorn" or "beforeDreadnought")
            {
                // The long Orbala instruction identifies this conversation
                // even on a fresh save. The short label is shared by three steps.
                var wanted = MatchesPin(s.Key, objective) ? s.Key
                    : Known("torgul") || _origin == "G2_9_2" ? "beforeDreadnought"
                    : Known("ruby") || _step?.Key is "useHorn" or "sandstorm" ? "afterHorn"
                    : Known("tower") || _origin == "G2_3" ? "afterStormFight" : "closedAsala";
                if (s.Key != wanted) continue;
            }
            // The crypt uses identical dialogue at steps 5 and 12. Only a
            // subsequent tracker change after the skull can mean a return.
            if (s.Key == "cryptTalk")
            {
                if (_held.Contains("SpiritDraught3")) return true;
                if (_step?.Key == "useSkull" || Known("SpiritDraught3")) continue;
            }
            // The first conversation with Elwynian predates the Cisterns.
            if (s.Key == "talkVial" && !Known("G5_3_1")) return true;
            if (s.Quest == Supply && (Known("supplyClosed") || RewardObserved("vial"))) return true;
            if (s.Quest == Blighted && s.Key != "cryptReturn" && RewardObserved("blight")) return true;
            if (s.Key == "lowerStairs" && (!Known("G3_2_2") || Known("doryani") || Known("queen"))) continue;
            if (s.Key == "presentAlva" && !Known("doryani")) return true;
            // Makoru appears before Arastas and again before departing for Oriath.
            if (s.Key == "mapMakoru" && Known("tribe")) continue;
            if (s.Key is "toOriath" or "finalMentor" && !Known("tribe")) return true;
            if (s.Key == "toZarka" && CanBoard) return true;
            if (s.Key is "introMentor" or "enterExpanse" && Known("G6_1")) return true;
            if (s.Key is "expanseTalk" or "expanseOriana")
            {
                bool rescuesComplete = Known("asala") && Known("thaumaturge") && Known("tavakai");
                if ((s.Key == "expanseOriana") != rescuesComplete) continue;
            }
            if (s.Key == "nextIsland" && _step?.Key is not ("islandTalk" or "islandWitness")) return true;
            // The final fragment changes the tracker directly from the mentor to Makoru.
            // A global Kingsmarch instruction cannot clear an unrelated island.
            if (s.Key == "islandMakoru" && !IslandComplete) return true;
            if (_step is { } prior)
            {
                if (s.Key == "cradleTalk" && prior.Key == "cradleMentor") continue;
                bool orianaInterlude = prior.Key == "fightOriana" && s.Key == "listenOriana";
                if (prior.Quest == s.Quest && prior.Order >= s.Order && !orianaInterlude) return true;
                _legs.Remove(StagePrefix + prior.Key);
            }
            _step = s;
            RememberStage(s);
            if (choices == ArastasSteps && s.Order >= 32) _passed.Add("followPreacher");
            if (choices == ArastasSteps && s.Order >= 36) _passed.Add("churchCleared");
            if (s.Key is "enterExcavation" or "excavatedSite" or "leaveSite")
            {
                _legs.Remove(Fighting);
                _legs.Add(Defeated);
            }
            if (s.Advance != null) _passed.Add(s.Advance);
            if (s.Key is "returnRisu" or "toHalani" or "townRisu" or "townAsala" or "toTraitor" or "exitTraitor")
                _passed.UnionWith(["rudja", "risuReady"]);
            if (s.Key == "toDeshar") _passed.Add("desharOpen");
            if (s.Key == "enterExpanse") _legs.Add("dreamMentor");
            if (s.Key is "listenOriana" or "fightOriana" && !Known("G6_6_1") && _passed.Remove("fractured"))
                _reached.Remove("fractured");
            if (s.Key == "enterGrotto") _passed.UnionWith(["seal1", "seal2", "seal3"]);
            if (s.Key == "returnCore") _passed.UnionWith(["sanctum", "barrens"]);
            if (s.Key == "stormReturn") _legs.Remove("atTower");
            if (s.Key == "toArastas") _passed.Add("arastasOpen");
            if (s.Key is "talkRescue" or "openCocoon")
            {
                var oldBranch = _area switch { "G6_2" => "asala", "G6_3" => "thaumaturge", _ => "tavakai" };
                _passed.Remove(oldBranch);
            }
            if (s.Key is "openCocoon" or "talkRescue")
            {
                var branch = _rules.Single(r => r.Destination == "G6_1").Key;
                _passed.Remove(branch);
                _reached.Remove(branch);
            }
            if (s.Key == "rescued")
                _passed.Add(_rules.Single(r => r.Destination == "G6_1").Key);
            if (s.Key is "sarcophagus" or "openSeaGate" or "enterSquare" or "rescueAlva" or "toAggorat" ||
                s.Quest == "The City of Seven Waters")
            {
                _legs.Remove(Fighting);
                _legs.Add(Defeated);
            }
            _current = _nearby = null;
            _pendingTransition = null;
            SaveProgress();
            return true;
        }
        return false;
    }

    internal static bool StageInteraction(string name) =>
        name.Contains("Lever", StringComparison.OrdinalIgnoreCase) ||
        NameMatches(name, "SummonAlly") ||
        NameMatches(name, "GemlingBoss") ||
        NameMatches(name, "AsalaDreamRescue") || NameMatches(name, "DoryaniDreamRescue") ||
        NameMatches(name, "AreaTransitionNoLift_Bottom") || NameMatches(name, "PortalTransition") ||
        NameMatches(name, "ClericArastas") || NameMatches(name, "TwilightOrderIsland") ||
        NameMatches(name, "TwilightOrderBarrierSegment") || NameMatches(name, "ChurchForceFieldDoor") ||
        NameMatches(name, "KaruiElderCage") || NameMatches(name, "SpireCorpseChest") ||
        NameMatches(name, "WaterLevelLever_FinalLever") ||
        SealSwitch(name) || NameMatches(name, "Risu") || NameMatches(name, "RisuCage") || NameMatches(name, "KeySocket1") ||
        NameMatches(name, "KeySocket2") || NameMatches(name, "KeySocket3") || NameMatches(name, "KeySocket4");

    private static bool ExpanseMentor(string metadata) =>
        metadata.StartsWith("Metadata/NPC/Four_Act6/", StringComparison.OrdinalIgnoreCase) &&
        Path.GetFileName(metadata).StartsWith("HoodedMentor", StringComparison.OrdinalIgnoreCase);

    private bool WantsStage(string metadata)
    {
        if (_area == "G6_1" && ExpanseMentor(metadata)) return true;
        if (MatikiIsland && NameMatches(metadata, "KaruiElderCage")) return true;
        if (_area == "G2_10_2" && (NameMatches(metadata, "RisuCage") || NameMatches(metadata, "Risu"))) return true;
        if (_area == "G5_3_1" && NameMatches(metadata, "RatKing")) return true;
        if (_area == "G5_6" && (NameMatches(metadata, "CyclopsBoss_") || NameMatches(metadata, "CyclopsBoss"))) return true;
        if (_area == "G5_16" && NameMatches(metadata, "LumeriusBoss")) return true;
        if (_area == "G5_11" && NameMatches(metadata,"GemlingBoss")) return true;
        if (_area == "G5_15" && metadata.Contains("Lever",StringComparison.OrdinalIgnoreCase)) return true;
        if (_step == null) return false;
        foreach (var name in _step.Names)
            if (NameMatches(metadata, name)) return true;
        return _step?.Key == "activeSeals" && SealSwitch(metadata);
    }

    private static bool SealSwitch(string name) => NameMatches(name, "TitanValley_Switch")
        || NameMatches(name, "TitanValley_Switch2") || NameMatches(name, "TitanValley_Switch3");

    private Step? ActiveStage => _area == "G5_5" ? PlazaStage() :
        _area == "G5_6" && !VeronicaPending ? Stages["G5_6"].First(s => s.Key == "returnVeronica") :
        _step == null && _area == "G5_1" && !Known("G5_town") && !_passed.Contains("odyg")
        ? HarbourRescue : _step == null && _area == "G5_town" && _passed.Contains("cisternWheelCleared") &&
        !RewardObserved("vial") && !Known("supplyClosed") ? Stages["G5_town"].First(s => s.Key == "talkVial")
        : _step == null && _area == "G2_10_2" && _passed.Contains("rudja")
        && !Known("risuReady") && !Known("G2_2") ? RescueRisu : TrackedStageActive ? _step : null;

    private bool TrackedStageActive => _step is { Hint: not null } s &&
        !(s.Quest == Supply && RewardObserved("vial")) &&
        !(s.Quest == Blighted && s.Key != "cryptReturn" && RewardObserved("blight")) && s.Key switch
    {
        "townRisu" => _departure != "G2_2" && !Known("risuTalked") && !Known("G2_2"),
        "fightOdyg" => !_passed.Contains("odyg"),
        "takeVeronica" => !Known("CyclopsBossDrop"),
        "takeRuby" => !Known("ruby"),
        "takeCore" or "reachCore" or "generators" or "zicoatl" => !Known("VaalSoulGem"),
        "takeIdol" => !Known("ZigguratDoorKey"),
        "findOriana" or "speakOriana" or "fightOriana" or "findBeast" or "listenOriana" => !_passed.Contains("fractured"),
        "locateNexusBeast" or "fightBeast" => !_passed.Contains("beast"),
        "expanseExplore" or "expanseTalk" => !Known("G6_2") && !Known("G6_3") && !Known("G6_4"),
        "takeWater" or "waitWater" or "talkWater" or "freeWater" => !Known("EssenceOfTheWaterGod"),
        "cryptTalk" or "summonElwynian" => !Known("SpiritDraught3") && !_legs.Contains("local/bossDown"),
        "takeSkull" => !Known("SpiritDraught3"),
        "cryptReturn" => !_held.Contains("SpiritDraught3"),
        "returnRunes" => !Known("spikes"),
        _ => true
    };

    private void ObserveOdyg(IReadOnlyList<Dot> entities)
    {
        if (_step?.Key is "freeCedrus" or "talkCedrus" || Known("G5_town")) return;
        bool dead = false;
        foreach (var e in entities)
        {
            if (!NameMatches(e.Metadata, "HarbourGuardBoss") || !e.HasLife) continue;
            if (!e.IsAlive) { dead = true; continue; }
            if (_step?.Key != "fightOdyg")
            {
                if (_step != null) _legs.Remove(StagePrefix + _step.Key);
                _passed.Remove("odyg");
                _step = Stages[_area].First(s => s.Key == "fightOdyg");
                RememberStage(_step);
            }
            return;
        }
        if (dead && !_passed.Contains("odyg"))
        {
            if (_step != null) _legs.Remove(StagePrefix + _step.Key);
            _step = Stages[_area].First(s => s.Key == "afterOdyg");
            RememberStage(_step);
            _passed.Add("odyg");
        }
    }

    private Goal? ReadyDreamExit(Step stage, Vec player, IReadOnlyList<Mark> marks, IReadOnlyList<Dot> entities)
    {
        if (stage.Key != "talkRescue" || Rescue is not { } npc ||
            _rules.FirstOrDefault(r => r.Key == stage.Tile) is not { } rule ||
            UniqueTile(marks, rule.Match)?.Footprint is not { } room || !room.Contains(player) ||
            entities.Any(e => NameMatches(e.Metadata, npc) && e.CanTarget != false))
            return null;

        var exits = entities.Where(e => e.CanTarget == true && NameMatches(e.Metadata, "AreaTransition_Animate") &&
            room.Contains(e.Grid)).DistinctBy(e => e.Id).Take(2).ToArray();
        if (exits is not [var exit]) return null;

        // Some rescue instructions disappear from the game tracker after dialogue,
        // without ever exposing "Quest Complete" on the HUD.
        ObserveStage(stage.Quest, "Quest Complete");
        return new(rule with { Key = "rescued", Selector = "entity", Match = exit.Metadata,
            Stage = TravelStage, Hint = "Вернитесь в Искажённые просторы" }, "e:" + exit.Id, exit.Grid, exit.Id);
    }

    private Goal? StageGoal(Step s, Vec player, IReadOnlyList<Mark> marks, IReadOnlyList<Dot> entities,
        Poe2Live.TerrainData? terrain)
    {
        if (ReadyDreamExit(s, player, marks, entities) is { } dreamExit) return dreamExit;
        if (s.Key is "locateNexusBeast" or "fightBeast" && terrain != null && NexusApproach(player, marks, entities, terrain) is { } nexus)
            return nexus;
        if (s.Key is "expanseExplore" or "expanseTalk" or "expanseReturn" or "expanseOriana")
        {
            var mentor = entities.Where(e => e.Grid != Vec.Zero && ExpanseMentor(e.Metadata))
                .OrderBy(e => Vec.DistanceSquared(e.Grid, _localWaypoint?.Grid ?? player)).FirstOrDefault();
            if (mentor.Grid != Vec.Zero) return Signal(mentor, s.Key, s.Hint!);
            if (_localWaypoint is { } waypoint)
                return new(new(_area, _area, TravelStage, [], s.Key, "entity", waypoint.Name, s.Hint),
                    "e:" + waypoint.Id, waypoint.Grid, waypoint.Id);
            if (s.Key is "expanseReturn" or "expanseOriana" && terrain != null &&
                UniqueTile(marks, "CathedralHeart_01") is { Footprint: { } bounds } sanctuary)
            {
                int start = Cell(player, terrain.Width, terrain.Height);
                if (start >= 0 && terrain.Walkable[start] != 0)
                {
                    if (!ReferenceEquals(_floorTerrain, terrain) || _connectedFloor == null || !_connectedFloor[start])
                    {
                        _floorTerrain = terrain;
                        _connectedFloor = ConnectedFloor(terrain, start);
                    }
                    if (FloorApproach(terrain, _connectedFloor, bounds, sanctuary.Center) is { } approach)
                        return new(new(_area, _area, TravelStage, [], s.Key, "entity", sanctuary.Name, s.Hint),
                            "expanse/mentor:" + sanctuary.Key, approach);
                }
            }
        }
        if (_area.StartsWith("G5_", StringComparison.Ordinal) && OriathStage(s, player, marks, entities) is { } target) return target;
        if (s.Key is "fightOdyg" or "reachHideaway")
        {
            var bossRule = new Rule(_area, _area, TravelStage, [], s.Key, "entity", "HarbourGuardBoss", s.Hint);
            foreach (var e in entities)
                if (e.IsAlive && e.Grid != Vec.Zero && NameMatches(e.Metadata, "HarbourGuardBoss"))
                    return new(bossRule, "e:" + e.Id, e.Grid, e.Id);
            if (_current is { Rule.Key: "fightOdyg" or "reachHideaway", EntityId: > 0 } last)
                return last with { Rule = bossRule };
            if (UniqueTile(marks, "Boss_Arena_01")?.Footprint is { Left:621, Top:1863, Width:621, Height:414 })
                return new(bossRule, "harbour/odyg", new(851.5f,2019.5f));
        }
        if (s.Key is "afterOdyg" or "enterHideaway")
        {
            var exitRule = new Rule(_area, _area, TravelStage, [], s.Key, "entity", "AreaTransition_Animate", s.Hint);
            var tile = UniqueTile(marks, "Town_Exit_Lower_02");
            // Recorded transition on the lower half of the harbour exit, close to the seam.
            Vec? approach = tile?.Footprint is { Width:276, Height:414 } b
                ? new Vec(b.Left + 40.5f, b.Top + 248.5f) : tile?.Center;
            foreach (var a in _anchors.Values)
                if (a.Name == "AreaTransition_Animate" && (approach == null || Vec.Distance(a.Grid, approach.Value) < 160))
                    return new(exitRule, "e:" + a.Id, a.Grid, a.Id);
            return approach is Vec p ? new(exitRule, "harbour/hideaway", p) : null;
        }
        if (s.Key is "freeCedrus" or "talkCedrus")
        {
            var cedrusRule = new Rule(_area, _area, TravelStage, [], s.Key, "entity", "Cedrus", s.Hint);
            foreach (var actor in _anchors.Values)
                if (actor.Name == "Cedrus") return new(cedrusRule, "e:" + actor.Id, actor.Grid, actor.Id);
            if (UniqueTile(marks, "CedrusLedgeFeature_01") is not { } ledge) return null;
            // Recorded harbour layout. Prefer the actual actor as soon as it streams in.
            var point = ledge.Footprint is { Left:2484, Top:966, Width:138, Height:138 }
                ? new Vec(2685.5f,908.5f) : ledge.Center;
            return new(cedrusRule, "harbour/cedrus", point);
        }
        if (s.Key is "takeCore" or "takeIdol" or "takeWater" or "takeSkull" or "findBeast" &&
            VisibleGoal(player, entities) is { } signal) return signal;

        // The return transition at the gates may have left entity range.
        if (_area == "G2_3a" || s.Key is "excavatedSite" or "sandstorm" or "useHorn" or "caravanShrine" or "caravanRamp" or "leaveCaravan"
            or "openKopec" or "enterKopec")
            return Travel(player, marks, entities);

        if (s.Key == "freeRisu")
        {
            // Both actors exist during the fight. Prefer the interaction the client
            // actually exposes. Old recordings may have no targetability samples.
            Dot? cage = null, prisoner = null;
            foreach (var e in entities)
            {
                if (e.Grid == Vec.Zero || e.CanTarget == false) continue;
                if (NameMatches(e.Metadata, "RisuCage") && !e.Opened && !e.IconComplete) cage = e;
                if (NameMatches(e.Metadata, "Risu")) prisoner = e;
            }
            if (cage is { CanTarget: true } door)
                return Signal(door, s.Key, "Откройте клетку Рису");
            if (prisoner is { CanTarget: true } npc)
                return Signal(npc, s.Key, "Поговорите с Рису");
            return (cage ?? prisoner) is { } approach ? Signal(approach, s.Key, s.Hint!) : null;
        }
        if (s.Key == "activeSeals")
        {
            // The tracker does not say which seal is left. Proximity is useful
            // for choosing approaches, never for overriding an active seal step.
            var switches = entities.Where(e => e.Grid != Vec.Zero && SealSwitch(e.Metadata)
                && !e.Opened && !e.IconComplete && e.CanTarget == true).ToArray();
            if (switches.Length > 0) return Signal(switches.MinBy(e => Vec.DistanceSquared(e.Grid, player)), s.Key, s.Hint!);
            return _rules.Where(r => r.Key is "seal1" or "seal2" or "seal3" && !Known(r.Key))
                .SelectMany(r => marks.Where(m => TileMatches(r, m)).Select(m => new Goal(r, "t:" + m.Key, m.Center)))
                .MinBy(g => Vec.DistanceSquared(player, g.Grid));
        }

        if (s.Names.Length != 0)
        {
            foreach (var name in s.Names)
            {
                Dot? best = null;
                foreach (var e in entities)
                {
                    if (e.Grid == Vec.Zero || !NameMatches(e.Metadata, name)) continue;
                    if (s.Key == "placeBusts" && (e.Opened || e.IconComplete || e.CanTarget != true)) continue;
                    if (s.Key == "nests" && (e.Opened || e.IconComplete || !e.IsAlive)) continue;
                    if (s.Key is "vermin" or "fightNero" or "fightMagnus" or "fightSiro" or "fightLumerius" or "findThrax" or "thrax" or "fightOriana" && !e.IsAlive) continue;
                    if (best == null || Vec.DistanceSquared(player, e.Grid) < Vec.DistanceSquared(player, best.Value.Grid))
                        best = e;
                }
                if (best is { } actor) return Signal(actor, s.Key, s.Hint!);
            }
        }
        if (_area.StartsWith("G5_", StringComparison.Ordinal) && OriathFallback(s, marks) is { } oriath) return oriath;
        if (s.Tile != null && _rules.FirstOrDefault(r => r.Key == s.Tile) is { } rule)
        {
            if (_area == "G6_5" && terrain != null && OrianaApproach(s, rule, player, marks, terrain) is { } oriana)
                return oriana;
            var candidates = marks.Where(m => TileMatches(rule, m)).Take(2).ToArray();
            if (candidates is [var m])
            {
                var goal = new Goal(rule with { Key = s.Key, Hint = s.Hint, Stage = TravelStage }, "t:" + m.Key, m.Center);
                return s.Key switch
                {
                    "returnTavakai" => TileExit(goal, marks) ?? RefineExit(player, goal) ?? goal,
                    "rescued" or "enterOriana" or "enterDomain" or "enterNexus" => TileExit(goal, marks) ?? goal,
                    _ => goal
                };
            }
        }
        return null;
    }
}
