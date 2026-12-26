using Ui = POE2Radar.Core.Game.Poe2.UiElement;

namespace POE2Radar.Core.Game;

// Matches the PoE2 1.0 quest rows in PoeScope.Core. No GGG account data is required.
public static class CampaignPassiveRewards
{
    private static readonly Dictionary<ushort, string> Names = new()
    {
        [34570] = "QuestFlagRewardPassiveCroneDropUsed",
        [46213] = "QuestFlagRewardPassiveSpiritDraught1Used",
        [17386] = "QuestFlagRewardPassiveManorGargoyleUsed",
        [22820] = "QuestFlagRewardPassiveMedallion",
        [49308] = "QuestFlagRewardPassiveKinarhaShrineActivated",
        [52660] = "QuestFlagRewardPassiveSnakeLadyPotion_",
        [49123] = "QuestFlagRewardPassiveSoulCoreConsumableUsed",
        [14354] = "QuestFlagRewardPassiveSpiritDraught2Used",
        [61963] = "QuestFlagRewardPassiveAct4Totem",
        [9654] = "QuestFlagRewardPassiveNavaliCorpseActivated",
        [30762] = "QuestFlagRewardPassiveTattoo1_",
        [61559] = "QuestFlagRewardPassiveTattoo2",
        [7855] = "QuestFlagRewardPassiveTattoo3",
        [64768] = "QuestFlagRewardPassiveJusticeScaleActive",
        [48343] = "QuestFlagRewardPassiveWaterWheelVial-TitansHeadUsed",
        [55625] = "QuestFlagRewardPassiveGemcrustSkullUsed",
        [44745] = "QuestFlagRewardPassiveLogbookQuestRune2Used_",
        [7753] = "QuestFlagRewardPassiveLogbookQuestRune3Used",
        [57906] = "QuestFlagRewardPassiveLogbookQuestRune4Used__",
    };

    internal static int Count => Names.Count;
    internal static bool IsReward(ushort id) => Names.ContainsKey(id);

    // Every expected ID must have its own matching row. False only describes
    // the retained widget. It cannot revoke a previously observed reward.
    public static IReadOnlyDictionary<ushort, bool>? Collect(IEnumerable<(ushort Id, string InternalId, bool Active)> nodes)
    {
        var result = new Dictionary<ushort, bool>();
        foreach (var (id, name, active) in nodes)
        {
            if (!Names.TryGetValue(id, out var expected)) continue;
            if (name != expected || !result.TryAdd(id, active)) return null;
        }
        return result.Count == Names.Count ? result : null;
    }
}

public sealed partial class Poe2Live
{
    private long _nextPassiveRead;

    // The parent closes, but the campaign widgets retain their own visible bit.
    // The second passive panel has no materialized graph. Never read a cached address.
    public IReadOnlyDictionary<ushort, bool>? ReadCampaignRewards(nint state, out bool open, out int? weaponSetTotal)
    {
        open = false;
        weaponSetTotal = null;
        long now = Environment.TickCount64;
        if (now < _nextPassiveRead) return null;
        _nextPassiveRead = now + 2000;
        var root = Ptr(state + Poe2.InGameState.UiRoot);
        if (root == 0 || !ChildSpan(root, out var panels, out var count)) return null;
        for (int i = 0; i < count; ++i)
        {
            var panel = Ptr(panels + i * 8);
            if (panel == 0 || Ptr(panel + Ui.Parent) != root) continue;
            foreach (var canvas in VisibleUiChildren(panel))
            {
                if (!ChildSpan(canvas, out var groups, out var total) || total < 1000) continue;
                var budget = VisibleUiChild(panel, "top_points_layout", 5);
                if (budget == 0) budget = VisibleUiChild(panel, "top_points_layout_kbm", 5);
                if (budget == 0) break;
                open = IsVisible(panel);
                weaponSetTotal = ReadWeaponSetTotal(budget);
                var rows = new List<(ushort, string, bool)>();
                // These singleton groups are near the tail. Their order and coordinates can vary.
                for (int j = (int)total - 1; j >= 0; --j)
                {
                    var group = Ptr(groups + j * 8);
                    if (group == 0 || !ChildSpan(group, out var start, out var n) || n != 1 ||
                        Ptr(group + Ui.Parent) != canvas) continue;
                    var widget = Ptr(start);
                    if (widget == 0 || Ptr(widget + Ui.Parent) != group) continue;
                    var data = Ptr(widget + 0x2C8);
                    var row = data == 0 ? 0 : Ptr(data);
                    if (row == 0 || !_reader.TryReadStruct<ushort>(row + 0x30, out var id) ||
                        !CampaignPassiveRewards.IsReward(id)) continue;
                    if (!_reader.TryReadStruct<uint>(widget + Ui.Flags, out var flags)) return null;
                    rows.Add((id, _reader.ReadStringUtf16(Ptr(row), 80), (flags & (1u << Ui.FlagVisibleBit)) != 0));
                    if (rows.Count == CampaignPassiveRewards.Count)
                        return Ptr(state + Poe2.InGameState.UiRoot) == root && Ptr(canvas + Ui.Parent) == panel
                            ? CampaignPassiveRewards.Collect(rows) : null;
                }
                return null;
            }
        }
        return null;
    }

    private int? ReadWeaponSetTotal(nint layout)
    {
        if (VisibleUiChildren(layout).Take(3).ToArray() is not [_, var first, var second])
            return null;
        var one = ReadRow(first);
        return one is { } total && total == ReadRow(second) ? total : null;

        int? ReadRow(nint row)
        {
            if (VisibleUiChildren(row).Take(5).ToArray() is not [_, _, var values, _] ||
                VisibleUiChildren(values).Take(3).ToArray() is not [var available, var totalLabel])
                return null;
            var text = ReadStdWString(totalLabel + Ui.Text).Trim();
            if (text.Length < 3 || text[0] != '(' || text[^1] != ')' ||
                !int.TryParse(text.AsSpan(1, text.Length - 2), out int total) ||
                !int.TryParse(ReadStdWString(available + Ui.Text).Trim(), out int remaining) ||
                remaining < 0 || remaining > total) return null;
            return total;
        }
    }
}
