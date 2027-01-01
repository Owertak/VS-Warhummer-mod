using System.Runtime.InteropServices;
using System.Text.Json;
using Cairo;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Simulation.Client;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Wilderness.Domain;

/// <summary>Знімок карти на K без гри: та сама сцена, той самий художник, місяць справжньої симуляції.</summary>
internal static class MapSheet
{
    public static void Render(Func<string, byte[]> read, Func<string, IEnumerable<string>> list, string city, double zoom, int width, int height, string output)
    {
        // Гра звертається до libcairo-2, як її звуть у Windows; у Linux та сама бібліотека має інше ім'я.
        if (OperatingSystem.IsLinux())
        {
            NativeLibrary.SetDllImportResolver(typeof(Context).Assembly, (name, _, _) => name.Contains("cairo-2") ? NativeLibrary.Load("libcairo.so.2") : IntPtr.Zero);
        }

        Dictionary<string, string> names = JsonSerializer.Deserialize<Dictionary<string, string>>(read("../lang/uk.json"))!;
        string Text(string key) => names.GetValueOrDefault(key.Replace("wholdworld:", ""), key);
        string Name(string name) => PlaceName.Resolve(name, (key, args) => string.Format(Text(key), args));

        ContinentRealm realm = WarhammerWorld.Load(read, list, MapSize.GrandOldWorld).Home;
        var engine = new StrategicSimulationEngine(SimulationMap.From(realm), new StrategicState { Seed = 2522 });
        for (int hour = 0; hour <= 24 * 30; hour += 3) engine.AdvanceTo(hour);
        engine.Trigger(WorldEventType.GreatWaaagh, "karak_eight_peaks");
        engine.Trigger(WorldEventType.Vermintide, "nuln");
        engine.Trigger(WorldEventType.ChaosInvasion, "praag");

        // «altdorf+middenheim»: карта стає посередині між двома містами.
        // «all»: увесь материк без подій і гравця, чистий аркуш для перегляду.
        bool whole = city == "all";
        SimulationPlace[] ends = [.. (whole ? "altdorf" : city).Split('+').Select(id => engine.Map.Find(id)!)];
        SimulationPlace home = ends[0], far = ends[^1];
        var view = new StrategicMapView(realm.Terrain.Projection.Size, realm.Atlas.Origin[0], realm.Atlas.Origin[1], width, height);
        view.LookAt((home.X + far.X) / 2, (home.Z + far.Z) / 2, zoom);
        double size = realm.Terrain.Projection.Size;
        if (whole) view.LookAt((0.5 - realm.Atlas.Origin[0]) * size, (0.5 - realm.Atlas.Origin[1]) * size, zoom);
        var known = new PlayerMapKnowledge { Discovered = whole ? [.. realm.Settlements.Catalog.SpecialSites.Select(s => s.Id)] : ["mordheim", "black_fire_pass", "blood_keep"] };
        IMapMarkerProvider[] providers =
        [
            new SimulationMarkers(engine),
            new SpecialSiteMarkers([.. realm.Settlements.Catalog.SpecialSites.Select(s => (s.Id, s.NameKey, "site-" + s.Icon, (double)realm.Settlements.Find(s.Id)!.X, (double)realm.Settlements.Find(s.Id)!.Z))], _ => known)
        ];
        (double X, double Z) player = (home.X + 4200, home.Z + 2600);
        SimulationPlace goal = engine.Map.Find("middenheim")!;
        StrategicAtlas atlas = StrategicAtlas.Build(realm);
        Console.WriteLine($"atlas places={atlas.Places.Count} roads={atlas.Roads.Sum(r => r.Points.Count)} rivers={atlas.Rivers.Sum(r => r.Points.Count)}");
        var scene = new MapScene(atlas);
        if (whole) scene.Apply(true, [.. providers[1].Markers("me")], [], [], []);
        else scene.Apply(true, [.. providers.SelectMany(p => p.Markers("me")), new MapMarker("w", MarkerKind.Waypoint, goal.X, goal.Z, "waypoint", ""), new MapMarker("p-2", MarkerKind.Player, home.X - 5200, home.Z + 3900, "player", "Ґотрек")],
            [], engine.State.Chronicle, [.. engine.State.Events.Select(e => new CorruptionZone(e.X, e.Z, engine.DefinitionOf(e).Radius, Math.Clamp(engine.DefinitionOf(e).Corruption, 0, 1)))]);

        List<MapIcon> icons = scene.Icons(view);
        using var surface = new ImageSurface(Format.Argb32, width, height);
        using (var ctx = new Context(surface))
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            new MapPainter(new MapPainterText("DejaVu Serif", Name, blocks => $"{blocks:#,0} блоків".Replace(',', ' '))).Paint(ctx, scene, view, icons, whole ? null : player, !whole, 1);
            Console.WriteLine($"painted in {clock.ElapsedMilliseconds} ms, icons={icons.Count}");
        }

        surface.WriteToPng(System.IO.Path.Combine(output, "overlay.png"));
        using var arrow = new ImageSurface(Format.Argb32, 34, 34);
        using (var ctx = new Context(arrow)) MapPainter.Arrow(ctx, 34, 0.5);
        arrow.WriteToPng(System.IO.Path.Combine(output, "arrow.png"));
        double away = Math.Sqrt(Math.Pow(goal.X - player.X, 2) + Math.Pow(goal.Z - player.Z, 2));
        (double playerX, double playerY) = view.WorldToScreen(player.X, player.Z);
        File.WriteAllText(System.IO.Path.Combine(output, "map.json"), JsonSerializer.Serialize(new
        {
            center = new[] { view.CenterX, view.CenterY }, zoom, player = new[] { playerX, playerY },
            distance = Math.Round(away), walking = TravelTime.Minutes(away, TravelTime.Walking), riding = TravelTime.Minutes(away, TravelTime.Riding), barge = TravelTime.Minutes(away, TravelTime.Barge),
            span = Math.Round(Math.Sqrt(Math.Pow(home.X - far.X, 2) + Math.Pow(home.Z - far.Z, 2))),
            spots = (ends.Length < 2 ? [] : realm.Settlements.Wilderness.Corridor.Concat(realm.Settlements.Wilderness.Inland)).Select(s => (Spot: s, At: view.WorldToScreen(s.X, s.Z)))
                .Where(s => s.At.X > 0 && s.At.X < width && s.At.Y > 0 && s.At.Y < height)
                .Select(s => new { id = s.Spot.Id, name = Name(s.Spot.Name), kind = s.Spot.Kind.ToString(), x = s.At.X, y = s.At.Y, off = Off(s.Spot.X, s.Spot.Z) }),
            icons = icons.Select(i => new { icon = i.Icon, x = i.ScreenX, y = i.ScreenY, size = i.Size, pulses = i.Pulses }),
            chronicle = scene.Chronicle.Select(c => new { day = Math.Floor(c.Hours / 24) + 1, text = string.Format(Text(c.Key), [.. c.Arguments.Select(Name)]) })
        }));

        // Відстань від прямої між містами: за нею аркуш обирає, що лежить у коридорі.
        double Off(double x, double z)
        {
            double dx = far.X - home.X, dz = far.Z - home.Z, t = Math.Clamp(((x - home.X) * dx + (z - home.Z) * dz) / Math.Max(1, dx * dx + dz * dz), 0, 1);
            return Math.Round(Math.Sqrt(Math.Pow(home.X + dx * t - x, 2) + Math.Pow(home.Z + dz * t - z, 2)));
        }
    }
}
