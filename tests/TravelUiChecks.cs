using POE2Radar.Core;
using POE2Radar.Core.Game;
using System.Runtime.InteropServices;
using V = System.Numerics.Vector2;

// Only the test process and the synthetic widget tree below participate in these checks.
internal static class TravelUiChecks
{
    public static void Run(Action<bool,string> check)
    {
        using var self = ProcessHandle.AttachToProcess(Environment.ProcessId);
        var live = new Poe2Live(new MemoryReader(self), 0);
        var blocks = new List<nint>();
        nint Block()
        {
            var p = Marshal.AllocHGlobal(1024);
            blocks.Add(p);
            Marshal.Copy(new byte[1024], 0, p, 1024);
            return p;
        }
        static void Float(nint p, int offset, float f) => Marshal.WriteInt32(p, offset, BitConverter.SingleToInt32Bits(f));
        nint StringData(string name)
        {
            var ptr = Block();
            var bytes = System.Text.Encoding.Unicode.GetBytes(name);
            Marshal.Copy(bytes, 0, ptr, bytes.Length);
            return ptr;
        }
        nint Widget(string name, int x, int y, int type = 0)
        {
            var p = Block();
            Marshal.WriteIntPtr(p, 0, self.MainModuleBase + type);
            Marshal.WriteIntPtr(p, 8, p);
            if (name.Length < 8)
                Marshal.Copy(System.Text.Encoding.Unicode.GetBytes(name), 0, p+0x98, name.Length*2);
            else Marshal.WriteIntPtr(p, 0x98, StringData(name));
            Marshal.WriteInt64(p, 0xA8, name.Length);
            Marshal.WriteInt64(p, 0xB0, Math.Max(7,name.Length));
            Marshal.WriteInt32(p, 0x168, 0x40800);
            Float(p,0xF8,0.5f);
            Float(p,0x100,x); Float(p,0x104,y);
            Float(p,0x270,60); Float(p,0x274,40);
            return p;
        }
        void Link(nint parent, params nint[] children)
        {
            var entries = Block();
            Marshal.WriteIntPtr(parent,0x10,entries);
            Marshal.WriteIntPtr(parent,0x18,entries+8*children.Length);
            for (int i=0;i<children.Length;i++)
            {
                Marshal.WriteIntPtr(entries,i*8,children[i]);
                Marshal.WriteIntPtr(children[i],0xB8,parent);
            }
        }
        try
        {
            var state=Block();
            var slot=Block();
            var game=Block();
            var stack=Block();
            var scene=new Poe2Live(new MemoryReader(self), slot);
            Marshal.WriteIntPtr(slot,game);
            Marshal.WriteIntPtr(game,0x10,stack);
            Marshal.WriteIntPtr(game,0x20,stack+32);
            Marshal.WriteIntPtr(stack,state);
            Marshal.WriteIntPtr(stack,16,Block());
            Marshal.WriteIntPtr(game,0x18,stack+32);
            check(!scene.IsActiveGame(state),"loading scene covers retained player");
            Marshal.WriteIntPtr(game,0x18,stack+16);
            check(scene.IsActiveGame(state),"game resumes after loading scene pops");
            Marshal.WriteIntPtr(game,0x18,stack);
            check(!scene.IsActiveGame(state),"empty scene stack clears overlay");
            var root=Block();
            Marshal.WriteIntPtr(state,0x308,root);
            var hud=Widget("HUD",200,100);
            var right=Widget("HUDRight",400,80);
            var button=Widget("create_portal_button",10,20,0x3444D58);
            var world=Widget("WorldScreen",0,0);
            Link(root,hud,world);
            Link(hud,right);
            Link(right,button);
            var map=Widget("map_control",50,50);
            var canvas=Widget("canvas",80,80,0x35E1D98);
            var layer=Widget("icons",20,10);
            var marker=Widget("marker",600,400,0x35DB600);
            Link(world,map);
            Link(map,canvas);
            Link(canvas,layer);
            Link(layer,marker);
            var row=Block();
            Marshal.WriteIntPtr(marker,744,row);
            Marshal.WriteIntPtr(row,0,StringData("G2_6"));
            var portal=new CampaignCue(null,"В город · Зарка");
            var valley=new CampaignCue("G2_6","Сюда · Долина титанов");
            Poe2Live.TravelHighlight? Read(CampaignCue cue) => live.ReadTravelHighlight(state,cue,800,600);
            var route = new CampaignGuide();
            route.Enter("G2_7", 1);
            route.Enter("G2_6", 2);
            var pad = new Poe2Live.EntityDot(722, 0, new(105,100), default, default,
                "Metadata/MiscellaneousObjects/Waypoint", 0, 0, true, 0, default, false);
            var testRow = Block();
            Marshal.WriteIntPtr(testRow, 0, StringData("G2_7"));
            Marshal.WriteIntPtr(marker,744,testRow);
            live.ReadTravelHighlight(state, default, 800,600,route);
            check(route.Next(new(100,100),[],[pad]) != "e:722", "locked UI marker cannot authorize shortcut");
            Marshal.WriteByte(marker,814,1);
            Marshal.WriteInt32(marker,0x168,0x40800);
            live.ReadTravelHighlight(state,default,800,600,route);
            check(route.Next(new(100,100),[],[pad]) == "e:722" && route.TravelCue()?.Area == "G2_7",
                "available UI marker feeds routing before any highlight");
            Marshal.WriteIntPtr(marker,744,row);
            Marshal.WriteByte(marker,814,0);
            check(Read(portal)==null,"HUD hidden behind WorldScreen");
            check(live.NavigationCovered(state), "WorldScreen hides navigation without a selected waypoint");
            check(Read(valley)==null,"locked waypoint ignored");
            var header = Widget("header",0,0);
            var title = Widget("title_label",0,0);
            var journey = valley with { Expedition = true };
            check(Read(journey)==null, "closed marker on regular waypoint map");
            Link(world,map,header);
            Link(header,title);
            Marshal.Copy(System.Text.Encoding.Unicode.GetBytes("Travel"),0,title+0x358,12);
            Marshal.WriteInt64(title,0x368,6);
            Marshal.WriteInt64(title,0x370,7);
            Marshal.WriteInt32(marker,0x168,0x5C6EF1);
            check(Read(journey)?.TopLeft==new V(300,200) && Read(valley)==null, "Travel destination without waypoint unlock");
            Marshal.WriteIntPtr(row,0,StringData("G4_1_1"));
            check(live.NavigationCovered(state) && Read(new("G4_1_1","Сюда · Остров Рода",Expedition:true))?.TopLeft==new V(300,200),
                "sailing retains destination highlight with world navigation hidden");
            foreach (var code in new[]{"G4_2_1","G4_1_1","G4_3_1","G4_5_1","G4_7","G4_4_1","G4_8a","G4_8b","G4_11_1b","G5_1"})
            {
                Marshal.WriteIntPtr(row,0,StringData(code));
                check(Read(new(code,"Сюда",true))?.TopLeft==new V(300,200),"sailing highlight " + code);
            }
            var arastas = new CampaignCue("G4_8a","Сюда · Арастас",true);
            Marshal.WriteIntPtr(row,0,StringData("G4_11_1a"));
            check(Read(new("G4_11_1b","Нгакану",true))!=null && Read(arastas)==null,"sailing alternative Ngakanu only");
            Marshal.WriteIntPtr(row,0,StringData("G4_8b"));
            check(Read(arastas)?.Label==arastas.Label,"sailing alternative Arastas");
            Marshal.WriteInt32(marker,0x168,0x586EF1);
            check(Read(arastas)==null,"sailing inactive alternative ignored");
            Marshal.WriteInt32(marker,0x168,0x5C6EF1);
            var primary=Widget("marker",200,200);
            var primaryRow=Block();
            Marshal.WriteIntPtr(primary,744,primaryRow);
            Marshal.WriteIntPtr(primaryRow,0,StringData("G4_8a"));
            Link(layer,marker,primary);
            check(Read(arastas)?.TopLeft==new V(100,100),"sailing exact phase wins");
            Link(layer,primary,marker);
            check(Read(arastas)?.TopLeft==new V(100,100),"sailing exact phase wins in reverse order");
            Link(layer,marker);
            Link(world,map);
            Marshal.WriteByte(marker,814,1);
            check(Read(arastas)==null,"waypoints never substitute island phases");
            Marshal.WriteByte(marker,814,0);
            Link(world,map,header);
            Marshal.WriteIntPtr(row,0,StringData("G2_6"));
            Link(header,title,Widget("act_buttons_layout",0,0));
            check(Read(journey)==null, "act tabs indicate a regular map");
            Link(header,title);
            Marshal.WriteInt32(marker,0x168,0x586EF1);
            check(Read(journey)==null, "inactive Travel marker");
            Marshal.WriteInt32(marker,0x168,0x40800);
            Link(world,map);
            Marshal.WriteByte(marker,814,1);
            check(Read(valley) is { } w && w.TopLeft==new V(300,200) && w.Size==new V(30,20)
                && w.Label==valley.Label,"waypoint uses absolute marker coordinates and area code");
            check(Read(new("G2_7","other"))==null,"different area ignored");
            Float(marker,0x100,1800);
            check(Read(valley)==null,"offscreen marker ignored");
            Float(marker,0x100,600);
            Marshal.WriteInt32(layer,0x168,0);
            check(Read(valley)==null,"hidden ancestor ignored");
            Marshal.WriteInt32(world,0x168,0);
            check(!live.NavigationCovered(state), "closing the travel screen resumes navigation");
            var skills = Widget("brequel_skill_tree_window",0,0);
            Link(root,hud,world,skills);
            check(live.NavigationCovered(state), "skill tree covers navigation");
            Marshal.WriteInt32(skills,0x168,0);
            check(!live.NavigationCovered(state), "hidden tree leaves local map routing intact");
            check(Read(portal) is { } p && p.TopLeft==new V(305,100) && p.Size==new V(30,20)
                && p.Label==portal.Label,"portal uses HUD parent positions and inherited scale");
            Marshal.WriteInt32(button,0x168,0);
            check(Read(portal)==null,"hidden portal button ignored");

            nint Label(string name, string text)
            {
                var node = Widget(name,0,0);
                Marshal.WriteIntPtr(node,0x358,StringData(text));
                Marshal.WriteInt64(node,0x368,text.Length);
                Marshal.WriteInt64(node,0x370,text.Length);
                return node;
            }
            var owner=Widget("quests_display_pages_root",0,0);
            var page=Widget("page",0,0);
            var quest=Widget("quest_display",0,0);
            var body=Widget("body",0,0);
            var heading=Widget("title_layout",0,0);
            var info=Widget("quest_info_layout",0,0);
            var entry=Widget("quest_info_entry",0,0);
            Link(root,hud,world,owner);
            Link(owner,page);
            Link(page,quest);
            Link(quest,body);
            Link(body,heading,info);
            Link(heading,Label("title_label","The Trail of Corruption"));
            Link(info,entry);
            Link(entry,Label("quest_info","Question the Faridun Defector"));
            var guide=new CampaignGuide();
            guide.Enter("G2_10_2",1);
            live.ObserveTrackedReturns(state,guide);
            guide.Next(new V(100,100),[],[]);
            check(guide.ObjectiveKey=="freeRisu","world tracker text reaches campaign stage");
            Link(entry,Label("quest_info","Use the Desert Map to travel to the Halani Gates"));
            new Poe2Live(new MemoryReader(self),0).ObserveTrackedReturns(state,guide);
            check(guide.Next(new V(100,100),[],[])==null && guide.ObjectiveKey=="toHalani" &&
                guide.TravelCue() is {Area:null,Label:"В город · Рису"},
                "world tracker jumps from prisoner to map while still in the mine");
            Marshal.WriteInt32(owner,0x168,0);
            guide=new CampaignGuide();
            guide.Enter("G2_10_2",1);
            new Poe2Live(new MemoryReader(self),0).ObserveTrackedReturns(state,guide);
            check(guide.ObjectiveKey==null,"hidden tracker cannot advance a quest");
        }
        finally { foreach (var address in blocks) Marshal.FreeHGlobal(address); }
    }
}
