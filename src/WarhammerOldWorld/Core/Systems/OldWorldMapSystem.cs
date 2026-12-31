using ProtoBuf;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Map;

namespace WarhammerOldWorld.Core.Systems;

/// <summary>Прив'язує макро-карту до координат конкретного світу.</summary>
public sealed class OldWorldMapSystem
{
    private const string SaveKey = "wholdworld:map_center";

    private readonly ICoreServerAPI api;
    private MapCenter? center;

    public OldWorldMapSystem(ICoreServerAPI api, OldWorldProvinceRegistry registry)
    {
        this.api = api;
        Registry = registry;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, ResolveCenter);
    }

    public OldWorldProvinceRegistry Registry { get; }

    public bool IsReady => center is not null;

    public ProvinceDefinition GetProvinceAt(EntityPos pos)
    {
        (double x, double z) = ToMapCoordinates(pos);
        return Registry.GetProvinceAt(x, pos.Y, z);
    }

    public LandmarkBearing FindNearestLandmark(EntityPos pos)
    {
        (double x, double z) = ToMapCoordinates(pos);
        return Registry.FindNearestLandmark(x, z);
    }

    public ExplorationZone? FindZoneAt(EntityPos pos)
    {
        (double x, double z) = ToMapCoordinates(pos);
        return Registry.FindZoneAt(x, z);
    }

    // Центр запам'ятовується у збереженні: якщо адміністратор перенесе спавн, провінції залишаться на місці.
    private void ResolveCenter()
    {
        ISaveGame save = api.WorldManager.SaveGame;
        center = save.GetData<MapCenter?>(SaveKey);
        if (center is not null) return;

        EntityPos spawn = api.World.DefaultSpawnPosition;
        center = new MapCenter { X = spawn.X, Z = spawn.Z };
        save.StoreData(SaveKey, center);
    }

    private (double X, double Z) ToMapCoordinates(EntityPos pos)
        => center is null
            ? throw new InvalidOperationException("The Old World map is not ready before the RunGame phase.")
            : (pos.X - center.X, pos.Z - center.Z);

    [ProtoContract]
    private sealed class MapCenter
    {
        [ProtoMember(1)]
        public double X { get; set; }

        [ProtoMember(2)]
        public double Z { get; set; }
    }
}
