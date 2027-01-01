using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Simulation.Systems;

/// <summary>Товариші по кооперативу та їхні мітки. Самого себе гравець бачить без сервера.</summary>
public sealed class PlayerMarkers(ICoreServerAPI api, OldWorldMapSystem map, StrategicSystem strategy) : IMapMarkerProvider
{
    public IEnumerable<MapMarker> Markers(string viewer)
    {
        foreach (IServerPlayer player in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (player.Entity is null || player.ConnectionState != EnumClientState.Playing) continue;
            if (player.PlayerUID != viewer)
            {
                (double x, double z) = map.ToMapCoordinates(player.Entity.Pos);
                yield return new MapMarker("p-" + player.PlayerUID, MarkerKind.Player, Math.Round(x), Math.Round(z), "player", player.PlayerName);
            }

            PlayerMapKnowledge known = strategy.KnowledgeOf(player);
            if (!known.HasWaypoint) continue;
            string id = player.PlayerUID == viewer ? "w" : "w-" + player.PlayerUID;
            yield return new MapMarker(id, MarkerKind.Waypoint, known.WaypointX, known.WaypointZ, "waypoint", player.PlayerUID == viewer ? "" : player.PlayerName);
        }
    }
}
