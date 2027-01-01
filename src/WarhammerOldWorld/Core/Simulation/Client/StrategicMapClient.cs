using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Simulation.Network;

namespace WarhammerOldWorld.Core.Simulation.Client;

/// <summary>Клієнтський бік карти: клавіша K, пакети й камера. Сам нічого не вирішує, лише просить сервер.</summary>
public sealed class StrategicMapClient : IMapModel
{
    private static readonly AssetLocation ParchmentPath = new("wholdworld", "textures/gui/oldworld_strategic_map.png");

    private readonly ICoreClientAPI api;
    private readonly IClientNetworkChannel channel;
    private GuiDialogStrategicMap? dialog;
    private GuiDialogPamphlets? pamphlets;
    private MapScene? scene;
    private StrategicMapView? view;
    private LoadedTexture? parchment;
    private (double X, double Z) center;

    /// <summary>Гравець попросив карту, але атлас ще в дорозі.</summary>
    private bool wanted;

    /// <summary>Куди глянути, щойно карта відкриється: листівка з дошки.</summary>
    private ChronicleEntry? pending;

    /// <summary>Знімок стану може випередити атлас, якщо той ще рахується на сервері.</summary>
    private readonly List<MapStatePacket> early = [];

    public StrategicMapClient(ICoreClientAPI api)
    {
        this.api = api;
        channel = api.Network.GetChannel(StrategicChannel.Name)
            .SetMessageHandler<MapAtlasPacket>(OnAtlas)
            .SetMessageHandler<MapStatePacket>(OnState)
            .SetMessageHandler<PamphletPacket>(OnPamphlets);
        api.Input.RegisterHotKey(GuiDialogStrategicMap.HotkeyCode, Lang.Get("wholdworld:hotkey-map"), GlKeys.K, HotkeyType.GUIOrOtherControls);
        api.Input.SetHotKeyHandler(GuiDialogStrategicMap.HotkeyCode, _ => Toggle());
        api.Event.LeaveWorld += Dispose;
    }

    public MapScene Scene => scene!;

    public StrategicMapView View => view!;

    public bool ShowCorruption { get; private set; } = true;

    public LoadedTexture Parchment => parchment!;

    public (double X, double Z) Player
    {
        get
        {
            EntityPos pos = api.World.Player.Entity.Pos;
            return (pos.X - center.X, pos.Z - center.Z);
        }
    }

    // Поворот голови в грі росте проти годинникової стрілки від півдня.
    public double Heading => Math.PI - api.World.Player.Entity.Pos.Yaw;

    public void SetWaypoint(double x, double z) => channel.SendPacket(new WaypointPacket { Set = true, X = x, Z = z });

    public void ClearWaypoint() => channel.SendPacket(new WaypointPacket());

    public void LookAtPlayer() => View.LookAt(Player.X, Player.Z, Math.Max(View.Zoom, 1.4));

    public void LookAtAll()
    {
        (double x, double z) = View.MapToWorld(StrategicMapView.TextureSize / 2.0, StrategicMapView.TextureSize / 2.0);
        View.LookAt(x, z, Math.Min(View.Width, View.Height) / StrategicMapView.TextureSize);
    }

    public void ToggleCorruption() => ShowCorruption = !ShowCorruption;

    public void Closed()
    {
        // Вікно закривається й тоді, коли гравець виходить зі світу, а каналу вже немає.
        if (channel.Connected) channel.SendPacket(new MapRequestPacket { Open = false });
    }

    private bool Toggle()
    {
        if (dialog?.IsOpened() == true) return dialog.TryClose();
        Ask();
        return true;
    }

    private void Ask()
    {
        if (!channel.Connected) return;
        wanted = true;
        channel.SendPacket(new MapRequestPacket { Open = true, NeedAtlas = scene is null });
        if (scene is null) api.ShowChatMessage(Lang.Get("wholdworld:map-drawing"));
        else Show();
    }

    private void OnAtlas(MapAtlasPacket packet)
    {
        if (packet.Size <= 0)
        {
            wanted = false;
            api.TriggerIngameError(this, "wholdworld-map", Lang.Get("wholdworld:map-none"));
            return;
        }

        center = (packet.CenterX, packet.CenterZ);
        scene = new MapScene(new StrategicAtlas(
            [.. packet.Places.Select(p => new MapPlace(p.Name, p.Icon, p.X, p.Z, p.Detail, p.Tier))],
            [.. packet.Roads.Select(Line)],
            [.. packet.Rivers.Select(Line)],
            [.. packet.Corruption.Select(Zone)])
        {
            Passes = [.. (packet.Passes ?? []).Select(Line)],
            Captions = [.. (packet.Captions ?? []).Select(c => new MapCaption(c.Name, c.X, c.Z, c.Sea))]
        });
        view = new StrategicMapView(packet.Size, packet.OriginU, packet.OriginV, api.Render.FrameWidth, api.Render.FrameHeight);
        view.LookAt(Player.X, Player.Z, 0.5);
        foreach (MapStatePacket state in early) Apply(state);
        early.Clear();
        if (wanted) Show();

        static MapLine Line(LinePacket line) => new([.. line.Points.Chunk(2).Where(p => p.Length == 2).Select(p => (p[0], p[1]))], line.Width);
    }

    private void OnState(MapStatePacket packet)
    {
        if (scene is null)
        {
            if (packet.Full) early.Clear();
            early.Add(packet);
            return;
        }

        Apply(packet);
    }

    private void Apply(MapStatePacket packet) => scene!.Apply(
        packet.Full, packet.Changed.Select(m => new MapMarker(m.Id, m.Kind, m.X, m.Z, m.Icon, m.Name, m.Detail, m.Radius)), packet.Removed,
        packet.Chronicle.Select(Entry), packet.Corruption?.Select(Zone).ToArray());

    private void Show()
    {
        wanted = false;
        if (parchment is null && !LoadParchment()) return;
        dialog ??= new GuiDialogStrategicMap(api, this);
        if (!dialog.IsOpened()) dialog.TryOpen();
        if (pending is { } entry) View.LookAt(entry.X, entry.Z, 2.6);
        pending = null;
    }

    // Стандартний кеш картинок гри не робить мініатюр, і на найдальшому плані карта рябіла б.
    private bool LoadParchment()
    {
        if (api.Assets.TryGet(ParchmentPath) is not { } asset)
        {
            api.Logger.Error("[wholdworld] missing {0}", ParchmentPath);
            return false;
        }

        using BitmapRef bitmap = api.Render.BitmapCreateFromPng(asset.Data);
        parchment = new LoadedTexture(api);
        api.Render.LoadTexture(bitmap, ref parchment, true, 0, true);
        return true;
    }

    private void OnPamphlets(PamphletPacket packet)
    {
        pamphlets?.TryClose();
        pamphlets = new GuiDialogPamphlets(api, new BlockPos(packet.X, packet.Y, packet.Z, api.World.Player.Entity.Pos.Dimension), [.. packet.News.Select(Entry)], packet.Rumours, entry =>
        {
            pending = entry;
            Ask();
        });
        pamphlets.TryOpen();
    }

    private void Dispose()
    {
        dialog?.Dispose();
        pamphlets?.Dispose();
        parchment?.Dispose();
        parchment = null;
    }

    private static CorruptionZone Zone(CorruptionZonePacket zone) => new(zone.X, zone.Z, zone.Radius, zone.Strength);

    private static ChronicleEntry Entry(ChroniclePacket c) => new() { Sequence = c.Sequence, Hours = c.Hours, Key = c.Key, Arguments = [.. c.Arguments], Icon = c.Icon, X = c.X, Z = c.Z };
}
