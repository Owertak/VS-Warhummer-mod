using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace WarhammerOldWorld.Core.Systems;

/// <summary>Предмети на поясі та в сумках гравця. Відкриті скрині й творче меню не враховуються.</summary>
public static class PlayerItems
{
    private static readonly string[] Inventories = [GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName];

    public static int Count(IPlayer player, AssetLocation code) => Slots(player, code).Sum(slot => slot.StackSize);

    /// <summary>Забирає рівно стільки предметів або не чіпає нічого.</summary>
    public static bool TryRemove(IServerPlayer player, AssetLocation code, int amount)
    {
        if (Count(player, code) < amount) return false;
        foreach (ItemSlot slot in Slots(player, code).ToArray())
        {
            if (amount <= 0) break;
            amount -= slot.TakeOut(Math.Min(amount, slot.StackSize))?.StackSize ?? 0;
            slot.MarkDirty();
        }

        return true;
    }

    /// <summary>Видає предмети; що не влізло, падає біля ніг.</summary>
    public static void Give(IServerPlayer player, AssetLocation code, int amount)
    {
        IWorldAccessor world = player.Entity.World;
        Item? item = world.GetItem(code);
        while (item is not null && amount > 0)
        {
            var stack = new ItemStack(item, Math.Min(amount, item.MaxStackSize));
            amount -= stack.StackSize;
            if (!player.InventoryManager.TryGiveItemstack(stack, true) && stack.StackSize > 0)
            {
                world.SpawnItemEntity(stack, player.Entity.Pos.XYZ);
            }
        }
    }

    /// <summary>Комірки з цим предметом.</summary>
    public static IEnumerable<ItemSlot> Slots(IPlayer player, AssetLocation code)
        => Inventories
            .Select(name => player.InventoryManager.GetOwnInventory(name))
            .Where(inventory => inventory is not null)
            .SelectMany(inventory => inventory!)
            .Where(slot => slot.Itemstack?.Collectible.Code == code);
}
