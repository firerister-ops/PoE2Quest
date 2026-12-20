using Vec = System.Numerics.Vector2;
using Ui = POE2Radar.Core.Game.Poe2.UiElement;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    // PoE2 1.0.0 HUD and WorldScreen fields, cross-checked against the PoeScope 1.0.0 profile.
    private const int ElementName = 0x98, PixelScale = 0xF8;
    private const int WaypointCanvasClass = 0x35E1D98, WaypointMarkerClass = 0x35DB600;
    private const int AreaRow = 0x2E8, TravelAvailable = 0x32E;
    private const uint Interactive = 0x40000;

    public readonly record struct TravelHighlight(Vec TopLeft, Vec Size, string Label);

    public TravelHighlight? ReadTravelHighlight(nint state, CampaignCue cue, int width, int height)
    {
        var root = Ptr(state + Poe2.InGameState.UiRoot);
        if (root == 0) return null;
        var image = _reader.Process.MainModuleBase;

        IEnumerable<nint> Children(nint parent)
        {
            if (parent == 0 || !ChildSpan(parent, out var first, out var count)) yield break;
            for (int i = 0; i < count; ++i)
            {
                var node = Ptr(first + 8 * i);
                if (node != 0 && IsVisible(node) && Ptr(node + Ui.Parent) == parent) yield return node;
            }
        }

        nint Named(nint parent, string name, int index)
        {
            if (parent == 0) return 0;
            if (index >= 0 && ChildSpan(parent, out var first, out var count) && index < count)
            {
                var prepared = Ptr(first + 8 * index);
                if (prepared != 0 && Ptr(prepared + Ui.Parent) == parent && ReadStdWString(prepared + ElementName) == name)
                    return IsVisible(prepared) ? prepared : 0;
            }
            return Children(parent).FirstOrDefault(n => ReadStdWString(n + ElementName) == name);
        }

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

        var panel = Named(root, "WorldScreen", Poe2.AtlasPanel.UiRootChildIndex);
        if (cue.Area == null)
        {
            if (panel != 0) return null;
            var hud = Named(root, "HUD", 103);
            var right = Named(hud, "HUDRight", 10);
            var button = Named(right, "create_portal_button", 8);
            // The button class changed while the visible, named HUD chain
            // and its bounds stayed intact. Named checks ownership on each hop.
            return button != 0 ? Bounds(button, false) : null;
        }
        var control = Named(panel, "map_control", 0);
        if (control == 0) return null;
        TravelHighlight? selected = null;
        foreach (var canvas in Children(control))
        {
            if (Ptr(canvas) != image + WaypointCanvasClass) continue;
            foreach (var layer in Children(canvas))
            foreach (var marker in Children(layer))
            {
                if (Ptr(marker) != image + WaypointMarkerClass ||
                    !_reader.TryReadStruct<uint>(marker + Ui.Flags, out var flags) || (flags & Interactive) == 0 ||
                    !_reader.TryReadStruct<byte>(marker + TravelAvailable, out var unlocked) || unlocked != 1) continue;
                var row = Ptr(marker + AreaRow);
                if (row == 0 || _reader.ReadStringUtf16(Ptr(row + Poe2.AreaInfo.Code), 64) != cue.Area) continue;
                // Waypoint marker positions are already absolute, unlike the nested HUD button.
                if (Bounds(marker, true) is not { } box) continue;
                if (selected != null && selected != box) return null;
                selected = box;
            }
        }
        return selected;
    }
}
