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
                ("Q078", "G2_12", trail, "DreadnoughtArena", "Speak to the Hooded One in the Shrine to the Northwest", "afterJamanra", ""),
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
                check(g.Next(here, [tile], []) == "t:" + tile.Key, id + " wrong title ignored");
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
            var king = Load("king", "G2_12");
            var boss = Dot("PerennialKing@32") with { HpMax=118842, HpCur=0 };
            var dread = Tile("DreadnoughtArena");
            king.Next(dread.Center,[dread],[boss with { Metadata="Metadata/Monsters/PerennialKingCorpseFriend5@32" }]);
            check(king.Next(dread.Center,[dread],[])=="t:"+dread.Key, "II minions and proximity do not retire Jamanra");
            king.Next(here,[dread],[boss]);
            check(king.TravelCue() is { Area:null }, "II final Jamanra without tracker");
            king.Enter("G2_town", 2);
            check(king.Next(here,[],[Dot("HoodedMentorReveal")])=="e:31","II town after Jamanra");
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
            vial.ObserveQuestStep(supply, "Quest Complete");
            vial = Load("Q130", "G5_town", 4);
            vial.ObserveQuestStep(supply, "Drink the Mysterious Vial");
            vial.Next(here, [], []);
            check(vial.ObjectiveKey is not ("drinkVial" or "vial") && vial.ObjectiveText?.Contains("флакон") != true,
                "Q130 completion retires reminder even on stale drink text");
            var dining = Load("Q138", "G5_11");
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
            dream = Load("Q150", "G6_5", 2);
            dream.ObserveQuestStep(edge, "Enter the Domain of the Beast");
            dream.ObserveQuestStep(edge, "Listen to Oriana");
            check(dream.Next(here, [arena,door], []) == "t:" + door.Key, "Q150 explicit domain, ignore older text");

            var arrival = Load("Q145","G6_town");
            arrival.ObserveQuestStep(edge,"Enter the Corrupted Expanse");
            arrival = Load("Q145","G6_town",2);
            check(arrival.Next(here,[],[Dot("HoodedMentorAct6TownStart"), Dot("AreaTransition_Animate",32)])=="e:32",
                "Q145 no repeated introduction");
            foreach (var (area,title,npc,who) in new[] {
                ("G6_2","Saving the Sekhema","AsalaDreamRescue","Asala"),
                ("G6_3","Saving the Thaumaturge","DoryaniDreamRescue","Doryani"),
                ("G6_4","Saving the Chieftain","TavakaiDreamRescue","Tavakai") })
            {
                var rescue = Load(npc,area);
                rescue.ObserveQuestStep(title,"Open the Cocoon");
                rescue.ObserveQuestStep(title,"Speak to " + who);
                var actor=Dot(npc);
                rescue.Next(actor.Grid,[],[actor]);
                rescue=Load(npc,area,2);
                check(rescue.Next(actor.Grid,[],[actor])=="e:31","VI proximity does not override rescue tracker "+area);
                rescue.ObserveQuestStep(title,"Quest Complete");
                check(rescue.Next(actor.Grid,[],[actor])==null && rescue.ObjectiveKey=="rescued","VI rescue confirmed "+area);
            }
            var domain = Load("Q151","G6_6_1");
            domain.ObserveQuestStep(edge,"Enter the Nexus of Nightmare");
            domain = Load("Q151","G6_6_1",2);
            check(domain.Next(here,[],[])==null && domain.ObjectiveKey=="enterNexus","Q151 no premature epilogue");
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
            check(caravan.Next(here, [], [table]) == "e:31" && caravan.TravelCue()?.Area=="G2_3a", "II gates after mine");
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
            var direct = Load("direct","G2_10_2");
            direct.ObserveQuestStep(trail,"Talk to the Defector");
            direct = Load("direct","G2_10_2");
            direct.ObserveQuestStep("What Lies Sealed",gates);
            check(direct.Next(here,[],[freed])=="e:39","II unrelated quest cannot complete dialogue");
            direct.ObserveQuestStep(trail,gates);
            direct.ObserveQuestStep("What Lies Sealed","Speak to Varric");
            check(direct.Next(here,[],[freed,cage with {CanTarget=false}])==null &&
                direct.ObjectiveKey=="toHalani" && direct.TravelCue() is {Area:null,Label:"В город · Ворота Халани"},
                "II live 11 to 13 releases targetable Risu immediately");
            direct = Load("direct","G2_10_2",2);
            direct.ObserveQuestStep(trail,"Question the Faridun Defector");
            check(direct.Next(here,[],[freed,cage])==null && direct.ObjectiveKey=="toHalani",
                "II restart and stale objective cannot restore the prisoner");
            direct = Load("direct","G2_town",3);
            check(direct.Next(here,[],[councilRisu,asala,table,exit])=="e:31" &&
                direct.TravelCue() is {Area:"G2_3a", Expedition:true},"II cold start in town preserves Halani map");
            direct.ObserveCaravanExit(["Ворота Халани"]);
            check(direct.Next(here,[],[table,exit])=="e:32" && direct.TravelCue()==null,
                "II Halani exit replaces desert map");
            direct.Enter("G2_3a",4);
            direct.Next(here,[],[Dot("AreaTransition_Animate",42)]);
            direct.ObserveQuestStep(trail,council);
            check(direct.Next(here,[],[councilRisu])=="e:42",
                "II reach caravan before Risu at gates");
            direct.Enter("G2_town",5);
            check(direct.Next(here,[],[table,councilRisu,asala])=="e:40","II gate instruction survives town load");
            direct.ObserveQuestStep(trail,"Talk to Asala about Risu's information");
            check(direct.Next(here,[],[table,councilRisu,asala])=="e:41","II release council Risu for Asala");
            direct.ObserveQuestStep(trail,passage);
            check(direct.Next(here,[],[table,councilRisu,asala,exit])=="e:31" &&
                direct.TravelCue()?.Area=="G2_2","II release Asala for passage map");
            direct.ObserveQuestStep(trail,"Ascend Traitor's Passage");
            check(direct.Next(here,[],[table,exit with {CanTarget=false}])==null &&
                direct.Next(here,[],[table,exit])=="e:32" && direct.TravelCue()==null,"II board enabled Passage exit only");
            var localized=Load("localized","G2_town");
            localized.ObserveQuestStep("След Порчи","Поднимитесь по Тропе изменницы");
            check(localized.Next(here,[],[table,exit])=="e:32" && localized.ObjectiveText!.Contains("Путь предателя"),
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
                    (instruction==council ? "e:40" : instruction==passage ? "e:31" : "e:41") &&
                    (instruction!=passage || early.TravelCue()?.Area=="G2_2"),"II early gates skip obsolete stops for "+instruction);
            }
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
