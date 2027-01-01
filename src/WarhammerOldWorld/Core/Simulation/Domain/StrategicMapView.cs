namespace WarhammerOldWorld.Core.Simulation.Domain;

/// <summary>Що видно на карті за теперішнього наближення.</summary>
public enum MapDetail
{
    /// <summary>Континент: столиці, особливі місця, події.</summary>
    Realm,

    /// <summary>Тракти, міста, села, загони в дорозі.</summary>
    Roads,

    /// <summary>Заїзди, вежі варти, мости, каплички.</summary>
    Wayside,

    /// <summary>Відкриті дикі місця, нори скавенів, поля битв.</summary>
    Wilds
}

/// <summary>
/// Камера стратегічної карти: переводить блоки світу в пікселі картинки 4096×4096 і в пікселі вікна.
/// Наближення 1 означає, що піксель картинки дорівнює пікселю екрана.
/// </summary>
public sealed class StrategicMapView
{
    public const int TextureSize = 4096;
    public const double MinZoom = 0.12, MaxZoom = 32;

    private readonly double worldSize, originU, originV;

    public StrategicMapView(double worldSize, double originU, double originV, double width, double height)
    {
        if (!double.IsFinite(worldSize) || worldSize <= 0) throw new ArgumentOutOfRangeException(nameof(worldSize), worldSize, null);
        (this.worldSize, this.originU, this.originV) = (worldSize, originU, originV);
        Resize(width, height);
    }

    public double Width { get; private set; }

    public double Height { get; private set; }

    public double Zoom { get; private set; } = 0.4;

    /// <summary>Точка картинки посередині вікна.</summary>
    public double CenterX { get; private set; } = TextureSize / 2.0;

    public double CenterY { get; private set; } = TextureSize / 2.0;

    public MapDetail Detail => DetailAt(Zoom);

    public double BlocksPerPixel => worldSize / TextureSize / Zoom;

    public static MapDetail DetailAt(double zoom) => zoom < 0.55 ? MapDetail.Realm : zoom < 2.4 ? MapDetail.Roads : zoom < 7 ? MapDetail.Wayside : MapDetail.Wilds;

    public void Resize(double width, double height)
    {
        (Width, Height) = (Math.Max(1, width), Math.Max(1, height));
        Clamp();
    }

    /// <summary>Блоки від центру карти в пікселі картинки.</summary>
    public (double X, double Y) WorldToMap(double x, double z) => ((x / worldSize + originU) * TextureSize, (z / worldSize + originV) * TextureSize);

    public (double X, double Z) MapToWorld(double mapX, double mapY) => ((mapX / TextureSize - originU) * worldSize, (mapY / TextureSize - originV) * worldSize);

    public (double X, double Y) WorldToScreen(double x, double z)
    {
        (double mapX, double mapY) = WorldToMap(x, z);
        return ((mapX - CenterX) * Zoom + Width / 2, (mapY - CenterY) * Zoom + Height / 2);
    }

    public (double X, double Z) ScreenToWorld(double screenX, double screenY)
        => MapToWorld((screenX - Width / 2) / Zoom + CenterX, (screenY - Height / 2) / Zoom + CenterY);

    public void Pan(double screenX, double screenY)
    {
        CenterX -= screenX / Zoom;
        CenterY -= screenY / Zoom;
        Clamp();
    }

    /// <summary>Наближає так, щоб точка під курсором лишилася під курсором.</summary>
    public void ZoomAt(double factor, double screenX, double screenY)
    {
        double before = Zoom;
        Zoom = Math.Clamp(Zoom * factor, MinZoom, MaxZoom);
        CenterX += (screenX - Width / 2) * (1 / before - 1 / Zoom);
        CenterY += (screenY - Height / 2) * (1 / before - 1 / Zoom);
        Clamp();
    }

    public void LookAt(double x, double z, double? zoom = null)
    {
        if (zoom is { } value) Zoom = Math.Clamp(value, MinZoom, MaxZoom);
        (CenterX, CenterY) = WorldToMap(x, z);
        Clamp();
    }

    public bool Sees(double x, double z, double margin = 0)
    {
        (double screenX, double screenY) = WorldToScreen(x, z);
        return screenX >= -margin && screenY >= -margin && screenX <= Width + margin && screenY <= Height + margin;
    }

    private void Clamp()
    {
        CenterX = Math.Clamp(CenterX, 0, TextureSize);
        CenterY = Math.Clamp(CenterY, 0, TextureSize);
    }
}

/// <summary>Скільки часу забере дорога. Швидкості виміряно для рівної землі, тому людям показуємо округлені хвилини.</summary>
public static class TravelTime
{
    /// <summary>Блоків за реальну секунду.</summary>
    public const double Walking = 4.2, Riding = 11.8, Barge = 7.5;

    /// <summary>Тракт довший за пряму приблизно на п'яту частину.</summary>
    private const double Detour = 1.2;

    public static int Minutes(double distance, double speed) => (int)Math.Max(1, Math.Round(Math.Max(0, distance) * Detour / speed / 60));
}
