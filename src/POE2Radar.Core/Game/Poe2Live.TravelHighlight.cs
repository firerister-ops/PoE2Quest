using Vec = System.Numerics.Vector2;
using Ui = POE2Radar.Core.Game.Poe2.UiElement;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    // PoE2 1.0.0 HUD and WorldScreen fields, cross-checked against the PoeScope 1.0.0 profile.
    private const int ElementName = 0x98, PixelScale = 0xF8;
    private const int AreaRow = 0x2E8, TravelAvailable = 0x32E;
    private const uint Interactive = 0x40000;

    public readonly record struct TravelHighlight(Vec TopLeft, Vec Size, string Label);

    private readonly List<int> _screenSlots = [];
    private (nint Root, nint First, long Count) _screenTree;

    // Keep only child indices. Re-read visibility each frame, including when a map
    // has no matching destination or navigation was selected manually.
    public bool NavigationCovered(nint state)
    {
        var root = Ptr(state + Poe2.InGameState.UiRoot);
        if (root == 0 || !ChildSpan(root, out var first, out var count)) return false;
        if (_screenTree != (root, first, count))
        {
            _screenTree = (root, first, count);
            _screenSlots.Clear();
            for (int i = 0; i < count; i++)
            {
                var panel = Ptr(first + 8 * i);
                if (panel == 0 || Ptr(panel + Ui.Parent) != root) continue;
                var name = ReadStdWString(panel + ElementName);
                if (name is "WorldScreen" or "brequel_skill_tree_window" or "EshopMainPage" or
                    "death_screen" or "instance_chooser_window" or "changing_area_message" or
                    "modal_dialog_overlay" or "brequel_exchange_window" or "loreweave_exchange_window" or
                    "verisium_smithing_window" or "conquerors_town_window" or "NPCBuyWindow" ||
                    ChildSpan(panel, out var children, out var n) && n > 5 &&
                    ReadStdWString(Ptr(children + 5 * 8) + ElementName) is "top_points_layout" or "top_points_layout_kbm")
                    _screenSlots.Add(i);
            }
        }
        foreach (var i in _screenSlots)
        {
            var panel = Ptr(first + 8 * i);
            if (panel != 0 && IsVisible(panel) && Ptr(panel + Ui.Parent) == root) return true;
        }
        return false;
    }

    private IEnumerable<nint> VisibleUiChildren(nint parent)
    {
        if (parent == 0 || !ChildSpan(parent, out var first, out var count)) yield break;
        for (int i = 0; i < count; ++i)
        {
            var node = Ptr(first + 8 * i);
            if (node != 0 && IsVisible(node) && Ptr(node + Ui.Parent) == parent) yield return node;
        }
    }

    private nint VisibleUiChild(nint parent, string name, int index)
    {
        if (parent == 0) return 0;
        if (index >= 0 && ChildSpan(parent, out var first, out var count) && index < count)
        {
            var prepared = Ptr(first + 8 * index);
            if (prepared != 0 && Ptr(prepared + Ui.Parent) == parent && ReadStdWString(prepared + ElementName) == name)
                return IsVisible(prepared) ? prepared : 0;
        }
        return VisibleUiChildren(parent).FirstOrDefault(n => ReadStdWString(n + ElementName) == name);
    }

    public TravelHighlight? ShipReturn(nint state, int width, int height)
    {
        nint Child(nint parent, int index)
        {
            if (parent == 0 || !ChildSpan(parent, out var first, out var count) || index >= count) return 0;
            var child = Ptr(first + 8 * index);
            return child != 0 && Ptr(child + Ui.Parent) == parent && IsVisible(child) ? child : 0;
        }
        var button = Child(Ptr(state + Poe2.InGameState.UiRoot), 16);
        if (button == 0) return null;
        var label = Child(Child(Child(Child(button, 0), 0), 0), 0);
        if (label == 0 || ReadStdWString(label + Ui.Text).Trim() is not
            ("Return to Ship" or "Вернуться на корабль" or "Возвращение на корабль")) return null;
        if (!TryUiElementRect(button, width, height, out var x, out var y, out var w, out var h)) return null;
        return new(new(x,y), new(w,h), "Вернитесь на корабль");
    }

    public float? ReadExperienceBarTop(nint state, int height)
    {
        var root = Ptr(state + Poe2.InGameState.UiRoot);
        var hud = VisibleUiChild(root, "HUD", 103);
        var bar = VisibleUiChild(hud, "experience_bar", 0);
        if (bar == 0 || !_reader.TryReadStruct<Vec>(bar + Ui.RelativePos, out var barPosition)
            || !_reader.TryReadStruct<Vec>(hud + Ui.RelativePos, out var hudPosition)
            || !_reader.TryReadStruct<float>(bar + PixelScale, out var scale)) return null;
        float top = (barPosition.Y + hudPosition.Y) * scale;
        return scale is > 0 and <= 1 && top >= height / 2f && top <= height ? top : null;
    }

    private nint TownPortalButton(nint root)
    {
        var hud = VisibleUiChild(root, "HUD", 103);
        var right = VisibleUiChild(hud, "HUDRight", 10);
        return VisibleUiChild(right, "create_portal_button", 8);
    }

    public bool CanCreateTownPortal(nint state)
    {
        var button = TownPortalButton(Ptr(state + Poe2.InGameState.UiRoot));
        return button != 0 && _reader.TryReadStruct<uint>(button + Ui.Flags, out var flags) && (flags & Interactive) != 0;
    }

    public TravelHighlight? ReadTravelHighlight(nint state, CampaignCue cue, int width, int height, CampaignGuide? guide = null)
    {
        var root = Ptr(state + Poe2.InGameState.UiRoot);
        if (root == 0) return null;

        TravelHighlight? Bounds(nint node, bool absolute)
        {
            if (!_reader.TryReadStruct<Vec>(node + Ui.SizeW, out var size)) return null;
            var position = Vec.Zero;
            float scale = 0;
            for (int depth = 0; node != root && depth < 16; depth++)
            {
                if (node == 0 || !IsVisible(node) || !_reader.TryReadStruct<Vec>(node + Ui.RelativePos, out var xy)
                    || !_reader.TryReadStruct<float>(node + PixelScale, out var factor)) return null;
                position += xy;
                if (absolute) { scale = factor; break; }
                if (factor is > 0 and <= 1) scale = factor;
                node = Ptr(node + Ui.Parent);
            }
            if (!absolute && node != root) return null;
            position *= scale;
            size *= scale;
            if (!(scale > 0 && size.X > 1 && size.Y > 1 && position.X >= 0 && position.Y >= 0
                && position.X + size.X <= width && position.Y + size.Y <= height)) return null;
            return new(position, size, cue.Label);
        }

        var panel = VisibleUiChild(root, "WorldScreen", Poe2.AtlasPanel.UiRootChildIndex);
        if (panel == 0)
        {
            if (cue.Area != null || string.IsNullOrEmpty(cue.Label)) return null;
            var button = TownPortalButton(root);
            // The button class changed while the visible, named HUD chain
            // and its bounds stayed intact. Named checks ownership on each hop.
            return button != 0 ? Bounds(button, false) : null;
        }
        var control = VisibleUiChild(panel, "map_control", 0);
        if (control == 0) return null;
        // The Desert Map uses the WorldScreen tree. TravelAvailable describes
        // waypoint unlocks, not the caravan destinations on the Travel screen.
        var header = VisibleUiChild(panel, "header", -1);
        var title = VisibleUiChild(header, "title_label", -1);
        bool travelMap = title != 0 && VisibleUiChild(header, "act_buttons_layout", -1) == 0 &&
            ReadStdWString(title + Ui.Text).Trim() is "Travel" or "Путешествие";
        bool expedition = cue.Expedition && travelMap;
        // Only sailing may use the other phase of the same island. A waypoint
        // must always match the exact area, even when both names are identical.
        string? alternate = expedition ? cue.Area switch
        {
            "G4_8a" => "G4_8b", "G4_8b" => "G4_8a",
            "G4_11_1b" => "G4_11_1a", "G4_11_1a" => "G4_11_1b",
            _ => null
        } : null;
        TravelHighlight? selected = null;
        bool exact = false, ambiguous = false;
        foreach (var canvas in VisibleUiChildren(control))
        {
            // Canvas and marker classes can move together. Follow the visible owned
            // map layers and require a unique interactive destination on screen.
            foreach (var layer in VisibleUiChildren(canvas))
            foreach (var marker in VisibleUiChildren(layer))
            {
                if (!_reader.TryReadStruct<uint>(marker + Ui.Flags, out var flags) || (flags & Interactive) == 0 ||
                    !_reader.TryReadStruct<byte>(marker + TravelAvailable, out var unlocked) || !(unlocked == 1 || expedition && unlocked == 0)) continue;
                var row = Ptr(marker + AreaRow);
                if (row == 0) continue;
                var area = _reader.ReadStringUtf16(Ptr(row + Poe2.AreaInfo.Code), 64);
                if (!travelMap && unlocked == 1 && !string.IsNullOrEmpty(area)) guide?.ObserveAvailableWaypoint(area);
                if (cue.Area == null || string.IsNullOrEmpty(area)) continue;
                bool match = area == cue.Area;
                if (!match && (exact || area != alternate)) continue;
                // Waypoint marker positions are already absolute, unlike the nested HUD button.
                if (Bounds(marker, true) is not { } box) continue;
                if (match && !exact)
                {
                    exact = true;
                    ambiguous = false;
                }
                else if (selected != null && selected != box) ambiguous = true;
                selected = box;
            }
        }
        return ambiguous ? null : selected;
    }
}
