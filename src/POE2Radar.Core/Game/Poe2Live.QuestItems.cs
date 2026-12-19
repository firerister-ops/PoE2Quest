namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    // Only the filtered quest scan resolves this metadata. Keep the outer
    // entity's ID and position and skip the full radar's item/price reader.
    private readonly Dictionary<nint, string?> _questDrops = new();
    private string? QuestDrop(nint entity)
    {
        if (_questDrops.TryGetValue(entity, out var cached)) return cached;
        var component = ResolveComponent(entity, "WorldItem");
        var item = component == 0 ? 0 : Ptr(component + Poe2.WorldItemComponent.ItemEntity);
        if (item == 0 || ReadMetadata(item) is not { Length: > 0 } metadata) return null;
        return _questDrops[entity] = CampaignGuide.IsCampaignItem(metadata) ? metadata : null;
    }

    // Same main inventory and item chain as the repository inventory probe.
    // Do not publish a partial snapshot as an empty bag.
    private long _nextQuestRead;
    private nint _questArea;
    private string? _questCharacter;

    public void ObserveQuestItems(nint area, CampaignGuide guide)
    {
        if (!guide.IsCampaign) return;
        var character = guide.Character;
        long now = Environment.TickCount64;
        if (_questArea == area && _questCharacter == character && now < _nextQuestRead) return;
        _questArea = area;
        _questCharacter = character;
        _nextQuestRead = now + 500;
        var server = Ptr(area + Poe2.AreaInstance.ServerDataPtr);
        if (server == 0 || !Vector(server + Poe2.ServerData.PlayerServerDataVec, 8, 8, out var players)) return;
        var data = Ptr(players.First);
        int stride = Poe2.ServerData.InvArrayStride;
        if (data == 0 || !Vector(data + Poe2.ServerData.PlayerInventoriesVec, stride, 256, out var inventories)) return;
        for (var entry = inventories.First; entry < inventories.Last; entry += stride)
        {
            if (!_reader.TryReadStruct<int>(entry + Poe2.ServerData.InvArrayId, out var id) || id != 1) continue;
            var bag = Ptr(entry + Poe2.ServerData.InvArrayPtr);
            if (bag == 0 || !Vector(bag + Poe2.Inventory.ItemListVec, 8, 256, out var slots)) return;
            HashSet<nint> seen = [];
            List<string> items = [];
            for (var cell = slots.First; cell < slots.Last; cell += 8)
            {
                if (!_reader.TryReadStruct<nint>(cell, out var slot)) return;
                if (slot == 0) continue;
                var item = Ptr(slot + Poe2.InventoryItem.Item);
                if (item == 0) return;
                if (!seen.Add(item)) continue;
                var metadata = ReadMetadata(item);
                if (metadata.Length == 0) return;
                if (CampaignGuide.IsCampaignItem(metadata))
                    items.Add(Path.GetFileName(metadata));
            }
            guide.ObserveItems(items);
            return;
        }

        bool Vector(nint address, int size, int maximum, out StdVector vector)
        {
            if (!_reader.TryReadStruct(address, out vector) || vector.First == 0 || vector.Last > vector.End) return false;
            long bytes = vector.Last - vector.First;
            return bytes > 0 && bytes <= maximum * size && bytes % size == 0;
        }
    }
}
