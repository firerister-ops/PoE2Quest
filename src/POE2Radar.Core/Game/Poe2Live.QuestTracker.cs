using Ui = POE2Radar.Core.Game.Poe2.UiElement;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    private long _nextTrackerRead;

    // Same named child chain as PoeScope. The mini helper has no companion
    // service dependency. Missing text leaves inventory and local events usable.
    public void ObserveTrackedReturns(nint state, CampaignGuide guide)
    {
        if (!guide.NeedsTrackedReturns || Environment.TickCount64 < _nextTrackerRead) return;
        _nextTrackerRead = Environment.TickCount64 + 2000;
        if (guide.InCaravan)
            guide.ObserveCaravanExit(ScanLootLabels(state).Select(label => label.Text.Trim()));
        var root = Ptr(state + Poe2.InGameState.UiRoot);
        if (root == 0) return;

        IEnumerable<nint> Children(nint parent, string? name = null)
        {
            if (parent == 0 || !ChildSpan(parent, out var first, out var count) ||
                parent != root && count > 32) yield break;
            for (int i = 0; i < count; ++i)
            {
                var node = Ptr(first + 8 * i);
                if (node != 0 && IsVisible(node) && Ptr(node + Ui.Parent) == parent &&
                    (name == null || ReadStdWString(node + ElementName) == name)) yield return node;
            }
        }

        nint Unique(nint parent, string? name) =>
            Children(parent, name).Take(2).ToArray() is [var match] ? match : 0;

        string Label(nint parent, string name)
        {
            var node = Unique(parent, name);
            return node == 0 ? "" : ReadStdWString(node + Ui.Text).Trim();
        }

        nint owner = 0;
        foreach (var branch in Children(root))
        {
            Queue<(nint Node, int Depth)> pending = new();
            pending.Enqueue((branch, 0));
            int seen = 0;
            while (pending.TryDequeue(out var current))
            {
                if (++seen > 256) return;
                if (ReadStdWString(current.Node + ElementName) == "quests_display_pages_root")
                {
                    if (owner != 0) return;
                    owner = current.Node;
                }
                else if (current.Depth < 4)
                    foreach (var child in Children(current.Node)) pending.Enqueue((child, current.Depth + 1));
            }
        }
        foreach (var page in Children(owner))
        foreach (var quest in Children(page, "quest_display"))
        {
            var body = Unique(quest, null);
            var title = Label(Unique(body, "title_layout"), "title_label");
            if (title.Length == 0) continue;
            foreach (var entry in Children(Unique(body, "quest_info_layout"), "quest_info_entry"))
                guide.ObserveQuestStep(title, Label(entry, "quest_info"));
        }
    }
}
