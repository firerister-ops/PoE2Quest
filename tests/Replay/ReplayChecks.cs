using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using POE2Radar.Core.Pathfinding;
using Path = System.IO.Path;

internal static class ReplayChecks
{
    internal static void Run(string temp, Action<bool, string> check)
    {
        var guide = new POE2Radar.Core.Game.CampaignGuide();
        guide.Enter("G2_5_2", 87);
        var scene = new RecordedScene(guide, "G2_5_2");
        using var drop = JsonDocument.Parse("""
            {"objects":[{"handle":"2876","entityId":2876,"metadata":"Metadata/MiscellaneousObjects/WorldItem",
            "x":1116,"y":1190,"itemMetadata":"Metadata/Items/QuestItems/Gallows/Act2/MedallionHyenaClan"},
            {"handle":"2877","entityId":2877,"metadata":"Metadata/MiscellaneousObjects/WorldItem",
            "x":1117,"y":1190,"itemMetadata":"Metadata/Items/Currency/Other"}]}
            """);
        scene.Observe(drop.RootElement);
        check(scene.Entities.Length == 1 && guide.Next(new(1100,1190), [], scene.Entities) == "e:2876" &&
            guide.ObjectiveKey == "pickup/MedallionHyenaClan", "replay unwraps quest drops at the outer ID");
        using var removed = JsonDocument.Parse("""{"missingHandles":["2876"]}""");
        scene.Observe(removed.RootElement);
        check(guide.Next(new(1100,1190), [], scene.Entities) == null, "removed ground drop clears immediately");

        guide.Enter("G1_12", 23);
        var freythorn = new RecordedScene(guide, "G1_12");
        using var altars = JsonDocument.Parse("""
            {"pointsOfInterest":[
              {"EntityId":28,"Metadata":"Metadata/Terrain/Gallows/Act1/1_12/Objects/CanopyRitualAltar",
               "ObservedInFrame":true,"Position":{"X":655,"Y":2794},"IsCompleted":true},
              {"EntityId":29,"Metadata":"Metadata/Terrain/Gallows/Act1/1_12/Objects/CanopyRitualAltar",
               "ObservedInFrame":true,"Position":{"X":700,"Y":2700},"IsCompleted":false}]}
            """);
        freythorn.Observe(altars.RootElement);
        check(guide.Next(new(636, 2795), [], freythorn.Entities) == "e:29" && guide.ObjectiveText!.EndsWith("1/3"),
            "replay reads the finished altar from PoeScope points of interest");

        var time = DateTimeOffset.UnixEpoch;
        var planner = new PathPlanner();
        var a = new MovementSample(time, new(1.125f, 1.1f));
        var b = new MovementSample(time.AddMilliseconds(250), new(4.125f, 4.1f));
        var mask = new MovementMask([a, b], []);
        var from = mask.Local(a.Player);
        var to = mask.Local(b.Player);
        check(!RouteCheck.Plan(planner, mask.Sampled, from, to).HasLine &&
            RouteCheck.Plan(planner, mask.Exact, from, to).Status == "exact",
            "fractional crossings missed by fixed subdivisions connect the recorded track");
        var reverse = new MovementMask([a with { Player = b.Player }, b with { Player = a.Player }], []);
        check(reverse.Exact.Walkable.SequenceEqual(mask.Exact.Walkable), "reverse traversal marks the same cells");
        var corner = new MovementMask([a with { Player = new(1,1) }, b with { Player = new(4,4) }], []);
        check(corner.Exact.Walkable.Sum(x => x) == 4 && !RouteCheck.Plan(planner, corner.Exact, from, to).HasLine,
            "exact corner touches never invent walkable neighbors");
        var vertical = new MovementMask([a, b with { Player = new(a.Player.X, a.Player.Y + 6) }], []);
        check(vertical.Exact.Walkable.Sum(x => x) == 7, "axis-aligned movement includes the six cell boundary");
        foreach (var skipped in new[] { b with { Dead = true }, b with { Utc = time.AddMilliseconds(251) },
                     b with { Utc = time.AddMilliseconds(-1) }, b with { Player = new(8,1) } })
        {
            var gap = new MovementMask([a, skipped], []);
            check(gap.Exact.Walkable.Sum(x => x) == 2, $"no interpolation over gap {skipped}");
        }

        string run = Directory.CreateDirectory(Path.Combine(temp, "replay")).FullName;
        string dir = Directory.CreateDirectory(Path.Combine(run, "terrain")).FullName;
        var visit = Guid.NewGuid();
        const string scope = "1234ABCD";
        var wall = new byte[7*5];
        Array.Fill(wall, (byte)3);
        for (int y = 0; y < 5; y++) wall[7*y+3] = 0;
        TerrainArchive.Entry Write(int second)
        {
            string hash = Convert.ToHexString(SHA256.HashData(wall));
            var entry = new TerrainArchive.Entry(visit, scope, time.AddSeconds(second), 7, 5, hash, $"7x5-{hash}.bin.gz");
            using var file = File.Create(Path.Combine(dir, entry.File));
            using var zip = new GZipStream(file, CompressionMode.Compress);
            zip.Write(wall);
            return entry;
        }

        check(new TerrainArchive(run).At(visit, scope, time) == null, "older runs lack terrain evidence");
        var closed = Write(1);
        wall[7*3+3] = 2;
        var open = Write(2);
        File.WriteAllLines(Path.Combine(dir, "index.jsonl"), new[] { open, closed }
            .Select(e => JsonSerializer.Serialize(e, JsonSerializerOptions.Web)));
        var archive = new TerrainArchive(run);
        check(archive.At(visit, scope, time) == null && archive.At(visit, "other", open.Utc) == null &&
            archive.At(Guid.NewGuid(), scope, open.Utc) == null, "reject future, foreign scope and foreign visit grids");
        check(archive.At(visit, scope, open.Utc.AddTicks(-1)) == closed &&
            archive.At(visit, scope, open.Utc) == open, "apply terrain changes from their capture time");
        var grid = archive.Read(open);
        check(grid.Walkable[24] == 1 && RouteCheck.Plan(planner, grid, (1,1), (5,1)) is { Status: "exact", Nodes: >= 3 },
            "row-major gzip clearance and a visible detour through the only doorway");
        check(RouteCheck.Plan(planner, grid, (1,1), (3,1)).Status == "approach" &&
            RouteCheck.Plan(planner, grid, (1,1), (7,1)).Status == "outside" &&
            RouteCheck.Plan(planner, grid, (1,1), (1,1)).Status == "stationary",
            "distinguish a nearby endpoint, an out-of-grid goal and a stationary result");

        string Frame(int second) =>
            $$"""{"kind":"observation","visitId":"{{visit}}","utc":"{{time.AddSeconds(second+1):O}}","observedAt":"{{time.AddSeconds(second):O}}","x":1,"y":1,"objects":[{"handle":"1","entityId":1,"metadata":"Metadata/Terrain/Gallows/Act1/1_5/Objects/QuestChestBase","x":5,"y":1}]}""";
        File.WriteAllLines(Path.Combine(run, "timeline.jsonl"), [
            $$"""{"kind":"visit-start","visitId":"{{visit}}","areaScope":"{{scope}}","areaId":"G1_5"}""",
            Frame(0), Frame(1), Frame(2), Frame(3)
        ]);
        using var output = new StringWriter();
        new CampaignReplay(output, run).Run(CampaignReplay.Runs(run));
        var rows = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        check(rows.Length == 4 && rows[1].Contains(",missing,") && rows[2].Contains(",no-path," + closed.Utc.ToString("O"))
            && rows[3].Contains(",exact," + open.Utc.ToString("O")),
            "use observation time before delayed writes, then recheck the same quest on terrain changes");

        // PoeScope writes the nested API record with its original property case.
        var town = Guid.NewGuid();
        File.WriteAllLines(Path.Combine(run, "timeline.jsonl"), [
            $$"""{"kind":"visit-start","visitId":"{{town}}","areaScope":"{{scope}}","areaId":"G1_town"}""",
            $$"""{"kind":"campaign-quests","visitId":"{{town}}","campaignQuests":[{"Quest":"The Lost Lute","Objective":"Return Una's Lute to her"}]}""",
            $$"""{"kind":"observation","visitId":"{{town}}","utc":"{{time:O}}","x":1,"y":1,"objects":[{"handle":"1","entityId":1,"metadata":"Metadata/NPC/Una","x":150,"y":1}]}"""
        ]);
        using var returns = new StringWriter();
        new CampaignReplay(returns, Path.Combine(run, "town")).Run(CampaignReplay.Runs(run));
        check(returns.ToString().Contains(",una,"), "replay binds the PoeScope quest record to Una without inventory");

        File.Copy(Path.Combine(dir, open.File), Path.Combine(dir, closed.File), true);
        bool failed = false;
        try { new TerrainArchive(run).Read(closed); }
        catch (InvalidDataException) { failed = true; }
        check(failed, "wrong terrain digest fails the replay");
    }
}
