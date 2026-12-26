using POE2Radar.Core.Game;
using V = System.Numerics.Vector2;

internal static class TrackerChecks
{
    internal static void Run(Action<bool, string> check)
    {
        const string trail = "The Trail of Corruption", supply = "Restoring the Supply",
            edge = "The Edge of Oblivion", siege = "The Siege of Oriath", vaal = "Legacy of the Vaal";
        static Poe2Live.Landmark Tile(string key, int x = 440) =>
            new(key, "Metadata/Terrain/" + key + ".tdt", new V(x, 100), 1, key);
        static Poe2Live.EntityDot Dot(string name, uint id = 31, int x = 300) =>
            new(id, 0, new V(x, 100), default, default, "Metadata/Misc/" + name, 0, 0, true, 0, default, false);
        var here = new V(100, 100);
        var folder = Directory.CreateTempSubdirectory("tracker-tests-");
        try
        {
            CampaignGuide Load(string name, string area, uint instance = 1)
            {
                var g = new CampaignGuide(folder.FullName);
                g.SelectCharacter(name, "League");
                g.Enter(area, instance);
                return g;
            }
            foreach (var (id, area, quest, old, objective, key, npc) in new[]
            {
                ("Q047", "G2_10_2", trail, "Munitions Bunker", "Talk to the Defector", "freeRisu", "Risu"),
                ("Q075", "G2_9_2", trail, "Arena", "Speak to Asala", "afterTorGul", ""),
                ("Q078", "G2_12", trail, "DreadnoughtArena_03", "Speak to the Hooded One in the Shrine to the Northwest", "afterJamanra", ""),
                ("Q100", "G3_12", vaal, "ZigguratArena_Flip", "Ride the Elevator", "elevator", ""),
                ("Q103", "G3_17", vaal, "Arena", "Speak to Doryani in Ziggurat Encampment", "returnDoryani", ""),
                ("Q120", "G4_10", "The Search", "Boss", "Enter the Excavated Site", "excavatedSite", "PrecursorEntranceDoor"),
                ("Q124", "G5_1", siege, "Boss_Arena_01", "Enter the Hideaway", "enterHideaway", ""),
                ("Q144", "G5_16", siege, "OriathSquare_Arena", "Witness Oriana and the Beast", "witnessOriana", ""),
                ("Q152", "G6_6_2", edge, "Nexus_BeastArena_01", "Speak to Doryani", "beastDoryani", "DoryaniEndgameTransition")
            })
            {
                var g = Load(id, area);
                var tile = Tile(old);
                g.ObserveQuestStep("Unrelated", objective);
                var before = g.Next(here, [tile], []);
                check(area == "G5_1" ? before == null && g.ObjectiveKey=="freeCedrus" : before == "t:" + tile.Key,
                    id + " wrong title ignored");
                g.ObserveQuestStep(quest, objective);
                check(g.Next(here, [tile], []) == null && g.ObjectiveKey == key && g.ObjectiveText?.Length > 0,
                    id + " tracker retires arena without seeing death");
                var restarted = Load(id, area, 2);
                check(restarted.Next(tile.Center, [tile], []) == null && restarted.ObjectiveKey == key,
                    id + " restart retains instruction, no stale coordinates");
                if (npc != "")
                    check(restarted.WantsEntity(Dot(npc).Metadata) && restarted.Next(here, [tile], [Dot(npc)]) == "e:31",
                        id + " target observed after reload");
            }
            var mine = Load("risu", "G2_10_2");
            var cage = Dot("RisuCage", 38, 390) with {CanTarget=true};
            var risu = Dot("Risu", 39, 389) with {CanTarget=false};
            var rudja = Dot("RudjaDreadEngineer@18", 40) with {HpMax=100, HpCur=20};
            var bunker = Tile("Munitions Bunker");
            check(mine.WantsEntity(cage.Metadata) && mine.WantsEntity(risu.Metadata) &&
                mine.Next(here,[bunker],[rudja,cage,risu])=="t:"+bunker.Key, "II captive does not skip Rudja");
            check(mine.Next(here,[bunker],[rudja with {HpCur=0},cage,risu])=="e:38" &&
                mine.TravelCue()==null, "II death with no tracker leads to cage, never to town");
            mine = Load("risu","G2_10_2",2);
            check(mine.Next(here,[],[])==null && mine.TravelCue()==null && mine.ObjectiveKey=="freeRisu",
                "II reload without visible prisoner retains rescue");
            mine.ObserveQuestStep(trail,"Question the Faridun Defector");
            check(mine.Next(here,[],[risu,cage])=="e:38" && mine.ObjectiveText!.Contains("клетку"),
                "II live tracker and closed cage");
            check(mine.Next(here,[],[risu with {CanTarget=true},cage with {CanTarget=false}])=="e:39" &&
                mine.ObjectiveText!.Contains("Поговорите") && mine.TravelCue()==null, "II free prisoner before return");
            mine.ObserveQuestStep(trail,"Return to the Caravan with the Defector");
            mine = Load("risu","G2_10_2",3);
            mine.ObserveQuestStep(trail,"Question the Faridun Defector");
            check(mine.Next(here,[],[risu,cage])==null && mine.TravelCue() is {Area:null} &&
                mine.ObjectiveKey=="returnRisu", "II confirmed return survives restart and stale cage");
            (ushort Id, string InternalId, bool Active)[] observed =
            [
                (34570, "QuestFlagRewardPassiveCroneDropUsed", true),
                (46213, "QuestFlagRewardPassiveSpiritDraught1Used", true),
                (17386, "QuestFlagRewardPassiveManorGargoyleUsed", true),
                (22820, "QuestFlagRewardPassiveMedallion", true),
                (49308, "QuestFlagRewardPassiveKinarhaShrineActivated", true),
                (52660, "QuestFlagRewardPassiveSnakeLadyPotion_", false),
                (49123, "QuestFlagRewardPassiveSoulCoreConsumableUsed", false),
                (14354, "QuestFlagRewardPassiveSpiritDraught2Used", false),
                (61963, "QuestFlagRewardPassiveAct4Totem", false),
                (9654, "QuestFlagRewardPassiveNavaliCorpseActivated", false),
                (30762, "QuestFlagRewardPassiveTattoo1_", false),
                (61559, "QuestFlagRewardPassiveTattoo2", false),
                (7855, "QuestFlagRewardPassiveTattoo3", false),
                (64768, "QuestFlagRewardPassiveJusticeScaleActive", false),
                (48343, "QuestFlagRewardPassiveWaterWheelVial-TitansHeadUsed", false),
                (55625, "QuestFlagRewardPassiveGemcrustSkullUsed", false),
                (44745, "QuestFlagRewardPassiveLogbookQuestRune2Used_", false),
                (7753, "QuestFlagRewardPassiveLogbookQuestRune3Used", false),
                (57906, "QuestFlagRewardPassiveLogbookQuestRune4Used__", false),
            ];
            var harbour = Load("harbour-landing","G5_1");
            var ledge = Tile("CedrusLedgeFeature_01",2542) with { Footprint = new(2484,966,138,138) };
            var odygArena = Tile("Boss_Arena_01",920) with { Center=new(920,2058.5f) };
            var stranded = Dot("Cedrus@54",1489) with { Metadata="Metadata/Monsters/NPC/Cedrus/Cedrus@54", Grid=new(2685,908) };
            check(harbour.UsesEntities && harbour.WantsEntity(stranded.Metadata) && harbour.WantsTile(ledge.Path) &&
                harbour.Next(here,[odygArena,ledge],[]) is { } shore && harbour.StaticTarget(shore)==new V(2685.5f,908.5f) &&
                harbour.ObjectiveText=="Освободите Седруса", "V harbour landing routes to Cedrus before Odyg");
            harbour.ObserveQuestStep(siege,"Free the Stranded Man");
            check(harbour.Next(here,[odygArena,ledge],[stranded])=="e:1489" &&
                harbour.Next(stranded.Grid,[odygArena],[])=="e:1489" && harbour.ObjectiveKey=="freeCedrus",
                "V Cedrus approach is not a rescue and survives missing frames");
            harbour.ObserveQuestStep("Осада Ориата","Поговорите с Седрусом");
            check(harbour.Next(here,[odygArena],[])=="e:1489" && harbour.ObjectiveText=="Поговорите с Седрусом",
                "V talk to Cedrus after rescue");
            harbour = Load("harbour-landing","G5_1",2);
            check(harbour.Next(here,[odygArena,ledge],[stranded with {Id=567}])=="e:567" &&
                harbour.ObjectiveKey=="talkCedrus","V Cedrus relog binds a fresh NPC");
            harbour.ObserveQuestStep(siege,"Reach Cedrus' Hideaway");
            check(harbour.Next(here,[odygArena,ledge],[stranded])=="t:"+odygArena.Key &&
                harbour.ObjectiveKey=="reachHideaway","V approach hideaway only after Cedrus");
            harbour.ObserveQuestStep(siege,"Defeat Odyg, the Watch Sergeant");
            check(harbour.Next(here,[odygArena],[stranded])=="t:"+odygArena.Key &&
                harbour.ObjectiveText=="Победите Одига","V Odyg has an action instead of a tile name");
            var odyg = Dot("HarbourGuardBoss@54",54) with { HpMax=256998, HpCur=800, Grid=new(851.5f,2019.5f) };
            var lowerExit = Tile("Town_Exit_Lower_02") with { Footprint = new(966,2277,276,414) };
            var hideawayDoor = Dot("AreaTransition_Animate",64) with { Grid=new(1007,2525), CanTarget=true };
            check(harbour.WantsEntity(odyg.Metadata) && harbour.WantsTile(lowerExit.Path) &&
                harbour.Next(here,[odygArena,lowerExit],[odyg,hideawayDoor])=="e:54" &&
                harbour.Next(here,[odygArena],[odyg with {Grid=new(833,1999)}])=="e:54" &&
                harbour.Next(here,[odygArena],[])=="e:54" && harbour.StaticTarget("e:54")==new V(833,1999),
                "V follow moving Odyg across missing frames before the exit");
            harbour.ObserveQuestStep("Осада Ориата","Доберитесь до Укрытия Седруса");
            check(harbour.Next(here,[odygArena,lowerExit],[])=="e:64" && harbour.ObjectiveKey=="afterOdyg",
                "V repeated hideaway tracker after Odyg resumes navigation");
            harbour = Load("harbour-landing","G5_1",3);
            check(harbour.Next(here,[odygArena,lowerExit],[])=="harbour/hideaway" &&
                harbour.StaticTarget("harbour/hideaway")==new V(1006.5f,2525.5f),"V hideaway approach on relog");
            harbour.ObserveQuestStep(siege,"Enter the Hideaway");
            check(harbour.Next(here,[odygArena],[stranded])==null && harbour.ObjectiveKey=="enterHideaway",
                "V hideaway supersedes Odyg and Cedrus");
            check(harbour.Next(here,[odygArena],[hideawayDoor])=="e:64","V actual hideaway transition on entry step");
            var harbourKill = Load("harbour-kill","G5_1");
            harbourKill.ObserveQuestStep(siege,"Reach Cedrus' Hideaway");
            check(harbourKill.Next(here,[odygArena],[odyg])=="e:54" &&
                harbourKill.Next(here,[odygArena,lowerExit],[odyg with { HpCur=0 }])=="harbour/hideaway" &&
                harbourKill.Next(here,[odygArena,lowerExit],[hideawayDoor])=="e:64","V Odyg death leads directly to hideaway");
            var oriath = Load("oriath-route","G5_town");
            var intro = Dot("CedrusTownIntro",29) with {Grid=new(379.5f,304.5f)};
            var mentorIntro = Dot("HoodedMentorTownIntro",30) with {Grid=new(377.5f,285.5f)};
            var upperTown = Tile("Town_GateHouse_Upper_Right_01") with { Footprint = new(322,207,414,552) };
            oriath.ObserveQuestStep(siege,"Speak to Cedrus");
            check(oriath.WantsEntity(intro.Metadata) && oriath.Next(here,[upperTown],[Dot("CedrusTown"),intro])=="e:29" &&
                oriath.Next(here,[upperTown],[])=="e:29","V Oriath introduction selects the correct Cedrus");
            oriath.ObserveQuestStep("Осада Ориата","Поговорите со Скрытным");
            check(oriath.Next(here,[upperTown],[intro,mentorIntro])=="e:30","V Oriath mentor after Cedrus");
            oriath.ObserveQuestStep(siege,"Enter the Slums of Theopolis");
            check(oriath.Next(here,[upperTown],[])=="oriath/slums" && oriath.StaticTarget("oriath/slums")==new V(607.5f,591.5f) &&
                oriath.Next(here,[upperTown],[hideawayDoor with {Grid=new(609,592)}])=="e:64","V Oriath slums gate before and after streaming");
            oriath.Enter("G5_2",2);
            oriath.ObserveQuestStep(siege,"Find the entrance to the Cisterns");
            var cisternGate = Tile("Cistern_Transition_01") with {Footprint=new(100,300,230,230)};
            var nextDoor = hideawayDoor with {Grid=new(200,460)};
            check(oriath.WantsTile(cisternGate.Path) && oriath.Next(here,[cisternGate],[nextDoor,hideawayDoor with {Id=65}])=="e:64",
                "V Oriath Cisterns ignores unrelated door");
            oriath.Enter("G5_3_1",3);
            oriath.ObserveQuestStep(siege,"Find the entrance to the Plaza of Patrons");
            var rat = Dot("RatKing@54",71) with {HpCur=50,HpMax=100};
            var plazaGate = cisternGate with {Name="Plaza_Exit",Path="Plaza_Exit.tdt"};
            check(oriath.Next(here,[plazaGate],[rat,nextDoor])=="e:71" &&
                oriath.Next(here,[plazaGate],[rat with {HpCur=0},nextDoor])=="e:64","V Oriath Vermin Lord before Plaza");
            oriath.Enter("G5_5",4);
            oriath.ObserveQuestStep(siege,"Find the entrance to the Eternal Pantheon");
            var plazaSummon = Dot("SummonAlly",73) with { CanTarget=true };
            check(oriath.Next(here,[],[plazaSummon])=="e:73" && oriath.ObjectiveKey=="plazaSummon",
                "V the live summon for Veronica comes before the Pantheon");
            oriath.ObserveQuestStep("Дорогая Вероника","Найдите Великую арену");
            oriath.ObserveQuestStep(siege,"Find the entrance to the Eternal Pantheon");
            var arenaGate = cisternGate with {Name="Arena_Entrance",Path="Arena_Entrance.tdt"};
            check(oriath.Next(here,[arenaGate],[nextDoor])=="e:64" &&
                !oriath.OriathAuxiliary(arenaGate.Name) && oriath.LandmarkLabel(arenaGate).Contains("Вероника"),
                "V Oriath arena before Pantheon and readable map entry");
            oriath.Enter("G5_6",5);
            oriath.ObserveQuestStep("Dear Veronica","Locate Thrax, Cyclops of Trarthus");
            var thraxPit = Tile("ArenaArena_01") with { Footprint = new(1127,460,207,345) };
            check(oriath.Next(here,[thraxPit,Tile("ArenaLobby_02"),Tile("ArenaWall_Cnr_02")],[])=="oriath/findThrax" &&
                oriath.StaticTarget("oriath/findThrax")==new V(1196.5f,632.5f),
                "V Grand Arena selects the Thrax arena amid similarly named tiles");
            oriath.ObserveQuestStep("Dear Veronica","Defeat Thrax, Cyclops of Trarthus");
            var thrax = rat with { Metadata="Metadata/Monsters/CyclopsMiniBoss/CyclopsBoss_@57" };
            check(oriath.Next(here,[],[thrax])=="e:71" && oriath.Next(here,[],[thrax with {HpCur=0}])==null &&
                oriath.ObjectiveKey=="takeVeronica","V Oriath Thrax to Veronica");
            oriath.Enter("G5_5",12);
            oriath.Next(here,[],[]);
            check(oriath.ObjectiveKey=="grandArena","V an arena visit without Veronica does not skip the quest");
            var arenaReward = Load("veronica-way-back","G5_6");
            var arenaWaypoint = Dot("Waypoint",84) with { Grid = new(321.5f,682.5f) };
            arenaReward.ObserveQuestStep("Dear Veronica","Pick up Veronica");
            check(arenaReward.Next(here,[],[arenaWaypoint])==null && arenaReward.ObjectiveKey=="takeVeronica",
                "V Thrax pickup stays active until the dagger is in the inventory");
            arenaReward.ObserveItems(["CyclopsBossDrop"]);
            var arenaLobby = Tile("ArenaLobby_03") with { Footprint = new(69,391,552,483) };
            var arenaExit = Dot("AreaTransition_Animate",85) with { Grid = new(283.5f,634.5f) };
            check(arenaReward.Next(here,[arenaLobby],[arenaWaypoint,arenaExit])=="e:85" && arenaReward.TravelCue()==null,
                "V first Arena visit without onward waypoints uses the exit to the Plaza");
            arenaReward.ObserveAvailableWaypoint("G5_5");
            check(arenaReward.Next(here,[arenaLobby],[arenaWaypoint])=="e:84" && arenaReward.TravelCue()?.Area=="G5_5",
                "V the unlocked Plaza waypoint continues the early story after Veronica");
            arenaReward.ObserveAvailableWaypoint("G5_16");
            check(arenaReward.Next(here,[arenaLobby],[arenaWaypoint])=="e:84" &&
                arenaReward.TravelCue()?.Area=="G5_16" && arenaReward.ObjectiveText=="Путевая точка → Сквер Спасителя",
                "V late Arena detour resumes at the final boss waypoint instead of sending Veronica to town");
            arenaReward.Enter("G5_town",2);
            arenaReward.ObserveItems(["CyclopsBossDrop"]);
            check(arenaReward.Next(here,[],[Dot("CedrusTown",86),arenaWaypoint])=="e:86" && arenaReward.ObjectiveKey=="veronica",
                "V carrying Veronica still prioritizes the hand-in once in the Hideaway");
            var arenaTransit = Load("veronica-transit","G5_6");
            arenaTransit.ObserveItems(["CyclopsBossDrop"]);
            arenaTransit.ObserveAvailableWaypoint("G5_16");
            var split = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1,100*50).ToArray(),100,50);
            for (int y=0;y<split.Height;y++) split.Walkable[y*split.Width+45]=0;
            var transitWaypoint = arenaWaypoint with { Grid=new(20,20) };
            check(arenaTransit.Next(new V(70,20),[],[transitWaypoint],split)=="e:84" &&
                arenaTransit.Journey(true,4) is { Destination:"G5_16" },
                "V the arena offers the real waypoint and final destination to the shared planner");
            arenaTransit.ObserveJourneyChoice("G5_16");
            arenaTransit.Enter("G5_town",2);
            arenaTransit.ObserveItems(["CyclopsBossDrop"]);
            check(arenaTransit.Next(here,[],[Dot("CedrusTown",86),transitWaypoint])=="e:84" &&
                arenaTransit.TravelCue()?.Area=="G5_16","V transit preserves the final destination through town");
            arenaReward.ObserveItems(["CyclopsBossSkillBook"]);
            check(arenaReward.Next(here,[],[Dot("CedrusTown",86),arenaWaypoint,Dot("MultiplexPortal",85)])=="e:84" &&
                arenaReward.TravelCue()?.Area=="G5_16" && arenaReward.ObjectiveText?.Contains("книгу +2")==true &&
                !arenaReward.RewardObserved("veronica"),
                "V receiving the book retires the Arena return without assuming skill points were granted");
            oriath.ObserveItems(["CyclopsBossDrop"]);
            oriath.Next(here,[],[]);
            check(oriath.ObjectiveKey=="findPantheon","V picking up Veronica restores the route to the Pantheon");
            var veronicaTravel = Load("veronica-waypoint","G5_2");
            veronicaTravel.Enter("G5_town",2);
            veronicaTravel.ObserveAvailableWaypoint("G5_5");
            check(veronicaTravel.Next(here,[],[Dot("Waypoint",82)])=="e:82" &&
                veronicaTravel.ObjectiveKey=="veronicaWaypoint" && veronicaTravel.TravelCue()?.Area=="G5_5",
                "V highlight the unlocked Plaza when the previous area has no waypoint");
            veronicaTravel.ObserveAvailableWaypoint("G5_6");
            check(veronicaTravel.TravelCue()?.Area=="G5_6","V highlight the arena when its waypoint has been unlocked");
            oriath.Enter("G5_7",6);
            oriath.ObserveQuestStep(siege,"Enter the Hallowed Tombs");
            var temples = Tile("Temples_Exit_01") with {Footprint=new(1794,2691,207,207)};
            check(oriath.Next(here,[temples],[])=="oriath/enterTombs" &&
                oriath.StaticTarget("oriath/enterTombs")==new V(1896.5f,2839.5f),"V Oriath Tombs use recorded exit offset");
            oriath.Enter("G5_10",7);
            oriath.ObserveQuestStep(siege,"Speak to Cedrus");
            check(oriath.Next(here,[],[Dot("CedrusEstates",77)])=="e:77","V Oriath Estates conversation");
            oriath.ObserveQuestStep(siege,"Enter the Estate of the High Templar");
            var estatesGate = Tile("EstatesDominusEntrance_01") with {Footprint=new(1173,2346,345,345)};
            check(oriath.Next(here,[estatesGate],[])=="oriath/enterEstate" &&
                oriath.StaticTarget("oriath/enterEstate")==new V(1452.5f,2518.5f),"V Oriath Estate exit offset");
            oriath.Enter("G5_11",8);
            oriath.ObserveQuestStep(siege,"Place the Busts on the Plinths");
            var siro = rat with
            {
                Metadata="Metadata/Monsters/GemlingPetMiniboss/GemlingBoss@58",
                Grid=new(838.5f,724.5f), HpCur=100, CanTarget=true
            };
            var siroHall = Tile("DiningArena") with {Footprint=new(759,667,161,207)};
            var under = nextDoor with {Grid=new(839,787)};
            var dormantSiro = siro with { CanTarget=false };
            check(oriath.Next(here,[siroHall],[dormantSiro,Dot("KeySocket4",73) with {CanTarget=true}])=="e:73" &&
                oriath.ObjectiveKey=="placeBusts","V dormant Siro keeps the plinth objective");
            check(oriath.Next(here,[siroHall],[dormantSiro,siro,under])=="e:71" && oriath.ObjectiveKey=="fightSiro" &&
                oriath.Next(here,[siroHall],[siro with {HpCur=0},under])=="e:64",
                "V targetable Siro at full life starts the fight objective before damage, then leads to Undercroft");
            oriath.Enter("G5_13",9);
            oriath.ObserveQuestStep(siege,"Witness the Choosing Ceremony");
            var cradleFloors = new[] {
                Tile("Cradle_boss_upper_01") with { Footprint = new(1288,598,345,506) },
                Tile("Cradle_boss_lower_01") with { Footprint = new(2116,1702,345,506) }
            };
            var ceremonyDescent = Dot("AreaTransition_Arena",72) with { Grid = new(1483.5f,913.5f) };
            check(oriath.Next(new V(1480,885),cradleFloors,[ceremonyDescent])=="e:72" &&
                oriath.ObjectiveText=="Спуститесь в зал церемонии" &&
                oriath.Next(new V(2313,2075),cradleFloors,[])==null && oriath.ObjectiveKey=="ceremony",
                "V ceremony still routes to the descent on the upper floor and waits only downstairs");
            oriath.ObserveQuestStep(siege,"Enter the Procession Hall");
            check(oriath.Next(here,[],[nextDoor,Dot("AreaTransition_Arena",72)])=="e:64","V Oriath Procession Hall exit");
            oriath.Enter("G5_14",10);
            oriath.ObserveQuestStep(siege,"Defeat Nero, Pontifex of Utopia");
            var neroActor = rat with {Metadata="Metadata/Monsters/TwilightOrderHighPriestBoss"};
            var terraces = Tile("Procession_Exit_01") with {Footprint=new(3243,138,276,138)};
            check(oriath.Next(here,[terraces],[neroActor])=="e:71" &&
                oriath.Next(here,[terraces],[neroActor with {HpCur=0}])=="oriath/afterNero","V Oriath Nero then Terraces");
            oriath.Enter("G5_15",11);
            oriath.ObserveQuestStep(siege,"Find the Sea Gate");
            var tower = Tile("AltGT_DomesLookoutTower_01") with {Footprint=new(2070,966,207,207)};
            check(oriath.Next(here,[tower,Tile("DomesOverlook_Arena")],[])=="oriath/findSeaGate" &&
                oriath.StaticTarget("oriath/findSeaGate")==new V(2202.5f,1035.5f),"V Oriath Magnus near lookout");
            oriath.Enter("G5_16",12);
            oriath.ObserveQuestStep(siege,"Speak to the Hooded One");
            check(oriath.Next(here,[],[Dot("HoodedMentorSquare",81)])=="e:81","V Oriath Square mentor");
            oriath.ObserveQuestStep(siege,"Defeat Lumerius, the Saviour");
            var saviour = rat with {Metadata="Metadata/Monsters/LumeriusBoss@54"};
            check(oriath.Next(here,[],[saviour])=="e:71" && oriath.Next(here,[],[saviour with {HpCur=0}])==null &&
                oriath.ObjectiveKey=="witnessOriana","V Oriath Lumerius then scene");
            var passives = CampaignPassiveRewards.Collect(observed)!;
            var finTown = Load("fin-with-totem-flag","G4_town");
            var totemFlag = passives.ToDictionary(x=>x.Key,x=>x.Key==61963 || x.Value);
            var healerTown = Dot("KaruiMedicineWomanKingsmarch",77,786) with {Grid=new(786,1406)};
            var finCaptain = Dot("BoatCaptainFemaleTavakaiDefeated",41,1035) with {Grid=new(1035,1402)};
            finTown.SetProgress("tribe",true);
            finTown.ObserveQuestStep("The Search","Speak to the Hooded One");
            finTown.ObserveItems(["GreatWhiteOneDrop"]);
            finTown.ObserveCampaignRewards(totemFlag);
            check(finTown.Next(here,[],[finCaptain]) is { } finId &&
                finTown.StaticTarget(finId)==new V(786.5f,1406.5f) &&
                finTown.ObjectiveKey=="kaimana" && finTown.TravelCue()==null,
                "IV held fin overrides active 61963 and mentor before Kaimana streams");
            check(finTown.Next(here,[],[finCaptain,healerTown])=="e:77" &&
                finTown.Next(healerTown.Grid,[],[finCaptain])=="e:77",
                "IV real Kaimana replaces recorded position and survives a missing frame");
            finTown = Load("fin-with-totem-flag","G4_town");
            finTown.ObserveItems(["GreatWhiteOneDrop"]);
            check(finTown.RewardObserved("kaimana") && finTown.Next(here,[],[healerTown])=="e:77",
                "IV saved 61963 cannot hide a held fin on relog");
            finTown.ObserveItems([]);
            finTown.Next(here,[],[healerTown]);
            check(finTown.ObjectiveKey!="kaimana","IV Kaimana clears once the fin leaves the bag");
            var giftGuide = Load("navali-gift","G4_4_1");
            var chase = Load("tavakai-chase","G4_11_2",31);
            var hallBoss = Dot("KaruiCaptainBoss@53",900,205) with { HpCur=145588, HpMax=304036 };
            var retreatBoss = Dot("KaruiCaptainBoss_2",901,672) with { HpCur=202391, HpMax=202391 };
            var combinedArena = Tile("ArenaCombined_01",414) with { Footprint = new(0,0,828,414), CuratedName="Boss" };
            chase.Next(here,[combinedArena],[hallBoss,retreatBoss]);
            chase = Load("tavakai-chase","G4_11_2",31);
            check(chase.Next(here,[combinedArena],[hallBoss]) is { } farId &&
                chase.StaticTarget(farId)==new V(672,207), "Tavakai restart keeps the retreat despite stale hall form");
            chase.Enter("G4_11_2",32);
            check(chase.Next(here,[combinedArena],[hallBoss])=="e:900", "Tavakai fresh instance starts in the hall");
            var silentHall = Tile("SudokuArena_03",390) with { CuratedName="Pay respects at end" };
            var hallExit = Tile("Hall of the dead",500);
            giftGuide.ObserveCampaignRewards(passives);
            check(giftGuide.WantsTile(silentHall.Path) &&
                giftGuide.Next(here,[hallExit,silentHall],[]) is { } giftId &&
                giftGuide.StaticTarget(giftId)==silentHall.Center && giftGuide.ObjectiveKey=="navali",
                "IV Navali gift precedes Halls before corpse loads");
            giftGuide.SetProgress("G4_4_3",true);
            giftGuide.Enter("G4_4_1",2);
            check(giftGuide.Next(here,[silentHall,hallExit],[Dot("NavaliCorpse",77,250)])=="e:77" &&
                giftGuide.Next(new(250,100),[silentHall,hallExit],[])=="e:77" &&
                !giftGuide.RewardObserved("navali"), "IV Navali return after tattoos waits for actual reward");
            giftGuide.ObserveCampaignRewards(passives.ToDictionary(x=>x.Key,x=>x.Key==9654 || x.Value));
            giftGuide = Load("navali-gift","G4_4_1",2);
            check(giftGuide.RewardObserved("navali") &&
                giftGuide.Next(here,[silentHall,hallExit],[Dot("NavaliCorpse",77,250)])!="e:77" &&
                giftGuide.ObjectiveKey!="navali", "IV Navali mana reward persists independently of tattoos");
            check(passives.Count == 19 && passives.Count(x => x.Value) == 5 && !passives[48343],
                "I-VI open and retained closed tree, five active plus fourteen hidden");
            check(CampaignPassiveRewards.Collect(observed.Skip(1)) == null &&
                CampaignPassiveRewards.Collect(observed.Append(observed[0])) == null &&
                CampaignPassiveRewards.Collect(observed.Skip(1).Append((observed[0].Id, observed[1].InternalId, true))) == null,
                "I-VI partial, duplicate and mismatched passive trees are unknown");
            var bonus = Load("passives", "G2_9_2");
            var sisters = Tile("Sisters of Garukhan (10% Lightning Res)");
            var tor = Tile("Arena", 770);
            check(bonus.Next(here,[sisters,tor],[]) == "t:"+sisters.Key, "II shrine is initially needed");
            bonus.ObserveCampaignRewards(passives);
            check(bonus.Next(here,[sisters,tor],[]) == "t:"+tor.Key && bonus.RewardObserved("relics"),
                "II active shrine and altar leave Tor Gul mandatory");
            bonus = Load("passives", "G2_9_2", 3);
            bonus.ObserveCampaignRewards(null);
            bonus.ObserveCampaignRewards(passives.ToDictionary(x=>x.Key,x=>false));
            check(bonus.Next(here,[sisters,tor],[]) == "t:"+tor.Key && bonus.RewardObserved("beira") &&
                bonus.RewardObserved("candlemass") && bonus.RewardObserved("mists") && !bonus.RewardObserved("vial"),
                "I-II restart and inactive data do not erase confirmed rewards or grant the vial");
            check(!Load("other", "G2_9_2").RewardObserved("sisters"), "II separate character");
            var otherLeague = new CampaignGuide(folder.FullName);
            otherLeague.SelectCharacter("passives", "Other");
            check(!otherLeague.RewardObserved("sisters"), "II separate league");
            bonus.Enter("G2_5_2", 4);
            check(bonus.ItemHint?.Contains("Реликвия") != true, "II applied relics retire drop reminders");
            bonus.Enter("G5_3_1", 5);
            bonus.Enter("G5_town", 6);
            bonus.ObserveQuestStep(supply,"Drink the Mysterious Vial");
            bonus.Next(here,[],[]);
            check(bonus.ObjectiveKey=="drinkVial", "V hidden 48343 keeps the current tracker objective");
            var all = passives.ToDictionary(x=>x.Key,x=>true);
            bonus.ObserveCampaignRewards(all.Where(x=>x.Key!=34570).ToDictionary());
            check(!bonus.RewardObserved("vial"), "V partial snapshot cannot grant 48343");
            bonus.ObserveCampaignRewards(all);
            bonus.ObserveQuestStep(supply,"Drink the Mysterious Vial");
            bonus.Next(here,[],[]);
            check(bonus.ObjectiveKey!="drinkVial" && bonus.ObjectiveText?.Contains("5% HP")!=true,
                "V applied 48343 retires a stale tracker step and reminder");
            bonus = Load("passives", "G5_town", 7);
            check(new[] {"beira", "mists", "candlemass", "relics", "sisters", "servi", "blackjaw", "witch", "kaimana", "navali", "tattoo1", "tattoo2", "tattoo3", "chapel", "vial", "blight", "vorana", "uhtred", "medved"}.All(bonus.RewardObserved) &&
                !bonus.RewardObserved("crowbell") && !bonus.RewardObserved("veronica"), "I-VI save all 19 separately from skill books");
            bonus.Enter("G3_4", 8);
            check(bonus.Next(here,[],[Dot("SnakeLadyPotionChest")])==null && bonus.ItemHint==null, "III no duplicate venom");
            bonus.Enter("G4_4_2", 9);
            check(bonus.Next(here,[Tile("3 Test Areas"),Tile("3 Test Areas",500),Tile("3 Test Areas",560),Tile("Boss - Yama")],[])=="t:"+Tile("Boss - Yama").Key,
                "IV three tattoos do not grant the Yama book");
            bonus.Enter("G5_8_2", 10);
            bonus.ObserveQuestStep("The Blighted", "Consume the Gemcrust Skull");
            bonus.Next(here,[],[]);
            check(bonus.ObjectiveKey!="useSkull" && bonus.ItemHint==null && bonus.ObjectiveText?.Contains("40 духа")!=true, "V confirmed skull");
            var deck = Tile("DreadnoughtArena_03", 110);
            var sand = Tile("DreadnoughtArena", 470);
            var map = new Poe2Live.TerrainData(new byte[600 * 200], 600, 200);
            for (int x = 1; x < 599; x++) if (x != 250) map.Walkable[600 * 100 + x] = 1;
            var liveBoss = Dot("PerennialKing@32", 37, 127) with { HpMax = 100, HpCur = 100 };
            var phases = Load("phases", "G2_12");
            check(phases.WantsTile(deck.Path) && phases.Next(here,[sand,deck],[],map)=="t:"+deck.Key, "II first reachable deck");
            check(phases.Next(here,[sand,deck],[liveBoss],map)=="e:37", "II reachable live Jamanra");
            check(phases.Next(deck.Center,[sand,deck],[liveBoss with {HpCur=0}],map)=="t:"+deck.Key &&
                phases.TravelCue()==null, "II deck phase is not victory");
            check(phases.Next(sand.Center,[sand,deck],[liveBoss],map)=="t:"+sand.Key, "II transfer ignores stranded first boss");
            phases = Load("phases", "G2_12");
            check(phases.Next(sand.Center,[sand,deck],[],map)=="t:"+sand.Key, "II restart after transfer");
            phases.Next(sand.Center,[sand,deck],[liveBoss with { HpCur=0, Grid=sand.Center }],map);
            check(phases.TravelCue() is { Area:null }, "II final arena corpse unlocks caravan");
            var king = Load("king", "G2_12");
            var boss = Dot("PerennialKing@32") with { HpMax=118842, HpCur=0 };
            var dread = Tile("DreadnoughtArena");
            king.Next(dread.Center,[dread],[boss with { Metadata="Metadata/Monsters/PerennialKingCorpseFriend5@32" }]);
            check(king.Next(dread.Center,[dread],[])=="t:"+dread.Key, "II minions and proximity do not retire Jamanra");
            king.Next(dread.Center,[dread],[boss]);
            check(king.TravelCue() is { Area:null }, "II final Jamanra without tracker");
            king.Enter("G2_town", 2);
            check(king.Next(here,[],[Dot("HoodedMentorReveal")])=="e:31","II town after Jamanra");
            var shrine = Tile("GarukhanShrine") with { Center = new(368,782) };
            var asalaCart = Tile("caravan_front_01") with { Center = new(552,241.5f) };
            var camp = new V(352.5f,252.5f);
            var shrineGuide = Load("caravan-shrine", "G2_town");
            check(shrineGuide.WantsTile(shrine.Path) && shrineGuide.Next(camp,[shrine],[])==null,
                "II shrine tile alone cannot start the post-Jamanra quest");
            shrineGuide.ObserveQuestStep(trail,"Speak to the Hooded One in the Shrine to the Northwest of the Caravan");
            var shrineId = shrineGuide.Next(camp,[shrine],[]);
            check(shrineId!=null && shrineGuide.StaticTarget(shrineId)==new V(378,800) &&
                shrineGuide.ObjectiveKey=="caravanShrine", "II walkable shrine offset before the mentor streams in");
            check(shrineGuide.Next(camp,[shrine,shrine],[])==null, "II never guess between two shrine tiles");
            var mentor = Dot("HoodedMentorReveal",105) with { Grid = new(378.5f,800.5f) };
            check(shrineGuide.Next(mentor.Grid,[shrine],[mentor])=="e:105" &&
                shrineGuide.Next(mentor.Grid,[shrine],[])=="e:105" && shrineGuide.StaticTarget("e:105")==mentor.Grid,
                "II live mentor and retained position outrank tile, proximity does not turn in");
            shrineGuide = Load("caravan-shrine", "G2_town", 2);
            check(shrineGuide.Next(camp,[shrine],[])==shrineId, "II shrine after reload without stale entity ID");
            shrineGuide.ObserveQuestStep(trail,"Head down a ramp northwest of the Caravan's midpoint");
            check(shrineGuide.Next(camp,[shrine],[])==shrineId && shrineGuide.ObjectiveKey=="caravanRamp",
                "II ramp instruction continues to the same shrine");
            shrineGuide.ObserveQuestStep(trail,"Talk to Asala to travel south to the Sandswept Marsh");
            check(shrineGuide.Next(mentor.Grid,[shrine,asalaCart],[mentor])=="t:"+asalaCart.Key &&
                shrineGuide.ObjectiveKey=="leaveCaravan", "II leave the shrine on the tracker change");
            shrineGuide = Load("caravan-shrine","G2_town",3);
            check(shrineGuide.Next(camp,[shrine,asalaCart],[mentor,Dot("MarakethMatriarchCouncil",32)])=="e:32",
                "II return to Asala survives restart");
            var fallback = Load("fallback-shrine", "G2_12");
            fallback.ObserveQuestStep(trail,"Speak to the Hooded One in the Shrine to the Northwest");
            fallback.Enter("G2_town",2);
            check(fallback.Next(camp,[shrine],[])==shrineId && fallback.ObjectiveKey=="caravanMentor",
                "II use the shrine after Dreadnought before the town tracker loads");
            {
                var venomGuide = Load("venom", "G3_3");
                var cryptDoor = Tile("The Venom Crypts", 680);
                var onward = Tile("Infested Barrens", 850);
                var simianArena = Tile("RuinedThinwall_End_02", 430) with { TileCount = 36 };
                Poe2Live.Landmark[] ruins = [
                    Tile("RuinedThinwall_Tri_06", 120), cryptDoor, onward, simianArena,
                    Tile("RuinedThinwall_Tri_06", 535), Tile("RuinedThinwall_End_03_feature", 327) with { TileCount = 18 }
                ];
                var firstRuins = Load("silverFirst", "G3_3");
                check(firstRuins.Next(here, ruins, []) == "t:" + simianArena.Key,
                    "III Silverfist first despite a nearby duplicate and the crypt entrance");
                firstRuins.ObserveItems(["QuadrillaSkillBook"]);
                check(firstRuins.Next(here, ruins, []) == "t:" + cryptDoor.Key, "III crypt after Silverfist");
                firstRuins.Enter("G3_4", 2);
                firstRuins.ObserveItems(["SnakeLadyPotion"]);
                firstRuins.Enter("G3_3", 3);
                check(firstRuins.Next(here, ruins, []) == "t:" + onward.Key && firstRuins.TravelCue() == null,
                    "III shortcut to barrens without backtracking through the ruins");
                check(venomGuide.Next(here, ruins.Where(m => m != simianArena).ToArray(), []) == "t:" + cryptDoor.Key,
                    "III ambiguous junctions without arena cannot identify the boss");
                venomGuide.Enter("G3_4", 2);
                var bodyTile = Tile("Machinarium_Entrance_01", 400);
                var venomBody = Dot("SnakeLadyPotionChest", 811, 335);
                var cryptEntry = Dot("AreaTransition_Animate", 812, 110);
                var shortcut = Dot("AreaTransition_Animate", 813, 420);
                check(venomGuide.Next(here, [bodyTile], [cryptEntry, shortcut, venomBody]) == "e:811", "III chest before shortcut");
                venomGuide.ObserveItems(["SnakeLadyPotion"]);
                check(venomGuide.Next(here, [bodyTile], []) == "e:813" && venomGuide.TravelCue() == null,
                    "III poison selects cached exit behind body, never entrance or portal");
                venomGuide = Load("venom", "G3_4", 3);
                check(venomGuide.Next(here, [], [cryptEntry]) == null && venomGuide.TravelCue() == null &&
                    venomGuide.ObjectiveText?.Contains("Быстрый выход") == true, "III no invented exit after restart");
                check(venomGuide.Next(here, [], [venomBody, shortcut]) == "e:813", "III exit identified by chest without tile");
                var mask = Enumerable.Repeat((byte)1, 500 * 150).ToArray();
                for (int y = 0; y < 150; y++) mask[y * 500 + 360] = 0;
                var surface = new Poe2Live.TerrainData(mask, 500, 150);
                var lip = venomGuide.Next(venomBody.Grid, [bodyTile], [shortcut], surface);
                check(lip != null && venomGuide.StaticTarget(lip) == new V(359, 100) &&
                    venomGuide.Next(new V(367, 100), [bodyTile], [], surface) == "e:813",
                    "III short passage uses reachable edge then switches components to actual exit");
                venomGuide.Enter("G3_3", 4);
                venomGuide.ObserveItems(["SnakeLadyPotion"]);
                check(venomGuide.Next(here, ruins, []) == "t:" + simianArena.Key && venomGuide.TravelCue() == null &&
                    venomGuide.Next(simianArena.Center, ruins, []) == "t:" + simianArena.Key,
                    "III ignore trader junction and retain arena until actual kill");
                venomGuide = Load("venom", "G3_3", 5);
                var simian = Dot("QuadrillaBoss@34", 814, 450) with { HpMax = 100, HpCur = 100 };
                check(venomGuide.Next(here, ruins, []) == "t:" + simianArena.Key &&
                    venomGuide.Next(here, ruins, [simian]) == "e:814", "III relog restores arena then live Silverfist");
                var tome = Dot("book", 815) with { Metadata = "Metadata/Items/QuestItems/Gallows/QuadrillaSkillBook" };
                check(venomGuide.Next(here, ruins, [simian with { HpCur = 0 }, tome]) == "e:815", "III take Silverfist book first");
                venomGuide.ObserveItems(["SnakeLadyPotion", "QuadrillaSkillBook"]);
                venomGuide.ObserveItems(["SnakeLadyPotion"]);
                venomGuide = Load("venom", "G3_3", 6);
                check(venomGuide.Next(here, ruins, [simian, tome]) == "t:" + onward.Key, "III no stale book or arena after reload");
                var lateBook = Load("earlyBook", "G3_3");
                lateBook.ObserveItems(["SnakeLadyPotion", "QuadrillaSkillBook"]);
                check(lateBook.Next(here, ruins, [simian]) == "t:" + onward.Key, "III book alone retires Silverfist");
                venomGuide.Enter("G3_town", 7);
                venomGuide.ObserveItems(["SnakeLadyPotion"]);
                venomGuide.ObserveQuestStep(vaal, "Open the door to the Temple of Kopec");
                Poe2Live.EntityDot[] townNpcs = [Dot("ServiZigguratEncampment", 816), Dot("LowerDoorTransition", 817)];
                check(venomGuide.Next(here, [], townNpcs) == "e:816" &&
                    venomGuide.Next(townNpcs[0].Grid, [], townNpcs) == "e:816", "III hand in poison only on town visit");
                venomGuide.ObserveItems(["SnakeLadyPotionConsumable"]);
                check(venomGuide.Next(here, [], townNpcs) == "e:817", "III resume story after Servi");
                venomGuide = Load("venom", "G3_town", 7);
                check(venomGuide.Next(here, [], townNpcs) == "e:817", "III no repeat hand-in on restart");
            }
            foreach (var (zone, item, name, key) in new[]
            {
                ("G1_town", "CraftingBenchTools", "Renly", "renly"),
                ("G1_town", "Lute", "UnaAfterHealHoodedMentor", "una"),
                ("G1_town", "RingOfTheCount", "UnaHoodedOneInjured", "ringUna"),
                ("G1_town", "RuneBlankQuest", "RenlyVisitedAct2", "runeRenly"),
                ("G1_town", "RuneBlankQuestConquerors", "RenlyAfterIronCount", "runeRenly"),
                ("G2_town", "SuicideNote", "MarakethTrader", "shambrin"),
                ("G3_town", "SnakeLadyPotion", "ServiZigguratEncampmentAfterTimePortalEntered", "servi"),
                ("G3_town", "BogWitchBroom", "ServiZigguratEncampment", "spearServi"),
                ("G3_town", "VaalForgermasterHammer", "OswaldZigguratEncampmentNearTimePortal", "hammerOswald"),
                ("G4_town", "GreatWhiteOneDrop", "KaruiMedicineWomanKingsmarch", "kaimana"),
                ("G4_town", "SirenPearl", "Rog", "pearlRog"),
                ("G4_town", "MapFragment1", "Dannig", "mapDannig"),
                ("G4_town", "MapFragment2", "Dannig", "mapDannig"),
                ("G4_town", "MapFragment3", "Dannig", "mapDannig"),
                ("G4_town", "MapFragment4", "Dannig", "mapDannig"),
                ("G4_town", "GreaterRuneBlankQuest", "Dannig", "runeDannig"),
                ("G5_town", "CyclopsBossDrop", "CedrusTownIntro", "veronica")
            })
            {
                var owner = "return" + item;
                var delivery = Load(owner, zone);
                if (key == "kaimana") delivery.SetProgress("tribe",true);
                var recipient = Dot(name, 990, 260);
                var prefix = item.Contains("RuneBlank") ? "SoulCores/" : "Gallows/Act" + zone[1] + "/";
                check(CampaignGuide.IsCampaignItem("Metadata/Items/QuestItems/" + prefix + item) &&
                    delivery.WantsEntity(recipient.Metadata), item + " included by item and NPC filters");
                delivery.ObserveItems([item]);
                check(delivery.Next(here, [], [recipient]) == "e:990" && delivery.ObjectiveKey == key &&
                    delivery.Next(recipient.Grid, [], [recipient]) == "e:990" && delivery.TravelCue() == null,
                    item + " held in town keeps the NPC at interaction range");
                delivery = Load(owner, zone, 2);
                delivery.ObserveItems([item]);
                check(delivery.Next(here, [], [recipient with { Id = 991 }]) == "e:991", item + " rebind on relog");
                delivery.ObserveItems([]);
                check(delivery.Next(here, [], [recipient]) != "e:990" && delivery.ObjectiveKey != key &&
                    !delivery.RewardObserved(key), item + " leaving the bag ends direction without granting reward");
                delivery = Load(owner, zone, 3);
                delivery.ObserveItems([]);
                check(delivery.Next(here, [], [recipient]) != "e:990", item + " history cannot repeat delivery");
            }
            var dual = Load("twoAtOnce", "G1_town");
            var pair = new[] {Dot("Una", 981, 540), Dot("Renly", 982, 250)};
            dual.ObserveItems(["CraftingBenchTools", "Lute"]);
            check(dual.Next(here, [], pair) == "e:982", "I nearer hand-in first");
            dual.ObserveItems(["Lute"]);
            check(dual.Next(here, [], pair) == "e:981", "I second hand-in after first item leaves bag");
            {
                static Poe2Live.EntityDot Pad(uint id, int x) => Dot("Waypoint", id, x) with {
                    Metadata = "Metadata/MiscellaneousObjects/Waypoint", CanTarget = true
                };
                var pad = Pad(721, 120);
                var remote = Pad(722, 101);
                var field = Load("pet", "G3_3");
                field.Enter("G3_2_1", 2);
                field.Enter("G3_5", 3);
                field.ObserveItems(["UltimatumKeyQuest"]);
                field.Next(here, [], [remote]);
                field.Enter("G3_6_1", 4);
                field.Next(here, [], [remote]);
                field.Enter("G3_3", 5);
                var far = Tile("Infested Barrens", 660);
                check(field.Next(here, [far], [pad]) == "e:721" && field.TravelCue()?.Area == "G3_6_1",
                    "III pet detour skips Barrens and Wetlands for confirmed Machinarium");
                field = Load("pet", "G3_3", 6);
                check(field.Next(here, [far], [pad with { Id = 723 }]) == "e:723" &&
                    field.TravelCue()?.Area == "G3_6_1", "III relog rebinds local pad and remembers destination only");
                field.Enter("G3_town", 7);
                field.ObserveItems(["SnakeLadyPotion"]);
                check(field.Next(here, [], [pad, Dot("ServiZigguratEncampment")]) == "e:31",
                    "III side delivery before waypoint");
                field.ObserveItems([]);
                check(field.Next(here, [], [pad, Dot("MultiplexPortal", 725, 101)]) == "e:721" &&
                    field.TravelCue()?.Area == "G3_6_1", "III town skips portal back to detour");
                field.Enter("G3_3", 8);
                check(field.Next(here, [far], [pad]) == "e:721" && field.TravelCue()?.Area == "G3_6_1",
                    "III interrupted route retained through visit to town");
                field.Enter("G3_6_1", 9);
                check(field.Next(here, [], [pad]) != "e:721" && field.TravelCue()?.Area == null,
                    "III no waypoint loop at destination");
                field.Enter("G3_6_2", 10);
                field.ObserveItems(["VaalSoulGem"]);
                field.Enter("G3_3", 11);
                var ramp = Tile("Jungle_Waterway_Ramp_02");
                check(field.Next(here, [far, ramp], [pad]) == "t:" + ramp.Key, "III story return to canals wins");
                var partial = Load("partialWp", "G3_3");
                partial.Enter("G3_2_1", 2);
                partial.Enter("G3_5", 3);
                partial.ObserveAvailableWaypoint("G3_5");
                partial.Enter("G3_6_1", 4);
                partial.Next(here, [], [Pad(901, 490)]);
                partial.Enter("G3_3", 5);
                check(partial.Next(here, [far], [pad]) == "e:721" && partial.TravelCue()?.Area == "G3_5",
                    "III closest confirmed waypoint on path, not distant sighting");
                var walking = Load("nearExit", "G3_2_1");
                walking.ObserveAvailableWaypoint("G3_2_1");
                walking.Enter("G3_3", 2);
                check(walking.Next(here, [far], [Pad(722, 995)]) == "t:" + far.Key, "III prefer closer adjacent exit");
                foreach (var (prior, later) in new[] {
                    ("G1_13_1", "G1_13_2"), ("G2_10_1", "G2_10_2"), ("G3_3", "G3_2_1"),
                    ("G4_3_1", "G4_3_2"), ("G5_9", "G5_10"), ("G6_6_1", "G6_6_2") })
                {
                    var path = Load("wp" + later, later);
                    path.Enter(prior, 2);
                    check(path.Next(here, [], [pad]) != "e:721", later + " visit alone cannot unlock");
                    path.ObserveAvailableWaypoint(later);
                    check(path.Next(here, [], [pad]) == "e:721" && path.TravelCue()?.Area == later,
                        later + " available destination restores interrupted branch");
                }
            }
            {
                var jimachine = Load("JI", "G3_6_1");
                var entry = Dot("KeyPedestal_Entrance", 91, 500);
                var bossDoor = Dot("KeyPedestal_Boss", 92, 900);
                var lastDoor = Dot("KeyPedestal_Exit", 93, 1200);
                var pile = Dot("Checkpoint_VaalWorkshopGem", 94, 210);
                var nextPile = pile with { Id = 95, Grid = new(700,100) };
                var sideDoor = Tile("dungeon_entrance_thin_v01_01") with { Center = new(100, -150) };
                Poe2Live.Landmark[] rooms = [sideDoor, sideDoor with { Center = new(100, 800) },
                    Tile("The Oubliette (10% Fire Res)"), Tile("Jiquani's Sanctum")];
                Poe2Live.EntityDot[] sockets = [entry, bossDoor, lastDoor];
                jimachine.ObserveItems([]);
                check(jimachine.Next(here, rooms, sockets) == null && jimachine.SearchAreas.Count == 2 &&
                    jimachine.ObjectiveText == "Ищите малое ядро душ", "III unknown first core shows wings only");
                check(jimachine.WantsEntity(pile.Metadata) && jimachine.Next(here, rooms, [pile]) == "e:94" &&
                    jimachine.SearchAreas.Count == 0, "III proven gem checkpoint replaces all search circles");
                var spare = Dot("VaalKeyGem2", 99) with { Metadata = "Metadata/Items/QuestItems/Gallows/Act3/VaalKeyGem2" };
                check(jimachine.Next(here, rooms, [spare, Dot("BlackJaw", 74, 120) with { HpCur=100, HpMax=100 }]) == "e:99"
                    && jimachine.SearchAreas.Count == 0, "III a dormant full-life boss cannot preempt a definite core");
                jimachine.ObserveItems(["VaalKeyGem2"]);
                check(jimachine.Next(pile.Grid, rooms, []) == "e:91" && jimachine.Next(entry.Grid, rooms, [spare]) == "e:91",
                    "III held core to entrance, proximity cannot open");
                jimachine.ObserveItems([]);
                check(jimachine.Next(entry.Grid, rooms, [nextPile]) == "e:95", "III ignore collected core");
                jimachine.Enter("G3_town", 2);
                jimachine = Load("JI", "G3_6_1", 3);
                jimachine.ObserveItems([]);
                check(jimachine.Next(here, rooms, [.. sockets, pile, nextPile]) == "e:95", "III used source and door survive town and relog");
                jimachine.ObserveItems(["VaalKeyGem3"]);
                check(jimachine.Next(nextPile.Grid, rooms, []) == "e:92", "III second core to Blackjaw");
                jimachine.ObserveItems([]);
                check(jimachine.Next(bossDoor.Grid, rooms, [spare]) == "t:" + rooms[2].Key, "III opened Blackjaw gate");
                jimachine.ObserveItems(["SoulCoreConsumable","VaalKeyGem5"]);
                check(jimachine.Next(here, rooms, []) == "e:93", "III bonus confirmed, last pedestal");
                jimachine.ObserveItems([]);
                check(jimachine.Next(lastDoor.Grid, rooms, []) == "t:" + rooms[3].Key, "III Sanctum after final spend");
                var jifresh = Load("JII", "G3_6_1");
                jifresh.ObserveItems(["VaalKeyGem"]);
                jifresh.Next(here, rooms, sockets);
                jifresh.ObserveItems([]);
                jifresh.Next(here, rooms, sockets);
                jifresh.ObserveItems(["VaalKeyGem2"]);
                check(jifresh.Next(here, rooms, sockets) == "e:91", "III unrelated disappearance away from door not activation");

                var north = Dot("MachinariumGeneratorButton", 81, 200);
                var south = Dot("MachinariumGeneratorButton", 82, 800);
                var jiarena = Tile("Boss");
                var floor = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1, 1000*200).ToArray(), 1000, 200);
                var jitemple = Load("JIII", "G3_6_2");
                jitemple.ObserveQuestStep(vaal, "Activate two Generators");
                jitemple.ObserveItems([]);
                check(jitemple.Next(here, [jiarena], [north, south], floor) == null && jitemple.SearchAreas.Count == 2 &&
                    jitemple.ObjectiveText!.EndsWith("0/2"), "III Sanctum search wings without false generator target");
                jitemple.ObserveItems(["VaalKeyGemMedium3"]);
                check(jitemple.Next(here, [jiarena], [], floor) == "e:81" && jitemple.SearchAreas.Count == 0 &&
                    jitemple.Next(north.Grid, [jiarena], []) == "e:81", "III nearest generator until real spend");
                jitemple.ObserveItems([]);
                check(jitemple.Next(north.Grid, [jiarena], [], floor) == null && jitemple.SearchAreas.Count == 1 &&
                    jitemple.SearchAreas[0].Center.X > south.Grid.X && jitemple.ObjectiveText!.EndsWith("1/2"),
                    "III remove only collected wing");
                jitemple = Load("JIII", "G3_6_2", 4);
                jitemple.ObserveItems(["VaalKeyGemMedium2"]);
                check(jitemple.Next(here, [jiarena], [north, south]) == "e:82", "III skip used generator across restart");
                jitemple.ObserveItems([]);
                check(jitemple.Next(south.Grid, [jiarena], [spare with { Metadata = spare.Metadata.Replace("Gem2", "GemMedium2") }]) == "t:" + jiarena.Key, "III distinct spends unlock Zicoatl");
                var extra = Load("extraCore", "G3_6_2");
                extra.ObserveItems(["VaalKeyGemMedium3"]);
                extra.Next(north.Grid, [jiarena], [north, south]);
                extra.ObserveItems([]);
                var middle = spare with { Id = 105, Grid = new(700,100), Metadata = spare.Metadata.Replace("Gem2", "GemMedium2") };
                var behind = middle with { Id = 106, Grid = here, Metadata = middle.Metadata.Replace("Medium2", "Medium4") };
                check(extra.Next(north.Grid, [jiarena], [behind, middle]) == "e:105" &&
                    extra.Next(north.Grid, [jiarena], []) == "e:105", "III prefer known core on way to remaining generator across missing frames");
                var late = Load("JIV", "G3_6_2");
                late.ObserveQuestStep(vaal, "Defeat Zicoatl");
                check(late.Next(here, [jiarena], [north, south], floor) == "t:" + jiarena.Key &&
                    late.SearchAreas.Count == 0, "III tracker past generators takes priority");
            }
            {
                // Cluster centres from the two G3_6_1 layouts. Neither the
                // character nor the map seed supplies a target coordinate.
                Poe2Live.Landmark Room(string name, float x, float y) =>
                    Tile("dungeon_" + name) with { Center = new(x, y) };
                const string jidoor = "entrance_thin_v01_01", jiwall = "wall_thin_end_v01_02",
                    shadow = "ruinroofshadow_v02_02", ruin = "ruin_v02_03";
                bool Covers(CampaignGuide g, V pos) => g.SearchAreas.Any(r => V.Distance(pos, r.Center) <= r.Radius);
                var roomGuide = Load("WorkshopMap", "G3_6_1");
                var jifront = Dot("KeyPedestal_Entrance", 110) with { Grid = new(509,816) };
                var farDoor = Dot("KeyPedestal_Exit", 111) with { Grid = new(2104,1008) };
                var blackjawDoor = Dot("KeyPedestal_Boss", 112) with { Grid = new(1652,264) };
                Poe2Live.EntityDot[] fixtures = [jifront, farDoor, blackjawDoor];
                Poe2Live.Landmark[] tiles = [Room(jidoor,322,621), Room(jidoor,491,307), Room(jidoor,506,1104),
                    Room(jiwall,1472,414), Room(shadow,1460,391), Room(ruin,1541,196), Room(shadow,1484,253),
                    Room(jiwall,1771,736), Room(shadow,1806,759), Room(jiwall,1840,1058), Room(shadow,1874,989)];
                V[] hall = [new(1560,204),new(1779,765),new(1868,1070),new(1509,407)];
                roomGuide.ObserveItems([]);
                check(roomGuide.Next(jifront.Grid, tiles, fixtures) == null && Covers(roomGuide, new(543,301)) &&
                    !hall.Any(p => Covers(roomGuide, p)), "III first wings cover recorded core without marking the hall");
                roomGuide.ObserveItems(["VaalKeyGem"]);
                check(roomGuide.Next(new(543,301), tiles, []) == "e:110" && roomGuide.SearchAreas.Count == 0,
                    "III carrying first core clears the search");
                roomGuide.ObserveItems([]);
                check(roomGuide.Next(jifront.Grid, tiles, []) == null && hall.All(p => Covers(roomGuide, p)) &&
                    !Covers(roomGuide, new(543,301)), "III first spend changes search to four recorded hall pickups");
                roomGuide = Load("WorkshopMap", "G3_6_1", 2);
                roomGuide.ObserveItems([]);
                check(roomGuide.Next(jifront.Grid, tiles, fixtures) == null && hall.All(p => Covers(roomGuide, p)),
                    "III restore hall search across restart without a nearby checkpoint");
                var seenDrop = Dot("VaalKeyGem5", 113) with { Grid = hall[3], Metadata = "Metadata/Items/QuestItems/Gallows/Act3/VaalKeyGem5" };
                roomGuide.ObserveItems(["VaalKeyGem3"]);
                check(roomGuide.Next(hall[1], tiles, [seenDrop]) == "e:112" && roomGuide.SearchAreas.Count == 0,
                    "III visible spare cannot displace boss socket");
                roomGuide.ObserveItems([]);
                roomGuide.Next(blackjawDoor.Grid, tiles, []);
                roomGuide.ObserveItems(["SoulCoreConsumable"]);
                check(roomGuide.Next(blackjawDoor.Grid, tiles, []) == "e:113" && roomGuide.SearchAreas.Count == 0,
                    "III exact spare seen on socket leg resumes after Blackjaw");
                roomGuide = Load("WorkshopMap", "G3_6_1", 3);
                roomGuide.Next(jifront.Grid, tiles, fixtures);
                check(!Covers(roomGuide, hall[1]) && Covers(roomGuide, hall[3]), "III collected hall room retired on relog");
                var liveMap = Load("OtherWorkshopMap", "G3_6_1");
                var door2 = jifront with { Grid = new(693,632) };
                var exit2 = farDoor with { Grid = new(2104,732) };
                Poe2Live.Landmark[] second = [Room(jidoor,230,345), Room(jidoor,598,368), Room(jidoor,276,805),
                    Room(jidoor,299,874), Room(jidoor,477,1006), Room(jiwall,1104,552), Room(shadow,1081,518)];
                liveMap.ObserveItems([]);
                liveMap.Next(door2.Grid, second, [door2, exit2]);
                check(liveMap.SearchAreas.Count == 2 && Covers(liveMap, new(351.5f,881.5f)),
                    "III second layout includes actual pickup outside storage cluster");
                liveMap.ObserveItems(["VaalKeyGem"]);
                liveMap.Next(new(351.5f,881.5f), second, []);
                liveMap.ObserveItems([]);
                liveMap.Next(door2.Grid, second, []);
                check(liveMap.SearchAreas.Count == 1 && !Covers(liveMap, new(351.5f,881.5f)),
                    "III second layout switches to hall rooms with no phantom pickup");
                var emptyRoom = liveMap.SearchAreas.Single().Center;
                liveMap.Next(emptyRoom, second, []);
                check(liveMap.SearchAreas.Count == 1, "III empty entity frame cannot survey a room");
                liveMap.Next(emptyRoom + new V(61,0), second, [door2]);
                check(liveMap.SearchAreas.Count == 1, "III touching edge of small circle does not clear it");
                liveMap.Next(emptyRoom + new V(30,0), second, [door2]);
                check(liveMap.SearchAreas.Count == 0 && liveMap.ObjectiveText == "Ищите малое ядро душ",
                    "III remove empty room on approach without crediting a pickup");
                liveMap = Load("OtherWorkshopMap", "G3_6_1");
                liveMap.Next(door2.Grid, second, [door2, exit2]);
                check(liveMap.SearchAreas.Count == 0, "III empty room stays retired on helper restart");
                check(liveMap.Next(door2.Grid, second, [seenDrop with { Grid = emptyRoom }]) == "e:113",
                    "III exact ground item overrides retired hint");
                liveMap = Load("OtherWorkshopMap", "G3_6_1", 2);
                liveMap.Next(door2.Grid, second, [door2, exit2]);
                check(liveMap.SearchAreas.Count == 1, "III different instance resets empty room");
                var newBay = Load("ColumnBay", "G3_6_1");
                Poe2Live.Landmark[] bayTiles = [..second,Room("column_v01_01",1288,460),
                    Room("wall_thin_corner_v01_01",1288,506),Room(jidoor,1288,529),Room(shadow,1334,448)];
                newBay.ObserveItems(["VaalKeyGem"]);
                newBay.Next(door2.Grid,bayTiles,[door2,exit2]);
                newBay.ObserveItems([]);
                newBay.Next(door2.Grid,bayTiles,[door2,exit2]);
                check(Covers(newBay,new(1322.5f,494.5f)) && !Covers(newBay,new(351.5f,881.5f)),
                    "III second layout includes real fourth core in column bay");
                var checkGem = Dot("Checkpoint_VaalWorkshopGem",114) with { Grid = new(1343,478) };
                check(newBay.Next(new(1322,494),bayTiles,[door2,exit2,checkGem])=="e:114" &&
                    newBay.SearchAreas.Count == 0, "III streamed checkpoint supersedes survey immediately");

                var survey = Load("WingSurvey", "G3_6_2");
                var g1 = Dot("MachinariumGeneratorButton",841,250);
                var g2 = Dot("MachinariumGeneratorButton",842,750);
                var mask = new byte[1000*200];
                foreach(int x in new[]{32,216,504,976,984}) mask[96000+x]=1;
                var surveyFloor = new Poe2Live.TerrainData(mask,1000,200);
                survey.ObserveItems([]);
                survey.Next(new(500,100),[],[g1,g2],surveyFloor);
                survey.ObserveItems(["VaalKeyGemMedium4"]);
                survey.Next(new(500,100),[],[g1,g2],surveyFloor);
                survey.ObserveItems([]);
                survey.Next(g1.Grid,[],[g1,g2],surveyFloor);
                check(survey.SearchAreas.Count == 2, "III central medium pickup does not retire nearest wing");
                survey.Next(new(220,100),[],[g1,g2],surveyFloor);
                check(survey.SearchAreas.Count == 2, "III partially searched wing remains");
                survey = Load("WingSurvey", "G3_6_2");
                survey.Next(new(30,100),[],[g1,g2],surveyFloor);
                check(survey.SearchAreas.Count == 1 && survey.SearchAreas[0].Center.X>750,
                    "III partial survey survives restart and ignores walls and central corridor");
                survey.Next(new(980,100),[],[g1,g2],surveyFloor);
                check(survey.SearchAreas.Count == 0 && survey.ObjectiveText!.EndsWith("1/2"),
                    "III no searches left is not generator progression");
                var lateGem = seenDrop with { Metadata = seenDrop.Metadata.Replace("Gem5","GemMedium2") };
                check(survey.Next(here,[],[g1,g2,lateGem],surveyFloor)=="e:113", "III exact medium pickup overrides empty wing");
            }
            foreach (bool trackerOnly in new[] { true, false })
            {
                string hero = "LargeCore" + trackerOnly;
                var home = Load(hero, "G3_6_2");
                if (trackerOnly) home.ObserveQuestStep(vaal, "Return to Jungle Ruins and activate the Stone Altar");
                else home.ObserveItems(["VaalSoulGem"]);
                home.Next(here, [], []);
                check(home.TravelCue() is { Area: null } && home.TravelCue()?.Label.Contains("В город") == true,
                    "III large core portal before waypoint " + hero);
                var present = Dot("WaypointTimePresent",661);
                var jungle = Tile("jungle_town");
                var exitToRuins = Dot("AreaTransition_Animate",662) with { Grid = jungle.Center + new V(0,40) };
                home.Enter("G3_town", 2);
                check(home.Next(here,[jungle],[exitToRuins]) == null && home.TravelCue()?.Area == "G3_3" &&
                    home.ObjectiveText!.Contains("Путевая точка"), "III wait for town pad, no walking exit " + hero);
                check(home.Next(here,[jungle],[present,exitToRuins,Dot("MultiplexPortal",663,100)]) == "e:661" &&
                    home.TravelCue()?.Area == "G3_3", "III waypoint to altar over south exit or portal " + hero);
                home = Load(hero, "G3_town", 2);
                check(home.Next(here,[jungle],[present,exitToRuins]) == "e:661" && home.TravelCue()?.Area == "G3_3",
                    "III relog at town restores ruins waypoint " + hero);
                home.Enter("G3_3",3);
                check(home.Next(here,[Tile("Jungle_Waterway_Ramp_02")],[Dot("WaterwaysUnlockControl",664)]) == "e:664",
                    "III waypoint to stone altar " + hero);
                home.Enter("G3_2_2",4);
                home.Enter("G3_town",5);
                check(home.TravelCue()?.Area != "G3_3" && home.Next(here,[jungle],[present]) != "e:662" &&
                    home.TravelCue()?.Area == "G3_2_2", "III no return to ruins after entering canals " + hero);
            }
            foreach (bool alternate in new[] { false, true })
            {
                string hero = "Matlan" + alternate;
                var mat = Load(hero, "G3_2_2", 83);
                string[] order = alternate ? ["A1","A2","A3","L4","L3","L1"] : ["A1","A3","A4","L4","L6","L1"];
                var plates = order.Select((suffix,i) => Dot("WaterLevelLever" + suffix,(uint)(700+i),170+70*i)).ToArray();
                var matApproach = Tile("WaterWays_to_CarverBog", 840);
                var bog = Tile("EntranceBog_02", 1030);
                var way = Dot("Waypoint_LongActivationRadius",710,730) with
                    { Metadata = "Metadata/MiscellaneousObjects/Waypoint_LongActivationRadius" };
                var f3 = Dot("WaterLevelLeverF3",711,1190);
                var gate = Dot("AreaTransition_Animate",712,1020);
                Poe2Live.Landmark[] landmarks = [matApproach,bog];
                check(mat.Next(here,landmarks,plates.Reverse().ToArray()) == "e:700", hero + " select first plate");
                for (int i = 0; i < plates.Length; ++i)
                {
                    var expected = i == 5 ? "t:" + matApproach.Key : "e:" + plates[i+1].Id;
                    check(mat.Next(plates[i].Grid,landmarks,[f3]) == expected && mat.WaterwayPlateReached,
                        hero + " advance from " + order[i]);
                    check(mat.Next(plates[i].Grid,landmarks,[]) == expected && !mat.WaterwayPlateReached,
                        hero + " refresh terrain once per plate " + order[i]);
                }
                check(mat.Next(plates[5].Grid,landmarks,[way]) == "e:710", hero + " use actual waypoint");
                check(mat.Next(way.Grid,landmarks,[f3]) == "t:" + bog.Key, hero + " waypoint before spirit detour");
                mat = Load(hero,"G3_2_2",83);
                check(mat.Next(way.Grid,landmarks,[gate,f3]) == "e:712", hero + " relog on fork leads to bog");
                mat.Enter("G3_7",84);
                mat.Next(here,[Tile("BurningWitchArena")],[]);
                check(mat.TravelCue() == null, hero + " arena is not a skull");
                mat.ObserveItems(["SpiritDraught2"]);
                mat.Next(here,[],[]);
                check(mat.TravelCue() is { Area: null }, hero + " portal after skull");
                mat.Enter("G3_town",85);
                mat.ObserveItems([]);
                check(mat.Next(here,[],[]) == null && mat.TravelCue()?.Area == "G3_2_2" &&
                    mat.ObjectiveText!.Contains("Матлана"), hero + " town menu while waypoint loads");
                mat = Load(hero,"G3_town",85);
                check(mat.Next(here,[],[Dot("Waypoint",713),Dot("MultiplexPortal",714)]) == "e:713" &&
                    mat.TravelCue()?.Area == "G3_2_2", hero + " town relog continues by waypoint");
                mat.Enter("G3_2_2",83);
                check(mat.Next(way.Grid,landmarks,[way,gate,plates[4],plates[5],f3]) == "e:711",
                    hero + " no repeat plates or detour after skull");
                check(mat.Next(f3.Grid,landmarks,[Dot("WaterLevelLever_FinalLever",715,1400)]) == "e:715",
                    hero + " final lever");
            }
            {
                var old = Load("MatlanUpgrade","G3_2_2",83);
                old.Next(here,[],[Dot("WaterLevelLeverL4",147,100)]);
                old = Load("MatlanUpgrade","G3_2_2",83);
                check(old.Next(here,[],[Dot("WaterLevelLeverA2",33,180),Dot("WaterLevelLeverL4",147,200),
                    Dot("WaterLevelLeverL1",142,310),Dot("WaterLevelLeverL3",143,220)]) == "e:143",
                    "Matlan update at L4 ignores missed A2 and restores L3 before L1");
            }
            {
                var pendingLever = Load("UnfinishedLever","G3_2_2");
                pendingLever.Next(here,[],[Dot("WaterLevelLever_FinalLever",725,100)]);
                pendingLever.Enter("G3_town",86);
                check(pendingLever.Next(here,[Tile("jungle_town"),Tile("jungle_town_staircase_mid_01")],
                    [Dot("WaypointTimePresent",733)]) != null && pendingLever.TravelCue()?.Area == "G3_2_2",
                    "III a trip to town before the lever is used cannot unlock the stairs");
            }
            foreach (string signal in new[] { "tracker", "pin", "target", "icon" })
            {
                string hero = "Drain" + signal;
                var mat = Load(hero,"G3_2_2",83);
                var handle = Dot("WaterLevelLever_FinalLever",726,100) with { CanTarget = true };
                mat.ObserveQuestStep(vaal, "Activate The Matlan Waterways");
                check(mat.Next(here,[],[handle]) == "e:726" && mat.TravelCue() == null,
                    hero + " standing by the lever is not activation");
                if (signal == "tracker") mat.ObserveQuestStep("Наследие ваал", "Поговорите с Альвой");
                if (signal == "pin") mat.ObserveQuestStep(vaal,
                    "Return to the Encampment and find Alva at the base of the Ziggurat");
                if (signal == "target") handle = handle with { CanTarget = false };
                if (signal == "icon") handle = handle with { IconComplete = true };
                check(mat.Next(here,[],[handle]) == null && mat.TravelCue() is { Area: null } &&
                    mat.ObjectiveText?.Contains("В город") == true, hero + " portal after activation");
                mat = Load(hero,"G3_2_2",83);
                check(mat.Next(here,[],[]) == null && mat.TravelCue() is { Area: null }, hero + " portal on relog");
                mat.Enter("G3_town",86);
                var stairs = Tile("jungle_town_staircase_mid_01",550);
                var past = Tile("jungle_town_past_staircase_mid_01",120);
                var matDoor = Dot("LowerDoorTransition",730,680);
                var city = Dot("SunkenCityEntrance",731,810);
                check(mat.Next(here,[past,stairs],[Dot("MultiplexPortal",732),Dot("WaypointTimePresent",733)]) == "t:" + stairs.Key &&
                    mat.TravelCue() == null, hero + " present stairs before door loads");
                check(mat.Next(stairs.Center,[stairs],[matDoor]) == "e:730", hero + " lower door");
                check(mat.Next(matDoor.Grid,[stairs],[city]) == "e:731", hero + " enter Drowned City");
            }
            {
                var city = Load("DrainedCamp","G3_town");
                var stairs = Tile("jungle_town_staircase_mid_01");
                city.ObserveQuestStep(vaal,"Talk to Alva");
                check(city.Next(here,[stairs],[]) == null, "III early Alva cannot lower water");
                check(city.Next(here,[stairs,Tile("jungle_town_waterlowered")],[]) == "t:" + stairs.Key,
                    "III lowered camp recovers stairs without lever history");
                city = Load("EnterCity","G3_town");
                city.ObserveQuestStep(vaal,"Enter The Drowned City");
                check(city.Next(here,[stairs],[]) == "t:" + stairs.Key, "III tracker recovers town descent");
                var idolCamp = Load("TempleIdol", "G3_town");
                idolCamp.ObserveItems(["ZigguratDoorKey"]);
                var lower = Tile("jungle_town_lower_entrance_01", 640);
                Poe2Live.Landmark[] descent = [Tile("jungle_town_past_staircase_mid_01", 140), stairs, lower];
                var alva = Dot("AlvaZigguratEncampmentZigguratKeyHeld", 741, 610);
                var templeDoor = Dot("LowerDoorTransition", 742, 660);
                check(idolCamp.Next(here, descent, [Dot("AlvaZigguratEncampmentPast")]) == "t:" + stairs.Key,
                    "III descend towards present Alva with idol");
                check(idolCamp.Next(stairs.Center, descent, []) == "t:" + lower.Key, "III approach lower landing");
                check(idolCamp.Next(stairs.Center, descent, [templeDoor, alva]) == "e:741", "III idol goes to Alva first");
                idolCamp.ObserveQuestStep(vaal, "Open the door to the Temple of Kopec");
                check(idolCamp.Next(stairs.Center, descent, [alva]) == "e:742", "III open Kopec skips stale Alva");
                idolCamp.ObserveQuestStep(vaal, "Enter the Temple of Kopec");
                idolCamp.Next(here, descent, []);
                idolCamp = Load("TempleIdol", "G3_town", 2);
                check(idolCamp.Next(here, descent, [alva]) == "t:" + stairs.Key, "III Kopec restart before door streams in");
                check(idolCamp.Next(here, descent, [templeDoor]) == "e:742", "III streamed Kopec entrance replaces stairs");
            }
            {
                var pastCamp = Load("PastCamp", "G3_town");
                var ascent = Tile("jungle_town_past_staircase_mid_01", 420);
                var landing = Tile("jungle_town_past_lower_entrance_01", 590);
                var utzaal = Tile("UtzaalCity_Transition_Past_01", 760);
                Poe2Live.Landmark[] campTiles = [Tile("jungle_town_staircase_mid_01", 110), ascent, landing, utzaal];
                pastCamp.ObserveQuestStep(vaal, "Enter Utzaal in the past");
                check(pastCamp.WantsTile(ascent.Path) && pastCamp.WantsTile(landing.Path) &&
                    pastCamp.Next(here, campTiles, [Dot("TimePortalPast")]) == "t:" + ascent.Key,
                    "III past camp descends before the blocked Utzaal tile");
                check(pastCamp.Next(ascent.Center, campTiles, []) == "t:" + landing.Key,
                    "III past stairs lead to the lower landing");
                pastCamp = Load("PastCamp", "G3_town");
                check(pastCamp.Next(landing.Center, campTiles, [Dot("AreaTransition_Animate", 743, 125)]) == "t:" + landing.Key,
                    "III past landing restart ignores distant transitions");
                check(pastCamp.Next(landing.Center, campTiles, [Dot("AreaTransition_Animate", 744, 708)]) == "e:744",
                    "III actual Utzaal transition supersedes the landing");
            }
            var seals = Load("Q067", "G2_6");
            var marks = new[] {Tile("TitanQuest01", 100), Tile("TitanQuest02", 300), Tile("TitanQuest03", 500), Tile("CentreTile_Larger", 800)};
            foreach (var m in marks.Take(3)) seals.Next(m.Center, marks, []);
            seals.ObserveQuestStep("A Crown of Stone", "Find and activate additional Ancient Seals");
            check(seals.Next(here, marks, []) == null && seals.ObjectiveKey == "activeSeals", "Q067 proximity cannot open grotto");
            seals = Load("Q067", "G2_6", 2);
            check(seals.Next(here, marks, [Dot("TitanValley_Switch2") with {CanTarget=true}]) == "e:31", "Q067 live seal after restart");
            seals.ObserveQuestStep("A Crown of Stone", "Enter the Titan Grotto at the Clasped Entry");
            check(seals.Next(here, marks, []) == "t:" + marks[3].Key, "Q067 explicit grotto entry");
            var vial = Load("Q130", "G5_3_1");
            vial.Enter("G5_town", 2);
            vial.ObserveQuestStep(supply, "Drink the Mysterious Vial");
            check(vial.Next(here, [], []) == null && vial.ObjectiveKey == "drinkVial", "Q130 drink reminder");
            vial = Load("Q130", "G5_town", 3);
            vial.Next(here, [], []);
            check(vial.ObjectiveKey == "drinkVial", "Q130 restart before drinking");
            vial.ObserveItems(["WaterWheelVial"]);
            check(vial.Next(here, [], []) == null && vial.ObjectiveKey == "drinkVial", "Q130 held vial still needs use");
            vial.ObserveItems([]);
            check(vial.Next(here, [], []) == null && vial.ObjectiveKey == "drinkVial", "Q130 empty inventory cannot grant the life passive");
            vial.ObserveCampaignRewards(passives.ToDictionary(x => x.Key, x => x.Key == 48343 || x.Value));
            vial = Load("Q130", "G5_town", 4);
            vial.ObserveQuestStep(supply, "Drink the Mysterious Vial");
            vial.Next(here, [], []);
            check(vial.ObjectiveKey is not ("drinkVial" or "vial") && vial.ObjectiveText?.Contains("флакон") != true,
                "Q130 active life passive retires stale drink text after restart");
            const string blighted="The Blighted", speak="Speak to Elwynian";
            var crypt=Load("skull","G5_8_2");
            var core=Tile("BlightCore01");
            crypt.ObserveQuestStep(blighted,"Summon Elwynian");
            crypt.ObserveQuestStep(blighted,speak);
            check(crypt.Next(here,[core],[])==null && crypt.ObjectiveKey=="cryptTalk" &&
                crypt.TravelCue()==null,"V first Elwynian dialogue stays inside crypt");
            crypt=Load("skull","G5_8_2",2);
            crypt.ObserveQuestStep("Заражённые","Поговорите с Эльвиниен");
            check(crypt.Next(here,[core],[])==null && crypt.ObjectiveKey=="cryptTalk" &&
                crypt.TravelCue()==null,"V early dialogue survives restart in Russian");
            crypt.ObserveQuestStep("Заражённые","Найдите источник заражения");
            check(crypt.Next(here,[core],[])=="t:"+core.Key,"V head to Blight core after local conversation");
            crypt.ObserveQuestStep(blighted,"Defeat the swarming Blighted monsters");
            crypt.ObserveQuestStep(blighted,"Defeat the Blighted Revulsion");
            crypt.ObserveQuestStep(blighted,speak);
            check(crypt.Next(here,[core],[Dot("PrimordialBlightBoss",47) with {HpCur=1,HpMax=1}])=="e:47" &&
                crypt.TravelCue()==null,"V stale early dialogue cannot retire live boss");
            crypt.ObserveQuestStep(blighted,"Pick up the Gemcrust Skull");
            crypt.Next(here,[],[]);
            check(crypt.ObjectiveKey=="takeSkull" && crypt.TravelCue()==null,"V collect skull before return");
            crypt.ObserveItems(["SpiritDraught3"]);
            crypt.ObserveQuestStep(blighted,"Consume the Gemcrust Skull");
            crypt.ObserveQuestStep(blighted,speak);
            crypt.Next(here,[],[]);
            check(crypt.ObjectiveKey=="useSkull" && crypt.ObjectiveText!.Contains("+40") &&
                crypt.TravelCue()==null,"V held skull takes priority over repeated dialogue");
            crypt=Load("skull","G5_8_2",3);
            crypt.ObserveItems(["SpiritDraught3"]);
            crypt.Next(here,[],[]);
            check(crypt.ObjectiveKey=="useSkull" && crypt.TravelCue()==null,"V restart before skull consumption");
            crypt.ObserveItems([]);
            crypt.ObserveQuestStep("Заражённые","Поговорите с Эльвиниен");
            var returnCryptEntrance = Tile("CryptEntrance_01") with { Footprint = new(2116,1495,276,207) };
            check(crypt.Next(here,[returnCryptEntrance],[])=="oriath/cryptReturn" && crypt.ObjectiveKey=="cryptReturn" &&
                crypt.TravelCue()==null,"V crypt returns to local entrance without a town portal");
            crypt=Load("skull","G5_8_2",4);
            crypt.Next(here,[],[]);
            check(crypt.ObjectiveKey=="cryptReturn" && crypt.TravelCue()==null,
                "V restart after late Elwynian dialogue");
            var legacyCryptDir=Directory.CreateDirectory(Path.Combine(folder.FullName,"oldCrypt"));
            var oldCrypt=new CampaignGuide(legacyCryptDir.FullName);
            oldCrypt.SelectCharacter("old","League");
            oldCrypt.Enter("G5_8_2",1);
            var cryptFile=legacyCryptDir.GetFiles("*.json").Single();
            var cryptSave=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(cryptFile.FullName))!;
            cryptSave["passed"]=new System.Text.Json.Nodes.JsonArray("blight");
            cryptSave["legs"]=new System.Text.Json.Nodes.JsonArray("tracker-stage/afterSkull");
            File.WriteAllText(cryptFile.FullName,cryptSave.ToJsonString());
            var recovered=new CampaignGuide(legacyCryptDir.FullName);
            recovered.SelectCharacter("old","League");
            recovered.Enter("G5_8_2",2);
            recovered.ObserveQuestStep(blighted,speak);
            recovered.ObserveQuestStep(blighted,"Find the Source of the Blight");
            check(recovered.Next(here,[core],[])=="t:"+core.Key && recovered.TravelCue()==null,
                "V dev.28 premature portal does not suppress crypt after restart");
            var dining = Load("Q138", "G5_11");
            dining.ObserveQuestStep(siege, "Speak to Elwynian");
            dining.ObserveQuestStep(siege, "Search the Estate for Busts (0/4)");
            var estateStairs = new[] {
                Tile("GrandStaircase_Lower_01") with { Center=new(840,448), Footprint=new(759,414,161,69) },
                Tile("GrandStaircase_Upper_01") with { Center=new(840,1552), Footprint=new(759,1518,161,69) },
                Tile("ThinWall_Door_01") with { Center=new(370,1630) },
                Tile("ThickWall_StBookshelf_01") with { Center=new(1220,1730) },
                Tile("ThinWall_Door_02") with { Center=new(420,640) }
            };
            var topFloor = new V(849,1604);
            var otherFloorBust = Dot("KeyBustDispenser4", 40) with { Grid = new(1301, 756) };
            check(dining.Next(topFloor, estateStairs, [otherFloorBust]) == null && dining.SearchAreas.Count == 2 &&
                dining.SearchAreas.All(s => s.Center.Y > 1000),
                "V bust search ignores a loaded bust on the other floor and marks the current floor");
            var actualBust = Dot("KeyBustDispenser1", 19) with { Grid = new(1270, 1700) };
            check(dining.Next(topFloor, estateStairs, [otherFloorBust, actualBust]) == "e:19" &&
                dining.StaticTarget("e:19") == actualBust.Grid && dining.SearchAreas.Count == 0,
                "V counted bust search routes to the observed bust on the current floor");
            dining.ObserveItems(["DominusBust1", "DominusBust2"]);
            check(dining.Next(topFloor, estateStairs, [otherFloorBust]) == "oriath/local/downstairs" &&
                dining.StaticTarget("oriath/local/downstairs") == new V(839.5f,1563.5f) &&
                dining.Next(new V(840,448), estateStairs, [otherFloorBust]) == "e:40",
                "V two inventory busts route to the central stairs and then to a bust downstairs");
            dining.ObserveQuestStep("Осада Ориата", "Поместите бюсты на постаменты");
            var socket = Dot("KeySocket2") with {CanTarget=true};
            check(dining.Next(here, [Tile("DiningArena")], [Dot("KeyBustDispenser1"), socket with {Id=8}]) == "e:8",
                "Q138 placement beats dispensers");
            dining = Load("Q138", "G5_11", 2);
            check(dining.Next(here, [], [socket with {CanTarget=false}]) == null && dining.ObjectiveKey == "placeBusts",
                "Q138 no invented plinth position");
            var dream = Load("Q150", "G6_5");
            var arena = Tile("CountessTempleArena_03",100);
            var door = Tile("CountessTempleArenaExit_01");
            dream.ObserveQuestStep(edge, "Defeat Oriana, the Fractured");
            for (int i=0; i<2; ++i)
                check(dream.Next(here, [arena,door], []) == "t:" + arena.Key, "Q150 no domain on approach");
            var orianaEntity = Dot("CountessDreamBoss", 70) with { HpMax = 100, HpCur = 0 };
            dream.ObserveQuestStep(edge, "Listen to Oriana");
            check(dream.Next(here,[arena,door],[orianaEntity]) == "t:" + arena.Key && dream.ObjectiveKey=="listenOriana",
                "VI Oriana's interlude follows the first fight and does not unlock the exit");
            dream.ObserveQuestStep(edge, "Defeat Oriana, the Fractured");
            check(dream.Next(here,[arena,door],[orianaEntity with { HpCur=45 }]) == "e:70" && dream.ObjectiveKey=="fightOriana",
                "VI the resumed Oriana fight follows the active boss");
            dream = Load("Q150", "G6_5", 2);
            dream.ObserveQuestStep(edge, "Enter the Domain of the Beast");
            dream.ObserveQuestStep(edge, "Listen to Oriana");
            check(dream.Next(here, [arena,door], []) == "t:" + door.Key, "Q150 explicit domain, ignore older text");

            var splitDream = Load("OrianaDisconnectedArena","G6_5");
            var oriPathTerrain = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1,240*120).ToArray(),240,120);
            for (int y=0;y<oriPathTerrain.Height;y++) oriPathTerrain.Walkable[y*oriPathTerrain.Width+110]=0;
            oriPathTerrain.Walkable[100*240+210]=0;
            var oriTreeRoom = Tile("Countess_TreeRoom_01",75) with { Footprint=new(60,85,30,30) };
            var oriArenaRoom = Tile("CountessTempleArena_03",160) with { Footprint=new(145,85,30,30) };
            var oriExitRoom = Tile("CountessTempleArenaExit_01",210) with { Footprint=new(195,85,30,30) };
            splitDream.ObserveQuestStep(edge,"Find Oriana");
            check(splitDream.Next(here,[oriTreeRoom,oriArenaRoom],[],oriPathTerrain)=="oriana:" + oriTreeRoom.Key,
                "VI find Oriana through the tree room on the entrance side of the disconnected arena");
            splitDream.ObserveQuestStep(edge,"Defeat Oriana, the Fractured");
            check(splitDream.Next(new V(130,100),[oriTreeRoom,oriArenaRoom],[],oriPathTerrain)=="oriana:" + oriArenaRoom.Key,
                "VI route to the arena after changing floors");
            splitDream.ObserveQuestStep(edge,"Enter the Domain of the Beast");
            var oriExitGoal = splitDream.Next(new V(160,100),[oriArenaRoom,oriExitRoom],[],oriPathTerrain);
            check(oriExitGoal=="oriana:" + oriExitRoom.Key && splitDream.StaticTarget(oriExitGoal) != oriExitRoom.Center,
                "VI use a reachable approach to the exit when the tile centre is blocked");
            var arrival = Load("Q145","G6_town");
            arrival.ObserveQuestStep(edge,"Travel to Corrupted Expanse");
            arrival = Load("Q145","G6_town",2);
            check(arrival.Next(here,[],[Dot("HoodedMentorAct6TownStart"), Dot("AreaTransition_Animate",32)])=="e:32",
                "Q145 no repeated introduction");
            var exitWalk = Load("G6TownExit", "G6_town");
            var town = Tile("G6_Town_Main_01") with { Center=new(322,552) };
            exitWalk.ObserveQuestStep(edge,"Travel to Corrupted Expanse");
            check(exitWalk.Next(town.Center,[town],[])=="expanse:" + town.Key &&
                exitWalk.StaticTarget("expanse:" + town.Key)==new V(334.5f,859.5f),
                "VI the exit approach continues past the town centre before the transition streams in");
            var expanse = Load("G6ExpanseMentor","G6_1");
            var expanseMentor = Dot("HoodedMentorCocoon", 73) with { Metadata = "Metadata/NPC/Four_Act6/HoodedMentorCocoon" };
            expanse.ObserveQuestStep(edge,"Speak to the Hooded One");
            check(expanse.Next(here,[],[])==null && expanse.ObjectiveKey=="expanseTalk" && expanse.WantsEntity(expanseMentor.Metadata),
                "VI Expanse retains the dialogue objective until the local actor is loaded");
            check(expanse.Next(here,[],[expanseMentor])=="e:73","VI Expanse introduction targets the Hooded One");
            expanse.ObserveQuestStep(edge,"Find a way to access Oriana's Dream");
            expanse.Next(here,[],[expanseMentor]);
            check(expanse.ObjectiveKey!="expanseTalk","VI completed Expanse dialogue releases the dream routes");
            expanse.SetProgress("asala",true);
            expanse.SetProgress("thaumaturge",true);
            expanse.SetProgress("tavakai",true);
            expanse.ObserveQuestStep(edge,"Return to the Hooded One");
            var centralRoom = Tile("CathedralHeart_01",230) with { Footprint = new(200,80,66,50) };
            var expanseTerrain = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1,320*220).ToArray(),320,220);
            expanseTerrain.Walkable[100*320+230]=0;
            var centerRoute = expanse.Next(here,[centralRoom],[],expanseTerrain);
            check(centerRoute != null && expanse.ObjectiveKey=="expanseReturn" &&
                expanse.StaticTarget(centerRoute) is { } mentorApproachPoint && mentorApproachPoint != centralRoom.Center &&
                centerRoute.StartsWith("expanse/mentor:",StringComparison.Ordinal),
                "VI approach the walkable central room before the Hooded One streams in");
            expanse.ObserveQuestStep(edge,"Speak to the Hooded One");
            check(expanse.Next(here,[],[expanseMentor])=="e:73" && expanse.ObjectiveKey=="expanseOriana",
                "VI returning after three rescues targets the second dialogue");
            foreach (var (area,title,npc,who) in new[] {
                ("G6_2","Saving the Sekhema","AsalaDreamRescue","Asala"),
                ("G6_3","Saving the Thaumaturge","DoryaniDreamRescue","Doryani"),
                ("G6_4","Saving the Chieftain","TavakaiDreamRescue","Tavakai") })
            {
                var rescue = Load(npc,area);
                var dreamMentor = Dot("HoodedMentorCocoon", 71);
                rescue.ObserveQuestStep(title,"Speak to the Hooded One");
                check(rescue.Next(here,[],[dreamMentor])=="e:71" && rescue.ObjectiveKey=="dreamMentor",
                    "VI talk to the local Hooded One before routing to the arena " + area);
                rescue.ObserveQuestStep(title,"Find a way to free " + who);
                rescue.Next(here,[],[dreamMentor]);
                check(rescue.ObjectiveKey!="dreamMentor","VI completed introduction releases the arena route " + area);
                rescue.ObserveQuestStep(title,"Open the Cocoon");
                rescue.ObserveQuestStep(title,"Speak to " + who);
                var actor=Dot(npc);
                rescue.Next(actor.Grid,[],[actor]);
                rescue=Load(npc,area,2);
                var rescueTarget = rescue.Next(actor.Grid,[],[actor]);
                check(area == "G6_4" ? rescueTarget == null && rescue.ObjectiveKey == "returnTavakai" :
                    rescueTarget == "e:31", "VI resume the correct rescue stage after restart " + area);
                rescue.ObserveQuestStep(title,"Quest Complete");
                check(rescue.Next(actor.Grid,[],[actor])==null && rescue.ObjectiveKey=="rescued","VI rescue confirmed "+area);
                var room = Tile(area switch { "G6_2" => "MeatChamber_01", "G6_3" => "Area_End_Transition", _ => "TavakaisDream_MeatChamber_01" })
                    with { Footprint = new(0,0,320,320) };
                var dreamExit = Dot("AreaTransition_Animate",72) with { Grid = new(150,160) };
                check(rescue.Next(here,[room],[actor,dreamExit])=="e:72",
                    "VI project the return route onto the actual exit after the rescue " + area);
            }
            foreach (var (area,title,npc,who,tileName,nextTile) in new[] {
                ("G6_2","Saving the Sekhema","AsalaDreamRescue","Asala","MeatChamber_01","Transition_FromRedRealm_01"),
                ("G6_3","Saving the Thaumaturge","DoryaniDreamRescue","Doryani","Area_End_Transition","Transition_FromTrailOfWorship_01") })
            {
                var departing = Load("depart-" + area,area);
                var chamber = Tile(tileName) with { Footprint = new(0,0,500,320) };
                var npcInRoom = Dot(npc,76);
                var transition = Dot("AreaTransition_Animate",77) with { CanTarget=true };
                departing.ObserveQuestStep(title,"Speak to " + who);
                check(departing.Next(here,[chamber],[npcInRoom,transition])=="e:76","VI talk while the rescue NPC is available " + area);
                check(departing.Next(here,[chamber],[transition with { CanTarget=false }])=="t:" + chamber.Key &&
                    departing.ObjectiveKey=="talkRescue","VI a closed exit cannot confirm the rescue " + area);
                check(departing.Next(here,[chamber],[transition])=="e:77" && departing.ObjectiveKey=="rescued" &&
                    departing.TravelCue()?.Area=="G6_1", "VI use the open chamber exit after the NPC leaves " + area);
                departing.Enter("G6_1",2);
                departing.ObserveQuestStep(edge,"Speak to the Hooded One");
                var onward = Tile(nextTile,460);
                check(departing.Next(here,[onward],[])=="t:" + onward.Key,"VI the open exit carries the rescue into the Expanse " + area);
            }
            var tavakaiReturn = Load("G6TavakaiReturn","G6_4");
            tavakaiReturn.ObserveQuestStep("Saving the Chieftain","Open the Cocoon");
            tavakaiReturn.ObserveQuestStep("Saving the Chieftain","Speak to Tavakai");
            var tavakaiRoom = Tile("TavakaisDream_MeatChamber_01") with { Footprint = new(200,20,280,160) };
            var expanseGate = Dot("AreaTransition_Animate",75) with { Grid = new(410,130) };
            check(tavakaiReturn.Next(here,[tavakaiRoom],[expanseGate])=="e:75" && tavakaiReturn.TravelCue()?.Area=="G6_1",
                "VI Tavakai's opened cocoon points to the Expanse without a conversation");
            tavakaiReturn.Enter("G6_1",2);
            tavakaiReturn.ObserveQuestStep(edge,"Speak to the Hooded One");
            var completedDream = Tile("Transition_FromJadePalace_01",100);
            var nextDream = Tile("Transition_FromRedRealm_01",400);
            check(tavakaiReturn.Next(here,[completedDream,nextDream],[])=="t:" + nextDream.Key,
                "VI route to an unfinished dream on return despite the stale initial dialogue");
            var domain = Load("Q151","G6_6_1");
            domain.ObserveQuestStep(edge,"Enter the Nexus of Nightmare");
            domain = Load("Q151","G6_6_1",2);
            check(domain.Next(here,[],[])==null && domain.ObjectiveKey=="enterNexus","Q151 no premature epilogue");
            var splitNexus = Load("G6NexusPassages","G6_6_2");
            var nexusTerrain = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1,450*160).ToArray(),450,160);
            for (int y=0;y<nexusTerrain.Height;y++)
            {
                nexusTerrain.Walkable[y*450+140]=0;
                nexusTerrain.Walkable[y*450+320]=0;
            }
            var firstDrop = Tile("Nexus_ThickWall_CcTransitionDown_New_01",125) with { Footprint=new(110,80,30,40) };
            var returnAscent = Tile("Nexus_ThickWall_CcTransitionUp_New_01",173) with { Footprint=new(160,80,30,40) };
            var secondDrop = Tile("Nexus_ThickWall_CcTransitionDown_New_02",288) with { Footprint=new(270,80,40,40) };
            var beastArena = Tile("Nexus_BeastArena_01",410) with { Footprint=new(390,80,40,40) };
            var nexusMarks = new[] { firstDrop, returnAscent, secondDrop, beastArena };
            var reversePortal = Dot("PortalTransition",520,173) with { CanTarget=true };
            var forwardPortal = Dot("PortalTransition",521,304) with { CanTarget=true };
            splitNexus.ObserveQuestStep(edge,"Locate the Beast");
            check(splitNexus.Next(here,nexusMarks,[],nexusTerrain)=="nexus/approach:"+firstDrop.Key &&
                splitNexus.ObjectiveKey=="nexusPassage","VI Nexus uses the departure on the reachable layer");
            var secondLeg = splitNexus.Next(new V(174,100),nexusMarks,[reversePortal,forwardPortal],nexusTerrain);
            check(secondLeg=="nexus/approach:"+secondDrop.Key && splitNexus.StaticTarget(secondLeg)==forwardPortal.Grid,
                "VI Nexus follows the live forward descent instead of the nearer arrival ascent");
            check(splitNexus.Next(new V(350,100),nexusMarks,[],nexusTerrain)=="nexus/approach:"+beastArena.Key &&
                splitNexus.ObjectiveKey=="fightBeast","VI Nexus retargets the arena after crossing layers");
            var nexus = Load("G6Refuge","G6_6_2");
            nexus.ObserveQuestStep(edge,"Travel to the Ziggurat Refuge");
            check(nexus.TravelCue()?.Area=="G_Endgame_Town","VI final quest highlights the Ziggurat Refuge on the world map");
            var temple = Load("Q099","G3_town");
            temple.ObserveQuestStep(vaal,"Open the door to the Temple of Kopec");
            check(temple.Next(here,[],[Dot("LowerDoorTransition")])=="e:31","Q099 key step directs to door");
            temple.ObserveQuestStep(vaal,"Speak to Doryani in Ziggurat Encampment");
            temple.ObserveQuestStep(vaal,"Use the Gateway");
            temple=Load("Q099","G3_town",2);
            check(temple.Next(here,[],[Dot("TimePortalPast")])=="e:31","Q104 gateway after Doryani");
            var island=Load("Q117","G4_7");
            island.ObserveQuestStep("The Search","Explore the Islands");
            check(island.TravelCue()==null,"IV generic exploration does not finish Shrike");
            island.ObserveQuestStep("The Search","Witness The Hooded One");
            check(island.Next(here,[],[Dot("HoodedMentorShrikeIslandSummon@50")])=="e:31","IV witness fragment");
            island.ObserveQuestStep("The Search","Explore the Islands");
            check(island.TravelCue() is {Area:null},"IV leave after scene");
            var lastIsland = Load("ShrikeMentor","G4_7");
            const string makoruReturn = "Speak to Makoru in Kingsmarch";
            lastIsland.ObserveQuestStep("The Search",makoruReturn);
            check(!lastIsland.CanReturnToShip && lastIsland.ObjectiveKey != "islandMakoru","IV global Makoru text cannot clear island");
            lastIsland.ObserveQuestStep("The Search","Speak to the Hooded One");
            check(lastIsland.Next(here,[],[Dot("HoodedMentorShrikeIslandSummon@50")])=="e:31" &&
                !lastIsland.CanReturnToShip,"IV Shrike keeps mentor before talk");
            lastIsland = Load("ShrikeMentor","G4_7");
            lastIsland.ObserveQuestStep("The Search",makoruReturn);
            check(lastIsland.Next(here,[],[Dot("HoodedMentorShrikeIslandSummon@50")])==null &&
                lastIsland.CanReturnToShip && lastIsland.ObjectiveText=="Вернитесь на корабль","IV Makoru replaces saved mentor even while NPC remains");
            lastIsland.ObserveQuestStep("The Search","Speak to the Hooded One");
            check(lastIsland.Next(here,[],[Dot("BoatCaptainFemale",x:130)])=="e:31" &&
                lastIsland.ObjectiveKey=="islandCaptain" && !lastIsland.CanReturnToShip,"IV captain takes over after return");
            var caravan = Load("caravan", "G2_town");
            var table = Dot("MapTable");
            var exit = Dot("ExitTransition", 32) with {CanTarget=true};
            caravan.ObserveQuestStep("След Порчи", "Обследуйте места присутствия Порчи");
            check(caravan.Next(here, [], [table, exit]) == "e:31" && caravan.TravelCue() is {Area:"G2_10_1", Expedition:true},
                "II prefer Mawdun, ignore unrelated exits");
            caravan.ObserveCaravanExit(["Mawdun Quarry"]);
            check(caravan.Next(here, [], [table, exit]) == "e:32" && caravan.TravelCue() == null, "II confirmed exit replaces table");
            caravan = Load("caravan", "G2_town", 2);
            check(caravan.Next(here, [], [table, exit]) == "e:31","II restart discards exit observation");
            caravan.Enter("G2_10_2", 3);
            caravan.ObserveQuestStep(trail,"Return to the Caravan with the Defector");
            caravan.Enter("G2_town", 4);
            check(caravan.Next(here, [], [table]) == "e:31" && caravan.TravelCue()?.Area=="G2_2", "II passage after mine without a gate visit");
            caravan.ObserveQuestStep(trail,"Talk to Risu about the closed Gates");
            check(caravan.Next(here, [], [Dot("RisuCouncil")]) == "e:31", "II Risu at closed gates");
            caravan.ObserveQuestStep(trail,"Use the Desert Map to travel to Traitor's Passage");
            check(caravan.Next(here, [], [table]) == "e:31" && caravan.TravelCue()?.Area=="G2_2", "II after gates go to Passage");
            const string gates = "Use the Desert Map to travel to the Halani Gates";
            const string council = "Talk to Risu about the closed Gates";
            const string passage = "Use the Desert Map to travel to Traitor's Passage";
            var freed = risu with {CanTarget=true};
            var councilRisu = Dot("RisuCouncil",40);
            var asala = Dot("MarakethMatriarchCouncil",41);
            var silent = Load("silent","G2_10_2");
            silent.Next(here,[bunker],[rudja with {HpCur=0},cage,risu]);
            silent.Enter("G2_town",2);
            var portal = Dot("MultiplexPortal",46,103);
            var eyeSale = Load("EyeSale","G4_4_1");
            eyeSale.Enter("G4_town",2);
            eyeSale.ObserveQuestStep("The Search","Travel to Arastas");
            var dock = new Poe2Live.Landmark("KalguurShip_Town_01_ghost","dock",new V(400,100),1);
            var makoru = Dot("BoatCaptainFemale",68,400);
            check(eyeSale.Next(here,[dock],[portal,makoru])=="e:46" && eyeSale.ObjectiveKey=="returnPortal" &&
                eyeSale.TravelCue()==null,"IV Eye portal beats Arastas sailing on arrival");
            eyeSale = Load("EyeSale","G4_town",2);
            check(eyeSale.Next(new V(160,100),[dock],[portal,makoru])=="e:46" &&
                eyeSale.ObjectiveText!.Contains("Око Хинекоры"),"IV Eye portal after sale and restart");
            check(eyeSale.Next(new V(160,100),[dock],[])=="e:46","IV portal survives a blank loading frame");
            check(eyeSale.Next(new V(160,100),[dock],[makoru,Dot("Waypoint",69)])=="e:68","IV missing Eye portal restores Makoru");
            eyeSale.Enter("G4_4_3",3);
            eyeSale.Enter("G4_town",4);
            eyeSale.ObserveQuestStep("The Search","Travel to Arastas");
            check(eyeSale.Next(here,[dock],[portal,makoru])=="e:68","IV completed Eye keeps Arastas voyage");
            silent.Next(here,[],[portal,table]); // arrive, then move away from our portal
            check(silent.Next(new V(150,100),[],[portal,table])=="e:46" && silent.ObjectiveKey=="returnPortal",
                "II kill alone cannot skip the cage when leaving early");
            check(silent.Next(here,[],[councilRisu,portal,table])=="e:40",
                "II visit 63 visible council Risu overrides the mine portal without tracker text");
            check(silent.Next(new V(295,100),[],[councilRisu,table])=="e:31" &&
                silent.TravelCue()?.Area=="G2_2","II visit 63 council approach leads to Passage");
            var direct = Load("direct","G2_10_2");
            direct.ObserveQuestStep(trail,"Talk to the Defector");
            direct = Load("direct","G2_10_2");
            direct.ObserveQuestStep("What Lies Sealed",gates);
            check(direct.Next(here,[],[freed])=="e:39","II unrelated quest cannot complete dialogue");
            direct.ObserveQuestStep(trail,gates);
            direct.ObserveQuestStep("What Lies Sealed","Speak to Varric");
            check(direct.Next(here,[],[freed,cage with {CanTarget=false}])==null &&
                direct.ObjectiveKey=="toHalani" && direct.TravelCue() is {Area:null,Label:"В город · Рису"},
                "II live 11 to 13 releases targetable Risu immediately");
            direct = Load("direct","G2_10_2",2);
            direct.ObserveQuestStep(trail,"Question the Faridun Defector");
            check(direct.Next(here,[],[freed,cage])==null && direct.ObjectiveKey=="toHalani",
                "II restart and stale objective cannot restore the prisoner");
            direct = Load("direct","G2_town",3);
            check(direct.Next(here,[],[councilRisu,asala,table,exit])=="e:40" &&
                direct.TravelCue()==null,"II cold start in town leads to Risu, not the locked gates");
            direct.ObserveCaravanExit(["Ворота Халани"]);
            check(direct.Next(new V(295,100),[],[councilRisu,table,exit])=="e:31" &&
                direct.TravelCue() is {Area:"G2_2", Expedition:true},"II stale Halani exit cannot replace Passage map");
            direct.ObserveCaravanExit(["Тропа изменницы"]);
            check(direct.Next(here,[],[table,exit])=="e:32" && direct.TravelCue()==null,
                "II localized Passage exit replaces desert map");
            // dev.28 sent the player to the closed gate before the caravan dialogue.
            direct.Enter("G2_3a",4);
            direct.Next(here,[],[Dot("AreaTransition_Animate",42)]);
            direct.ObserveQuestStep(trail,gates);
            check(direct.Next(here,[],[])=="e:42" && direct.ObjectiveText!.Contains("Рису"),
                "II lingering map prompt inside closed gates returns to caravan");
            direct.ObserveQuestStep(trail,council);
            check(direct.Next(here,[],[councilRisu])=="e:42",
                "II reach caravan before Risu at gates");
            direct.Enter("G2_town",5);
            check(direct.Next(here,[],[table,councilRisu,asala])=="e:40","II gate instruction survives town load");
            direct.ObserveQuestStep(trail,"Talk to Asala about Risu's information");
            check(direct.Next(here,[],[table,councilRisu,asala])=="e:31" &&
                direct.TravelCue()?.Area=="G2_2","II Asala prompt after Risu goes straight to Passage");
            direct=Load("direct","G2_town",8);
            direct.ObserveQuestStep(trail,gates);
            check(direct.Next(here,[],[table,councilRisu,asala])=="e:31" &&
                direct.TravelCue()?.Area=="G2_2","II stale gates cannot displace Passage after relog");
            direct.ObserveQuestStep(trail,passage);
            check(direct.Next(here,[],[table,councilRisu,asala,exit])=="e:31" &&
                direct.TravelCue()?.Area=="G2_2","II release Asala for passage map");
            direct.ObserveQuestStep(trail,"Ascend Traitor's Passage");
            check(direct.Next(here,[],[table,exit with {CanTarget=false}])==null &&
                direct.Next(here,[],[table,exit])=="e:32" && direct.TravelCue()==null,"II board enabled Passage exit only");
            var localized=Load("localized","G2_town");
            localized.ObserveQuestStep("След Порчи","Поднимитесь по Тропе изменницы");
            check(localized.Next(here,[],[table,exit])=="e:32" && localized.ObjectiveText!.Contains("Тропа изменницы"),
                "II localized instruction already requires the exit");
            direct.Enter("G2_2",6);
            direct.Next(here,[],[freed,table,exit]);
            check(direct.ObjectiveKey is not ("exitTraitor" or "caravanExit" or "freeRisu"),"II leave caravan stage behind");

            foreach (var instruction in new[]{council, "Поговорите с Асалой о предоставленных Рису сведениях", passage})
            {
                var early=Load("early"+instruction.Length,"G2_3a");
                early.Enter("G2_10_2",2);
                early.ObserveQuestStep(trail,"Talk to the Defector");
                early.ObserveQuestStep(trail,instruction);
                check(early.Next(here,[],[freed])==null && early.TravelCue() is {Area:null},
                    "II early gates still leave mine for "+instruction);
                early.Enter("G2_town",3);
                check(early.Next(here,[],[councilRisu,asala,table])==
                    (instruction==council ? "e:40" : "e:31") &&
                    (instruction==council || early.TravelCue()?.Area=="G2_2"),"II early gates skip obsolete stops for "+instruction);
            }
            foreach (var oldStage in new[]{"toHalani","townAsala"})
            {
                var oldDir=Directory.CreateDirectory(Path.Combine(folder.FullName,oldStage));
                var old=new CampaignGuide(oldDir.FullName);
                old.SelectCharacter("legacy","League");
                old.Enter("G2_town",1);
                var file=oldDir.GetFiles("*.json").Single();
                var save=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file.FullName))!;
                save["origin"]="G2_3a";
                save["pending"]=oldStage;
                save["legs"]=new System.Text.Json.Nodes.JsonArray("asalaCamp","risu","tracker-stage/"+oldStage,"zarka");
                save["passed"]=new System.Text.Json.Nodes.JsonArray("rudja","risuReady");
                File.WriteAllText(file.FullName,save.ToJsonString());
                var upgraded=new CampaignGuide(oldDir.FullName);
                upgraded.SelectCharacter("legacy","League");
                upgraded.Enter("G2_town",2);
                check(upgraded.Next(here,[],[table,Dot("RisuCaravan",44),asala])==
                    (oldStage=="toHalani" ? "e:44" : "e:31"),"II restore dev.28 "+oldStage);
                upgraded.ObserveQuestStep("След Порчи","Поговорите с Асалой о предоставленных Рису сведениях");
                check(upgraded.Next(here,[],[table,councilRisu,asala])=="e:31" &&
                    upgraded.TravelCue() is {Area:"G2_2",Label:"Сюда · Тропа изменницы",Expedition:true},
                    "II restore dev.28 map without visiting Asala or Halani");
            }
            const string trialQuest="Ascent to Power";
            const string stormStep="Return to the Caravan and speak to Zarka";
            const string trialStep="Return to the Ardura Caravan and speak to Zarka";
            var stormGuide=Load("storm","G2_3");
            stormGuide.SetProgress("tower",true);
            var stormMarks=new[]{Tile("boss_arena",1200),Tile("CliffBorderOuter_Transition",100),
                Tile("GatesSubcanyonTracks_Long_1",100),Tile("GatesSubcanyonTracks_Long_1",376),
                Tile("GatesSubcanyonTracks_Long_1",652)};
            var stormPoint=Dot("Checkpoint",389,455);
            stormGuide.ObserveQuestStep(trialQuest,trialStep);
            stormGuide.ObserveQuestStep("A Call to Arms","Travel to The Ardura Caravan");
            stormGuide.ObserveQuestStep("Other",stormStep);
            check(stormGuide.Next(here,stormMarks,[stormPoint])=="e:389" && stormGuide.TravelCue()==null,
                "II trial and unrelated caravan instructions do not skip the storm");
            stormGuide.ObserveQuestStep(trail,stormStep);
            stormGuide.ObserveQuestStep(trialQuest,trialStep);
            check(stormGuide.Next(here,stormMarks,[stormPoint])==null && stormGuide.ObjectiveKey=="stormReturn"
                && stormGuide.TravelCue()?.Label=="В город · Зарка","II live tracker retires storm checkpoint");
            stormGuide=Load("storm","G2_3",2);
            check(stormGuide.Next(here,stormMarks,[stormPoint])==null && stormGuide.TravelCue()?.Label=="В город · Зарка",
                "II keep storm portal through relog without tracker");
            stormGuide.Enter("G2_town",3);
            var stormNpc=Dot("MarakethMystic",587);
            check(stormGuide.Next(here,[],[stormNpc,table,portal])=="e:587",
                "II storm story dialogue survives return to caravan without a fresh tracker");
            stormGuide.ObserveQuestStep(trail,stormStep);
            check(stormGuide.Next(stormNpc.Grid,[],[stormNpc,table])=="e:587" && stormGuide.ObjectiveKey=="stormZarka",
                "II approach alone does not clear active Zarka instruction");
            const string orbala="Speak to Asala to learn about Orbala's footsteps";
            const string trialMap="Use the Desert Map to travel to the Trial of the Sekhemas";
            stormGuide=Load("storm","G2_town",3);
            stormGuide.ObserveQuestStep(trail,orbala);
            stormGuide.ObserveQuestStep(trialQuest,trialMap);
            stormGuide.ObserveQuestStep("A Call to Arms","Speak to Varric");
            check(stormGuide.Next(here,[],[stormNpc,Dot("MarakethMatriarchCouncil",588),table])=="e:588"
                && stormGuide.TravelCue()==null, "II live Orbala dialogue supersedes Zarka despite simultaneous side quests");
            stormGuide=Load("storm","G2_town",4);
            stormGuide.ObserveQuestStep(trail,"Speak to Asala");
            stormGuide.ObserveQuestStep(trail,stormStep);
            check(stormGuide.Next(here,[],[stormNpc,Dot("MarakethMatriarchCouncil",588)])=="e:588",
                "II next story step releases Zarka and ignores stale return");
            stormGuide.ObserveQuestStep(trail,"Retrace the legendary Orbala's path to recreate the Horn of the Vastiri");
            stormGuide.ObserveQuestStep(trialQuest,"Use the Desert Map to travel to the Trial of the Sekhemas");
            check(stormGuide.Next(here,[],[stormNpc,table])=="e:31" &&
                stormGuide.TravelCue() is {Area:"G2_5_1", Expedition:true} &&
                stormGuide.ObjectiveText!.Contains("Земли мастодонтов"),
                "II after Asala the map highlights Mastodon Badlands, never Sekhemas");
            stormGuide.SetProgress("sekhemaMap",true);
            stormGuide.SetProgress("sekhemaZarka",true);
            stormGuide=Load("storm","G2_town",5);
            stormGuide.ObserveQuestStep(trialQuest,trialMap);
            stormGuide.ObserveCaravanExit(["Trial of the Sekhemas"]);
            check(stormGuide.Next(here,[],[stormNpc,table,exit])=="e:31" &&
                stormGuide.TravelCue()?.Area=="G2_5_1","II ignore dev.32 flags and active trial exit after relog");
            stormGuide.ObserveCaravanExit(["Mastodon Badlands"]);
            check(stormGuide.Next(here,[],[stormNpc,table,exit])=="e:32" && stormGuide.TravelCue()==null &&
                stormGuide.ObjectiveText!.Contains("Земли мастодонтов"),"II leave caravan at the story destination");
            var fresh=Load("freshOrbala","G2_town");
            fresh.ObserveQuestStep(trail,orbala);
            check(fresh.Next(here,[],[Dot("MarakethMatriarchWalk",588),table])=="e:588" &&
                fresh.ObjectiveKey=="afterStormFight","II unambiguous Asala instruction on a fresh save");
            fresh.ObserveQuestStep(trail,"Return to Zarka to obtain the Horn of the Vastiri");
            check(fresh.Next(here,[],[stormNpc,table])=="e:587" && fresh.ObjectiveKey=="horn",
                "II horn hand-in is a separate Zarka visit");
            fresh.ObserveQuestStep(trail,"Use the Desert Map to return to the Sandstorm at the Halani Gates");
            var front = Tile("caravan_front_01", 552);
            check(fresh.Next(here,[front],[stormNpc,table,exit])=="e:31" && fresh.ObjectiveKey=="sandstorm" &&
                fresh.TravelCue() is { Area:"G2_3s", Expedition:true },
                "II return to the sandstorm map marker, not the normal Halani exit or Deshar");
            fresh = Load("freshOrbala","G2_town",2);
            fresh.ObserveCaravanExit(["The Halani Gates"]);
            check(fresh.Next(here,[front],[stormNpc,exit])=="t:"+front.Key && fresh.TravelCue()?.Area=="G2_3s",
                "II sandstorm survives restart and ignores a same-name exit when the table is out of range");
            fresh.ObserveQuestStep(trail,"Use the Horn of the Vastiri to clear the Sandstorm");
            var clearStorm = Dot("ClearSandstorm",589,676);
            check(fresh.WantsEntity(clearStorm.Metadata) && fresh.Next(here,[front],[table,exit,clearStorm])=="e:589" &&
                fresh.TravelCue()==null && fresh.ObjectiveKey=="useHorn","II horn object at bow, not the table or exit");
            check(fresh.Next(here,[front],[table])=="e:589" && fresh.StaticTarget("e:589")==clearStorm.Grid,
                "II keep the fixed horn through a missing entity frame");
            fresh = Load("freshOrbala","G2_town",3);
            fresh.ObserveQuestStep(trail,"Use the Desert Map to return to the Sandstorm");
            check(fresh.Next(here,[front],[table,exit])==null && fresh.ObjectiveKey=="useHorn" && fresh.TravelCue()==null,
                "II stale tracker or table cannot restart the trip or invent a horn location");
            check(fresh.Next(here,[front],[clearStorm with {Id=591},table])=="e:591",
                "II resolve the horn again in the new instance");
            fresh.ObserveQuestStep(trail,"Speak to Asala");
            check(fresh.Next(here,[front],[Dot("MarakethMatriarchCouncil",590),table])=="e:590" &&
                fresh.ObjectiveKey=="afterHorn" && fresh.TravelCue()==null,"II Asala after horn before Deshar");
            fresh.ObserveQuestStep(trail,"Use the Desert Map to travel to Deshar");
            check(fresh.Next(here,[front],[table,exit,stormNpc])=="e:31" && fresh.TravelCue()?.Area=="G2_8",
                "II after Asala route to Deshar");
            fresh.ObserveCaravanExit(["Deshar"]);
            check(fresh.Next(here,[front],[table,exit])=="e:32" && fresh.TravelCue()==null,
                "II leave for Deshar only after caravan arrival");
            // Live Deshar: the arena was 687 cells from the actual Fallen Dekhara.
            const string toll = "Tradition's Toll";
            var deshar = Load("deshar", "G2_8");
            var falseArena = Tile("Forgotten Corpses") with { Center = new(2231, 851) };
            var mourning = Tile("Path of Mourning") with { Center = new(2541.5f, 2024) };
            var soldier = Dot("SpireCorpseChest", 701) with
                { Metadata = "Metadata/Chests/SpireCorpseChest", Grid = new(1772.5f, 1362.5f) };
            var note = Dot("note", 702) with
                { Metadata = "Metadata/Items/QuestItems/Gallows/Act2/SuicideNote", Grid = new(1770, 1362) };
            var anOldSave = Directory.GetFiles(folder.FullName, "*.json").Single(path =>
                System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!["character"]!.GetValue<string>() == "deshar");
            var oldDeshar = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(anOldSave))!;
            oldDeshar["reached"] = new System.Text.Json.Nodes.JsonArray("letter");
            File.WriteAllText(anOldSave, oldDeshar.ToJsonString());
            deshar = Load("deshar", "G2_8");
            check(deshar.Next(here, [falseArena], []) == null && deshar.ItemHint?.Contains("тело солдата") == true,
                "II unrelated arena never marks the letter, including old proximity saves");
            deshar.Next(here, [falseArena, mourning], []);
            deshar.ObserveQuestStep(toll, "Look for the owner of the abandoned rhoa in Deshar");
            check(deshar.Next(here, [falseArena, mourning], [Dot("MarakethZombieCorpse@28")]) == null &&
                deshar.ObjectiveText?.Contains("солдата") == true, "II active search overrides an early exit, ignoring zombie corpses");
            check(deshar.WantsEntity(soldier.Metadata) && deshar.WantsEntity(note.Metadata) &&
                deshar.Next(new(1734.5f,1380.5f), [falseArena, mourning], [soldier]) == "e:701" &&
                deshar.StaticTarget("e:701") == soldier.Grid, "II direct line to the measured Fallen Dekhara");
            check(deshar.Next(soldier.Grid, [mourning], [soldier with { Opened=true }]) == "e:701" &&
                deshar.Next(soldier.Grid, [mourning], []) == "e:701", "II approach, opening and lost frame do not confirm pickup");
            deshar = Load("deshar", "G2_8", 2);
            check(deshar.Next(here, [falseArena, mourning], []) == null && deshar.StaticTarget("e:701") == null &&
                deshar.Next(here, [mourning], [soldier with { Id=705 }]) == "e:705",
                "II restart keeps search but resolves the current instance");
            check(deshar.Next(here, [falseArena, mourning], [soldier, note]) == "e:702" && deshar.ItemHint != null,
                "II letter on the ground outranks the body");
            deshar.ObserveItems(["SuicideNote"]);
            check(deshar.Next(here, [falseArena, mourning], [soldier, note]) == "t:"+mourning.Key && deshar.ItemHint == null,
                "II inventory releases the path of mourning");
            deshar.ObserveItems([]);
            deshar = Load("deshar", "G2_8", 3);
            check(deshar.Next(here, [falseArena, mourning], [soldier, note]) == "t:"+mourning.Key && deshar.ItemHint == null,
                "II no return to the corpse after hand-in or relog");
            var corpseRefresh = Load("corpseRefresh", "G2_8");
            var earlierCorpse = soldier with { Id = 474, Grid = new(1914.5f, 1772.5f) };
            var activeCorpse = soldier with { Id = 475, Grid = new(2018.5f, 1772.5f), CanTarget = true, Poi = true };
            var desharPlayer = new System.Numerics.Vector2(2004.72f, 1741.96f);
            check(corpseRefresh.Next(desharPlayer, [mourning], [earlierCorpse]) == "e:474" &&
                corpseRefresh.Next(desharPlayer, [mourning], [earlierCorpse with { CanTarget = false }, activeCorpse]) == "e:475" &&
                corpseRefresh.StaticTarget("e:475") == activeCorpse.Grid, "II active Deshar corpse replaces a cached position");
            var recovery = Load("letterRecovery", "G2_8");
            recovery.ObserveItems(["SuicideNote"]);
            recovery.SetProgress("jamanra", true);
            recovery.Enter("G2_town", 2);
            recovery.ObserveItems([]);
            var caravanPad = Dot("Waypoint", 34) with { Grid = new(345.5f, 172.5f) };
            var shambrin = Dot("MarakethTrader", 13) with { Grid = new(355.5f, 265.5f) };
            check(recovery.Next(here, [], [caravanPad, shambrin]) == "e:34" && recovery.TravelCue()?.Area == "G2_8",
                "II recovery routes to the Deshar waypoint despite stale letter history");
            recovery.Enter("G2_8", 3);
            recovery.ObserveItems([]);
            check(recovery.Next(here, [mourning], [soldier]) == "e:701" &&
                recovery.Next(here, [mourning], [soldier, note]) == "e:702", "II recover the letter at its current position");
            recovery.ObserveItems(["SuicideNote"]);
            check(recovery.Next(here, [mourning], [soldier, note]) == null &&
                recovery.TravelCue()?.Area == "G2_town", "II recovered letter points back to the caravan");
            recovery.Enter("G2_town", 4);
            recovery.ObserveItems(["SuicideNote"]);
            check(recovery.Next(shambrin.Grid, [], [caravanPad, shambrin]) == "e:13" &&
                recovery.StaticTarget("e:13") == shambrin.Grid && recovery.TravelCue() == null,
                "II return the recovered letter to Shambrin");
            recovery.ObserveItems(["FinalLetterSkillBook"]);
            check(recovery.Next(here, [], [caravanPad, shambrin]) == null &&
                recovery.ObjectiveText?.Contains("Использовать книгу +2") == true && recovery.TravelCue() == null,
                "II book in the bag suppresses the Deshar detour");
            var noteTracker = Load("noteTracker", "G2_8");
            noteTracker.ObserveQuestStep("Unrelated", "Return the letter to someone in the Ardura Caravan");
            check(noteTracker.Next(here, [mourning], [soldier]) == "e:701", "II letter tracker scoped to the quest");
            noteTracker.ObserveQuestStep(toll, "Return the letter to someone in the Ardura Caravan");
            noteTracker = Load("noteTracker", "G2_8");
            check(noteTracker.ItemHint == null && noteTracker.Next(here, [mourning], [soldier, note]) == "t:"+mourning.Key,
                "II actual return instruction covers a missed bag snapshot");
            var noteRu = Load("noteRu", "G2_8");
            noteRu.ObserveQuestStep("Дань традиции", "Верните прощальное письмо");
            check(noteRu.ItemHint == null && noteRu.Next(here, [mourning], [soldier]) == "t:"+mourning.Key,
                "II localized instruction also confirms pickup");
            var asc=Load("barya","G2_2");
            var gatesTile=Tile("The Halani Gates");
            var balbala=Dot("Balbala",601) with {HpCur=0,HpMax=10};
            var barya=Dot("barya",602) with {Metadata="Metadata/Items/QuestItems/Sanctum/SanctumKeyQuest"};
            check(asc.Next(here,[gatesTile],[balbala])==null && asc.ObjectiveText!.Contains("барью"),
                "II wait for the Barya before leaving");
            check(asc.Next(here,[gatesTile],[barya])=="e:602","II collect Barya");
            asc.ObserveItems(["SanctumKeyQuest"]);
            check(asc.Next(here,[gatesTile],[])=="t:"+gatesTile.Key,"II Barya still requires the story gates");
            asc.Enter("G2_3",2);
            asc.SetProgress("tower",true);
            asc.Enter("G2_town",3);
            var mystic=Dot("MarakethMystic",603);
            asc.ObserveQuestStep(trialQuest,"Return to the Ardura Caravan");
            check(asc.Next(here,[],[mystic,table])=="e:31" && asc.TravelCue()?.Area=="G2_5_1",
                "II Barya and the trial tracker do not require a separate Zarka visit");
            asc.ObserveQuestStep("Восхождение к власти","Откройте карту пустыни и отправляйтесь к Испытанию Сехем");
            check(asc.Next(here,[],[mystic,table])=="e:31" &&
                asc.TravelCue() is {Area:"G2_5_1",Expedition:true},"II Russian trial tracker cannot redirect the caravan");
            asc.Enter("G2_13",4);
            check(asc.Next(here,[],[Dot("SanctumRelicDevice")])==null && asc.ObjectiveText==null,
                "II lobby alone is enough, no altar objective");
            asc=Load("barya","G2_town",5);
            asc.ObserveQuestStep(trialQuest,"Use the Desert Map to travel to the Trial of the Sekhemas");
            check(asc.Next(here,[],[mystic,table,portal])=="e:31" && asc.TravelCue()?.Area=="G2_5_1",
                "II skip trial, relog and resume Badlands even with stale trial tracker");
            var approach=Load("trialApproach","G2_town");
            approach.SetProgress("tower",true);
            approach.SetProgress("tusks",true);
            approach.ObserveQuestStep(trialQuest,trialMap);
            check(approach.Next(here,[],[mystic,table])=="e:31" && approach.TravelCue()?.Area=="G2_4_1",
                "II optional trial cannot override the later route to Keth");
            const string sun = "Реликвия клана Солнца · убивайте гиен";
            const string serpent = "Реликвия клана Кабалы · убивайте монстров по пути";
            foreach (var (zone, relic, other, prompt) in new[]
            {
                ("G2_5_2", "MedallionHyenaClan", "MastodonTusks", sun),
                ("G2_4_1", "MedallionSerpentClan", "SerpentClanCasterBossDrop", serpent)
            })
            {
                var name = "hint" + zone;
                var g = Load(name, zone);
                var both = g.ItemHint;
                check(both?.StartsWith(prompt + "   |   ") == true, zone + " separate relic and boss sources before drop");
                var drop = Dot(relic) with { Metadata = "Metadata/Items/QuestItems/Gallows/Act2/" + relic };
                check(g.Next(here, [], [drop]) == "e:31" && g.ObjectiveKey == "pickup/" + relic && g.ItemHint == both,
                    zone + " ground line does not count as pickup or replace item hint");
                g.ObserveItems([other]);
                check(g.ItemHint == prompt, zone + " boss item does not clear relic");
                g = Load(name, zone, 2);
                check(g.ItemHint == prompt, zone + " missing relic survives restart");
                g.ObserveItems([relic]);
                g.ObserveItems([]);
                check(g.ItemHint == null && Load(name, zone, 3).ItemHint == null, zone + " no reminder after hand-in and relog");
                g = Load(name + "other", zone);
                check(g.ItemHint == both, zone + " independent character history");
                g.ObserveItems([relic]);
                g.Next(here, [], []);
                check(g.ItemHint != null && !g.ItemHint.Contains("Реликвия") && g.ObjectiveText?.Contains("реликви") != true,
                    zone + " relic first leaves only boss reminder");
                g.Enter("G2_town", 4);
                check(g.ItemHint == null, zone + " no hint leak into town");
            }
            var afterViper = Load("AfterViper", "G3_14");
            var pyramid = Tile("jungle_pyramid_entrance_atziri_01_metatile") with { CuratedName = "Aggorat" };
            afterViper.ObserveQuestStep(vaal, "Rescue Alva from Doryani");
            check(afterViper.Next(here, [pyramid], []) == "t:" + pyramid.Key && afterViper.ObjectiveKey == "rescueAlva",
                "III route beyond Viper while Alva is out of range");
            afterViper = Load("AfterViper", "G3_14");
            var captive = Dot("AlvaSunkenCityPast", 745);
            check(afterViper.Next(here, [pyramid], [captive]) == "e:745", "III rescue Alva after restart");
            afterViper.ObserveQuestStep(vaal, "Enter Aggorat");
            check(afterViper.Next(here, [pyramid], [captive]) == "t:" + pyramid.Key, "III continue to Aggorat after rescue");
            var heartHint = Load("heartHint", "G3_14");
            check(heartHint.ItemHint == "Ищите жертвенное сердце · для алтаря в Аггорате" &&
                Load("noHeartHint", "G3_16").ItemHint == null, "III heart before dagger");
            heartHint.ObserveItems(["SacrificialHeart"]);
            heartHint.Enter("G3_16", 2);
            check(heartHint.ItemHint?.Contains("кинжал") == true, "III dagger after heart");
            heartHint.ObserveItems(["AggoratDagger"]);
            check(heartHint.ItemHint == null && Load("heartHint", "G3_14", 3).ItemHint == null,
                "III no heart reminder after sacrifice and restart");
            var runeHint = Load("runeHint", "G1_5");
            runeHint.ObserveItems(["RunedArtifact1", "RunedArtifact2"]);
            check(runeHint.ItemHint != null && runeHint.ItemHint == runeHint.SearchHint, "I one shared rune hint until third rune");
            var lastRune = Dot("rune", 91) with { Metadata = "Metadata/Items/QuestItems/Gallows/RunedArtifact3" };
            check(runeHint.Next(here, [], [Dot("TheRustKingBoss") with { HpMax = 100 }, lastRune]) == "e:91" &&
                runeHint.ItemHint?.Contains("Ржавого короля") == true, "I boss death still leaves rune on ground");
            runeHint.ObserveItems(["RunedArtifact3"]);
            check(runeHint.ItemHint == null && runeHint.SearchHint == null, "I all runes collected");
            var idolHint = Load("idolHint", "G3_11");
            idolHint.ObserveQuestStep(vaal, "Pick up the Temple Door Idol");
            check(idolHint.ItemHint != null, "III defeated boss is not pickup");
            idolHint.ObserveQuestStep(vaal, "Return to Alva with the Temple Door Idol");
            check(Load("idolHint", "G3_11").ItemHint == null, "III tracker confirms idol after restart");

            foreach (var (zone, items) in new (string, string[])[]
            {
                ("G1_2", ["CroneDrop"]), ("G1_7", ["RingOfTheCount"]),
                ("G1_8", ["GraveyardKey2"]), ("G1_9", ["GraveyardKey1"]),
                ("G1_11", ["CrowbellSkillBook"]), ("G1_12", ["SpiritDraught1"]),
                ("G1_13_1", ["Lute"]), ("G1_13_2", ["CraftingBenchTools"]), ("G1_15", ["ManorGargoyleDrop"]),
                ("G2_2", ["SanctumKeyQuest"]), ("G2_4_3", ["EssenceOfTheWaterGod"]),
                ("G3_3", ["QuadrillaSkillBook"]), ("G3_4", ["SnakeLadyPotion"]), ("G3_5", ["UltimatumKeyQuest"]),
                ("G3_6_1", ["SoulCoreConsumable"]), ("G3_6_2", ["VaalSoulGem"]), ("G3_7", ["SpiritDraught2"]),
                ("G3_11", ["ZigguratDoorKey"]), ("G4_2_2", ["Verisium"]), ("G4_3_1", ["GreatWhiteOneDrop"]),
                ("G4_4_2", ["BlankTattoo4"]), ("G4_5_1", ["PrisonKey"]), ("G5_4", ["DwarvenPipeBossSkillBook"]),
                ("G5_8_2", ["SpiritDraught3"]), ("G5_11", ["DominusBust1", "DominusBust2", "DominusBust3", "DominusBust4"])
            })
            {
                var name = "single" + zone;
                var g = Load(name, zone);
                check(!string.IsNullOrEmpty(g.ItemHint), zone + " item source on entry");
                g.ObserveItems(items);
                g.ObserveItems([]);
                check(g.ItemHint == null && Load(name, zone, 2).ItemHint == null, zone + " hint retired after pickup and restart");
            }

            var ch=Load("ultimatum","G3_5");
            var machine=Tile("Observatory_Entrance_01");
            var templeTile=Tile("ChimeralJungle_to_ChaosTemple");
            var trialKey=Dot("trialKey",604) with {Metadata="Metadata/Items/QuestItems/UltimatumKeyQuest"};
            var chimera=Dot("ChimeraWetlandsBoss",605) with {HpCur=0,HpMax=10};
            check(ch.WantsEntity(trialKey.Metadata) && !ch.WantsEntity(trialKey.Metadata+"Extra") && ch.WantsTile(templeTile.Path),
                "III accept recorded trial item and temple tile");
            check(ch.Next(here,[machine,templeTile],[chimera])==null && ch.ObjectiveText!.Contains("ультиматум"),
                "III wait for the Chimera drop");
            check(ch.Next(here,[machine,templeTile],[trialKey])=="e:604","III visible Ultimatum before exit");
            ch.ObserveItems(["UltimatumKeyQuest"]);
            ch=Load("ultimatum","G3_5");
            check(ch.Next(here,[machine],[])==null && ch.ObjectiveText=="Найдите вход в Храм Хаоса",
                "III do not send to Machinarium without a known entrance");
            check(ch.Next(here,[machine,templeTile],[])=="t:"+templeTile.Key,"III resume at temple tile with Ultimatum");
            var entrance=Dot("ChaosTempleTransition",606,590);
            check(ch.Next(here,[machine,templeTile],[entrance])=="e:606","III refine to actual entrance");
            ch.Enter("G3_10_Airlock",6);
            var chaosWp = Dot("Waypoint", 607, 361) with { Grid = new(361, 483) };
            var backGate = Dot("AreaTransition_Animate", 608, 246) with { Grid = new(246, 486) };
            check(!ch.InTrial && ch.IsCampaign && ch.UsesEntities && ch.WantsEntity(chaosWp.Metadata) &&
                ch.Next(here, [], [Dot("DoorUltimatum")]) == null && ch.ObjectiveText!.Contains("путевой"),
                "III lobby guides to waypoint only, never trial device");
            check(ch.Next(new(288,485), [], [chaosWp, backGate]) == "e:607", "III visit 118 enter lobby");
            ch = Load("ultimatum", "G3_10_Airlock", 6);
            check(ch.Next(new(342,482), [], [chaosWp, backGate]) == "e:607" &&
                ch.Next(new(344.65f,479.97f), [], []) == "e:608", "III recorded waypoint approach then return");
            ch = Load("ultimatum", "G3_10_Airlock", 6);
            check(ch.Next(here, [], [chaosWp, backGate]) == "e:608", "III restart after waypoint keeps return exit");
            ch=Load("ultimatum","G3_5",7);
            check(!ch.InTrial && ch.Next(here,[templeTile,machine],[entrance])=="t:"+machine.Key,
                "III resume Machinarium after lobby, no trial loop");
            ch.Enter("G3_town",8);
            ch.Enter("G3_10_Airlock",9);
            check(ch.InTrial && ch.Next(here, [], [chaosWp, backGate]) == null && ch.ObjectiveText == null,
                "III visits 127 and 129: later voluntary trial visit stays silent");
            var firstTemple=Load("earlyTemple","G3_5");
            var awakeChimera = chimera with { HpCur = 10, Grid = new(120, 100) };
            check(firstTemple.Next(here,[machine,templeTile],[awakeChimera])=="t:"+templeTile.Key,
                "III temple first even when full-life Chimera streams early");
            firstTemple.Enter("G3_10_Airlock",8);
            firstTemple.Enter("G3_5",9);
            check(firstTemple.Next(here,[machine,templeTile],[])=="t:"+templeTile.Key,
                "III entering without waypoint cannot finish detour");
            firstTemple.Enter("G3_10_Airlock",10);
            firstTemple.Next(chaosWp.Grid, [], [chaosWp]);
            firstTemple=Load("earlyTemple","G3_5",11);
            var wall = Tile("JungleWall_Cv_01") with { Center = machine.Center - new V(69,138) };
            check(firstTemple.Next(here,[machine,templeTile,wall],[entrance])=="t:"+wall.Key &&
                firstTemple.ObjectiveKey=="chimeraApproach", "III restart heads to Chimera ahead of Machinarium");
            check(firstTemple.Next(here,[machine,templeTile],[awakeChimera])=="e:605", "III live Chimera after temple");
            check(firstTemple.Next(here,[machine,templeTile],[trialKey])=="e:604","III visit 119 key after opening temple");
            firstTemple.ObserveItems(["UltimatumKeyQuest"]);
            check(firstTemple.Next(here,[machine,templeTile],[trialKey])=="t:"+machine.Key,
                "III opening temple early never skips key or forces second visit");
            var water=Load("Q066","G2_4_3");
            water.ObserveQuestStep("The City of Seven Waters","Talk to Zarka");
            water.Enter("G2_town",2);
            check(water.Next(here,[],[Dot("MarakethMystic",45),table])=="e:45","II Zarka before first inventory poll");
            var horn=Load("Q071","G2_7");
            horn.ObserveQuestStep("A Crown of Stone","Take the Flame Ruby to town");
            horn.Enter("G2_town",2);
            check(horn.Next(here,[],[Dot("MarakethMystic",45),table])=="e:45" && horn.TravelCue()==null,
                "II ruby does not authorize Deshar");
            horn.ObserveQuestStep(trail,"Use the Desert Map to travel to Deshar");
            check(horn.Next(here,[],[table])=="e:31" && horn.TravelCue()?.Area=="G2_8","II explicit Deshar");
            horn.Enter("G2_9_2",3);
            horn.Enter("G2_town",4);
            horn.ObserveQuestStep(trail,"Speak to Asala");
            horn.Next(here,[],[]);
            check(horn.ObjectiveKey=="beforeDreadnought","II context of repeated Asala text");
            horn.ObserveQuestStep(trail,"Use the Desert Map to travel to the Dreadnought");
            check(horn.Next(here,[],[table])=="e:31" && horn.TravelCue()?.Area=="G2_12","II explicit Dreadnought");
            var ship = Load("ship", "G4_town");
            var port = Tile("KalguurShip_Town_01_ghost",1000);
            ship.ObserveQuestStep("The Search","Talk to Makoru");
            check(ship.Next(here,[port],[Dot("BoatCaptainFemale",41,1010),Dot("BoatCaptainFemale",42,100)]) == "e:41"
                && ship.ObjectiveText!.Contains("Макору"), "IV talk before sailing");
            ship.ObserveQuestStep("The Search","Set Sail");
            ship = Load("ship","G4_town", 2);
            check(ship.Next(here,[port],[Dot("BoatCaptainFemale",41,1010)]) == "e:41"
                && ship.TravelCue() is {Area:"G4_2_1",Expedition:true}, "IV restored sailing to Kedge Bay");
            var islands = Load("recorded-sailing", "G4_town");
            islands.SetProgress("tujen",true);
            foreach (var (done, next, name) in new[]{
                ("G4_2_2","G4_1_1","Остров Рода"), ("GoblinGiantBoss","G4_3_1","Вакапану"),
                ("siren","G4_5_1","Тюрьма"), ("prisoner","G4_7","Остров Шрайк"),
                ("shrike","G4_4_1","Око Хинекоры"), ("G4_4_3","G4_8a","Арастас"),
                ("G4_8a","G4_8b","Арастас"), ("benedictus","G4_11_1b","Нгакану")})
            {
                islands.SetProgress(done,true);
                islands.Next(here,[port],[Dot("BoatCaptainFemale",41,1010)]);
                check(islands.TravelCue() is { Expedition:true } sailing && sailing.Area==next &&
                    islands.ObjectiveText?.Contains(name)==true, "IV recorded sailing and caption " + next);
            }
            islands.ObserveQuestStep("The Search","Speak to Rhodri");
            var rhodri = Dot("LilyRothsCrewBrawnTownCaptain",45,1010);
            check(islands.Next(here,[port],[rhodri])=="e:45" && islands.ObjectiveText=="Поговорите с Родри" &&
                islands.TravelCue() is { Area:"G4_11_1b", Expedition:true, Label:"Сюда · Нгакану" },
                "IV Rhodri map opens while Speak to Rhodri is still pinned");
            islands = Load("recorded-sailing","G4_town",2);
            islands.Next(here,[port],[]);
            check(islands.TravelCue() is {Area:"G4_11_1b", Expedition:true},
                "IV restored Rhodri stage retains Ngakanu without captain in view");
            islands.ObserveQuestStep("The Search","Speak to Rhodri to sail to Ngakanu");
            islands.Next(here,[port],[rhodri]);
            check(islands.ObjectiveText=="Поговорите с Родри → Нгакану" &&
                islands.TravelCue() is {Area:"G4_11_1b", Expedition:true}, "IV Rhodri sailing caption and map agree");
            var eyeShip = Load("eye-voyage","G4_4_3");
            eyeShip.ObserveItems(["Tattoo4"]);
            eyeShip.ObserveItems([]);
            eyeShip.SetProgress("arastasOpen",true);
            eyeShip.Enter("G4_4_1",2);
            eyeShip.Next(here,[],[Dot("BoatCaptainFemale",41,104)]);
            eyeShip.Next(here,[],[]);
            check(eyeShip.ObjectiveText=="Поговорите с Макору → Арастас" &&
                eyeShip.TravelCue() is {Area:"G4_8a",Expedition:true},"IV Eye ship retains Arastas cue during map");
            ship.ObserveQuestStep("The Search","Speak to Makoru");
            ship.Next(here,[port],[Dot("BoatCaptainFemale",41,1010)]);
            check(ship.TravelCue()==null && ship.ObjectiveText!.Contains("Макору"), "IV ambiguous Makoru is not a ticket to Oriath");
            ship.SetProgress("tribe",true);
            ship.ObserveQuestStep("The Search","Speak to Makoru");
            check(ship.Next(here,[port],[Dot("BoatCaptainFemaleTavakaiDefeated",43,1010)]) == "e:43"
                && ship.TravelCue()?.Area=="G5_1","IV departure after Tavakai");
        }
        finally { folder.Delete(true); }
    }
}
