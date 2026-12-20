using POE2Radar.Core.Game;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Vec = System.Numerics.Vector2;

internal static class FreythornChecks
{
    internal static void Run(Action<bool, string> check)
    {
        const string prefix = "Metadata/Terrain/Gallows/Act1/1_12/Objects/";
        static Dot At(uint id, float x, float y, string metadata)
            => new(id, 0, new Vec(x, y), default, default, metadata, 0, 0, true, 0, default, false);

        var first = At(29, 379, 1069, prefix + "CanopyRitualAltar");
        var second = At(24, 1345, 655, first.Metadata);
        var third = At(19, 1069, 1483, first.Metadata);
        var final = At(35, 654, 1483, prefix + "CanopyBossRitualAltar");
        var phaseTwo = At(1121, 630, 1506, "Metadata/Monsters/VoodooKing/VoodooKingBoss2@11") with
            { HpCur = 3567, HpMax = 3567 };
        var phaseThree = At(1266, 608, 1519, "Metadata/Monsters/VoodooKing/VoodooKingBoss3@11") with
            { HpCur = 3567, HpMax = 3567 };

        var directory = Directory.CreateTempSubdirectory("freythorn-");
        try
        {
            CampaignGuide Open(long session, uint instance)
            {
                var guide = new CampaignGuide(directory.FullName, session);
                guide.SelectCharacter("Explorer", "Test");
                guide.Enter("G1_12", instance);
                return guide;
            }

            var guide = Open(10, 23);
            check(guide.WantsEntity(first.Metadata) && guide.WantsEntity(final.Metadata) &&
                guide.Next(first.Grid, [], [final]) == null && guide.SearchHint!.EndsWith("0/3"),
                "Freythorn: boss altar alone does not unlock a route");
            check(guide.Next(first.Grid, [], [first, second]) == "e:29" &&
                guide.Next(first.Grid, [], []) == "e:29" && guide.ObjectiveText!.EndsWith("0/3"),
                "Freythorn: approach and temporary loss are not completion");
            var done = first with { IconComplete = true };
            check(guide.Next(first.Grid, [], [done, done, second]) == "e:24" && guide.ObjectiveText!.EndsWith("1/3"),
                "Freythorn: first altar counted once");
            guide.Enter("G1_town", 25);
            guide = Open(10, 23);
            check(guide.Next(second.Grid, [], [second]) == "e:24" && guide.ObjectiveText!.EndsWith("1/3"),
                "Freythorn: first altar saved through town and helper restart");
            check(guide.Next(second.Grid, [], [second with { IconComplete = true }, third]) == "e:19" &&
                guide.ObjectiveText!.EndsWith("2/3"), "Freythorn: second altar unlocks the third");
            guide = Open(10, 23);
            check(guide.Next(third.Grid, [], [third, final]) == "e:19" && guide.ObjectiveText!.EndsWith("2/3"),
                "Freythorn: two cleared altars restored on restart");
            check(guide.Next(third.Grid, [], [third with { IconComplete = true }, final]) == "e:35",
                "Freythorn: third altar unlocks the final altar");
            guide = Open(10, 23);
            check(guide.Next(final.Grid, [], [final]) == "e:35", "Freythorn: final altar restored on restart");
            check(guide.Next(final.Grid, [], [phaseTwo]) == "e:1121" &&
                guide.Next(final.Grid, [], [phaseThree, phaseTwo with { HpCur = 0 }]) == "e:1266",
                "Freythorn: follows both phases of the King");

            guide = Open(11, 23);
            check(guide.Next(first.Grid, [], [first, final]) == "e:29" && guide.ObjectiveText!.EndsWith("0/3"),
                "Freythorn: a new client cannot restore old altar IDs");
            check(guide.Next(first.Grid, [], [done, second with { IconComplete = true }, third, final]) == "e:19"
                && guide.ObjectiveText!.EndsWith("2/3"), "Freythorn: reconstructs completion from live icons on re-entry");
            guide.Enter("G1_12", 27);
            check(guide.Next(first.Grid, [], [first, final]) == "e:29" && guide.ObjectiveText!.EndsWith("0/3"),
                "Freythorn: a new zone instance starts fresh");
            var skull = At(1300, 690, 1510, "Metadata/Items/QuestItems/Gallows/Act1/SpiritDraught1");
            check(guide.Next(skull.Grid, [], [phaseThree with { HpCur = 0 }, skull]) == "e:1300",
                "Freythorn: the dropped skull takes priority");
            var exitTile = new Poe2Live.Landmark("CanopySpireTransition_01",
                "Metadata/Terrain/Woods/Canopy/Features/CanopySpireTransition_01.tdt", new(1334, 851), 9, "Hunting Grounds");
            var exit = At(4, 1348, 853, "Metadata/MiscellaneousObjects/AreaTransition_Animate");
            check(guide.Next(skull.Grid, [exitTile], [exit]) == null && guide.ObjectiveText == "Подберите череп +30 духа",
                "Freythorn: boss death alone does not skip the skull");
            guide.ObserveItems(["SpiritDraught1"]);
            check(guide.Next(skull.Grid, [exitTile], [exit]) == "e:4" &&
                guide.ObjectiveText == "Разбить череп +30 духа · В Охотничьи угодья → фермы Огама",
                "Freythorn: show the use instruction and refine the exit to the actual gate");
            guide.ObserveItems([]);
            guide = Open(12, 27);
            check(guide.Next(skull.Grid, [exitTile], []) == "t:" + exitTile.Key,
                "Freythorn: restore the route to the exit after reconnecting with no gate entity");
            guide.SetProgress("crowbell", true);
            guide.Enter("G1_11", 26);
            var farm = new Poe2Live.Landmark("Bramble_Cnr_transition_01",
                "Metadata/Terrain/Woods/HuntingGrounds/Bramble_Cnr_transition_01.tdt", new(816, 1541), 9);
            check(guide.Next(exit.Grid, [farm], []) == "t:" + farm.Key,
                "Freythorn: returning to the Hunting Grounds continues to Ogham Farmlands");
        }
        finally { directory.Delete(recursive: true); }
    }
}
