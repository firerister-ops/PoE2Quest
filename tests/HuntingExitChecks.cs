using System.IO.Compression;
using POE2Radar.Core.Game;
using V = System.Numerics.Vector2;

internal static class HuntingExitChecks
{
    internal static void Run(Action<bool, string> check)
    {
        const string asset = "Bramble_Cnr_transition_01";
        const string path = "Metadata/Terrain/Woods/AreaTransitions/" + asset + ".tdt";
        const int edge = 900;
        var grid = new Poe2Live.TerrainData(new byte[edge * edge], edge, edge);
        const string encoded = "H4sIAAAAAAAC/+3aQQ7CMAwEwPX/P82VA7QSSJBsZl+QkWoldp1sn3lKcHBwTuWkjBMcHLWD497BwcHBwfmXBsfHhoOjQcDBwTHJwcHBwdnDg4ODczInODg4OH2c4ODg4ODg4ODg4OBoEHBwcHBqOf6+WZOwAHb4LuhMEWdmL87lIWc241ycc15my8KYt9mqMu7TpZkuDc7KGhycn2lwcI7nDA4ODg4ODo5XQWe/0zYraBtMfQJKqkBJmkRJmkRJFShdnnR5cFb2pMuDs7IHBwcHB8e9g4PjRY2Dg4ODg4ODg4PzPecBH3ffKpZvAAA=";
        using var sample = new GZipStream(new MemoryStream(Convert.FromBase64String(encoded)), CompressionMode.Decompress);
        var cells = new byte[207 * 138];
        sample.ReadExactly(cells);
        var old = new Poe2Live.Landmark(asset, path, new(620, 560), 54)
            { Footprint = new(551, 456, 138, 207) };
        var trueTile = new Poe2Live.Landmark(asset, path, new(203, 169), 54)
            { Footprint = new(100, 100, 207, 138) };
        var rotated = new Poe2Live.Landmark(asset, path, new(419, 303), 54)
            { Footprint = new(350, 200, 138, 207) };
        var start = new V(650, 625);

        for (int y = 0; y < 138; y++)
        for (int x = 0; x < 207; x++)
            grid.Walkable[(100 + y) * edge + 100 + x] = cells[y * 207 + x];

        CampaignGuide Enter()
        {
            var guide = new CampaignGuide();
            guide.Enter("G1_11", 23);
            guide.ObserveItems(["SpiritDraught1"]);
            guide.SetProgress("crowbell", true);
            return guide;
        }

        var guide = Enter();
        var id = guide.Next(start, [old, trueTile], [], grid);
        check(id != null && guide.StaticTarget(id) == new V(262, 188) && guide.ObjectiveKey == "farm",
            "Hunting Grounds: matching local clearance finds the gate, not the closest dead end");

        var worldGate = new Poe2Live.EntityDot(78, 0, new(263, 189), default, default,
            "Metadata/MiscellaneousObjects/AreaTransition_Animate", 0, 0, true, 0, default, false);
        check(guide.Next(start, [old, trueTile], [worldGate], grid) == "e:78",
            "Hunting Grounds: the streamed gate replaces the recorded approach");
        check(guide.Next(start, [old, trueTile], [], grid) == "e:78" && guide.StaticTarget("e:78") == worldGate.Grid,
            "Hunting Grounds: the gate keeps its position when it streams out");

        Array.Clear(grid.Walkable);
        for (int y = 0; y < 138; y++)
        for (int x = 0; x < 207; x++)
            grid.Walkable[(200 + x) * edge + 350 + 137 - y] = cells[y * 207 + x];
        guide = Enter();
        id = guide.Next(start, [old, rotated], [], grid);
        check(id != null && guide.StaticTarget(id) == new V(399, 362),
            "Hunting Grounds: rotating the same footprint rotates the recorded approach");

        guide = Enter();
        check(guide.Next(start, [old], [], grid) == null && guide.ObjectiveText == "Найдите переход на фермы Огама",
            "Hunting Grounds: a dead end alone gives the correct search objective");
    }
}
