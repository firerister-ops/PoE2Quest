using System.Text.Json;
using POE2Radar.Core.Game;
using V = System.Numerics.Vector2;

static class CampaignPersistenceChecks
{
    public static void Run(Action<bool, string> check)
    {
        var temporary = Directory.CreateTempSubdirectory("poe2-campaign-").FullName;
        var errorOutput = Console.Error;
        try
        {
            var here = new V(99, 100);
            CampaignGuide Forest(string area, uint instance, string hero = "Runner")
            {
                var guide = new CampaignGuide(Path.Combine(temporary, "forest"));
                guide.SelectCharacter(hero, "League");
                guide.Enter(area, instance);
                return guide;
            }
            static Poe2Live.EntityDot Dot(string name, uint id, int x) =>
                new(id, 0, new V(x, 100), default, default, "Metadata/Misc/" + name, 0, 0, true, 0, default, false);
            foreach (var (areaId, enemy, expected) in new[]
            {
                ("G1_2", "UrchinHagBoss", "beira"), ("G1_2", "UrchinHagBossCampaignSTANDALONE", "beira"), ("G1_6", "FungusBehemoth", "druid"), ("G2_4_3", "ForsakenSon", "azarian"),
                ("G3_5", "ChimeraWetlandsBoss", "chimera"), ("G3_6_1", "BlackJaw", "blackjaw"),
                ("G3_14", "ViperNapuatzi", "viper"),
                ("G4_8b", "TwilightOrderGuardBoss", "torvian"), ("G5_13", "EssiePaulius_Paulius", "paulius"),
                ("G5_14", "TwilightOrderHighPriestBoss", "nero"), ("G5_15", "TwilightOrderTenderizer", "magnus"),
                ("G6_2", "AsalaDreamBoss", "asala"), ("G6_4", "TavakaiDreamBoss", "tavakai"),
                ("G6_3", "DreamDoryani", "doryani")
            })
            {
                var encounterGuide = Forest(areaId, 20, enemy);
                var living = Dot(enemy + "@57", 600, 110) with { HpCur = 50, HpMax = 100 };
                var later = living with { Id = 601, Grid = new(250, 100) };
                var corpse = living with { HpCur = 0 };
                check(encounterGuide.UsesEntities && encounterGuide.WantsEntity(living.Metadata) &&
                    !encounterGuide.WantsEntity("Metadata/Misc/" + enemy + "Copy@57") &&
                    encounterGuide.Next(living.Grid, [], [living]) == "e:600" && encounterGuide.ObjectiveKey == "fight/" + expected &&
                    encounterGuide.Next(here, [], [corpse, later]) == "e:601" &&
                    encounterGuide.Next(here, [], [later, corpse]) == "e:601" &&
                    encounterGuide.Next(here, [], [Dot("Checkpoint", 601, 700)]) is { } missing &&
                    encounterGuide.StaticTarget(missing) == later.Grid, "combat: live target, duplicates and gaps " + enemy);
                var hint = encounterGuide.ObjectiveText;
                encounterGuide.Enter("", 0);
                var reloaded = Forest(areaId, 20, enemy);
                check(reloaded.Next(here, [], []) == null && reloaded.ObjectiveText == hint &&
                    reloaded.Next(here, [], [living with { Id = 602 }]) == "e:602" &&
                    reloaded.Next(here, [], [corpse]) == null && reloaded.ObjectiveText != hint &&
                    !reloaded.RewardObserved(expected), "combat: restart, new ID and death " + enemy);
                reloaded.Next(here, [], [living]);
                var fresh = Forest(areaId, 21, enemy);
                fresh.Next(here, [], []);
                check(fresh.ObjectiveText != hint && fresh.Next(here, [], [later]) == "e:601",
                    "combat: new instance does not inherit the previous fight " + enemy);
            }
            var forgeGuide = Forest("G4_10", 75, "DigsiteFight");
            var forgeMark = new Poe2Live.Landmark("BossArena_Forge_PCR_01","forge.tdt",new(1320,2518),540,"Boss")
                { ForgeRoom = new(1863,2518) };
            var herald = Dot("TwilightOrderOverlord@52",453,1368) with {Grid=new(1368,2518), HpCur=181540,HpMax=181540};
            var forgeDoor = Dot("PrecursorEntranceDoor",457,1441) with {Grid=new(1441,2517)};
            var digStart = new V(1058,2476);
            check(forgeGuide.WantsEntity(herald.Metadata) && forgeGuide.WantsEntity(forgeDoor.Metadata) &&
                forgeGuide.Next(digStart,[forgeMark],[forgeDoor])=="t:"+forgeMark.Key &&
                forgeGuide.Next(forgeMark.Center,[forgeMark],[forgeDoor])=="t:"+forgeMark.Key,
                "Digsite: neither the arena centre nor a preloaded door completes Benedictus");
            check(forgeGuide.Next(digStart,[forgeMark],[forgeDoor,herald])=="e:453" &&
                forgeGuide.Next(forgeMark.Center,[forgeMark],[herald,forgeDoor])=="e:453" &&
                forgeGuide.ObjectiveKey=="fight/benedictus" &&
                forgeGuide.Next(forgeMark.Center,[forgeMark],[forgeDoor])=="last/fight/benedictus",
                "Digsite: live herald replaces the approach and survives a missing frame");
            check(forgeGuide.Next(forgeMark.Center,[forgeMark],[herald with {HpCur=0}])=="forge:room" &&
                forgeGuide.ObjectiveKey=="excavatedSite" &&
                forgeGuide.StaticTarget("forge:room")==forgeMark.ForgeRoom &&
                Forest("G4_10",75,"DigsiteFight").Next(forgeMark.Center,[forgeMark],[forgeDoor])=="forge:room",
                "Digsite: after death and restart the goal is beyond the door");
            var digMentor = Dot("HoodedMentorDigsite",487,1863) with {Grid=new(1863,2518)};
            forgeGuide.ObserveQuestStep("The Search","Enter the Excavated Site");
            check(forgeGuide.Next(forgeDoor.Grid,[forgeMark],[])=="forge:room" &&
                forgeGuide.Next(new V(1637,2517),[forgeMark],[digMentor,forgeDoor])=="e:487" &&
                forgeGuide.Next(digMentor.Grid,[forgeMark],[])=="e:487","Digsite: track mentor after streaming past door");
            forgeGuide.ObserveQuestStep("The Search","Return to Kingsmarch");
            check(forgeGuide.Next(digMentor.Grid,[forgeMark],[digMentor])==null && forgeGuide.ObjectiveKey=="leaveSite",
                "Digsite: leave after the room");
            // Vastiri recording: three Rathbreaker bodies, then the portal
            // lands in G2_1, beside Zarka and the initially locked caravan.
            var outskirts = Forest("G2_1", 71, "Vastiri");
            var cliff = Tile("Dune_Platform_Feature_01", 631) with { CuratedName = "Raiders Cliffs", Center = new(631, 876) };
            var rath = Dot("RathbreakerBoss@16", 719, 631) with { Grid = cliff.Center, HpCur = 245, HpMax = 9280 };
            var fallen = rath with { HpCur = 0 };
            var zarka = Dot("MarakethVastiriOutskirts", 172, 1551) with { Grid = new(1551, 623) };
            var caravanDoor = Dot("AreaTransition_Animate", 244, 1565) with { Grid = new(1565, 576), CanTarget = false };
            var camp = new V(1484, 629);
            check(outskirts.WantsEntity(rath.Metadata) && outskirts.WantsEntity(zarka.Metadata) &&
                outskirts.WantsEntity(caravanDoor.Metadata) && !outskirts.WantsEntity("Metadata/Misc/HyenaMonsterBossMinion@16") &&
                outskirts.Next(camp, [cliff], [zarka, caravanDoor]) == "t:" + cliff.Key &&
                outskirts.Next(cliff.Center, [cliff], []) == "t:" + cliff.Key && outskirts.TravelCue() == null,
                "Vastiri: visiting the camp or cliff does not kill Rathbreaker");
            check(outskirts.Next(cliff.Center, [cliff], [fallen with { Id = 720 }, rath]) == "e:719" &&
                outskirts.Next(cliff.Center, [cliff], []) == "last/fight/rath" && outskirts.TravelCue() == null,
                "Vastiri: living body and temporary loss keep the fight");
            check(outskirts.Next(cliff.Center, [cliff], [fallen, fallen with { Id = 720 }, fallen with { Id = 721 }]) == null &&
                outskirts.TravelCue() is { Area: null, Label: "В город · Зарка" } && outskirts.ObjectiveText!.Contains("Зарке"),
                "Vastiri: after death show portal instead of the cliff or distant NPC");
            outskirts = Forest("G2_1", 72, "Vastiri");
            check(outskirts.Next(camp, [cliff], [zarka, caravanDoor]) == "e:172" && outskirts.TravelCue() == null &&
                outskirts.Next(zarka.Grid, [cliff], [caravanDoor]) == "e:172" &&
                outskirts.Next(zarka.Grid, [cliff], [caravanDoor with { CanTarget = true }]) == "e:244",
                "Vastiri: resume at Zarka, proximity does not open the caravan");
            outskirts = Forest("G2_1", 73, "Vastiri");
            check(outskirts.Next(camp, [cliff], [zarka, caravanDoor with { CanTarget = true }]) == "e:244" &&
                outskirts.TravelCue() == null, "Vastiri: resume open entrance after restart");
            foreach (var (title, talk, board) in new[] {
                ("Earning Passage", "Speak to Zarka", "Enter the Ardura Caravan"),
                ("Плата за проезд", "Поговорите с Заркой", "Взойдите на караван Ардура") })
            {
                var vastiriTracker = Forest("G2_1", 71, title);
                vastiriTracker.ObserveQuestStep("Other", talk);
                check(vastiriTracker.Next(here, [cliff], []) == "t:" + cliff.Key, "Vastiri: ignore unrelated talk step");
                vastiriTracker.ObserveQuestStep(title, talk);
                check(vastiriTracker.Next(camp, [cliff], [zarka]) == "e:172", "Vastiri: recover missed kill " + title);
                vastiriTracker.ObserveQuestStep(title, board);
                vastiriTracker.ObserveQuestStep(title, talk);
                check(vastiriTracker.Next(camp, [cliff], [caravanDoor]) == "e:244", "Vastiri: stale tracker after boarding " + title);
            }
            var cemeteryArena = Tile("GraveyardArena", 885) with { Center = new(885.5f, 782) };
            var huntingExit = Tile("GraveyardToHuntingGrounds_01", 644) with { Center = new(644, 782) };
            var atLachlann = new V(862.73566f, 754.7152f);
            var lach = Dot("BitterGuyBoss@9", 769, 907) with { Grid = new(907.5f, 774.5f), HpCur = 2813, HpMax = 2813 };
            var wrongGate = Dot("AreaTransition_Animate", 52, 1014) with { Grid = new(1014.5f, 792.5f) };
            var signet = Dot("RingOfTheCount", 800, 900) with { Metadata = "Metadata/Items/QuestItems/Gallows/RingOfTheCount" };
            Poe2Live.Landmark[] graveyard = [cemeteryArena, huntingExit, Tile("mausoleum_01", 1127), Tile("tomb_01", 1610)];
            // Restore actual pickups even if the death or arena approach was never streamed.
            foreach (var (zone, label, monster, item, exitName) in new[]
            {
                ("G1_8", "MausoleumBoss_ArenaFloor", "HusbandMonster", "GraveyardKey2", "ExitTransition_Mausoleum"),
                ("G1_9", "Asinia", "WifeMonster", "GraveyardKey1", "ExitTransition_Tomb")
            })
            {
                var arenaMark = Tile("crypt", 280) with { CuratedName = label };
                var guardian = Dot(monster, 11, 130) with { HpMax = 100, HpCur = 20 };
                var doorway = Dot(exitName, 12, 240);
                var crypt = Forest(zone, 101, monster);
                check(crypt.Next(here, [arenaMark], [guardian, doorway]) == "t:" + arenaMark.Key,
                    "crypt: live guardian blocks exit " + monster);
                crypt.ObserveItems([item]);
                check(crypt.Next(here, [arenaMark], [guardian, doorway]) == "e:12",
                    "crypt: key overrides stale life " + monster);
                crypt.Enter("", 0);
                crypt.Enter(zone, 101);
                check(crypt.Next(here, [arenaMark], []) == null &&
                    crypt.Next(here, [arenaMark], [doorway]) == "e:12", "crypt: wait for exit after login " + monster);
                var deadGuard = Forest(zone, 102, monster + "Dead");
                deadGuard.Next(here, [arenaMark], [guardian with { HpCur = 0 }]);
                check(Forest(zone, 103, monster + "Dead").Next(here, [arenaMark], []) == null &&
                    Forest(zone, 103, monster).Next(here, [arenaMark], []) == null,
                    "crypt: death alone and key alone survive restart " + monster);
            }
            var graveKeys = Forest("G1_7", 104, "Keys");
            graveKeys.ObserveItems(["GraveyardKey1", "GraveyardKey2"]);
            check(Forest("G1_7", 104, "Keys").Next(here, graveyard, []) == "t:" + cemeteryArena.Key,
                "crypt: skip both tombs with two keys");

            var allRunes = Forest("G1_5", 105, "JustRunes");
            var rustChest = Dot("QuestChestBase", 30, 200);
            allRunes.ObserveItems(["RunedArtifact3", "RunedArtifact1"]);
            check(allRunes.Next(here, [], [rustChest]) == "e:30" && allRunes.TravelCue() == null,
                "rust: two runes including the third do not complete the encounter");
            allRunes.ObserveItems(["RunedArtifact1", "RunedArtifact2", "RunedArtifact3"]);
            var renlyGuide = Forest("G1_5", 106, "JustRunes");
            check(renlyGuide.Next(here, [], [rustChest]) == null && renlyGuide.TravelCue()?.Label == "В город · Ренли",
                "rust: restore Renly with all three runes without seeing death");

            var mistMark = Tile("ritual", 300) with { CuratedName = "The King in the Mists (30 Spirit + Spirit Gem Level 4)" };
            var ritual = Forest("G1_12", 107, "Skull");
            ritual.Next(here, [mistMark], []);
            ritual.ObserveItems(["SpiritDraught1"]);
            check(ritual.Next(here, [mistMark], []) == null && ritual.ObjectiveText == "Разбить череп +30 духа · В Охотничьи угодья → фермы Огама" &&
                !ritual.RewardObserved("mists"), "Freythorn: keep use instruction without claiming spirit");
            ritual.ObserveItems([]);
            var freythornBranch = Tile("freythornBranch", 220) with { CuratedName = "Freythorn" };
            var farmGate = Tile("Bramble_Cnr_transition_01", 440);
            check(Forest("G1_11", 108, "Skull").Next(here, [freythornBranch, farmGate], []) == "t:" + farmGate.Key,
                "Freythorn: do not send the character back after consuming the skull");

            var manor = Forest("G1_15", 109, "Gargoyle");
            var gargoyle = Tile("gargoyle", 410) with { CuratedName = "Candlemass (+20 Max Life)" };
            var throne = Tile("throne", 540) with { CuratedName = "Throne of the Wolf" };
            var lifeDrop = Dot("life", 41, 128) with { Metadata = "Metadata/Items/QuestItems/Gallows/Act1/ManorGargoyleDrop" };
            check(manor.Next(here, [gargoyle, throne], []) == "t:" + gargoyle.Key &&
                manor.Next(here, [gargoyle, throne], [lifeDrop]) == "e:41" &&
                manor.Next(here, [gargoyle, throne], []) == null &&
                manor.Next(here, [gargoyle, throne], [lifeDrop]) == "e:41", "Candlemass: no arena bounce between drop and bag");
            manor.ObserveItems(["ManorGargoyleDrop"]);
            var stairsOne = Tile("stairs-one", 145) with
                { CuratedName = "Stairs Down", Footprint = new(137, 90, 23, 23) };
            var stairsTwo = Tile("stairs-two", 345) with
                { CuratedName = "Stairs Down", Footprint = new(337, 90, 23, 23) };
            throne = throne with { Footprint = new(525, 91, 23, 23) };
            var manorArena = Tile("ArenaBottom_01", 745) with { Footprint = new(737, 90, 23, 23) };
            Poe2Live.Landmark[] manorMarks = [gargoyle, stairsTwo, throne, stairsOne, manorArena];
            var manorGrid = new Poe2Live.TerrainData(new byte[800 * 160], 800, 160);
            for (int floor = 0; floor < 4; floor++)
            for (int y = 95; y <= 105; y++)
            for (int x = 70 + floor * 200; x < 148 + floor * 200; x++)
                manorGrid.Walkable[y * manorGrid.Width + x] = 1;
            var firstStair = Dot("AreaTransition_Animate", 45, 145);
            var secondStair = Dot("AreaTransition_Animate", 46, 345);
            var elevator = Dot("BossElevatorTransitionDown", 47, 541);
            manor = Forest("G1_15", 109, "Gargoyle");
            check(manor.Next(here, manorMarks, [], manorGrid) is { } approach &&
                manor.ObjectiveKey == "manorStairs" && manor.StaticTarget(approach) == stairsOne.Center,
                "Manor: after Candlemass and restart, choose the first reachable stair before it streams");
            check(manor.Next(here, manorMarks, [secondStair, firstStair, elevator], manorGrid) == "e:45",
                "Manor: use the real stair inside the first floor landmark");
            check(manor.Next(here + new V(200, 0), manorMarks, [firstStair, secondStair, elevator], manorGrid) == "e:46",
                "Manor: after traversing the first stair, select the second on the new floor");
            check(manor.Next(here + new V(400, 0), manorMarks, [firstStair, secondStair, elevator], manorGrid) == "e:47" &&
                manor.ObjectiveKey == "manorElevator", "Manor: select the live elevator on floor three");
            manor = Forest("G1_15", 109, "Gargoyle");
            var geonor = Dot("BaronBossHumanForm", 48, 715) with { HpCur = 100, HpMax = 100 };
            check(manor.Next(here + new V(600, 0), manorMarks, [elevator, geonor], manorGrid) == "e:48" &&
                manor.ObjectiveKey == "count", "Manor: restart in the arena selects living Geonor");
            var wolf = geonor with { Metadata = "Metadata/Monsters/BaronBossCorruptedWolfForm", HpCur = 0 };
            check(manor.Next(here + new V(600, 0), manorMarks, [wolf], manorGrid) == null &&
                manor.TravelCue()?.Label == "В город · Незнакомец", "Manor: Geonor's final death still exposes the town cue");

            var temple = Forest("G3_12", 110, "Kopec");
            var upper = Tile("ZigguratArena_Flip", 545) with { Footprint = new(537, 90, 23, 23) };
            Poe2Live.Landmark[] floors = [upper, stairsTwo with { CuratedName = "Stairs Up" },
                stairsOne with { CuratedName = "Stairs Up" }];
            check(temple.Next(here, floors, []) == null && temple.ObjectiveText == "Поднимитесь на следующий этаж",
                "Kopec: no arena across floors before terrain loads");
            check(temple.Next(here, floors, [], manorGrid) is { } ascent && temple.StaticTarget(ascent) == stairsOne.Center &&
                temple.ObjectiveText == "Поднимитесь на следующий этаж", "Kopec: reachable first ascent");
            check(temple.Next(here + new V(200, 0), floors, [firstStair, secondStair], manorGrid) == "e:46",
                "Kopec: second ascent after floor switch");
            check(temple.Next(here + new V(400, 0), floors, [], manorGrid) != null &&
                temple.ObjectiveText == "Победите Кецули", "Kopec: boss objective only on final floor");
            check(temple.Next(here, floors, [firstStair], manorGrid) == "e:45", "Kopec: return to first floor");
            temple.ObserveQuestStep("Legacy of the Vaal", "Summon Alva");
            check(temple.Next(here, floors, [firstStair], manorGrid) == null && temple.ObjectiveText == "Позовите Альву",
                "Kopec: Alva replaces ascent after boss");

            var queenMark = Tile("filth", 280) with { CuratedName = "Queen of Filth" };
            var apex = Forest("G3_11", 110, "Idol");
            apex.Next(here, [queenMark], []);
            apex.ObserveItems(["ZigguratDoorKey"]);
            check(apex.Next(here, [queenMark], []) == null && apex.TravelCue()?.Label == "В город · Альва" &&
                Forest("G3_11", 110, "Idol").Next(here, [queenMark], []) == null,
                "apex: idol overrides selected arena and retires it before the next bag poll");

            var captainMark = Tile("BossArena_02", 400);
            var captainEntry = Dot("ArenaQuestPortal", 51, 330);
            var nearbyTujen = Dot("TujenJourneysEndSummon", 52, 200);
            var ingotGuide = Forest("G4_2_2", 111, "Ingots");
            ingotGuide.ObserveItems(["Verisium"]);
            check(ingotGuide.Next(here, [captainMark], [captainEntry, nearbyTujen]) == null && ingotGuide.TravelCue()?.Label == "В город · Данниг" &&
                Forest("G4_2_2", 112, "Ingots").Next(here, [captainMark], [captainEntry]) == null, "captain: ingots before Tujen");
            var withSpikes = Forest("G4_2_2", 113, "SpikesOnly");
            withSpikes.ObserveItems(["VerisiumSpikes"]);
            check(withSpikes.Next(here, [captainMark], [captainEntry]) == null &&
                Forest("G4_2_2", 113, "SpikesOnly").Next(here, [captainMark], [nearbyTujen]) == "e:52",
                "captain: spikes alone reopen Tujen without repeating the arena");

            var coinHall = Forest("G4_4_2", 114, "SilverCoin");
            var yamaMark = Tile("white", 420) with { CuratedName = "Boss - Yama" };
            var silverCoin = Dot("coin", 61, 190) with { Metadata = "Metadata/Items/QuestItems/Gallows/Act4/BlankTattoo4" };
            coinHall.SetProgress("totems", true);
            coinHall.ObserveItems(["BlankTattoo3"]);
            check(coinHall.Next(here, [yamaMark], []) == "t:" + yamaMark.Key &&
                coinHall.Next(here, [yamaMark], [silverCoin]) == "e:61", "Yama: third tattoo is not the silver coin");
            var ancestor = Dot("AncestorPortal",94,240);
            var beforeCoin = Forest("G4_4_2",116,"BeforeCoin");
            check(beforeCoin.Next(here,[yamaMark],[silverCoin,ancestor]) == "e:61", "Yama: pickup before portal");
            coinHall.ObserveItems(["BlankTattoo4"]);
            var trialMarks = new[] { 200, 300, 400 }.Select(x => Tile("trial", x) with { CuratedName = "3 Test Areas" }).ToArray();
            Forest("G4_4_2",23,"LegacyTrials").ObserveItems(["BlankTattoo1","BlankTattoo2"]);
            var oldTrialsPath = Directory.GetFiles(Path.Combine(temporary,"forest"),"*.json")
                .Single(file => System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!["character"]!.GetValue<string>()=="LegacyTrials");
            var oldTrials = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(oldTrialsPath))!;
            oldTrials["reached"] = new System.Text.Json.Nodes.JsonArray("totems","totems/23/0","totems/23/1","totems/23/2");
            oldTrials["pending"] = "yama";
            File.WriteAllText(oldTrialsPath,oldTrials.ToJsonString());
            var restoredTrials = Forest("G4_4_2",23,"LegacyTrials");
            check(restoredTrials.Next(here,[..trialMarks,yamaMark],[Dot("ArenaTotem",49,170)])=="e:49",
                "IV old three visits with two tattoos reopen current arena");
            restoredTrials = Forest("G4_4_2",23,"LegacyTrials");
            check(restoredTrials.Next(new V(398,100),[..trialMarks,yamaMark],[])=="t:"+trialMarks[0].Key,
                "IV restart retains unfinished trial without stale entity ID");
            restoredTrials.ObserveItems(["BlankTattoo3"]);
            restoredTrials = Forest("G4_4_2",23,"LegacyTrials");
            check(restoredTrials.Next(new V(398,100),[..trialMarks,yamaMark],[Dot("ArenaTotem",73,170)])=="e:73" &&
                restoredTrials.ObjectiveKey=="tattooHandIn","IV restart retains the last totem for exchange");
            restoredTrials.ObserveItems(["Tattoo1","Tattoo2","Tattoo3"]);
            check(Forest("G4_4_2",25,"LegacyTrials").Next(here,[..trialMarks,yamaMark],[])=="t:"+yamaMark.Key,
                "IV all three tattoos persist across instances");
            for (int i=1; i<=3; i++)
            {
                var name = "BlankTattoo" + i;
                var tattooHall = Forest("G4_4_2", 114, name);
                var tattoo = silverCoin with { Metadata = "Metadata/Items/QuestItems/Gallows/Act4/" + name };
                tattooHall.Next(here,trialMarks,[]);
                check(tattooHall.WantsEntity(tattoo.Metadata) &&
                    tattooHall.Next(here,trialMarks,[tattoo]) == "e:61" &&
                    tattooHall.ObjectiveKey == "pickup/" + name &&
                    tattooHall.ObjectiveText == "Подобрать татуировку", "Trial drop interrupts navigation " + name);
                tattooHall.ObserveItems([name]);
                check(tattooHall.Next(here,trialMarks,[tattoo])?.StartsWith("t:") == true,
                    "Trial resumes after pickup " + name);
            }
            check(coinHall.Next(here, [yamaMark], []) == null && coinHall.ObjectiveText!.Contains("Навали") &&
                Forest("G4_4_2", 115, "SilverCoin").Next(here, [.. trialMarks, yamaMark], []) == null,
                "Yama: coin retires fight and trials across instances");
            var bridge = Tile("Sinkhole_Quarter_BridgeDown_01",200) with { Footprint = new(180,90,40,20) };
            var hallFloor = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1,300*200).ToArray(),300,200);
            check(coinHall.Next(here,[bridge],[],hallFloor)?.StartsWith("passage:") == true &&
                coinHall.Next(here,[bridge],[ancestor],hallFloor) == "e:94" &&
                coinHall.ObjectiveKey == "ancestorPortal" && coinHall.Next(here,[],[]) == "e:94",
                "AncestorPortal: bridge approach then cached portal after silver coin");
            var navaliReward = Forest("G4_4_3",117,"TrialReward");
            var navaliNpc = Dot("NavaliHallsOfTheDead",95,200);
            navaliReward.ObserveItems(["BlankTattoo4","Tattoo1","Tattoo2","Tattoo3"]);
            navaliReward.ObserveItems([]);
            check(navaliReward.Next(here,[],[navaliNpc])=="e:95" && !navaliReward.CanReturnToShip,
                "Navali: coin and first three tattoos cannot finish the island");
            navaliReward.ObserveItems(["Tattoo4"]);
            check(navaliReward.Next(here,[],[navaliNpc])==null && !navaliReward.CanReturnToShip &&
                navaliReward.ObjectiveText=="Примените татуировку +2","Navali: use the held reward before returning");
            navaliReward = Forest("G4_4_3",117,"TrialReward");
            check(!navaliReward.CanReturnToShip,"Navali: wait for full bag after restart");
            navaliReward.ObserveItems([]);
            check(navaliReward.Next(here,[],[navaliNpc])==null && navaliReward.CanReturnToShip &&
                navaliReward.ObjectiveText=="Вернитесь на корабль","Navali: recover consumption across update");
            navaliReward = Forest("G4_4_3",117,"TrialReward");
            check(navaliReward.Next(here,[],[navaliNpc,Dot("BoatCaptainFemale",96,140)])=="e:96" &&
                navaliReward.ObjectiveKey=="islandCaptain" && !navaliReward.CanReturnToShip,"Navali: Makoru takes over on ship");

            var countGuide = Forest("G1_7", 70, "Signet");
            check(countGuide.WantsTile(huntingExit.Path) && countGuide.WantsEntity(lach.Metadata) &&
                countGuide.WantsEntity(signet.Metadata) && countGuide.WantsEntity(wrongGate.Metadata) &&
                countGuide.Next(atLachlann, graveyard, [lach]) != "e:769", "cemetery: do not skip the tombs for a preloaded boss");
            countGuide.SetProgress("draven", true);
            countGuide.SetProgress("asinia", true);
            check(countGuide.Next(atLachlann, graveyard, [wrongGate]) == "t:" + cemeteryArena.Key &&
                countGuide.Next(atLachlann, graveyard, [lach]) == "e:769" &&
                countGuide.Next(atLachlann, graveyard, [lach with { HpCur = 0 }, wrongGate]) == "t:" + huntingExit.Key &&
                countGuide.Next(atLachlann, graveyard, []) == "t:" + huntingExit.Key,
                "cemetery: a dead Lachlann retires the arena even when skipping the ring");
            var exitTransition = Dot("AreaTransition_Animate", 801, 632) with { Grid = new(632, 790) };
            check(countGuide.Next(huntingExit.Center, graveyard, [exitTransition]) == "e:801" &&
                countGuide.Next(huntingExit.Center, graveyard, []) == "e:801",
                "cemetery: refine the onward tile only with its own transition");
            var oldRing = Forest("G1_7", 71, "OldRing");
            oldRing.SetProgress("draven", true);
            oldRing.SetProgress("asinia", true);
            check(oldRing.Next(atLachlann, graveyard, []) == "t:" + cemeteryArena.Key, "cemetery: old gate selected");
            oldRing.ObserveItems(["RingOfTheCount"]);
            var resumeRing = Forest("G1_7", 72, "OldRing");
            check(resumeRing.Next(atLachlann, graveyard, [wrongGate]) == "t:" + huntingExit.Key &&
                resumeRing.TravelCue() == null && resumeRing.ObjectiveText == "Выйти в Охотничьи угодья" &&
                resumeRing.Next(atLachlann, [cemeteryArena], [wrongGate]) == null &&
                resumeRing.Next(atLachlann, graveyard, []) == "t:" + huntingExit.Key,
                "cemetery: dev.13 saved ring overrides pending gate after restart, missing exit never returns to arena");
            var groundRing = Forest("G1_7", 73, "GroundRing");
            check(groundRing.Next(atLachlann, graveyard, [signet]) == "t:" + huntingExit.Key &&
                Forest("G1_7", 74, "GroundRing").Next(atLachlann, graveyard, []) == "t:" + huntingExit.Key,
                "cemetery: sighting the dropped ring is sufficient without a pickup or hand-in");
            var trackerRing = Forest("G1_7", 75, "TrackerRing");
            trackerRing.ObserveQuestStep("The Mysterious Shade", "Bring Count Lachlann's Ring to Una");
            check(trackerRing.Next(atLachlann, graveyard, []) == "t:" + huntingExit.Key &&
                !trackerRing.RewardObserved("una"), "cemetery: observed return step proves passage and never awards Una");
            var ceremony = Forest("G5_13", 8, "Ceremony");
            var hall = Tile("ThickWall_BossEntrance_01", 1000);
            var rector = Dot("HeadmasteroftheNine@59", 42, 110) with { HpCur = 100, HpMax = 100 };
            check(ceremony.WantsEntity(rector.Metadata) && ceremony.Next(here, [hall], [rector]) == "t:" + hall.Key &&
                ceremony.Next(here, [hall], [rector with { HpCur = 99 }]) == "e:42" &&
                ceremony.Next(here, [hall], []) == "t:" + hall.Key &&
                Forest("G5_13", 8, "Ceremony").Next(here, [hall], [rector]) == "t:" + hall.Key,
                "combat: rector is conditional on visible damage and never mandatory");
            var gates = Forest("G5_15", 10, "Gates");
            var tower = Tile("AltGT_DomesLookoutTower_01", 110);
            var guard = Dot("TwilightOrderTenderizer", 40, 120) with { HpCur = 100, HpMax = 100 };
            check(gates.Next(here, [tower], []) == "t:" + tower.Key && gates.ObjectiveKey == "magnusApproach" &&
                gates.Next(here, [tower], [guard]) == "e:40" &&
                Forest("G5_15", 10, "Gates").Next(here, [tower], []) == null &&
                gates.Next(here, [tower], [guard with { HpCur = 0 }]) == "t:" + tower.Key &&
                gates.ObjectiveKey == "seaGate" &&
                gates.Next(here, [tower], [Dot("AreaTransition_Animate", 43, 110)]) == "e:43" &&
                gates.ObjectiveKey == "square", "combat: Magnus, lever and actual exit");
            var kethFight = Forest("G2_4_3", 9, "Azarian");
            var azarian = Dot("ForsakenSon", 77, 2000) with { HpCur = 100, HpMax = 100 };
            var essence = Dot("EssenceOfTheWaterGod", 78, 111) with
                { Metadata = "Metadata/Items/QuestItems/Gallows/EssenceOfTheWaterGod" };
            check(kethFight.Next(here, [], [azarian]) == null &&
                kethFight.Next(here, [], [azarian with { HpCur = 70 }]) == "e:77" &&
                kethFight.Next(here, [], [essence]) == "e:78" && kethFight.Next(here, [], []) == null &&
                kethFight.ObjectiveText != "Победите Азариана", "combat: distant spawn and drop without a death frame");
            var king = Forest("G1_5", 5, "Runes");
            var rune = Dot("RunedArtifact3", 9, 127) with
                { Metadata = "Metadata/Items/QuestItems/Gallows/RunedArtifact3" };
            check(king.Next(here, [], [Dot("TheRustKingBoss", 7, 180) with { HpMax = 100 }, rune]) == "e:9" &&
                king.TravelCue() == null, "portal: third rune takes precedence over town");
            king.ObserveItems(["RunedArtifact1", "RunedArtifact2", "RunedArtifact3"]);
            var restartedKing = Forest("G1_5", 5, "Runes");
            check(king.Next(here, [], [rune]) == null && king.TravelCue() is { Area: null, Label: "В город · Ренли" } &&
                restartedKing.Next(here, [], []) == null && restartedKing.TravelCue() == king.TravelCue(),
                "portal: Renly after pickup and cold restart");
            var woods = Forest("G1_4", 1);
            var tree = Tile("GrimtangleTransitionDown_02", 300);
            var cave = Tile("OldForestToGrimTangle_02_metatile", 650);
            var red = Tile("redvale_transition_02_oldforest", 140);
            Poe2Live.Landmark[] forest = [tree, cave, red];
            var point = Dot("Waypoint_LongActivationRadius", 10, 365);
            var wrong = Dot("AreaTransition_Animate", 11, 140);
            check(woods.WantsEntity(point.Metadata) && woods.Next(here, forest, []) == "t:" + tree.Key &&
                woods.Next(tree.Center, forest, [Dot("Checkpoint", 9, 300)]) == "t:" + tree.Key,
                "grelwood: tree guides the approach but never confirms a waypoint");
            check(woods.Next(tree.Center, forest, [point]) == "e:10" &&
                woods.Next(point.Grid, forest, [wrong]) == "t:" + cave.Key,
                "grelwood: real waypoint then cave, ignoring the Red Vale transition");
            var resumedForest = Forest("G1_4", 2);
            check(resumedForest.Next(here, forest, [Dot("AreaTransition_Animate", 12, 628)]) == "e:12",
                "grelwood: resume at the precise cave entrance after restart");
            var grave = new Poe2Live.Landmark("Exit", "Exit.tdt", new V(140, 100), 1, "Cemetery of the Eternals");
            var intro = Tile("IntroArea", 1000);
            resumedForest.Enter("G1_6", 3);
            var innerPoint = Dot("Waypoint", 20, 1030);
            check(resumedForest.WantsTile(intro.Path) && resumedForest.WantsEntity(innerPoint.Metadata) &&
                resumedForest.Next(here, [grave], [wrong]) == null && resumedForest.ObjectiveText!.Contains("точка") &&
                resumedForest.Next(here, [intro, grave], []) == "t:" + intro.Key,
                "grelwood: early cave never exposes the cemetery when the waypoint is missing");
            var earlyCave = Forest("G1_6", 3);
            check(earlyCave.Next(here, [intro, grave], [innerPoint]) == "e:20" &&
                earlyCave.Next(innerPoint.Grid, [intro, grave], [wrong, Dot("AreaTransition_Animate", 21, 1128)]) == "e:21",
                "grelwood: reload inside the cave, tag the waypoint and turn around");
            var druid = Dot("FungusBehemoth", 502, 385) with
            {
                Metadata = "Metadata/Monsters/BeehiveBehemoth/FungusBehemoth@6",
                Grid = new(385.2722f, 706.5f), HpCur = 1595, HpMax = 1595, CanTarget = true
            };
            var playerInArena = new V(381.5f, 737.5f);
            var cemetery = grave with { Center = new(276, 1449) };
            var arena = Tile("BossArena_01", 402) with { Center = new(402.5f, 678.5f) };
            Poe2Live.Landmark[] tangle = [arena, cemetery];
            var battle = Forest("G1_6", 42, "Druid");
            check(battle.WantsEntity(druid.Metadata) &&
                !battle.WantsEntity("Metadata/Monsters/BeehiveBehemoth/FungusBehemothMap@6") &&
                !battle.WantsEntity("Metadata/Monsters/FungusZombie/FungalBurstSpawnerFungusBehemothPit") &&
                battle.Next(here, tangle, [druid]) == "t:" + cemetery.Key &&
                battle.Next(playerInArena, tangle, [druid with { CanTarget = false }]) == "t:" + cemetery.Key,
                "druid: an arena, far spawn or dormant boss does not create a detour");
            battle.ObserveQuestStep("The Mysterious Shade", "Continue through the Grim Tangle");
            check(battle.Next(playerInArena, tangle, [druid]) == "e:502" &&
                battle.ObjectiveKey == "fight/druid" && battle.ObjectiveText == "Победите Гнилого друида" &&
                battle.Next(playerInArena, tangle, []) is { } lostDruid && battle.StaticTarget(lostDruid) == druid.Grid,
                "druid: targetable full-life boss interrupts the exit and survives a missed frame");
            battle = Forest("G1_6", 42, "Druid");
            check(battle.Next(playerInArena, tangle, []) == null && battle.ObjectiveText == "Победите Гнилого друида" &&
                battle.Next(playerInArena, tangle, [druid with { Id = 512, HpCur = 700 }]) == "e:512" &&
                battle.Next(playerInArena, tangle, [druid with { Id = 512, HpCur = 0 }]) == "t:" + cemetery.Key &&
                Forest("G1_6", 42, "Druid").Next(playerInArena, tangle, []) == "t:" + cemetery.Key,
                "druid: restart in the arena, reacquire, then resume cemetery after death");
            var retryDruid = Forest("G1_6", 100, "RetryDruid");
            retryDruid.Next(playerInArena, tangle, [druid]);
            retryDruid.Enter("G1_6", 101);
            check(retryDruid.Next(playerInArena, tangle, []) == null &&
                retryDruid.ObjectiveText == "Победите Гнилого друида" &&
                retryDruid.Next(playerInArena, tangle, [druid with { Id = 503 }]) == "e:503",
                "druid: checkpoint reload holds the exit until the boss reappears");
            retryDruid.Enter("G1_6", 102);
            check(retryDruid.Next(playerInArena, [arena with { Center = new(420, 670) }, cemetery], []) == "t:" + cemetery.Key,
                "druid: changed arena cannot inherit a fight");
            retryDruid.Next(playerInArena, tangle, [druid]);
            retryDruid.Enter("G1_6", 103);
            check(retryDruid.Next(here, tangle, []) == "t:" + cemetery.Key,
                "druid: entry away from the arena does not force an optional fight");
            var back = Forest("G1_6", 4);
            check(back.Next(here, [intro, grave], [wrong]) == "t:" + intro.Key &&
                back.ObjectiveKey == "backToGrelwood", "grelwood: restart loses stale entity IDs, keeps return leg");
            back.Enter("G1_4", 5);
            check(back.Next(here, forest, []) == "t:" + red.Key &&
                Forest("G1_4", 6).Next(here, forest, []) == "t:" + red.Key,
                "grelwood: both waypoints persist and unlock the normal Red Vale leg");
            check(Forest("G1_4", 7, "Other").Next(here, forest, []) == "t:" + tree.Key,
                "grelwood: waypoint memory is character specific");
            back.Enter("G1_5", 8);
            back.SetProgress("rust", true);
            back.Enter("G1_town", 9);
            back.Enter("G1_4", 10);
            check(back.Next(here, forest, []) == "t:" + tree.Key, "grelwood: Rust King still unlocks the actual tree step");
            back.Enter("G1_6", 11);
            check(back.Next(here, [intro, grave], [innerPoint]) == "t:" + grave.Key,
                "grelwood: later visit continues to the cemetery");
            // Recreate dev.10 progress after Una. Visiting the cave for its waypoint is not a release.
            var old = Forest("G1_4", 12, "Tree");
            old.ObserveItems(["Spikes"]);
            var path = Directory.GetFiles(Path.Combine(temporary, "forest"), "*.json")
                .Single(file => System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!["character"]!.GetValue<string>() == "Tree");
            var legacyTree = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            legacyTree["reached"] = new System.Text.Json.Nodes.JsonArray("tree", "grelwoodWaypoint", "tangleWaypoint");
            legacyTree["visited"] = new System.Text.Json.Nodes.JsonArray("G1_4", "G1_5", "G1_6", "G1_town");
            legacyTree["pending"] = "roots";
            File.WriteAllText(path, legacyTree.ToJsonString());
            var seals = Forest("G1_4", 12, "Tree");
            static Poe2Live.EntityDot Stake(int i, int x) => Dot("TreeOfSoulsNailStake" + i, (uint)(200 + i), x)
                with { CanTarget = true };
            var one = Stake(1, 359);
            var two = Stake(2, 340);
            var three = Stake(3, 312);
            check(seals.WantsEntity(three.Metadata) && !seals.WantsEntity(Stake(4, 310).Metadata) &&
                seals.Next(here, forest, []) == "t:" + tree.Key &&
                seals.Next(tree.Center, forest, [one, two, three]) == "e:203",
                "tree: repair dev.10 and use the nearest available stake");
            seals.ObserveItems(["Spikes"]);
            seals.ObserveQuestStep("Secrets in the Dark", "Stab the Rune Spikes into the Tree of Souls");
            seals.ObserveQuestStep("The Mysterious Shade", "The roots are impassable for now");
            check(seals.Next(three.Grid, forest, [three, two, one]) == "e:203" &&
                seals.Next(tree.Center, forest, [three with { CanTarget = false }, two, one]) == "e:202" &&
                seals.Next(one.Grid, forest, [three with { CanTarget = null }]) == null &&
                seals.Next(tree.Center, forest, [two with { CanTarget = false }, one]) == "e:201" &&
                seals.Next(one.Grid, forest, [one with { CanTarget = false }]) == null &&
                seals.SearchHint?.Contains("три древние руны") == true,
                "tree: proximity, disabled and unknown states cannot unlock the exit");
            seals.Enter("", 0);
            seals = Forest("G1_4", 13, "Tree");
            seals.ObserveItems([]);
            check(seals.Next(tree.Center, forest, []) == null &&
                seals.Next(tree.Center, forest, [one with { Id = 401 }]) == "e:401",
                "tree: restore after relog, empty initial bag and fresh entity IDs");
            seals.ObserveQuestStep("Secrets in the Dark", "Speak to Una");
            check(seals.Next(here, forest, [one]) == "t:" + cave.Key &&
                Forest("G1_4", 14, "Tree").Next(here, forest, []) == "t:" + cave.Key,
                "tree: confirmed release survives a restart");
            var direct = Forest("G1_4", 15, "TreeOnly");
            direct.ObserveQuestStep("Secrets in the Dark", "Stab the Rune Spikes into the Tree of Souls");
            check(direct.Next(here, forest, [two]) == "e:202", "tree: tracker can recover a missed town visit");
            direct.ObserveItems(["Spikes"]);
            direct.ObserveItems([]);
            check(direct.Next(tree.Center, forest, []) == "t:" + cave.Key,
                "tree: spent spikes in the same visit with a hidden tracker");
            var directory = Path.Combine(temporary, "progress");
            static Poe2Live.Landmark Tile(string name, int x) =>
                new(name, "Metadata/Terrain/" + name + ".tdt", new V(x, 100), 1);
            var dreams = new[] { Tile("Transition_FromTrailOfWorship_01", 100),
                Tile("Transition_FromJadePalace_01", 160), Tile("Transition_FromRedRealm_01", 240),
                Tile("CathedralHeart_01", 101) };
            var first = new CampaignGuide(directory);
            check(!first.SelectCharacter("", "League") && !first.SelectCharacter("Hero", ""),
                "persistence: incomplete identity stays unbound");
            first.Enter("G6_1", 1);
            check(first.Next(here, dreams, []) is null && !Directory.Exists(directory),
                "persistence: no anonymous progress file or route");
            first.SelectCharacter("Hero", "League");
            first.Enter("G6_1", 1);
            first.SetProgress("asala", true);
            check(first.Next(here, dreams, []) == "t:" + dreams[1].Key,
                "persistence: select and save the next dream");

            var file = Directory.GetFiles(directory).Single();
            using (var json = JsonDocument.Parse(File.ReadAllText(file)))
                check(json.RootElement.GetProperty("character").GetString() == "Hero" &&
                      json.RootElement.GetProperty("league").GetString() == "League",
                    "persistence: named serializer fields retain character identity");

            // A new guide reads only the file; all former instance/entity coordinates are gone.
            var restarted = new CampaignGuide(directory);
            restarted.SelectCharacter("Hero", "League");
            restarted.Enter("G6_1", 999);
            check(restarted.Next(new V(239, 100), [], []) is null,
                "persistence: restored goal waits for current landmarks");
            var regenerated = dreams.Select(m => m with { Center = m.Center + new V(400, 0) }).ToArray();
            check(restarted.Next(new V(639, 100), regenerated, []) == "t:" + regenerated[1].Key,
                "persistence: full restart resumes saved leg with fresh landmark identity");
            var unchangedFile = Directory.GetFiles(directory).Single();
            var oldTime = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(unchangedFile, oldTime);
            restarted.Next(new V(639, 100), regenerated, []);
            check(File.GetLastWriteTimeUtc(unchangedFile) == oldTime,
                "persistence: unchanged world ticks do not rewrite progress");

            check(!restarted.SelectCharacter("", "League") && !restarted.Active,
                "persistence: identity gap hides the former character route");
            restarted.SelectCharacter("Other", "League");
            restarted.Enter("G6_1", 999);
            check(restarted.Next(here, dreams, []) == "t:" + dreams[0].Key,
                "persistence: another character starts with its own progress");
            restarted.SetProgress("tavakai", true);
            restarted.SelectCharacter("Hero", "League");
            restarted.Enter("G6_1", 999);
            check(restarted.Next(here, dreams, []) == "t:" + dreams[1].Key,
                "persistence: switching back restores Hero without Other's flags");
            restarted.SelectCharacter("Hero", "Other league");
            restarted.Enter("G6_1", 999);
            check(restarted.Next(here, dreams, []) == "t:" + dreams[0].Key,
                "persistence: same name in another league has separate progress");
            restarted.SelectCharacter("Hero", "League");
            restarted.Enter("G6_1", 1);
            restarted.SetProgress("asala", false);
            var corrected = new CampaignGuide(directory);
            corrected.SelectCharacter("Hero", "League");
            corrected.Enter("G6_1", 1);
            check(corrected.Next(here, dreams, []) == "t:" + dreams[0].Key,
                "persistence: a progress correction survives restart");

            var inner = new[] { Tile("Arena_01", 100), Tile("MeatChamber_01", 150) };
            var branch = new CampaignGuide(directory);
            branch.SelectCharacter("Dream", "League");
            branch.Enter("G6_2", 2);
            branch.Next(here, [inner[0]], []);
            branch.Next(here, [inner[0]], []);
            var interrupted = new CampaignGuide(directory);
            interrupted.SelectCharacter("Dream", "League");
            interrupted.Enter("G6_1", 1);
            check(interrupted.Next(here, dreams, []) == "t:" + dreams[0].Key,
                "persistence: restart after arena alone does not close the dream");
            interrupted.Enter("G6_2", 3);
            check(interrupted.Next(here, inner, []) == "t:" + inner[1].Key,
                "persistence: unfinished dream resumes at its cocoon");
            var early = new CampaignGuide(directory);
            early.SelectCharacter("Dream", "League");
            early.Enter("G6_1", 4);
            check(early.Next(here, dreams, []) == "t:" + dreams[0].Key,
                "persistence: restart 51 cells before cocoon keeps Asala unfinished");
            var second = new CampaignGuide(directory);
            second.SelectCharacter("Dream", "League");
            second.Enter("G6_2", 5);
            check(second.Next(here, inner, []) == "t:" + inner[1].Key,
                "persistence: repeat restart keeps the inner goal");
            second.Next(inner[1].Center, inner, [new Poe2Live.EntityDot(99, 0, inner[1].Center,
                default, default, "Metadata/NPC/Four_Act6/AsalaDreamRescue", 0, 0, true, 0, default, false)]);
            var afterCocoon = new CampaignGuide(directory);
            afterCocoon.SelectCharacter("Dream", "League");
            afterCocoon.Enter("G6_1", 4);
            check(afterCocoon.Next(here, dreams, []) == "t:" + dreams[1].Key,
                "persistence: saved cocoon transition restores outer branch after restart");

            var handin = new CampaignGuide(directory);
            handin.SelectCharacter("Fin", "League");
            handin.Enter("G4_3_1", 1);
            handin.ObserveItems(["GreatWhiteOneDrop"]);
            handin.ObserveItems([]);
            handin.Enter("G4_11_2", 7);
            handin.ObserveQuestStep("The Search","Return to Kingsmarch");
            var handinRestart = new CampaignGuide(directory);
            handinRestart.SelectCharacter("Fin", "League");
            handinRestart.Enter("G4_town", 2);
            var kaimana = new Poe2Live.EntityDot(17, 0, here, default, default,
                "Metadata/NPC/Four_Act4/KaruiMedicineWomanKingsmarch", 0, 0, true, 0, default, false);
            check(handinRestart.Next(here, [], [kaimana]) == "e:17",
                "persistence: absence is not proof of exchanging the fin");
            handinRestart.SelectCharacter("New", "League");
            handinRestart.Enter("G4_town", 2);
            check(handinRestart.Next(here, [], [kaimana]) == null,
                "persistence: inventory history belongs to its character");

            var objects = new CampaignGuide(directory);
            objects.SelectCharacter("Busts", "League");
            objects.Enter("G5_11", 1);
            objects.SetProgress("bust1", true);
            objects.SetProgress("bust2", true);
            objects.SetProgress("bust3", true);
            var lastBust = new Poe2Live.EntityDot(42, 0, here, default, default,
                "Metadata/Objects/KeyBustDispenser4", 0, 0, true, 0, default, false);
            objects.Next(here, [], [lastBust]);
            var newProcess = new CampaignGuide(directory);
            newProcess.SelectCharacter("Busts", "League");
            newProcess.Enter("G5_11", 200);
            check(newProcess.Next(here, [], [lastBust with { Id = 987 }]) == "e:987",
                "persistence: object goal resolves a new process's entity id");

            var international = new CampaignGuide(directory);
            international.SelectCharacter("Герой:测试/", "League");
            international.Enter("G6_1", 1);
            international.SetProgress("asala", true);
            var internationalRestart = new CampaignGuide(directory);
            internationalRestart.SelectCharacter("Герой:测试/", "League");
            internationalRestart.Enter("G6_1", 2);
            check(internationalRestart.Next(here, dreams, []) == "t:" + dreams[1].Key,
                "persistence: Unicode identity is independent of filename characters");

            var legacyDirectory = Path.Combine(temporary, "legacy");
            var legacy = new CampaignGuide(legacyDirectory);
            legacy.SelectCharacter("Old", "League");
            legacy.Enter("G6_1", 1);
            var legacyFile = Directory.GetFiles(legacyDirectory).Single();
            File.WriteAllText(legacyFile, """
                {"character":"Old","league":"League","area":"G6_1","pending":"tavakai",
                 "passed":["woods","sekhema","asala","cocoon1"]}
                """);
            var migrated = new CampaignGuide(legacyDirectory);
            migrated.SelectCharacter("Old", "League");
            migrated.Enter("G6_1", 2);
            using (var snapshot = JsonDocument.Parse(File.ReadAllText(legacyFile)))
                check(!snapshot.RootElement.GetProperty("passed").EnumerateArray().Any(k => k.GetString()=="asala"),
                    "persistence: legacy inferred rescue is not treated as verified");
            check(migrated.Next(here, dreams, []) == "t:" + dreams[0].Key,
                "persistence: stale next dream is recomputed after migration");
            migrated.Enter("G1_2", 3);
            var exit = Tile("woods", 160) with { CuratedName = "The Grelwood" };
            check(migrated.Next(here, [exit], []) == "t:" + exit.Key,
                "persistence: legacy forward exits become reusable");
            migrated.Enter("G5_3_1", 4);
            migrated.Enter("G5_6", 5);
            var hideaway = new CampaignGuide(legacyDirectory);
            hideaway.SelectCharacter("Old", "League");
            hideaway.Enter("G5_town", 6);
            check(hideaway.Next(here, [], []) == null && hideaway.ObjectiveText!.Contains("+5% HP") &&
                hideaway.ObjectiveText.Contains("Cedrus"), "persistence: both Hideaway reminders survive a restart");

            var bellStart = Tile("CairnBrecon", 1541) with
                { Center = new(1541, 299), CuratedName = "Crowbell Start (+2 Passive)" };
            var bellEnd = Tile("DolmenDeAzutan_03", 885) with
                { Center = new(885.5f, 368), CuratedName = "Crowbell Arena (+2 Passive)" };
            Poe2Live.Landmark[] bells = [bellEnd, bellStart];
            var bellGuide = Forest("G1_11", 35, "Crowbell");
            var idleBell = Dot("CrowBellBoss_@10", 146, 1519) with { Grid = new(1519, 301), HpCur = 4843, HpMax = 4843 };
            var movingBell = idleBell with { Grid = new(1130, 275), HpCur = 4097 };
            var lastBell = movingBell with { Grid = new(871, 379), HpCur = 5 };
            check(bellGuide.Next(bellEnd.Center, bells, [idleBell]) == "t:" + bellStart.Key &&
                bellGuide.Next(bellStart.Center, bells, []) == "t:" + bellStart.Key &&
                bellGuide.Next(bellStart.Center, bells, [idleBell]) == "e:146",
                "Crowbell: guide to the start, proximity to either landmark cannot finish the fight");
            check(bellGuide.Next(new(1171, 251), bells, [movingBell]) == "e:146" &&
                bellGuide.Next(new(1171, 251), bells, []) is { } heldBell &&
                bellGuide.StaticTarget(heldBell) == movingBell.Grid &&
                bellGuide.Next(bellEnd.Center, bells, [lastBell]) == "e:146",
                "Crowbell: follow the moving boss and hold its last position across an observation gap");
            var bellBook = Dot("book", 88, 871) with { Metadata = "Metadata/Items/QuestItems/Gallows/Act1/CrowbellSkillBook" };
            check(bellGuide.Next(bellEnd.Center, bells, [lastBell with { HpCur = 0 }]) == null &&
                bellGuide.Next(bellEnd.Center, bells, [bellBook]) == "e:88" &&
                Forest("G1_11", 36, "Crowbell").Next(bellEnd.Center, bells, []) == null,
                "Crowbell: keep the dropped book visible and persist the kill");
            var bookOnly = Forest("G1_11", 35, "BookOnly");
            bookOnly.ObserveItems(["CrowbellSkillBook"]);
            check(bookOnly.Next(bellEnd.Center, bells, [lastBell]) == null &&
                Forest("G1_11", 37, "BookOnly").Next(bellEnd.Center, bells, []) == null &&
                !bookOnly.RewardObserved("crowbell"), "Crowbell: a book retires the fight without claiming points");
            var oldBellDir = Path.Combine(temporary, "old-bell");
            var oldBell = new CampaignGuide(oldBellDir);
            oldBell.SelectCharacter("Hunter", "League");
            oldBell.Enter("G1_11", 35);
            File.WriteAllText(Directory.GetFiles(oldBellDir).Single(), """
                {"character":"Hunter","league":"League","area":"G1_11","reached":["crowbell"],"passed":[]}
                """);
            var resumedBell = new CampaignGuide(oldBellDir);
            resumedBell.SelectCharacter("Hunter", "League");
            resumedBell.Enter("G1_11", 35);
            check(resumedBell.Next(bellEnd.Center, bells, []) == "t:" + bellStart.Key,
                "Crowbell: dev.16 final arena proximity is not a kill");
            resumedBell.Next(bellEnd.Center, bells, [movingBell]);
            resumedBell.Enter("G1_11", 36);
            check(resumedBell.Next(bellEnd.Center, bells, []) == "t:" + bellStart.Key,
                "Crowbell: a new zone instance never inherits the last boss position");

            var oldIdol = Path.Combine(temporary, "old-idol");
            var oldApex = new CampaignGuide(oldIdol);
            oldApex.SelectCharacter("Explorer", "League");
            oldApex.Enter("G3_11", 1);
            File.WriteAllText(Directory.GetFiles(oldIdol).Single(), """
                {"character":"Explorer","league":"League","area":"G3_11","pending":"queen","passed":[],"reached":[],"items":["ZigguratDoorKey"]}
                """);
            var restoredApex = new CampaignGuide(oldIdol);
            restoredApex.SelectCharacter("Explorer", "League");
            restoredApex.Enter("G3_11", 2);
            check(restoredApex.Next(here, [queenMark], []) == null && !restoredApex.RewardObserved("queen"),
                "persistence: dev.14 item history alone overrides a stale arena before any inventory poll");
            restoredApex.SelectCharacter("Explorer", "OtherLeague");
            restoredApex.Enter("G3_11", 2);
            check(restoredApex.Next(here, [queenMark], []) == "t:" + queenMark.Key,
                "persistence: old idol does not cross leagues");

            var oldFight = Path.Combine(temporary, "old-fight");
            var fight = new CampaignGuide(oldFight);
            fight.SelectCharacter("Hunter", "League");
            fight.Enter("G4_2_2", 1);
            var fightFile = Directory.GetFiles(oldFight).Single();
            File.WriteAllText(fightFile, """
                {"character":"Hunter","league":"League","area":"G4_2_2","passed":["CaptainRothBoss"],"reached":["darkMists"]}
                """);
            var retryFight = new CampaignGuide(oldFight);
            retryFight.ProgressError = (_, error) => throw new InvalidDataException("Invalid legacy fixture", error);
            retryFight.SelectCharacter("Hunter", "League");
            retryFight.Enter("G4_2_2", 2);
            var demon = new Poe2Live.EntityDot(23, 0, here, default, default,
                "Metadata/Monsters/LeagueAffliction/JourneyEndAfflictionDemonBoss@47", 50, 100, true, 0, default, false);
            check(retryFight.Next(here, [], [demon]) == "e:23" && retryFight.Next(here, [], [demon]) == "e:23",
                "persistence: a legacy proximity mark does not hide a living Dark Mists boss");
            retryFight.Next(here, [], [demon with { HpCur=0 }]);
            var killed = new CampaignGuide(oldFight);
            killed.SelectCharacter("Hunter", "League");
            killed.Enter("G4_2_2", 3);
            check(killed.Next(here, [], [demon]) == null && killed.TravelCue()?.Label.Contains("Туджен")==true,
                "persistence: confirmed Dark Mists death survives restart");

            var sacrifice = new CampaignGuide(directory);
            sacrifice.SelectCharacter("Heart", "League");
            sacrifice.Enter("G3_16", 1);
            sacrifice.ObserveItems(["SacrificialHeart"]);
            sacrifice.ObserveItems(["AggoratDagger"]);
            var dagger = Tile("AggoratOuterArena_02", 300) with { CuratedName="Sacrificial Dagger (+2 Passive)" };
            var chambers = Tile("exit", 900) with { CuratedName="The Black Chambers" };
            sacrifice.ObserveItems(["SacrificialHeart", "AggoratDagger"]);
            check(sacrifice.Next(here, [dagger,chambers], []) == "t:"+dagger.Key &&
                sacrifice.ObjectiveText == "Положите сердце на алтарь", "Aggorat: both items ready for placement");
            sacrifice.ObserveItems(["AggoratDagger"]);
            check(sacrifice.Next(dagger.Center, [dagger,chambers], []) == "t:"+dagger.Key &&
                sacrifice.ObjectiveText == "Разрежьте сердце жертвенным кинжалом" && sacrifice.ItemHint == null &&
                !sacrifice.RewardObserved("sacrifice"), "Aggorat: placement leaves the cut pending");
            sacrifice = new CampaignGuide(directory);
            sacrifice.SelectCharacter("Heart", "League");
            sacrifice.Enter("G3_16", 1);
            sacrifice.ObserveItems(["AggoratDagger"]);
            check(sacrifice.Next(here, [dagger,chambers], []) == "t:"+dagger.Key &&
                sacrifice.ObjectiveText == "Разрежьте сердце жертвенным кинжалом", "Aggorat: restart between placement and cut");
            sacrifice.Next(here, [dagger,chambers], []);
            sacrifice.ObserveItems([]);
            var resumedHeart = new CampaignGuide(directory);
            resumedHeart.SelectCharacter("Heart", "League");
            resumedHeart.Enter("G3_16", 2);
            check(resumedHeart.Next(here, [dagger,chambers], []) == "t:"+chambers.Key,
                "persistence: an empty bag after both items retires the Aggorat direction across restarts");

            var invalidDirectory = Path.Combine(temporary, "invalid");
            var invalid = new CampaignGuide(invalidDirectory);
            invalid.SelectCharacter("Broken", "League");
            invalid.Enter("G6_1", 1);
            File.WriteAllText(Directory.GetFiles(invalidDirectory).Single(), "{broken");
            using var errors = new StringWriter();
            Console.SetError(errors);
            var corrupted = new CampaignGuide(invalidDirectory);
            corrupted.SelectCharacter("Broken", "League");
            corrupted.Enter("G6_1", 1);
            check(corrupted.Next(here, dreams, []) == "t:" + dreams[0].Key &&
                  errors.ToString().Contains("Campaign progress load failed:"),
                "persistence: corrupt JSON reports its error and keeps directions usable");

            var blockedPath = Path.Combine(temporary, "regular-file");
            File.WriteAllText(blockedPath, "cannot be a directory");
            var unwritable = new CampaignGuide(blockedPath);
            unwritable.SelectCharacter("Blocked", "League");
            unwritable.Enter("G6_1", 1);
            check(unwritable.Next(here, dreams, []) == "t:" + dreams[0].Key &&
                  errors.ToString().Contains("Campaign progress save failed:"),
                "persistence: save failure reports the OS error without stopping directions");
            File.Delete(blockedPath);
            unwritable.Next(here, dreams, []);
            check(Directory.GetFiles(blockedPath, "*.json").Length == 1,
                "persistence: unchanged progress saves after the filesystem error clears");

            var lockedDirectory = Path.Combine(temporary, "locked");
            var locked = new CampaignGuide(lockedDirectory);
            locked.SelectCharacter("Locked", "League");
            locked.Enter("G6_1", 1);
            locked.Next(here, dreams, []);
            var lockedFile = Directory.GetFiles(lockedDirectory).Single();
            var original = File.ReadAllText(lockedFile);
            using (var handle = File.Open(lockedFile, FileMode.Open, FileAccess.Read, FileShare.None))
                locked.SetProgress("asala", true);
            check(File.ReadAllText(lockedFile) == original,
                "persistence: failed replacement preserves the previous save");
            locked.Next(here, dreams, []);
            var unlockedRestart = new CampaignGuide(lockedDirectory);
            unlockedRestart.SelectCharacter("Locked", "League");
            unlockedRestart.Enter("G6_1", 2);
            check(unlockedRestart.Next(here, dreams, []) == "t:" + dreams[1].Key,
                "persistence: replacement succeeds after a transient sharing violation");
            using (var handle = File.Open(lockedFile, FileMode.Open, FileAccess.Read, FileShare.None))
                locked.SetProgress("asala", false);
            locked.SelectCharacter("Visitor", "League");
            locked.SelectCharacter("Locked", "League");
            locked.Enter("G6_1", 3);
            check(locked.Next(here, dreams, []) == "t:" + dreams[0].Key,
                "persistence: character switch saves outstanding changes before replacing memory");
            foreach (var zone in new[] { "G1_5", "G2_4_2", "G3_5", "G4_3_1", "G5_13", "G6_2" })
            {
                var city = zone[..3] + "town";
                var sale = Forest(zone, 101, zone);
                if (zone == "G1_5")
                {
                    sale.ObserveItems(["RunedArtifact1", "RunedArtifact2"]);
                    check(sale.Next(here, [], []) == null && sale.SearchHint?.Contains("3 руны") == true,
                        "town: two runes still require the third obelisk");
                    check(sale.Next(here, [], [Dot("QuestChestBase", 30, 430)]) == "e:30" &&
                        sale.SearchHint == null, "town: Red Vale switches from caption to measured goal");
                }
                sale.Enter(city, 102);
                var tp = Dot("MultiplexPortal", 40, 100);
                var wp = Dot(zone[1] == '3' ? "WaypointTimePresent" : "Waypoint", 41, 420);
                sale.Next(here, [], []);
                sale.Next(tp.Grid, [], [tp, wp]);
                var restartSale = Forest(city, 102, zone);
                var vendor = new V(400, 100);
                check(restartSale.Next(vendor, [], [tp, wp]) == "e:40" &&
                    restartSale.ObjectiveKey == "returnPortal" && restartSale.TravelCue() == null,
                    "town: " + zone + " resumes via arrival portal after cold restart");
                check(restartSale.Next(vendor, [], [wp]) == "e:40",
                    "town: " + zone + " distant vendor does not retire unloaded portal");
                check(restartSale.Next(new V(145, 100), [], [wp]) == "e:41" && restartSale.TravelCue()?.Area == zone,
                    "town: " + zone + " expired portal uses direct waypoint and matching menu node");
                var noPortal = new CampaignGuide();
                noPortal.Enter(zone, 13);
                noPortal.Enter(city, 11);
                check(noPortal.Next(here, [], [wp, Dot("AreaTransition_Animate", 42, 110)]) == "e:41" &&
                    noPortal.TravelCue()?.Area == zone, "town: " + zone + " direct waypoint before walking");
            }
            var trialEnd = Forest("Sanctum_1_Foyer_3", 1, "AfterTrial");
            trialEnd.Enter("G2_13", 2);
            trialEnd.Enter("G2_town", 3);
            var arrival = Dot("MultiplexPortal", 60, 100);
            trialEnd.Next(here, [], [arrival]);
            check(trialEnd.Next(new V(200,100), [], [arrival]) == null && trialEnd.ObjectiveKey != "returnPortal",
                "town: finished ascension does not send the player back to the trial");
            var church = Forest("G4_8a", 12, "Church");
            var lorandis = Dot("ClericArastas", 44, 99);
            var frontDoor = Dot("ChurchFrontDoor", 46, 140);
            var rearDoor = Dot("ChurchBackDoor", 47, 374) with { Grid = new(374,1045) };
            check(church.Next(here,[],[rearDoor])=="church:approach" &&
                church.StaticTarget("church:approach")==new V(370,863),"Arastas: recorded approach from the ship");
            church.ObserveQuestStep("The Search","Ask someone about the Weapon");
            check(church.Next(here,[],[lorandis,frontDoor])=="e:44" &&
                church.Next(here,[],[frontDoor])=="e:44" && church.ObjectiveKey=="arastasCleric",
                "Arastas: reaching the cleric cannot skip his dialogue");
            church.ObserveQuestStep("Поиски","Следуйте за проповедником");
            check(church.Next(here,[],[lorandis,frontDoor])=="church:inside" && church.ObjectiveKey=="churchDoor",
                "Arastas: church after dialogue");
            var afterChurch = Forest("G4_town", 13, "Church");
            afterChurch.Next(here, [], [arrival]);
            check(afterChurch.Next(new V(200,100), [], [arrival]) == null && afterChurch.ObjectiveKey != "returnPortal",
                "town: Arastas keeps its onward leg when restarted before town entry");
            var churchBattle = Forest("G4_8b",14,"Church");
            var arenaTorvian = Tile("TwilightArena",500) with { CuratedName="Boss" };
            var arastasMarks = new[]{arenaTorvian,Tile("TwilightExit_03",700)};
            var fieldDoor = Dot("ChurchForceFieldDoor",48,155);
            var segment = Dot("TwilightOrderBarrierSegment@52",49,180) with { CanTarget=true };
            var attacker = Dot("TwilightOrderOfficer_ChurchAmbush@52",50,185) with { HpCur=25,HpMax=30 };
            check(churchBattle.WantsEntity(segment.Metadata) && churchBattle.WantsEntity(attacker.Metadata) &&
                churchBattle.Next(here,arastasMarks,[Dot("TwilightOrderIsland",51,240),frontDoor])=="church:inside",
                "Arastas: enter church before arena after town");
            churchBattle.ObserveQuestStep("The Search","Investigate the commotion outside the church.");
            check(churchBattle.Next(here,arastasMarks,[frontDoor,fieldDoor])=="e:48" && churchBattle.ObjectiveKey=="churchOutside",
                "Arastas: investigate outside");
            churchBattle.ObserveQuestStep("Поиски","Уничтожьте силовое поле");
            check(churchBattle.Next(here,arastasMarks,[attacker,segment])=="e:49" && churchBattle.ObjectiveKey=="churchField",
                "Arastas: break the barrier before ambush");
            churchBattle.ObserveQuestStep("The Search","Survive the ambush");
            churchBattle = Forest("G4_8b",14,"Church");
            check(churchBattle.Next(here,arastasMarks,[attacker,segment])=="e:50" &&
                churchBattle.Next(here,arastasMarks,[])==null && churchBattle.ObjectiveText=="Отбейте засаду",
                "Arastas: restart and blank frame keep ambush");
            churchBattle.ObserveQuestStep("Поиски","Найдите способ перековать Оружие");
            check(churchBattle.Next(here,arastasMarks,[])=="t:"+arenaTorvian.Key &&
                churchBattle.Next(arenaTorvian.Center,arastasMarks,[])=="t:"+arenaTorvian.Key,
                "Arastas: reaching Torvian does not prove death");
            churchBattle.ObserveQuestStep("The Search","Enter the Excavation");
            check(churchBattle.Next(here,arastasMarks,[])=="t:"+arastasMarks[1].Key,"Arastas: exit after Torvian");
            var digTile = Tile("TwilightExit_03",2093) with {Center=new(2093,1265)};
            var torvianGate = Dot("AreaTransition_Animate",71,2087) with {Grid=new(2087,1124)};
            var digGate = torvianGate with {Id=72,Grid=new(2097,1300)};
            var priorGate = torvianGate with {Id=73,Grid=new(2070,931)};
            var torvianStart = new V(2103,1025);
            check(churchBattle.WantsEntity(digGate.Metadata) &&
                churchBattle.Next(torvianStart,[digTile],[priorGate,torvianGate])=="t:"+digTile.Key &&
                churchBattle.Next(torvianStart,[digTile],[torvianGate,digGate,priorGate])=="e:72" &&
                churchBattle.Next(torvianStart,[digTile],[])=="e:72" &&
                churchBattle.StaticTarget("e:72")==digGate.Grid,"Arastas: recorded excavation gate beats both arena transitions");
            var tileGuide = Forest("G5_9",101,"TileExit");
            var estatesTile = Tile("EstatesEntrance_01",320) with {Footprint=new(280,70,100,65)};
            var estatesExit = Dot("AreaTransition_Animate",77,356);
            check(tileGuide.Next(here,[estatesTile],[Dot("AreaTransition_Animate",76,265)])=="t:"+estatesTile.Key &&
                tileGuide.Next(here,[estatesTile],[estatesExit])=="e:77" &&
                tileGuide.Next(here,[estatesTile],[])=="e:77","tile approach: refine only within destination footprint");
            var noTracker = Forest("G4_8b",15,"NoChurchTracker");
            check(noTracker.Next(here,arastasMarks,[segment,attacker])=="e:49" &&
                noTracker.Next(here,arastasMarks,[attacker])=="e:50" &&
                noTracker.Next(here,arastasMarks,[])==null &&
                noTracker.Next(here,arastasMarks,[attacker with {HpCur=0}])=="t:"+arenaTorvian.Key &&
                noTracker.Next(here,arastasMarks,[attacker])=="e:50","Arastas: without tracker another wave resumes combat");
            var torvian = Dot("TwilightOrderGuardBoss@52",52,120) with {HpCur=50,HpMax=100};
            check(noTracker.Next(here,arastasMarks,[torvian])=="e:52" &&
                noTracker.Next(here,arastasMarks,[torvian with {HpCur=0}])=="t:"+arastasMarks[1].Key,
                "Arastas: Torvian death exposes excavation without tracker");
            var nave = Forest("G4_8b",16,"ChurchNave");
            var priest = Dot("TwilightOrderIsland",61,382) with {Grid=new(382,1131), CanTarget=true};
            var entrance = frontDoor with {Grid=new(370,1139)};
            var rear = rearDoor with {Grid=new(374,1321)};
            var gate = fieldDoor with {Grid=new(375,1123)};
            var churchGuard = attacker with {Grid=new(408,1080)};
            var shield = segment with {Grid=new(391,1107)};
            check(nave.Next(priest.Grid,[],[priest,entrance,rear,gate])=="e:61" &&
                nave.Next(priest.Grid,[],[priest with {CanTarget=false},entrance,rear,gate])=="church:inside" &&
                nave.StaticTarget("church:inside") is {Y: >1240 and <1300} && nave.ObjectiveText=="Войдите в церковь",
                "Arastas: dialogue directs through the threshold into the nave");
            check(nave.Next(new V(367,1155),[],[])=="church:inside" &&
                nave.Next(new V(349,1255),[],[churchGuard,shield])=="church:outside" &&
                nave.StaticTarget("church:outside")==gate.Grid && nave.ObjectiveText=="Выйдите из церкви" &&
                nave.Next(new V(363,1192),[],[])=="church:outside",
                "Arastas: guards reverse the route before combat even on missing frames");
            check(nave.Next(new V(378,1124),[],[churchGuard,shield])=="e:49" &&
                nave.Next(new V(381,1109),[],[churchGuard])=="e:50","Arastas: barrier and guards outside");
            nave.ObserveQuestStep("The Search","Destroy the forcefield");
            check(nave.Next(new V(378,1124),[],[churchGuard,shield])=="e:49","Arastas: field tracker overrides stale ambush");
            var town = new CampaignGuide(temporary);
            town.SelectCharacter("Town", "League");
            town.Enter("G1_5", 1);
            town.SetProgress("rust", true);
            town.Enter("G1_town", 2);
            static Poe2Live.EntityDot Person(string name, uint id, int x) =>
                new(id,0,new(x,100),default,default,"Metadata/NPC/"+name,0,0,true,0,default,false);
            var smith = Person("Renly", 12, 150);
            check(town.Next(smith.Grid, [], [smith, Person("Una", 13, 300)]) == "e:13",
                "town: advance from Renly to Una");
            var restart = new CampaignGuide(temporary);
            restart.SelectCharacter("Town", "League");
            restart.Enter("G1_town", 4);
            check(restart.Next(new(50,100), [], [Person("Renly", 24, 150), Person("Una", 25, 300)]) == "e:25",
                "town: resume Una after cold restart with new entity ids");
            town.Enter("G3_10", 11);
            var door = Person("DoorUltimatum", 19, 300);
            var trial = new CampaignGuide(temporary);
            trial.SelectCharacter("Town", "League");
            foreach (uint sequence in new uint[]{11,12})
            {
                trial.Enter("G3_10",sequence);
                check(trial.Next(here,[],[door])==null && trial.ObjectiveText==null && trial.InTrial,
                    "trial: relog or new instance stays silent");
            }
            trial.Enter("G1_town",4);
            check(!trial.InTrial && trial.Next(new(50,100),[],[Person("Renly",24,150),Person("Una",25,300)])=="e:25",
                "trial: preserve prior campaign leg across restart");
            CampaignGuide Prison()
            {
                var guide = new CampaignGuide(temporary);
                guide.SelectCharacter("Prison", "League");
                guide.Enter("G4_5_1", 175);
                return guide;
            }
            var prison = Prison();
            var stairs = Tile("stairs", 800) with { CuratedName = "Dungeon entrance down" };
            var statue = Person("GoddessOfJusticeUI", 114, 480);
            check(prison.Next(here, [stairs], []) == "t:" + stairs.Key, "IV: prison before finding the key");
            prison.ObserveItems(["PrisonKey"]);
            check(prison.Next(here, [stairs], [Person("JusticeDoorLocked", 1110, 330)]) == "e:1110",
                "IV: held key preempts the descent");
            var unlocked = Prison();
            unlocked.ObserveItems([]);
            check(unlocked.Next(here, [stairs], [statue]) == "e:114",
                "IV: key left the bag across restart, approach the observed statue");
            var resumedPrison = Prison();
            var rebound = statue with { Id = 214 };
            check(resumedPrison.Next(here, [stairs], [rebound]) == "e:214" &&
                resumedPrison.Next(statue.Grid, [stairs], [rebound]) == "t:" + stairs.Key,
                "IV: rebind the statue after restart, then resume the descent");
            var returned = Prison();
            check(returned.Next(here, [stairs], [statue]) == "t:" + stairs.Key,
                "IV: no repeated chapel from a historical key");
            var pending = new CampaignGuide(temporary);
            pending.SelectCharacter("Pickup", "League");
            pending.Enter("G2_5_2", 87);
            var drop = Person("item", 91, 500) with { Metadata = "Metadata/Items/QuestItems/Gallows/Act2/MedallionHyenaClan" };
            check(pending.Next(here, [], [drop]) == "e:91", "II: select a visible relic");
            var resumedPickup = new CampaignGuide(temporary);
            resumedPickup.SelectCharacter("Pickup", "League");
            resumedPickup.Enter("G2_5_2", 87);
            check(resumedPickup.Next(here, [], []) == null &&
                resumedPickup.Next(here, [], [drop with { Id = 92 }]) == "e:92",
                "II: no saved ground coordinates, rebind only from a new observation");
            var tracked = new CampaignGuide(temporary);
            tracked.SelectCharacter("Tracker", "League");
            tracked.Enter("G1_town", 1);
            var una = Person("Una", 27, 350);
            tracked.ObserveQuestStep("The Lost Lute", "Find Una's Lute");
            check(tracked.Next(here, [], [una]) != "e:27", "tracker: a quest name cannot imply a return");
            tracked.ObserveQuestStep("The Lost Lute", "Return Una's Lute to her");
            check(tracked.Next(here, [], [una]) == "e:27" && !tracked.RewardObserved("una"),
                "tracker: a recorded return directs to Una without claiming a reward");
            tracked = new CampaignGuide(temporary);
            tracked.SelectCharacter("Tracker", "League");
            tracked.Enter("G1_town", 2);
            check(tracked.Next(here, [], [una with { Id = 28 }]) == "e:28",
                "tracker: return rebinds after restart without the tracker");
            tracked.ObserveQuestStep("Finding the Forge", "Bring the tools back to Renly");
            check(tracked.Next(una.Grid, [], [una with { Id = 28 }, smith]) == "e:12", "tracker: tools return to Renly");
            tracked.Enter("G4_town", 3);
            tracked.ObserveQuestStep("Tribal Medicine", "Find a use for the Shark Fin");
            check(tracked.Next(here, [], [Person("KaruiMedicineWomanKingsmarch", 29, 300)]) != "e:29",
                "tracker: fin alone cannot unlock the Kingsmarch exchange");
            tracked.SetProgress("tribe",true);
            check(tracked.Next(here, [], [Person("KaruiMedicineWomanKingsmarch", 29, 300)]) == "e:29",
                "tracker: fin return to Kaimana");

            const string forgePath = "Metadata/Terrain/Woods/Village/Blacksmith.tdt";
            var workshop = new Poe2Live.Landmark("Blacksmith", forgePath, new(1058, 1541), 225,
                CustomLandmarkData.TryMatch("G1_13_2", forgePath));
            var block = new Poe2Live.Landmark("VillageArena_02", "VillageArena_02.tdt", new(1000, 2260), 30,
                "Executioner's Block");
            var smithingTools = Dot("CraftingBenchTools", 101, 1058) with
            {
                Metadata = "Metadata/Items/QuestItems/Gallows/CraftingBenchTools", Grid = new(1015, 1473)
            };
            var village = Forest("G1_13_2", 12, "Forge");
            check(village.Next(block.Center, [block], []) == null &&
                village.ObjectiveText?.Contains("мастерскую Ренли") == true,
                "forge: missing workshop shows a search hint instead of leading to the boss");
            check(village.Next(block.Center, [block, workshop], []) == "t:" + workshop.Key &&
                village.Next(workshop.Center, [block, workshop], []) == "t:" + workshop.Key,
                "forge: match the recorded workshop and keep it when approached");
            village = Forest("G1_13_2", 12, "Forge");
            check(village.Next(workshop.Center, [block, workshop], [smithingTools]) == "e:101",
                "forge: restart keeps the tools ahead of the arena and prefers the actual item");
            village.ObserveItems(["CraftingBenchTools"]);
            check(village.Next(workshop.Center, [block, workshop], [smithingTools]) == "t:" + block.Key,
                "forge: after pickup continue to the arena even if the old drop is still visible");
            village = Forest("G1_13_2", 13, "Forge");
            check(village.Next(workshop.Center, [block, workshop], []) == "t:" + block.Key,
                "forge: saved pickup restores the arena without the tracker");
            var trackedForge = Forest("G1_13_2", 14, "TrackedForge");
            trackedForge.ObserveQuestStep("Finding the Forge", "Bring the tools back to Renly");
            check(trackedForge.Next(workshop.Center, [block, workshop], [smithingTools]) == "t:" + block.Key,
                "forge: the confirmed return step also advances the village route");

            var executioner = Dot("GuillotineExecutioner", 1047, 1042) with
            {
                Metadata = "Metadata/Monsters/GuillotineExecutioner/GuillotineExecutioner@13",
                Grid = new(1042, 2423), HpCur = 3000, HpMax = 5597
            };
            var lever = Dot("TortureDevice", 1015, 970) with { Grid = new(970, 2500) };
            var prisoner = Dot("ExecutionerFemaleNPC", 1014, 979) with { Grid = new(979, 2496), CanTarget = false };
            var arenaGate = Dot("AreaTransition_Animate", 181, 1000) with { Grid = new(1000, 2196) };
            var manorGate = arenaGate with { Id = 167, Grid = new(1000, 2520) };
            var atArena = new V(1000, 2435);
            check(village.Next(atArena, [block], [executioner, lever, prisoner, arenaGate]) == "e:1047",
                "Executioner: the captive and device can load before the boss is dead");
            check(village.Next(atArena, [block], [executioner with { HpCur = 0 }, lever, prisoner, arenaGate]) == "e:1015" &&
                village.ObjectiveKey == "freeLeitis", "Executioner: death immediately switches the route to the lever");
            village = Forest("G1_13_2", 13, "Forge");
            check(village.Next(atArena, [block], []) == null && village.ObjectiveText?.Contains("рычаг") == true,
                "Executioner: a restart with no objects retains the lever objective and clears stale coordinates");
            check(village.Next(lever.Grid, [block], [lever with { Id = 21 }, prisoner]) == "e:21",
                "Executioner: rebind the lever after a restart; reaching it is not a rescue");
            check(village.Next(lever.Grid, [block], [prisoner with { CanTarget = true }, arenaGate, manorGate]) == "e:1014",
                "Executioner: targetable Leitis advances from the lever to the conversation");
            check(village.Next(lever.Grid, [block], [prisoner, arenaGate, manorGate]) == "e:167",
                "Executioner: continue to the manor exit next to the rescued prisoner");
            village = Forest("G1_13_2", 14, "Forge");
            check(village.Next(lever.Grid, [block], [prisoner, arenaGate]) == null &&
                village.Next(lever.Grid, [block], [prisoner, arenaGate, manorGate]) == "e:167",
                "Executioner: saved rescue survives relog and never targets the entrance gate");
            var trackerRescue = Forest("G1_13_2", 15, "TrackerRescue");
            trackerRescue.ObserveQuestStep("The Trail of Corruption", "Free the Prisoner");
            check(trackerRescue.Next(atArena, [block], [lever]) == "e:1015",
                "Executioner: exact post-boss tracker step recovers the missed death");

            var logPath = Path.Combine(temporary, "Client.txt");
            const string firstGrant = ": You have received 2 Passive Skill Points.";
            const string secondGrant = ": You have received 2 Weapon Set Passive Skill Points.";
            const string cedrus = "Cedrus: Oh, how I've missed you, Veronica...";
            static string Line(string message, int seconds = 48, int pid = 123) =>
                $"2026/12/17 04:43:{seconds:00} 1000 1234 [INFO Client {pid}] {message}\r\n";
            var pair = Line(firstGrant) + Line(secondGrant);
            var evidence = new CampaignGrantLog(logPath, 123);
            var reward = new CampaignGuide(temporary);
            reward.SelectCharacter("Grants", "League");
            reward.Enter("G5_3_1", 1);
            reward.Enter("G5_6", 2);
            reward.Enter("G5_town", 3);
            File.WriteAllText(logPath, Line(cedrus, 22) + pair);
            evidence.Poll(reward, 0);
            long now = 0;
            void Append(string data)
            {
                File.AppendAllText(logPath, data);
                evidence.Poll(reward, now += 500);
            }
            Append(Line(cedrus, 22) + Line(firstGrant, pid: 321) + Line(secondGrant, pid: 321) +
                Line("Player: " + firstGrant) + Line(secondGrant) + Line(firstGrant, 47) + Line(secondGrant));
            check(!reward.RewardObserved("veronica"), "grant: skip history, chat, another PID and unpaired messages");
            evidence.Reset(reward);
            Append("");
            Append(pair);
            check(!reward.RewardObserved("veronica"), "grant: no dialogue across session reset");
            Append(Line(cedrus, 22) + pair.TrimEnd());
            check(!reward.RewardObserved("veronica"), "grant: wait for the full second line");
            Append("\r\n");
            check(reward.RewardObserved("veronica") && !reward.RewardObserved("vial"),
                "V: Cedrus pair is independent of the life vial");
            reward = new CampaignGuide(temporary);
            reward.SelectCharacter("Grants", "League");
            reward.Enter("G5_town", 4);
            reward.Next(here, [], [Person("CedrusTown", 31, 300)]);
            check(reward.RewardObserved("veronica") && reward.ObjectiveText?.Contains("+5% HP") == true &&
                !reward.ObjectiveText.Contains("Cedrus"), "V: restart retains only the outstanding vial reminder");
            reward.SelectCharacter("Grants", "Other");
            check(!reward.RewardObserved("veronica"), "grant: league isolation");
            reward.SelectCharacter("Other", "League");
            check(!reward.RewardObserved("veronica"), "grant: character isolation");

            foreach (var (area, item, key) in new[]
            {
                ("G1_town", "Lute", "una"), ("G1_11", "CrowbellSkillBook", "crowbell"),
                ("G2_4_1", "SerpentClanCasterBossDrop", "kabala"), ("G3_3", "QuadrillaSkillBook", "silver"),
                ("G3_16", "AggoratDagger", "sacrifice"), ("G4_town", "BlindBeastSkillBook", "tujen"),
                ("G5_4", "DwarvenPipeBossSkillBook", "armando"),
                ("G2_town", "FinalLetterSkillBook", "shambrin")
            })
            {
                reward.Enter(area, 5);
                evidence.Reset(reward);
                Append("");
                if (key == "sacrifice") reward.ObserveItems(["SacrificialHeart"]);
                reward.ObserveItems([item]);
                if (key == "kabala") Append(pair);
                check(!reward.RewardObserved(key), "grant: item alone cannot prove " + key);
                reward.ObserveItems([]);
                if (key != "kabala")
                {
                    check(!reward.RewardObserved(key), "grant: missing item cannot prove " + key);
                    Append(pair);
                }
                check(reward.RewardObserved(key), "grant: item and two messages for " + key);
            }
            reward.Enter("G6_6_2", 6);
            reward.Enter("G_Endgame_Town", 7);
            evidence.Reset(reward);
            Append("");
            Append(Line("Doryani: Let us speak. There is no time to waste.", 42) + pair);
            check(reward.RewardObserved("finalBook"), "VI: final dialogue and paired grant");
            reward = new CampaignGuide();
            reward.Enter("G_Endgame_Town", 7);
            evidence.Reset(reward);
            Append("");
            reward.ObserveItems(["BeastKilledSkillBook"]);
            reward.ObserveItems([]);
            Append(pair);
            check(reward.RewardObserved("finalBook"), "VI: final book consumption with paired grant");
            check(!Directory.EnumerateFiles(temporary, "*.tmp", SearchOption.AllDirectories).Any(),
                "persistence: atomic writes leave no temporary files");
        }
        finally
        {
            Console.SetError(errorOutput);
            Directory.Delete(temporary, recursive: true);
        }
    }
}
