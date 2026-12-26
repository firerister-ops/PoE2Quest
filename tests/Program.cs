using POE2Radar.Core.Game;
using V = System.Numerics.Vector2;

static Poe2Live.Landmark Tile(string name, int x, string? label = null) =>
    new(name, $"Metadata/Terrain/{name}.tdt", new V(x, 100), 1, label);

static void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    Console.WriteLine("OK " + detail);
}

TrackerChecks.Run(Check);
{
    var fight = new CampaignGuide();
    fight.Enter("G4_11_2",1);
    var arena = Tile("ArenaCombined_01",3243,"Boss") with
        { Center = new(3243,897), Footprint = new(2829,690,828,414) };
    var startHall = new V(2710,895);
    var first = Npc("KaruiCaptainBoss@53",900) with { Grid=new(3034,897), HpCur=304036, HpMax=304036 };
    var runner = Npc("KaruiCaptainBoss_2",901) with { Grid=new(3120,897), HpCur=202391, HpMax=202391 };
    var lastForm = Npc("KaruiCaptainBoss_3",902) with { Grid=new(3501,875), HpCur=28948, HpMax=304036 };
    Check(fight.UsesEntities && fight.WantsEntity(first.Metadata) && fight.WantsEntity(runner.Metadata) &&
        fight.WantsEntity(lastForm.Metadata) && !fight.WantsEntity(first.Metadata.Replace("@53","GodTotem")),
        "Tavakai reads three campaign forms and excludes totems");
    Check(fight.Next(startHall,[arena],[]) is { } approach && fight.StaticTarget(approach)==first.Grid &&
        fight.Next(startHall,[arena],[first])=="e:900" &&
        fight.Next(first.Grid,[arena],[])=="last/tribe" && fight.StaticTarget("last/tribe")==first.Grid,
        "Tavakai first form stays in the hall across missing frames");
    Check(fight.Next(first.Grid,[arena],[runner,first])=="e:901" &&
        fight.Next(first.Grid,[arena],[first,runner with {Grid=new(3491,895)}])=="e:901" &&
        fight.Next(first.Grid,[arena],[first])=="last/tribe" && fight.StaticTarget("last/tribe")==new V(3491,895),
        "Tavakai follows retreat to far end despite stale first form");
    Check(fight.Next(first.Grid,[arena],[lastForm,runner,first])=="e:902" &&
        fight.Next(first.Grid,[arena],[runner])=="last/tribe" && fight.StaticTarget("last/tribe")==lastForm.Grid &&
        fight.TravelCue()==null, "Tavakai third form wins during overlap");
    fight.Next(lastForm.Grid,[arena],[first,runner,lastForm with {HpCur=0}]);
    Check(fight.TravelCue() is { Area:null, Label:"В город · Кингсмарш" }, "Tavakai only final death permits return");
    foreach (bool vertical in new[]{false,true})
    foreach (bool reverse in new[]{false,true})
    {
        var rotated = new CampaignGuide();
        rotated.Enter("G4_11_2",2);
        var room = arena with { Footprint = vertical ? new(0,0,414,828) : new(0,0,828,414) };
        V At(int i) => vertical ? new(207,reverse ? 828-i : i) : new(reverse ? 828-i : i,207);
        Check(rotated.Next(At(20),[room],[]) is { } nearHall && rotated.StaticTarget(nearHall)==At(205) &&
            rotated.Next(At(205),[room],[first with {HpCur=0, Grid=At(205)}]) is { } retreat &&
            rotated.StaticTarget(retreat)==At(672) && rotated.TravelCue()==null,
            "Tavakai rotated hall and retreat " + vertical + reverse);
    }
}
{
    var eye = new CampaignGuide();
    eye.Enter("G4_4_1", 42);
    var entry = Tile("Sinkhole_Surface_QuarterWalkable_01",100,"Passageway") with { Footprint = new(70,80,80,60) };
    var hall = Tile("halls",500,"Hall of the dead");
    var marksEye = new[] {entry,hall};
    var gridEye = new byte[600*150];
    for (int x=10;x<560;x++) if(x!=200) gridEye[600*100+x]=1;
    var landEye = new Poe2Live.TerrainData(gridEye,600,150);
    var doorEye = new Poe2Live.EntityDot { Id=53,Grid=new(134,100),Metadata="Metadata/MiscellaneousObjects/AreaTransition_Animate",CanTarget=true };
    Check(eye.WantsTile(entry.Path) && eye.WantsEntity(doorEye.Metadata),"Eye reads passage and surface");
    Check(eye.Next(new(20,100),marksEye,[],landEye) is { } approachEye &&
        eye.StaticTarget(approachEye)==entry.Center,"Eye approaches passage before transition loads");
    Check(eye.Next(new(80,100),marksEye,[doorEye],landEye)=="e:53" &&
        eye.ObjectiveText=="Войдите в проход","Eye targets actual Passageway");
    Check(eye.Next(new(90,100),marksEye,[],landEye)=="e:53" && eye.StaticTarget("e:53")==doorEye.Grid,
        "Eye keeps observed passage during entity gap");
    Check(eye.Next(new(300,100),marksEye,[doorEye],landEye)=="t:"+hall.Key,
        "Eye ignores old passage after same-area crossing");
    var giftRoom = Tile("SudokuArena_03",400,"Pay respects at end") with
        { Center = new(400,96), Footprint = new(370,80,60,40) };
    var eyeRooms = new[] {entry,hall,giftRoom};
    Check(eye.Next(new(20,100),eyeRooms,[doorEye],landEye)=="e:53" &&
        eye.Next(new(300,100),eyeRooms,[doorEye],landEye) is { } roomId &&
        eye.StaticTarget(roomId)==new V(400,100) && eye.ObjectiveKey=="navali",
        "Eye passage before Navali, reachable room approach instead of blocked center");
}
{
    var mine = new CampaignGuide();
    mine.Enter("G4_1_2", 4);
    var cage = Npc("KaruiElderCage",77) with { Metadata="Metadata/Terrain/Gallows/Act4/4_1_2/Objects/KaruiElderCage",
        Grid=new(1165.5f,2488.5f), CanTarget=true };
    var slain = Npc("GoblinGiantBoss@48") with { HpMax=227766, HpCur=0 };
    var at = new V(1156,2467);
    Check(mine.WantsEntity(cage.Metadata) && mine.Next(at,[],[slain,cage])=="e:77" &&
        mine.ObjectiveKey=="freeMatiki" && mine.TravelCue()==null, "Matiki: active cage before departure");
    Check(mine.Next(at,[],[slain,cage with { CanTarget=false }])!="e:77" && mine.ObjectiveKey!="freeMatiki",
        "Matiki: release retires cage even with trapped NPC still loaded");
    Check(mine.CanReturnToShip, "Matiki: allow visible Return to Ship after freeing captive");
    mine.SetProgress("G4_2_2",true);
    mine.Enter("G4_1_1",5);
    var makoru=Npc("BoatCaptainFemale",78);
    Check(mine.WantsEntity(makoru.Metadata) && mine.Next(makoru.Grid,[],[makoru])=="e:78" &&
        !mine.CanReturnToShip && mine.TravelCue()?.Area=="G4_3_1","Makoru: sail from ship to Whakapanu");
}
var guide = new CampaignGuide();
var here = new V(99,100);
var dreams = new[] {Tile("Transition_FromTrailOfWorship_01",100),
    Tile("Transition_FromJadePalace_01",160), Tile("Transition_FromRedRealm_01",240), Tile("CathedralHeart_01",101)};
guide.Enter("G6_1",123);
Check(guide.Next(here,dreams,[])=="t:"+dreams[0].Key,"do not take nearby gated exit");
Check(guide.Next(new V(239,100),dreams,[])=="t:"+dreams[0].Key,"stable active leg");
guide.Enter("G6_2", 124);
guide.Enter("G6_1", 123);
Check(guide.Next(here,dreams,[])=="t:"+dreams[0].Key,"early return does not finish dream");
guide.Enter("G6_2",124);
var inner = new[]{Tile("Arena_01",100),Tile("MeatChamber_01",150)};
guide.Next(here,inner,[]);
Check(guide.Next(here,inner,[])=="t:"+inner[1].Key,"local arena to cocoon");
guide.Next(inner[1].Center,inner,[Npc("AsalaDreamRescue",10,150)]);
guide.Enter("G6_1",123);
Check(guide.Next(here,dreams,[])=="t:"+dreams[1].Key,"resume other dream");
guide.SetProgress("tavakai",true);
guide.SetProgress("thaumaturge",true);
Check(guide.Next(here,dreams,[])=="t:"+dreams[3].Key,"three branches open the last leg");
guide.Suppress();
Check(guide.Next(here,dreams,[]) is null,"F7");
guide.Enter("G5_3_1",100);
Check(guide.Next(here,dreams,[]) is null,"no Cisterns marker invented");
guide.Enter("G1_2",3);
var wood=Tile("ChangeOfLayout",35,"The Grelwood");
Check(guide.Next(here,[wood],[])=="t:"+wood.Key,"native label cluster");
guide.Enter("G2_6",11);
var seals = new[] {Tile("TitanQuest01",101),Tile("TitanQuest02",20),Tile("TitanQuest03",190),Tile("CentreTile_Larger",191)};
Check(guide.Next(here,seals,[])=="t:"+seals[1].Key,"shortest overall chain includes final exit");
guide.Enter("G5_11",22);
var busts=Enumerable.Range(1,4).Select(i=>new Poe2Live.EntityDot((uint)i,0, new V(100+i,100),default,default,
    "Metadata/Objects/KeyBustDispenser"+i,0,0,true,0,default,false,true)).ToArray();
var dining=Tile("DiningArena",10);
Check(guide.Next(here,[dining],[]) is null,"no busts seen means unknown");
Check(guide.Next(here,[dining],busts)=="t:"+dining.Key,"four completed interactables unlock next leg");
guide.Enter("MapTest",99);
Check(!guide.Active && guide.Next(here,dreams,[]) is null,"no endgame routes");

// December 17, 2026. Exit cells from research/campaign/exit-candidates.csv,
// first player position from the first G6_1 observation. No recorded position is used at runtime.
static Poe2Live.Landmark Replay(string name,int col,int row) =>
    new(name,$"Metadata/Terrain/Nightmare/Path/Features/{name}.tdt",new V(col*23+11.5f,row*23+11.5f),1);
var replay = new CampaignGuide();
var paths = new[] {Replay("Transition_FromTrailOfWorship_01",20,84),
    Replay("Transition_FromJadePalace_01",83,15), Replay("Transition_FromRedRealm_01",83,84),
    Replay("CathedralHeart_01",46,48)};
replay.Enter("G6_1",1);
Check(replay.Next(new V(324,321),paths,[])=="t:"+paths[1].Key,"replay: Tavakai first");
replay.SetProgress("tavakai",true);
Check(replay.Next(new V(1928,352),paths,[])=="t:"+paths[2].Key,"replay: Doryani second");
replay.SetProgress("thaumaturge",true);
Check(replay.Next(new V(1935,1942),paths,[])=="t:"+paths[0].Key,"replay: Asala third");
replay.SetProgress("asala",true);
Check(replay.Next(new V(462,1940),paths,[])=="t:"+paths[3].Key,"replay: Oriana last");

// Reaching the arena alone must not finish the outer dream branch.
var interrupted = new CampaignGuide();
interrupted.Enter("G6_1",1);
interrupted.Next(here,dreams,[]);
interrupted.Enter("G6_2",2);
interrupted.Next(here,[inner[0]],[]);
Check(interrupted.Next(here,[inner[0]],[]) is null,"unseen cocoon leaves no invented goal");
interrupted.Enter("G6_1",1);
Check(interrupted.Next(here,dreams,[])=="t:"+dreams[0].Key,"arena-only return keeps dream unfinished");
interrupted.Enter("G6_2",2);
Check(interrupted.Next(here,inner,[])=="t:"+inner[1].Key,"return resumes at cocoon");
interrupted.Next(inner[1].Center,inner,[]);
interrupted.Enter("G6_1",1);
Check(interrupted.Next(here,dreams,[])=="t:"+dreams[0].Key,"even reaching the cocoon tile alone is insufficient");

var sanctum = new CampaignGuide();
var sanctumDoor=Tile("sanctum",100,"Jiquani's Sanctum");
var barrens=Tile("barrens",100,"Infested Barrens");
var canal=Tile("Jungle_Waterway_Ramp_02",200);
sanctum.Enter("G3_3",1);
sanctum.Next(here,[barrens,canal],[]);
sanctum.Enter("G3_2_1",2);
sanctum.Enter("G3_6_1",3);
sanctum.Next(here,[sanctumDoor],[]);
sanctum.Enter("G3_6_2",4);
sanctum.Enter("G3_town",5);
sanctum.Enter("G3_3",1);
Check(sanctum.Next(here,[barrens,canal],[])=="t:"+barrens.Key,"resume the path to Sanctum before acquiring the core");
sanctum.Enter("G3_6_2",4);
var core=Tile("core",100,"Boss");
sanctum.Next(here,[core],[]);
sanctum.Next(here,[core],[]);
sanctum.Enter("G3_town",5);
sanctum.Enter("G3_3",1);
Check(sanctum.Next(here,[barrens,canal],[])=="t:"+barrens.Key,"arena visit does not prove core pickup");
sanctum.Enter("G3_6_2",6);
sanctum.ObserveItems(["VaalSoulGem"]);
sanctum.Enter("G3_town",5);
sanctum.Enter("G3_3",1);
Check(sanctum.Next(here,[barrens,canal],[])=="t:"+canal.Key,"core traversal resumes waterways through town");

sanctum.Enter("G3_2_1",7);
var ruins = Tile("ruins",200,"Jungle Ruins");
Check(sanctum.Next(here,[ruins,Tile("wet",100,"Chimeral Wetlands")],[])=="t:"+ruins.Key,
    "III: return from Barrens with core avoids repeating the Wetlands");
sanctum.Enter("G3_3",8);
Check(sanctum.Next(here,[canal],[Npc("WaterwaysUnlockControl")])=="e:10","III: insert core before ramp");
var spikes = new CampaignGuide();
var redvale=Tile("redvale_transition_02_oldforest",100);
var tree=Tile("GrimtangleTransitionDown_02",200);
spikes.Enter("G1_4",1);
spikes.Next(here,[redvale,tree],[]);
spikes.Enter("G1_5",2);
spikes.Enter("G1_town",3);
spikes.Enter("G1_4",1);
Check(spikes.Next(here,[redvale,tree],[])=="t:"+redvale.Key,"early Red Vale return does not skip spikes");
spikes.Enter("G1_5",2);
spikes.SetProgress("rust",true);
spikes.Enter("G1_town",3);
spikes.Enter("G1_4",1);
Check(spikes.Next(here,[redvale,tree],[])=="t:"+tree.Key,"observed Rust objective and town resume tree");

foreach (bool reverse in new[]{false,true})
{
    var cemetery=new CampaignGuide();
    var graves=new[]{Tile("mausoleum_01",100),Tile("tomb_01",200),Tile("GraveyardArena",300)};
    int[] order=reverse ? [1,0] : [0,1];
    cemetery.Enter("G1_7",1);
    foreach(int i in order)
    {
        cemetery.Next(new V(graves[i].Center.X,100),graves,[]);
        cemetery.Enter(i==0 ? "G1_8" : "G1_9",(uint)(i+2));
        var boss=Tile("boss",100,i==0 ? "MausoleumBoss_ArenaFloor" : "Asinia");
        cemetery.Next(here,[boss],[]);
        cemetery.Next(here,[boss],[]);
        cemetery.Enter("",0);
        cemetery.Enter("G1_7",1);
        Check(cemetery.Next(graves[i].Center,graves,[])=="t:"+graves[i].Key,
            "death or relog at the arena without the exit cannot finish branch "+i);
        cemetery.Enter(i==0 ? "G1_8" : "G1_9",(uint)(i+12));
        var exitNpc=Npc(i==0 ? "ExitTransition_Mausoleum" : "ExitTransition_Tomb");
        Check(cemetery.Next(here,[boss],[exitNpc])=="e:10","I: branch exit observed "+i);
        cemetery.Next(here,[boss],[exitNpc]);
        cemetery.Enter("G1_town",10);
        cemetery.Enter("G1_7",1);
    }
    Check(cemetery.Next(here,graves,[])=="t:"+graves[2].Key,"cemetery joins both branches through town reverse="+reverse);
}

// Simulated game relog; the overlay and this character's provisional history stay alive.
var relog = new CampaignGuide();
relog.Enter("G6_1",1);
relog.SetProgress("asala",true);
relog.SetProgress("tavakai",true);
Check(relog.Next(here,dreams,[])=="t:"+dreams[2].Key,"pre-relog remaining dream");
relog.Enter("",0);
Check(relog.Next(here,dreams,[]) is null,"login screen hides old target");
relog.Enter("G6_1",99);
Check(relog.Next(here,[],[]) is null,"relog waits for new zone landmarks");
var regenerated=dreams.Select(m=>m with {Center=m.Center+new V(300,0)}).ToArray();
Check(relog.Next(here,regenerated,[])=="t:"+regenerated[2].Key,"relog restores remaining branch with fresh landmark id");
relog.Enter("G6_1",100);
Check(relog.Next(here,regenerated,[])=="t:"+regenerated[2].Key,"new instance discards stale current goal");
var restarted = new CampaignGuide();
restarted.Enter("G6_1",100);
Check(restarted.Next(here,dreams,[])=="t:"+dreams[0].Key,"in-memory-only guide has no saved character progress");

var fourth = new CampaignGuide();
fourth.Enter("G4_8b",1);
var arastas=Tile("arastas",500,"Boss");
var excavation=Tile("TwilightExit_03",100);
Check(fourth.Next(here,[arastas,excavation],[])=="t:"+arastas.Key,"act IV keeps arena before excavation exit");
Check(fourth.Next(arastas.Center,[arastas,excavation],[])=="t:"+arastas.Key,"act IV arena traversal cannot defeat Torvian");
fourth.ObserveQuestStep("The Search","Enter the Excavation");
Check(fourth.Next(arastas.Center,[arastas,excavation],[])=="t:"+excavation.Key,"act IV quest progression exposes excavation exit");

var fifth = new CampaignGuide();
fifth.Enter("G5_11",1);
Check(fifth.Next(here,[dining],busts[..3]) is null,"three bust observations cannot skip the fourth");
var unopened=busts[3] with {Id=40,IconComplete=false};
Check(fifth.Next(here,[dining],[unopened])=="e:40","fourth bust remains the local goal");
fifth.Enter("",0);
fifth.Enter("G5_11",2);
Check(fifth.Next(here,[dining],[]) is null,"entity relog does not invent the missing interactable");
Check(fifth.Next(here,[dining],[unopened with {Id=99}])=="e:99","entity relog acquires new entity id");
Check(fifth.Next(here,[dining],[unopened with {Id=99,IconComplete=true}])=="t:"+dining.Key,"entity relog retains earlier provisional observations");

var loading = new CampaignGuide();
loading.Enter("G6_1",1);
loading.Next(here,dreams,[]);
loading.Enter("",0);
Check(!loading.Active && loading.Next(here,dreams,[]) is null,"loading hides provisional line");
loading.Enter("G6_2",2);
loading.Next(here,inner,[]);
loading.Next(inner[1].Center,inner,[Npc("AsalaDreamRescue",10,150)]);
loading.Enter("",0);
loading.Enter("G6_1",1);
Check(loading.Next(here,dreams,[])=="t:"+dreams[1].Key,"loading gap preserves the cocoon return transition");
loading.Enter("",0);
loading.Enter("G6_1",1);
Check(loading.Next(here,dreams,[])=="t:"+dreams[1].Key,"same-instance relog reactivates remaining route");
var coreRelog = new CampaignGuide();
coreRelog.Enter("G3_3",1);
coreRelog.Next(here,[barrens,canal],[]);
coreRelog.Enter("G3_2_1",2);
coreRelog.Enter("G3_6_2",3);
coreRelog.Next(here,[core],[]);
coreRelog.Next(here,[core],[]);
coreRelog.ObserveItems(["VaalSoulGem"]);
coreRelog.Enter("",0);
coreRelog.Enter("G3_3",1);
Check(coreRelog.Next(here,[barrens,canal],[])=="t:"+canal.Key,"core return survives login/loading gap");


// Re-entering a cleared connector must still offer its forward path, including after a town detour.
var roads = new CampaignGuide();
roads.Enter("G1_2",1);
var beira = Tile("wolf",150,"Beira of the Rotten (10% Cold Res)");
Check(roads.Next(here,[wood,beira],[])=="t:"+beira.Key,"I: Beira before the Grelwood exit");
Check(roads.Next(beira.Center,[wood,beira],[])=="t:"+wood.Key,"I: proceed after visiting the wolf");
roads.Enter("G1_4",2);
roads.Enter("G1_town",3);
roads.Enter("G1_2",4);
Check(roads.Next(here,[wood,beira],[])=="t:"+wood.Key,"I: Clearfell exit is reusable");
roads.Enter("G1_11",44);
var freythorn = Tile("ritual",99,"Freythorn");
var farm = Tile("Bramble_Cnr_transition_01",155);
roads.Next(here,[farm,freythorn],[]);
Check(roads.Next(here,[farm,freythorn],[])=="t:"+freythorn.Key,"I: near a branch entrance is not inside");
roads.Enter("G1_12",45);
roads.Enter("G1_11",44);
Check(roads.Next(here,[farm,freythorn],[])=="t:"+freythorn.Key,"I: short visit does not finish Freythorn");
roads.Enter("G1_12",46);
var king=Tile("mists",100,"The King in the Mists (30 Spirit + Spirit Gem Level 4)");
Check(roads.Next(here,[king],[]) == null, "I: Freythorn arena alone does not unlock the boss");
roads.ObserveItems(["SpiritDraught1"]);
roads.Enter("G1_11",44);
Check(roads.Next(here,[farm,freythorn],[])=="t:"+farm.Key,"I: return from Freythorn resumes main path");
roads.Enter("G1_13_1",5);
var lute = Tile("yurt",145,"Una's Lute (+2 Passive)");
Check(roads.Next(here,[lute],[])=="t:"+lute.Key,"I: lute location");
roads.Enter("G1_town",6);
static Poe2Live.EntityDot Npc(string name,uint id=10,int x=99) =>
    new(id,0,new V(x,100),default,default,"Metadata/NPC/"+name,0,0,true,0,default,false);
{
    var shipwreck = new CampaignGuide();
    shipwreck.Enter("G4_2_2", 99);
    var room = Tile("BossArena_02", 400);
    var portal = Npc("ArenaQuestPortal@47", 52, 420) with { CanTarget=false };
    var captain = Npc("CaptainRothBoss@47", 53, 410) with { HpMax=50, HpCur=50 };
    var ore = Npc("Verisium",54,409) with { Metadata="Metadata/Items/QuestItems/Gallows/Verisium" };
    var near = new V(405,100);
    Check(shipwreck.Next(here,[room],[portal]) == "t:"+room.Key && shipwreck.ObjectiveKey=="captainRoom",
        "Hartlin: hidden portal cannot displace arena approach");
    Check(shipwreck.Next(near,[room],[portal,captain])=="e:53" &&
        shipwreck.ObjectiveText=="Победите капитана Хартлина", "Hartlin: boss before portal");
    portal = portal with { CanTarget=true };
    Check(shipwreck.Next(near,[room],[portal,captain with {HpCur=0}])==null &&
        shipwreck.ObjectiveText=="Подберите веризий для Даннига", "Hartlin: wait for drop before portal");
    Check(shipwreck.Next(near,[room],[portal,ore])=="e:54" && shipwreck.ObjectiveKey=="pickup/Verisium" &&
        shipwreck.ItemHint==null, "Hartlin: route to ore before available portal");
    shipwreck.ObserveItems(["Verisium"]);
    Check(shipwreck.Next(near,[room],[portal with { CanTarget=false }])==null,
        "Hartlin: a disabled portal is not a valid destination after pickup");
    Check(shipwreck.Next(near,[room],[portal])=="e:52" && shipwreck.ObjectiveKey=="captainPortal" &&
        shipwreck.TravelCue()==null, "Hartlin: arena portal before town");
    Check(shipwreck.Next(here,[room],[])==null && shipwreck.TravelCue()?.Label=="В город · Данниг",
        "Hartlin: town portal after leaving arena");
}
{
    var bay = new CampaignGuide();
    bay.Enter("G4_2_1", 42);
    var cliff = Tile("UnwalkableCliff_Transition_Up_01",2817,"Journey's end") with
        { Center = new(2817.5f,1437.5f), Footprint = new(2622,1380,414,138) };
    var gate = Npc("AreaTransition_Animate",18) with
        { Metadata = "Metadata/MiscellaneousObjects/AreaTransition_Animate", Grid = new(2976.5f,1447.5f), CanTarget = true };
    var approach = new V(2922,1427);
    Check(bay.WantsEntity(gate.Metadata) && bay.Next(approach,[cliff],[gate with { Id=17, Grid=new(2610,1400) }])=="t:"+cliff.Key,
        "Kedge Bay: ignore the gate outside the cliff and keep a distant approach");
    Check(bay.Next(approach,[cliff],[gate])=="e:18" && bay.ObjectiveKey=="journey",
        "Kedge Bay: use actual Journey's End gate 159 cells from tile center");
    Check(bay.Next(approach,[cliff],[])=="e:18" && bay.StaticTarget("e:18")==gate.Grid,
        "Kedge Bay: retain the observed exit when it leaves entity range");
}
Check(roads.Next(here,[],[Npc("Una")])==null,"I: seeing the lute tile alone cannot trigger a hand-in");
roads.ObserveItems(["Lute"]);
Check(roads.Next(here,[],[Npc("Una")])=="e:10","I: actual lute on a natural town visit");

var bonuses = new CampaignGuide();
bonuses.Enter("G2_4_1",1);
var kabala = Tile("queen",200,"Kabala (+2 Passive)");
Check(bonuses.Next(here,[kabala],[])=="t:"+kabala.Key,"II: Kabala");
bonuses.Enter("G2_6",2);
var altar = Tile("medallion",150,"Medallion");
bonuses.ObserveItems(["MedallionHyenaClan"]);
Check(bonuses.Next(here,[altar,..seals],[])!="t:"+altar.Key,"II: one relic is insufficient");
bonuses.ObserveItems(["MedallionSerpentClan","MedallionHyenaClan"]);
bonuses.Enter("G2_6",3);
Check(bonuses.Next(here,[altar,..seals],[])=="t:"+altar.Key,"II: both relics lead to altar");
bonuses.Enter("G2_9_2",4);
var torgul = Tile("pillar",200,"Arena");
Check(bonuses.Next(here,[torgul],[])=="t:"+torgul.Key,"II: absent optional marker cannot block story");
bonuses.Enter("G3_7",5);
var witch=Tile("BurningWitchArena",145);
Check(bonuses.Next(here,[witch],[])=="t:"+witch.Key,"III: Ignagduk spirit reward");
bonuses.ObserveItems(["SpiritDraught2"]);
Check(bonuses.Next(here,[witch],[])==null && bonuses.ObjectiveText!.Contains("+30"),"III: holding skull prompts use");
bonuses.Enter("G4_3_1",6);
var shark=Tile("shark",145,"Boss - Shark");
Check(bonuses.Next(here,[shark],[])=="t:"+shark.Key,"IV: Tribal Medicine");
bonuses.ObserveItems(["GreatWhiteOneDrop"]);
bonuses.Enter("G4_town",7);
bonuses.ObserveItems(["GreatWhiteOneDrop"]);
Check(bonuses.Next(here,[],[Npc("KaruiMedicineWomanKingsmarch")])!="e:10","IV: early fin waits for final boss");
bonuses.SetProgress("tribe",true);
Check(bonuses.Next(here,[],[Npc("KaruiMedicineWomanKingsmarch")])=="e:10","IV: fin at Kingsmarch");
bonuses.ObserveItems(["KaomTotem"]);
Check(bonuses.Next(here,[],[Npc("KaruiMedicineWomanKingsmarch")])==null && bonuses.ObjectiveText!.Contains("Каома"),"IV: lesson replaces exchange");
bonuses.Enter("G4_4_1",8);
Check(bonuses.Next(here,[],[Npc("NavaliCorpse")])=="e:10","IV: Navali");
bonuses.Enter("G4_4_2",51);
var trials = new[]{Tile("door",100,"3 Test Areas"),Tile("door",200,"3 Test Areas"),Tile("door",300,"3 Test Areas")};
var yama = Tile("boss",350,"Boss - Yama");
Check(bonuses.Next(here,[yama,..trials],[])=="t:"+trials[0].Key,"IV: first trial");
Check(bonuses.Next(here,[yama,..trials],[])=="t:"+trials[0].Key,"IV: entrance does not complete trial");
var activeTotem = Npc("ArenaTotem",91,110);
Check(bonuses.WantsEntity(activeTotem.Metadata) && bonuses.Next(here,[yama,..trials],[activeTotem])=="e:91",
    "IV: hold actual arena totem during fight");
Check(bonuses.Next(new(198,100),[yama,..trials],[])=="e:91" && bonuses.StaticTarget("e:91")==activeTotem.Grid,
    "IV: movement and missing totem frame do not advance fight");
var tattooDrop = Npc("drop",92,109) with { Metadata="Metadata/Items/QuestItems/Gallows/Act4/BlankTattoo2" };
Check(bonuses.Next(here,[yama,..trials],[tattooDrop])=="e:92" &&
    bonuses.Next(here,[yama,..trials],[])=="e:91","IV: dropped tattoo does not advance until collected");
bonuses.ObserveItems(["BlankTattoo2"]);
Check(bonuses.Next(here,[yama,..trials],[])=="t:"+trials[1].Key,"IV: two trials remain after first pickup");
bonuses.Enter("",0);
bonuses.Enter("G4_4_2",51);
Check(bonuses.Next(here,[trials[2],trials[1],trials[0],yama],[])=="t:"+trials[1].Key,"IV: reordered clusters after relog");
Check(bonuses.Next(trials[1].Center,[yama,..trials],[])=="t:"+trials[1].Key,"IV: hold second during combat");
bonuses.ObserveItems(["BlankTattoo1"]);
Check(bonuses.Next(trials[1].Center,[yama,..trials],[])=="t:"+trials[2].Key,"IV: third trial");
Check(bonuses.Next(trials[2].Center,[yama,..trials],[])=="t:"+trials[2].Key,"IV: hold last before Yama");
bonuses.ObserveItems(["BlankTattoo3"]);
Check(bonuses.Next(trials[2].Center,[yama,..trials],[Npc("ArenaTotem",93,320)])=="e:93" &&
    bonuses.ObjectiveKey=="tattooHandIn","IV: third pickup points back to last totem");
bonuses.ObserveItems([]);
Check(bonuses.Next(here,[yama,..trials],[])=="e:93","IV: blank bag alone does not finish exchange");
bonuses.ObserveItems(["Tattoo1","Tattoo2","Tattoo3"]);
Check(bonuses.Next(trials[2].Center,[yama,..trials],[])=="t:"+yama.Key,"IV: only then Yama");
bonuses.Enter("G4_5_1",9);
var chapel=Tile("chapel",140,"Flask buff - Need key");
bonuses.ObserveItems(["PrisonKey"]);
Check(bonuses.Next(here,[chapel],[])=="t:"+chapel.Key,"IV: chapel with key");
bonuses.Enter("G5_town",10);
var town = new[]{Npc("Elwynian",11,120),Npc("CedrusTown",12,250)};
Check(bonuses.Next(here,[],town)==null,"V: no errands before visiting branches");
bonuses.Enter("G5_3_1",11);
Check(bonuses.Next(here,[],[])==null && bonuses.ObjectiveText!.Contains("+5% HP"),"V: wheel hint without coordinates");
bonuses.Enter("G5_6",12);
bonuses.Enter("G5_town",13);
Check(bonuses.Next(here,[],[])==null && bonuses.ObjectiveText!.Contains("Cedrus") && bonuses.ObjectiveText.Contains("Elwynian"),"V: combined turn-in hint");
Check(bonuses.Next(here,[],town)=="e:11","V: nearer Elwynian first");
Check(bonuses.Next(town[0].Grid,[],town)=="e:12","V: Veronica in same town visit");
bonuses.Enter("G5_4",14);
Check(bonuses.WantsEntity("Metadata/Monsters/DwarvenPipeBoss@59") &&
    !bonuses.WantsEntity("Metadata/Monsters/DwarvenPipeBossSmokeClone@59") &&
    bonuses.Next(here,[],[Npc("DwarvenPipeBoss@59")])=="e:10","V: Armando suffix without clones");
bonuses.Enter("G5_8_2",15);
Check(bonuses.Next(here,[],[Npc("PrimordialBlightBoss@58")])=="e:10","V: Blighted Crypt");
bonuses.Enter("G6_1",16);
bonuses.SetProgress("asala",true);
bonuses.SetProgress("tavakai",true);
bonuses.SetProgress("thaumaturge",true);
Check(bonuses.Next(here,dreams,[Npc("HoodedMentorPathOfExileSummon@61")])=="e:10","VI: mentor before Oriana");
bonuses.Enter("G6_5",17);
var oriana=Tile("CountessTempleArena_03",99);
bonuses.Next(here,[oriana],[]);
bonuses.Next(here,[oriana],[]);
Check(bonuses.ObjectiveText!.Contains("книгу +2"),"VI: first book");
bonuses.Enter("G6_6_2",18);
bonuses.Enter("G_Endgame_Town",19);
var finalDoryani = Npc("DoryaniZigguratEntrance");
Check(bonuses.Next(here, [], [finalDoryani]) == "e:10" &&
    bonuses.Next(finalDoryani.Grid, [], [finalDoryani]) == "e:10" &&
    bonuses.StaticTarget("e:10") == finalDoryani.Grid, "VI: keep the book marker at interaction range");
bonuses.ObserveItems(["BeastKilledSkillBook"]);
Check(bonuses.Next(here, [], [finalDoryani]) == null && bonuses.ObjectiveText == "Использовать книгу +2",
    "VI: receiving the book switches to using it");
bonuses.Enter("MapTest",20);
Check(bonuses.Next(here,[],[])==null && bonuses.ObjectiveText==null,"no route outside the campaign");
var completed = new CampaignGuide();
completed.Enter("G6_6_2", 21);
completed.SetProgress("beast", true);
completed.Enter("G_Endgame_Town", 22);
completed.ObserveWeaponSetTotal(22);
Check(!completed.CampaignFinished && completed.Next(here, [], [finalDoryani]) == "e:10",
    "a missing book still routes after the Beast");
completed.Enter("HideoutShoreline", 23);
completed.ObserveWeaponSetTotal(24);
completed.Enter("G2_8", 25);
completed.Enter("G2_town", 24);
Check(completed.CampaignFinished && completed.Next(here, [], town) == null &&
    completed.ObjectiveText == null && completed.ItemHint == null && completed.TravelCue() == null,
    "all campaign points quiet old story, map, and reward hints on revisiting town");

foreach (var (zone, npc, branch) in new[]{("G6_2","AsalaDreamRescue",0),("G6_3","DoryaniDreamRescue",2),("G6_4","TavakaiDreamRescue",1)})
{
    var rescue = new CampaignGuide();
    rescue.Enter(zone,1);
    Check(rescue.WantsEntity("Metadata/NPC/"+npc),"VI: listen to area-specific rescue "+zone);
    rescue.Next(here,[],[Npc(npc,10,360)]);
    rescue.Enter("G6_1",2);
    foreach(var (i,key) in new[]{"asala","tavakai","thaumaturge"}.Index())
        if(i!=branch) rescue.SetProgress(key,true);
    Check(rescue.Next(here,dreams,[])=="t:"+dreams[branch].Key,"VI: distant rescue cannot close "+zone);
    rescue.Enter(zone,3);
    rescue.Next(here,[],[Npc(npc)]);
    rescue.Enter("G6_town",4);
    rescue.Enter("G6_1",5);
    Check(rescue.Next(here,dreams,[])=="t:"+dreams[3].Key,"VI: rescue through town "+zone);
}

static void ReplayRegressions()
{
    var g = new CampaignGuide();
    var start = new V(99,100);
    g.Enter("G1_5",1);
    var rust = Npc("TheRustKingBoss@5") with { HpMax = 1305, HpCur = 1 };
    Check(g.WantsEntity(rust.Metadata), "I: Rust King is sampled");
    g.Next(start,[],[rust]);
    Check(g.ObjectiveText == null, "I: a living Rust King is insufficient");
    g.Next(start,[],[rust with { HpCur = 0 }]);
    g.Enter("G1_town",2);
    g.Next(start,[],[]);
    Check(g.ObjectiveText!.Contains("Ренли"), "I: dead Rust King resumes at Renly");
    g.Enter("G1_4",3);
    var wood = Tile("GrimtangleTransitionDown_02",117);
    var roots = Tile("OldForestToGrimTangle_02_metatile",500);
    g.Next(start,[wood,roots],[]);
    Check(g.Next(start,[wood,roots],[])==null && g.SearchHint != null, "I: tree edge cannot release the Hooded One");
    g.ObserveQuestStep("The Mysterious Shade", "Travel to the Grim Tangle");
    Check(g.Next(start,[wood,roots],[])=="t:"+roots.Key, "I: tracker confirms the onward journey");
    g.Enter("G1_11",4);
    var bell = Tile("bell",800,"Crowbell Arena (+2 Passive)");
    var ritual = Tile("ritual",120,"Freythorn");
    var farms = new[]{Tile("Bramble_Cnr_transition_01",300),Tile("Bramble_Cnr_transition_01",850)};
    g.Next(start,[bell,ritual],[]);
    g.Next(bell.Center,[bell,ritual],[]);
    g.SetProgress("mists",true);
    Check(g.Next(start,[bell,..farms],[])=="t:"+farms[0].Key &&
          g.Next(bell.Center,[bell,..farms],[])=="t:"+farms[1].Key,"I: incidental Crowbell and duplicate farm clusters");

    g.Enter("G2_town",5);
    g.ObserveItems(["EssenceOfTheWaterGod"]);
    g.ObserveItems([]);
    g.Next(start,[],[]);
    Check(g.ObjectiveText!.Contains("титанов"),"II: essence advances the caravan even after removal");
    g.Enter("G2_6",6);
    var valley = new[]{Tile("TitanQuest01",100),Tile("TitanQuest02",500),Tile("TitanQuest03",900),Tile("CentreTile_Larger",1300)};
    g.Next(start,valley,[]);
    g.Next(new(842,100),valley,[]);
    Check(g.Next(new(468,100),valley,[])=="t:"+valley[3].Key, "II: order-independent seal rooms lead to the grotto");

    g.Enter("G3_16",7);
    var altar = Tile("altar",600,"Altar");
    var door = Tile("end",1000,"The Black Chambers");
    g.ObserveItems(["SacrificialHeart"]);
    Check(g.Next(start,[altar,door],[])=="t:"+door.Key, "III: heart alone cannot route to altar");
    g.ObserveItems(["AggoratDagger"]);
    Check(g.Next(start,[altar,door],[])=="t:"+altar.Key, "III: dagger reopens altar while on exit leg");
    Check(g.Next(door.Center,[altar,door],[])=="t:"+door.Key,"III: onward exit remains usable");
    g.Enter("G4_4_1",8);
    var halls = Tile("halls",500,"Hall of the dead");
    g.Next(start,[halls],[]);
    Check(g.Next(start,[halls],[Npc("NavaliCorpse",18,180)])=="e:18","IV: Navali interrupts Halls entrance");
    Check(g.Next(start,[halls],[])=="e:18" && g.StaticTarget("e:18")==new V(180,100),"IV: keep observed corpse during gap");
    Check(g.Next(new(160,100),[halls],[])=="e:18","IV: approaching Navali does not grant the mana passive");
    g.Enter("G5_7",9);
    var boss = Tile("Boss_room_01",500);
    var onward = Tile("Temples_Exit_01",1200);
    g.Next(start,[boss,onward],[]);
    Check(g.Next(onward.Center,[boss,onward],[])=="t:"+onward.Key &&
          g.Next(start,[boss,onward],[])=="t:"+boss.Key,"V: local exit override never completes Phanos");
    g.Enter("G5_town",10);
    Check(g.Next(start,[],[Npc("Elwynian")])==null && g.ObjectiveText!.Contains("+5% HP") &&
          g.ObjectiveText.Contains("+2"),"V: partial history offers conditional reminder without NPC route");
    g.Enter("G5_11",11);
    g.Next(start,[],[Npc("KeyBustDispenser1",21,320)]);
    Check(g.Next(start,[],[])=="e:21","V: retain bust between observations");
    g.Enter("",0);
    Check(g.StaticTarget("e:21")==null,"V: no stale coordinates during loading");
    g.Enter("G5_11",12);
    Check(g.Next(start,[],[])==null,"V: do not carry a bust into a new instance");
    g.Enter("G6_6_2",13);
    var retry = new CampaignGuide();
    retry.Enter("G4_3_2",1);
    var siren = Tile("SirenDonut_01",130);
    var live = Npc("SirenBoss@49") with { HpMax = 200013, HpCur = 27267 };
    retry.Next(start,[siren],[live]);
    retry.Next(start,[siren],[live]);
    retry.Enter("",0);
    retry.Enter("G4_3_2",2);
    Check(retry.Next(start,[siren],[live])=="t:"+siren.Key,"IV: arena proximity cannot finish a retry");
    retry.Next(start,[siren],[live with { HpCur=0 }]);
    retry.Enter("G4_3_2",3);
    Check(retry.Next(start,[siren],[])==null,"IV: Siren death survives re-entry");
    retry.Enter("G1_8",4);
    var husband = Npc("HusbandMonster@8") with { HpMax=2349, HpCur=931 };
    var exit = Npc("ExitTransition_Mausoleum",88,130);
    Check(retry.Next(start,[],[husband,exit])==null,"I: living Draven takes precedence over exit");
    Check(retry.Next(start,[],[exit])==null,"I: one missing boss snapshot cannot enable exit");
    Check(retry.Next(start,[],[husband with { HpCur=0 },exit])=="e:88","I: exit after Draven");
    retry.Enter("G6_6_2",5);
    Check(!retry.WantsEntity("Metadata/Monsters/TheBeastPhase1@64") &&
          retry.WantsEntity("Metadata/Monsters/TheBeastPhase3@64"),"VI: only the last phase can confirm the kill");
    var beast = Tile("Nexus_BeastArena_01",128);
    g.Next(start,[beast],[]);
    g.Next(start,[beast],[]);
    g.Enter("G6_6_2",14);
    Check(g.Next(new(900,100),[beast],[])==null && g.ObjectiveText!.Contains("Дориани"),"VI: phase change keeps onward hint");
    g.Enter("G_Endgame_Town",15);
    g.Enter("G4_town",16);
    Check(g.Next(start,[],[])==null && g.ObjectiveText==null,"VI: epilogue does not restart Kingsmarch");
}

ReplayRegressions();
static void TravelChecks()
{
    var start = new V(50,100);
    var g = new CampaignGuide();
    g.Enter("G1_5", 1);
    g.Next(start, [], []);
    Check(g.TravelCue() == null, "I: no portal on missing boss data");
    g.Next(start, [], [Npc("TheRustKingBoss@5") with { HpMax=1, HpCur=0 }]);
    Check(g.TravelCue() is { Area:null, Label:"В город · Ренли" }, "I: return to Renly after Rust King");
    g.Enter("G1_town", 2);
    var smith = Npc("Renly", 21, 200);
    var una = Npc("Una", 22, 400);
    Check(g.Next(start, [], [una, smith, Npc("Waypoint", 23)]) == "e:21" && g.TravelCue()==null,
        "I: prioritize smith over waypoint");
    Check(g.Next(smith.Grid, [], []) == "e:22" && g.Next(una.Grid, [], []) == "e:23" &&
        g.TravelCue()?.Area=="G1_4", "I: Una then Grelwood on sparse observations");
    g.Enter("", 0);
    Check(g.TravelCue()==null, "I: no stale cue during loading");

    g = new CampaignGuide();
    g.Enter("G2_1", 1);
    g.Enter("G2_town", 2);
    var front = Tile("caravan_front_01",552);
    Check(g.Next(start, [front], [Npc("ExitTransition",1,400), Npc("MapTable",2,567)])=="e:2"
        && g.TravelCue()?.Area=="G2_10_1", "II: Desert Map before gates");
    g.SetProgress("water",true);
    Check(g.Next(start, [front], [])=="e:2" && g.TravelCue()?.Area=="G2_6",
        "II: same caravan exit, different destination after water");
    g.ObserveItems(["EssenceOfTheWaterGod"]);
    Check(g.Next(start,[front],[Npc("MarakethMystic",3,300)])=="e:3" &&
        g.Next(new(300,100),[front],[])=="e:2" && !g.ObjectiveText!.Contains("Зарка"),
        "II: no repeated Zarka direction after approach");
    foreach (var trial in new[]{"G2_13","Sanctum_1_Foyer_1","Sanctum_2","Sanctum_4_Foyer_3","G3_10"})
    {
        g.Enter(trial,3);
        Check(g.InTrial && !g.IsCampaign && !g.UsesEntities && !g.Active &&
            g.Next(start,[Tile("GrandEntrance",400)],[Npc("SanctumRelicDevice",4,200),Npc("DoorUltimatum",6)])==null &&
            g.ObjectiveKey==null && g.ObjectiveText==null && g.TravelCue()==null && g.SearchHint==null,
            "no automatic directions inside " + trial);
    }
    g.Enter("G3_town",5);
    g.ObserveItems(["ZigguratDoorKey"]);
    Check(g.Next(start,[],[Npc("LowerDoorTransition",7,340)])==null &&
        g.Next(start,[],[Npc("AlvaZigguratEncampmentZigguratKeyHeld",8,220)])=="e:8"
        && g.Next(new(220,100),[],[])=="e:7","III: Alva before lower door when holding key");
    g.Enter("G4_town",6);
    Check(g.Next(start,[Tile("KalguurShip_Town_01_ghost",1000)],
        [Npc("BoatCaptainFemale",9,100),Npc("BoatCaptainFemale",10,1010)])=="e:10"
        && g.TravelCue()?.Area=="G4_2_1", "IV: select captain near ship only");
    g.Enter("G4_2_2", 7);
    g.Next(start, [], [Npc("CaptainRothBoss") with { HpMax=1, HpCur=0 }]);
    g.Enter("G4_town",8);
    Check(g.Next(start,[],[Npc("Tujen")])==null && g.ObjectiveText!.Contains("Dark Mists"),
        "IV: Captain Hartlin alone does not unlock Tujen's book");
    g.ObserveItems(["Verisium"]);
    Check(g.Next(start,[],[Npc("Tujen"),Npc("Dannig",24)])=="e:24" && g.ObjectiveKey=="verisium",
        "IV: Dannig exchanges Verisium before Tujen's book leg");
    g.ObserveItems(["VerisiumSpikes"]);
    Check(g.Next(start,[],[Npc("Waypoint",25)])=="e:25" && g.TravelCue()?.Area=="G4_2_2",
        "IV: spikes lead back to Journey's End");
    g.Enter("G4_2_2",9);
    g.Next(start,[],[Npc("JourneyEndAfflictionDemonBoss") with { HpMax=1, HpCur=0 }]);
    g.Enter("G4_town",10);
    Check(g.Next(start,[],[Npc("Tujen")])=="e:10","IV: Tujen after Omniphobia");
    Check(g.Next(start,[Tile("KalguurShip_Town_01_ghost",1000)],[])=="e:10",
        "IV: ship cannot displace Tujen during an observation gap");
    var portal = Npc("MultiplexPortal",11,100);
    g.Enter("G5_15",7);
    g.Enter("G5_town",8);
    Check(g.Next(portal.Grid,[],[portal])==null && g.ObjectiveText==null,
        "V: portal arrival does not suggest unfinished detours");
    Check(g.Next(new(300,100),[],[])=="e:11" && g.ObjectiveText=="Вернитесь через портал → Noble Terraces",
        "V: return portal caption only names the destination");
    g.Enter("G6_6_1",9);
    g.Enter("G6_town",10);
    Check(g.Next(portal.Grid,[],[portal,Npc("Waypoint",12,400)])==null &&
        g.Next(new(200,100),[],[])=="e:11" && g.Next(portal.Grid,[],[])=="e:11",
        "VI: no alternating return portal and waypoint");
    Check(g.Next(start,[],[Npc("MultiplexPortal",13,440)])==null, "VI: ambiguous return portal suppressed");
    g.Enter("G6_6_2",11);
    Check(g.Next(start,[],[Npc("AreaTransitionEndgameTown",14,400)])==null, "VI: no early epilogue");
    Check(g.Next(start,[],[Npc("TheBeastPhase3@64") with { HpMax=1, HpCur=0 },
        Npc("DoryaniEndgameTransition",15,200)])=="e:15" && g.Next(new(200,100),[],[])=="e:14",
        "VI: Doryani then epilogue after the final phase");
}

static void RecordedRouteChecks()
{
    var g = new CampaignGuide();
    var start = new V(50,100);
    g.Enter("G1_5",1);
    var checkpoint = Npc("CheckpointBoss_Rustking",1,200);
    var king = Npc("TheRustKingBoss",2,550) with { HpMax=100, HpCur=55 };
    Check(g.Next(start,[],[checkpoint])=="e:1" && g.Next(checkpoint.Grid,[],[])=="e:1"
        && g.TravelCue()==null, "I: Rust checkpoint survives sparse updates without granting a kill");
    var cache = Npc("QuestChestBase",30,255);
    Check(g.Next(checkpoint.Grid,[],[cache])=="e:30" && g.Next(cache.Grid,[],[])=="e:30"
        && g.Next(start,[],[])==null && g.Next(cache.Grid,[],[])==null && g.TravelCue()==null, "I: retire the visited chest without pointing back or claiming a kill");
    Check(g.Next(checkpoint.Grid,[],[king])=="e:2" && g.Next(start,[],[king with { HpCur=0 }])==null
        && g.TravelCue() is { Area:null }, "I: Rust King replaces checkpoint until confirmed dead");

    g.Enter("G2_7",2);
    var titan = Npc("TitanBoss@27",3,510) with { HpMax=100, HpCur=55 };
    Check(g.Next(start,[],[titan])=="e:3" && g.Next(start,[],[])=="e:3" &&
        g.StaticTarget("e:3")==titan.Grid && g.Next(start,[],[titan with { HpCur=0 }])==null,
        "II: Titan without tiles retains his last known position until death");

    g.Enter("G3_2_1",3);
    g.Enter("G3_town",4);
    var portal = Npc("MultiplexPortal",4,50);
    g.Next(start,[],[portal]);
    Check(g.Next(new(130,100),[],[])=="e:4" && g.ObjectiveKey=="returnPortal",
        "III: return to Barrens via a unique portal at arrival");
    g.Enter("G3_5",5);
    var machine = Tile("Observatory_Entrance_01",800);
    var chaos = Npc("ChaosTempleTransition",5,450);
    Check(g.Next(start,[machine],[chaos])=="e:5" && g.Next(chaos.Grid,[machine],[])=="e:5",
        "III: open the Temple before Chimera even from a distance");
    g.Enter("G3_10_Airlock",6);
    g.Next(start, [], [Npc("Waypoint", 8, (int)start.X) with {Grid=start}]);
    g.Enter("G3_5",5);
    Check(g.Next(chaos.Grid,[machine],[chaos])=="t:"+machine.Key, "III: no loop back to Chaos");
    g.Enter("G3_10",7);
    Check(g.Next(start,[Tile("UltimatumDoor_Entrance",240),Tile("ChaosTreasurePlatform_01",800)],
        [Npc("DoorUltimatum",6,260),Npc("ChaosGodOwlBoss__",7) with {HpCur=1,HpMax=10}])==null &&
        g.ObjectiveText==null,"III: no trial door, fight or treasure directions");
    g.Enter("G3_2_2",8);
    var a1 = Npc("WaterLevelLeverA1",7,250);
    var a3 = Npc("WaterLevelLeverA3",8,220);
    Check(g.Next(start,[],[a3,a1])=="e:7" && g.Next(a1.Grid,[],[])=="e:8",
        "III: prefer the next observed channel lever over the closest parallel one");
    g.Enter("G3_2_2",9);
    Check(g.Next(start,[],[a1])=="e:7", "III: a different instance can reuse lever IDs");
    g.Next(new(500,100),[],[Npc("WaterLevelLever_FinalLever",9,518)]);
    g.Enter("G3_town",4);
    Check(g.Next(start,[],[Npc("WaypointTimePresent",10),Npc("LowerDoorTransition",11,350)])=="e:11",
        "III: Matlan final lever leads downstairs on return");
    g.Enter("G3_16",10);
    g.ObserveItems(["SacrificialHeart"]);
    var dagger = Tile("Aggorat_SacrificialAltar_02",400,"Sacrificial Dagger (+2 Passive)");
    var glyph = Tile("Aggorat_AtziriAltar_01",120,"Altar");
    Check(g.Next(start,[dagger],[])=="t:"+dagger.Key && g.Next(dagger.Center,[dagger],[])=="t:"+dagger.Key
        && g.Next(new(443,100),[dagger],[])=="t:"+dagger.Key,
        "III: wait at the dagger for the inventory update");
    g.ObserveItems(["AggoratDagger","SacrificialHeart"]);
    Check(g.Next(start,[glyph],[])==null && g.Next(start,[glyph,dagger],[])=="t:"+dagger.Key,
        "III: sacrifice at dagger location instead of Atziri glyph");

    g.Enter("G4_11_1b",11);
    g.ObserveItems(["GreatWhiteOneDrop"]);
    var healer = Npc("KaruiMedicineWomanLiving",12,400);
    var heartExit = Tile("heart",800,"Heart of the Tribe");
    Check(!g.WantsEntity(healer.Metadata) && g.Next(start,[heartExit],[healer])=="t:"+heartExit.Key,
        "IV: skip island Kaimana and go directly to Heart of the Tribe");
    g.Enter("G4_11_2",111);
    var tribalArena = Tile("tribal",500,"Boss");
    var finalForm = Npc("KaruiCaptainBoss_3",44,500) with { HpCur=500, HpMax=500 };
    g.Next(start,[tribalArena],[finalForm]);
    Check(g.Next(tribalArena.Center,[tribalArena],[finalForm])=="e:44" &&
        g.TravelCue()==null,"IV: arena proximity cannot complete the final fight");
    g.Enter("G4_town",112);
    g.ObserveItems(["GreatWhiteOneDrop"]);
    Check(g.Next(start,[],[Npc("KaruiMedicineWomanKingsmarch",13,400)])!="e:13",
        "IV: no fin exchange on a town visit during combat");
    g.Enter("G4_11_2",113);
    g.Next(start,[tribalArena],[finalForm with { HpCur=0 }]);
    g.Enter("G4_town",12);
    g.ObserveItems(["GreatWhiteOneDrop"]);
    Check(g.Next(start,[],[Npc("KaruiMedicineWomanKingsmarch",13,400)])=="e:13",
        "IV: final boss alone enables Kaimana in Kingsmarch without a rescue");
    g.ObserveItems(["KaomTotem"]);
    Check(g.Next(start,[],[])==null && g.ObjectiveText!.Contains("Каома"),"IV: use the actual reward");

    g.Enter("G5_7",13);
    var exit = Tile("Temples_Exit_01",700);
    Check(g.Next(start,[Tile("Boss_room_01",1100),exit],[Npc("CedrusPantheon",14),Npc("InnocenceTemple",15)])=="t:"+exit.Key,
        "V: late Pantheon observation avoids sending the player back to Phanos");
    g.Enter("G5_8_2",14);
    var crypt = Tile("BlightCore01",800);
    var boss = Npc("PrimordialBlightBoss",16,720) with { HpCur=1, HpMax=1 };
    Check(g.Next(start,[crypt],[])=="t:"+crypt.Key && g.Next(start,[crypt],[boss])=="e:16"
        && g.Next(start,[crypt],[boss with { HpCur=0 }])==null, "V: crypt core, live boss, no corpse target");
    g.Enter("G5_11",15);
    var stairs = new[]{Tile("GrandStaircase_Lower_01",180),Tile("GrandStaircase_Upper_01",1350)};
    Check(g.Next(start,stairs,[Npc("AreaTransition_Animate",17,175)])=="e:17"
        && g.Next(new(1350,100),stairs,[])==null, "V: estate transition only on the current floor");
    Check(g.Next(start,[],[Npc("Checkpoint_DominusBusts",18,360)])=="e:18" &&
        g.Next(start,[],[Npc("KeyBustDispenser1",19,350)])=="e:19", "V: replace bust checkpoint by dispenser");
    g.Enter("G5_12",16);
    var den = Tile("Tunnel_to_Den_Transition_01",180);
    var cradle = Tile("Tunnels_CradleTransition_02",1000);
    Check(g.Next(start,[den,cradle],[Npc("AreaTransition_Animate_Toggleable",20,190)])=="e:20",
        "V: Den of Pleasure before Cradle from Undercroft");
    g.Enter("G5_4",17);
    var arena = Tile("Den_PleasureDaddy_02",510);
    Check(g.Next(start,[arena],[])=="t:"+arena.Key, "V: Armando arena before spawn");
    g.Enter("G5_12",16);
    Check(g.Next(start,[den,cradle],[])=="t:"+cradle.Key,"V: no Den loop on return");
    g.Enter("G5_15",18);
    var lookout = Tile("AltGT_DomesLookoutTower_01",1400);
    Check(g.Next(new(950,100),[Tile("DomesOverlook_Arena",100),lookout],[])=="t:"+lookout.Key,
        "V: follow onward progress toward the lookout");

    g.Enter("G6_town",19);
    var center = Tile("G6_Town_Main_01",150);
    Check(g.Next(start,[center],[Npc("HoodedMentorAct6TownStart",21,50)])=="expanse:"+center.Key
        && g.Next(new(200,100),[center],[])=="expanse:"+center.Key, "VI: advance past the town centre until the gate loads");
    g.Enter("G6_1",20);
    var asala = Tile("Transition_FromTrailOfWorship_01",700);
    var tavakai = Tile("Transition_FromRedRealm_01",110);
    Check(g.Next(start,[asala,tavakai],[])=="t:"+tavakai.Key &&
        g.Next(new(630,100),[asala,tavakai],[Npc("AreaTransition_Animate",22,690)])=="t:"+asala.Key,
        "VI: approach an observed alternative dream without completing it");
}

static void ApproachChecks()
{
    var g = new CampaignGuide();
    g.Enter("G1_11", 33);
    var player = new V(294,1273);
    var woods = Tile("CanopyRoadTransition_01",299,"Freythorn") with { Center=new(299,1265) };
    var gate = Npc("AreaTransition_Animate",84) with { Grid=new(266,1276) };
    var farm = Tile("Bramble_Cnr_transition_01",300) with { Center=new(300,752) };
    var onward = Npc("AreaTransition_Animate",78) with { Grid=new(369,778) };
    Poe2Live.Landmark[] marks = [woods,farm];
    Check(g.Next(player,marks,[])=="t:"+woods.Key &&
          g.Next(player,marks,[gate])=="e:84" && g.StaticTarget("e:84")==gate.Grid &&
          g.Next(gate.Grid,marks,[])=="e:84", "I: Freythorn refines the tile to the observed gate on the opposite side");
    Check(g.Next(new(404,780),marks,[onward])=="e:84", "I: passing the farm on the way back does not switch branches");
    Check(g.Next(onward.Grid,marks,[onward])=="e:78" && g.ObjectiveKey=="farm" &&
          g.Next(player,marks,[])=="e:84", "I: taking the farm branch keeps the unfinished spirit detour available");
    g.Enter("G1_11",34);
    Check(g.Next(player,marks,[gate,gate with { Id=85, Grid=new(318,1260) }])=="t:"+woods.Key,
        "I: ambiguous transitions retain the Freythorn landmark");

    g.Enter("G2_town",92);
    g.SetProgress("water",true);
    var front = Tile("caravan_front_01",552) with { Center=new(552,241) };
    var exit = Npc("ExitTransition",53) with { Grid=new(563,297) };
    Check(g.Next(player,[front],[exit,exit with { Id=54 },Npc("ExitTransition",55,386)])=="t:"+front.Key &&
          g.ObjectiveText!.Contains("Карта пустыни") && g.TravelCue()?.Area=="G2_6",
          "II: stacked inactive exits are not a map table");
    g.ObserveCaravanExit(["Долина титанов"]);
    Check(g.Next(player,[front],[exit with {CanTarget=true},exit with { Id=56, Grid=new(520,260), CanTarget=true }])=="t:"+front.Key,
          "II: ambiguous active exits cannot identify the departure point");

    g.Enter("G3_16",145);
    var dagger = Tile("AggoratOuterArena_02",400,"Sacrificial Dagger (+2 Passive)");
    var chambers = Tile("end",1000,"The Black Chambers");
    marks = [dagger,chambers];
    g.ObserveItems(["SacrificialHeart"]);
    g.ObserveItems([]);
    Check(g.Next(player,marks,[])=="t:"+dagger.Key, "III: placing the heart alone does not retire the dagger");
    g.ObserveItems(["AggoratDagger"]);
    Check(g.Next(player,marks,[])=="t:"+dagger.Key && g.ObjectiveKey=="sacrifice",
          "III: separate heart and dagger readings open the sacrifice");
    g.Next(dagger.Center,marks,[]);
    g.ObserveItems(["AggoratDagger"]);
    Check(g.Next(dagger.Center,marks,[])=="t:"+dagger.Key && g.ObjectiveKey=="sacrifice",
          "III: reaching the tile with the dagger does not clear the sacrifice");
    g.ObserveItems([]);
    Check(g.Next(player,marks,[])=="t:"+chambers.Key && g.ObjectiveKey=="chambers" &&
          g.ObjectiveText?.Contains("кинжал")!=true, "III: both items gone, stop pointing back at the dagger");
    g.ObserveItems(["AggoratDagger"]);
    Check(g.Next(player,marks,[])=="t:"+dagger.Key, "III: inventory evidence reopens an unfinished sacrifice");

    g.Enter("G4_2_2",153);
    var boss = Npc("JourneyEndAfflictionDemonBoss@47",3265) with { Grid=new(843,448), HpCur=91379, HpMax=91379 };
    var near = new V(845,458);
    Check(g.Next(near,[],[boss])=="e:3265" && g.Next(near,[],[boss])=="e:3265" &&
          g.Next(near,[],[])==null && g.TravelCue()==null &&
          g.Next(near,[],[boss with { Grid=new(928,451) }])=="e:3265",
          "IV: close range and a missing snapshot do not finish Dark Mists");
    Check(g.Next(near,[],[boss with { HpCur=0 }])==null && g.TravelCue()?.Label.Contains("Туджен")==true &&
          g.ObjectiveText?.Contains("Омнифобия")==false, "IV: only the observed kill opens the Tujen hand-in");
}

static void SignalChecks()
{
    var here = new V(100, 100);
    const string root = "Metadata/Items/QuestItems/";
    foreach (var (area, name, key) in new[]
    {
        ("G1_11", "CrowBellBoss_", "crowbell"), ("G2_2", "Balbala", "balbala"),
        ("G2_4_1", "SerpentClanCasterBoss", "kabala"), ("G3_3", "QuadrillaBoss", "silver"),
        ("G4_3_1", "GreatWhiteOne", "shark"), ("G6_5", "CountessDreamBoss", "fractured")
    })
    {
        var fight = new CampaignGuide();
        fight.Enter(area, 1);
        var boss = Npc(name + "@19", 7, 101) with { HpMax = 100, HpCur = 50 };
        Check(fight.WantsEntity(boss.Metadata) && !fight.WantsEntity("Metadata/Monsters/" + name + "Clone@19")
            && fight.Next(here, [], [boss]) == "e:7" && fight.ObjectiveKey == key &&
            fight.Next(here, [], [boss with { Grid = here }]) == "e:7" &&
            fight.StaticTarget("e:7") == null && fight.Next(here, [], [boss with { HpCur = 0 }]) != "e:7",
            "fight follows living form until death: " + name);
    }
    var g = new CampaignGuide();
    g.Enter("G1_11", 1);
    var woods = Tile("woods", 120, "Freythorn");
    var distant = Npc("CrowBellBoss_@10", 8, 1500) with { HpCur = 100, HpMax = 100 };
    Check(g.Next(here, [woods], [distant]) == "t:" + woods.Key, "I: distant idle boss leaves Freythorn available");
    g.Enter("G1_9", 2);
    g.Enter("G1_town", 3);
    Check(g.Next(here, [], [Npc("MultiplexPortal")]) == null && g.ObjectiveText!.Contains("Азинии"),
        "I: already standing on the return portal to Asinia");
    g.Enter("G2_2", 4);
    var barya = Npc("drop", 9) with { Metadata = root + "Sanctum/SanctumKeyQuest" };
    Check(g.WantsEntity(barya.Metadata) && !g.WantsEntity(root + "Sanctum/Other") &&
        !g.WantsEntity(root + "Gallows/Act1/Lute") && g.Next(here, [], [barya]) == "e:9" &&
        g.StaticTarget("e:9") == null && g.Next(here, [], []) == null, "II: Barya outside Gallows, no stale drop");
    g.ObserveItems(["SanctumKeyQuest"]);
    Check(g.Next(here, [], [barya]) == null, "II: held item overrides an old ground snapshot");
    g.Enter("G2_3", 5);
    var tower = Tile("boss_arena", 110);
    var exit = Npc("AreaTransition_Animate", 63, 180);
    var king = Npc("PerennialKingHumanBoss@20", 30) with { HpMax = 200, HpCur = 100 };
    Check(g.Next(here, [tower], [king,exit]) != "e:63" &&
        g.Next(here, [tower], [king with { HpCur = 0 },exit,Npc("MarakethMatriarchGate@20",4,103)]) == "e:63" &&
        g.Next(here, [tower], [Npc("MarakethMatriarchGate@20",4,103)])=="e:63" &&
        g.ObjectiveText!.Contains("проход"), "II: Asala near defeated Jamanra does not skip the passage");
    var tracks = new[] { tower, Tile("CliffBorderOuter_Transition",1200),
        Tile("GatesSubcanyonTracks_Long_1",1752),Tile("GatesSubcanyonTracks_Long_1",1200),
        Tile("GatesSubcanyonTracks_Long_1",1476) };
    Check(g.Next(new(1200,100), tracks, [Npc("MarakethMatriarchGate@20", 4,1201)])=="t:"+tracks[4].Key &&
        g.ObjectiveText!.Contains("бури"),"II: cross passage and follow tracks toward storm");
    Check(g.Next(new(1480,100), tracks, [Npc("Checkpoint",389,1571)])=="e:389",
        "II: storm checkpoint replaces distant tile");
    g.ObserveQuestStep("След Порчи","Вернитесь к каравану");
    Check(g.Next(new(1550,100), tracks, [])==null && g.ObjectiveKey=="stormReturn",
        "II: tracker return takes priority over storm checkpoint");
    g.Enter("Sanctum_1_Foyer_3", 6);
    g.Enter("G2_13", 7);
    Check(g.Next(here, [], [Npc("SanctumRelicDevice", 4, 230)]) == null &&
        g.ObjectiveText==null && g.TravelCue()==null,
        "II: Sekhema return does not send the player back to the entrance");
    g.Enter("G2_5_2", 8);
    g.ObserveItems(["MastodonTusks"]);
    g.Enter("G2_4_1", 9);
    g.Enter("G2_5_2", 10);
    var relic = Npc("drop", 10) with { Metadata = root + "Gallows/Act2/MedallionHyenaClan" };
    Check(g.Next(here, [], []) == null && !g.ObjectiveText!.Contains("Бивни") &&
        g.Next(here, [], [relic]) == "e:10", "II: return for the second clan relic");
    g.ObserveItems(["MedallionHyenaClan", "MedallionSerpentClan"]);
    Check(g.Next(here, [], []) == null && g.TravelCue()?.Label.Contains("Кет") == true &&
        g.ObjectiveText!.Contains("алтарь"), "II: Keth before the altar while water is outstanding");
    g.Enter("G2_6", 11);
    g.ObserveItems(["MedallionSerpentClan", "MedallionHyenaClan"]);
    var altar = Npc("MedallionUI", 11);
    var seal = Tile("TitanQuest01", 800);
    Check(g.Next(here, [seal], [altar]) == "e:11", "II: real altar overrides the seal");
    g.ObserveItems(["MedallionSerpentClan"]);
    Check(g.Next(here, [seal], []) == "e:11", "II: one insertion left");
    g.ObserveItems([]);
    Check(g.Next(here, [seal], []) == "t:" + seal.Key && g.ObjectiveText!.Contains("бонус"),
        "II: seals resume with a choice reminder");
    g.Enter("G3_4", 12);
    var sector = Tile("Machinarium_Entrance_01", 450);
    Check(g.Next(here, [sector, Tile(sector.Name, 650)], []) == null &&
        g.Next(here, [sector], []) == "t:" + sector.Key && g.ObjectiveText!.Contains("Возможный") &&
        g.Next(here, [sector], [Npc("SnakeLadyPotionChest", 17, 515)]) == "e:17",
        "III: only a unique provisional sector until the actual chest");
    g.ObserveItems(["SnakeLadyPotion"]);
    Check(g.Next(here, [sector], []) == "t:" + sector.Key && g.ObjectiveKey == "venomExit" && g.TravelCue() == null,
        "III: poison switches to the short exit without opening a town portal");
    g.Enter("G3_2_2", 13);
    var bog = Tile("EntranceBog_02", 193);
    var lever = Npc("WaterLevelLeverA1", 18, 660);
    Check(g.Next(here, [bog], [exit,lever]) == "e:63" && g.ObjectiveKey == "bog",
        "III: real Azak gate takes precedence near EntranceBog");
    g.Enter("G3_7", 14);
    g.Enter("G3_2_2", 13);
    Check(g.Next(here, [bog], [exit,lever]) == "e:18", "III: return to levers, never use a transition as a lever");
    g.Enter("G5_3_1", 15);
    g.Enter("G5_6", 16);
    g.Enter("G5_town", 17);
    g.Next(here, [], [Npc("Elwynian")]);
    g.Next(here, [], [Npc("Elwynian")]);
    g.Next(new(500,100), [], []);
    Check(g.ObjectiveText!.Contains("+5% HP") && g.ObjectiveText.Contains("Cedrus"),
        "V: reaching Elwynian cannot confirm the vial");
    g.Enter("G6_5", 18);
    g.Next(here, [], [Npc("CountessDreamBoss@63") with { HpMax = 100, HpCur = 0 }]);
    g.Enter("G6_6_1", 19);
    g.Next(here, [], []);
    Check(g.ObjectiveText!.Contains("Ориану"), "VI: retain the unconfirmed reward at the domain entrance");
}

SignalChecks();
ApproachChecks();
RecordedRouteChecks();
TravelChecks();
TravelUiChecks.Run(Check);
CampaignPersistenceChecks.Run(Check);
FreythornChecks.Run(Check);
HuntingExitChecks.Run(Check);
