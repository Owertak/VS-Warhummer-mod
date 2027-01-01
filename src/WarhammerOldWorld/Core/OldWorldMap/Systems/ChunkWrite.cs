using Vintagestory.API.Common;

namespace WarhammerOldWorld.Core.OldWorldMap.Systems;

/// <summary>Єдине місце, де генератор пише блоки напряму в чанк.</summary>
internal static class ChunkWrite
{
    /// <summary>
    /// Повітря в порожній шар писати не можна: 1.22.8 падає з NullReferenceException, і решта стовпа міста
    /// не будується. Якщо там і так повітря, писати нічого.
    /// </summary>
    public static void Block(IChunkBlocks data, int index, int id)
    {
        if (id == 0 && data.GetBlockIdUnsafe(index) == 0) return;
        data.SetBlockUnsafe(index, id);
    }
}
