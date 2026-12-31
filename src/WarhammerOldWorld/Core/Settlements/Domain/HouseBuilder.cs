using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Звичайний будинок: кам'яний низ, каркасні поверхи, дах за типом. Двері дивляться на південь рамки (+z).</summary>
public static class HouseBuilder
{
    /// <param name="f">Лівий північний кут будинку на рівні підлоги.</param>
    public static void Build(PartPainter painter, HouseType type, Frame f, int width, int depth, int floors, int seed)
    {
        int h = type.FloorHeight, wallTop = floors * h, jettyFront = 0;
        for (int floor = 0; floor < floors; floor++)
        {
            // Нависання лише вперед і назад: збоку може стояти сусід.
            if (floor > 0) jettyFront = Math.Min(jettyFront + type.Jetty, 2);
            Storey(painter, type, f, width, depth, floor, jettyFront, seed);
        }

        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < depth; z++)
            {
                if (x > 0 && x < width - 1 && z > 0 && z < depth - 1) continue;
                (int wx, int wy, int wz) = f.Map(x, 0, z);
                painter.Support(wx, wy, wz, type.Base);
            }
        }

        Roof(painter, type, f.Move(0, wallTop, -jettyFront, 0), width, depth + 2 * jettyFront, seed);
        Interior(painter, f, width, depth, floors, h);
        if (type.Chimney) Chimney(painter, f, width, depth, wallTop + width / 2 * type.Pitch + 2, seed);
        if (type.Turret > 0 && Noise.Unit(seed, 5, 77) < type.Turret && width >= 6)
        {
            painter.Paint(
            [
                new Part(PartKind.Tower, [width - 1, h, depth - 1], R: 2, H: wallTop - h + 3, Block: type.Facade, Windows: "window", Foot: false),
                new Part(PartKind.Cone, [width - 1, wallTop + 4, depth - 1], R: 3, H: 9, Block: type.RoofBlock, Trim: type.Decor)
            ], f);
        }
    }

    private static void Storey(PartPainter painter, HouseType type, Frame f, int width, int depth, int floor, int jetty, int seed)
    {
        int h = type.FloorHeight, y0 = floor * h, zMin = -jetty, zMax = depth - 1 + jetty, doorX = width / 2;
        bool stone = floor < type.BaseFloors;
        for (int x = 0; x < width; x++)
        {
            for (int z = zMin; z <= zMax; z++)
            {
                bool edgeX = x == 0 || x == width - 1, edgeZ = z == zMin || z == zMax;
                painter.Put(f, x, y0, z, edgeX || edgeZ ? (stone && floor == 0 ? type.Base : type.Frame) : type.Floor, edgeX ? 0 : 1);
                for (int y = 1; y < h; y++)
                {
                    if (!edgeX && !edgeZ)
                    {
                        painter.Put(f, x, y0 + y, z, "air");
                        continue;
                    }

                    if (type.Ruin > 0 && Noise.Unit(x * 7 + z, y0 + y, seed) < type.Ruin * (0.4 + 0.25 * (floor + 1))) continue;
                    int along = edgeX ? z - zMin : x;
                    bool post = edgeX && edgeZ || !stone && along % type.Post == 0;
                    bool window = y == 2 && !(edgeX && edgeZ) && along % type.Post == type.Post / 2 && (!stone || along % 2 == 1);
                    string role = post ? (stone ? type.Base : type.Frame) : window ? "window" : stone ? type.Base : type.Facade;
                    painter.Put(f, x, y0 + y, z, role, edgeX ? 1 : 0);
                }
            }
        }

        if (floor > 0) return;
        for (int y = 1; y <= 2; y++) painter.Put(f, doorX, y, depth - 1, y == 1 ? "door_low" : "door_high", 2);
        painter.Put(f, doorX, 3, depth - 1, type.Frame, 1);
    }

    private static void Roof(PartPainter painter, HouseType type, Frame f, int width, int depth, int seed)
    {
        string block = type.RoofBlock;
        switch (type.Roof)
        {
            case HouseRoof.Gable when type.SideRidge:
                // Гребінь уздовж вулиці: дах повернуто на чверть.
                painter.Gable(f.Move(width - 1, 0, 0, 1), depth, width, type.Pitch, block, type.Decor, type.Facade);
                break;
            case HouseRoof.Gable:
                painter.Gable(f, width, depth, type.Pitch, block, type.Decor, type.Facade);
                break;
            case HouseRoof.Hull:
                Hull(painter, f, width, depth, block, type.Decor);
                break;
            case HouseRoof.Flat:
                painter.Paint([new Part(PartKind.Box, [0, 0, 0], [width, 1, depth], Block: block, Crenel: true, Foot: false)], f);
                break;
            case HouseRoof.Hip:
                painter.Paint([new Part(PartKind.Pyramid, [-1, 0, -1], [width + 2, depth + 2], H: Math.Max(2, Math.Min(width, depth) / 2 * type.Pitch), Block: block, Trim: type.Decor, Hollow: true)], f);
                break;
            default:
                int r = Math.Max(width, depth) / 2 + 1;
                PartKind kind = type.Roof is HouseRoof.Dome ? PartKind.Dome : type.Roof is HouseRoof.Leaf ? PartKind.Onion : PartKind.Cone;
                painter.Paint([new Part(kind, [width / 2, 0, depth / 2], R: r, H: r * type.Pitch, Block: block, Trim: type.Decor, Hollow: true)], f);
                break;
        }
    }

    // Перевернутий човен: гребінь підіймається до кінців, схили опуклі.
    private static void Hull(PartPainter painter, Frame f, int width, int depth, string block, string? decor)
    {
        double half = width / 2.0;
        for (int z = -1; z <= depth; z++)
        {
            double t = 2.0 * (z + 1) / (depth + 1) - 1, lift = 2.2 * t * t, crest = half * 1.25 + lift;
            for (int x = -1; x <= width; x++)
            {
                double side = Math.Abs(x + 0.5 - half) / (half + 1), top = crest * Math.Sqrt(Math.Max(0, 1 - side * side));
                int y = (int)Math.Round(top);
                bool gable = z == 0 || z == depth - 1;
                for (int k = 0; k < y; k++) painter.Put(f, x, k, z, gable ? "facade" : k >= y - 2 ? block : "air");
                painter.Put(f, x, y, z, block);
            }
        }

        if (decor is null) return;
        painter.Put(f, (int)half, (int)(half * 1.25 + 3.2), -1, decor, 0);
        painter.Put(f, (int)half, (int)(half * 1.25 + 3.2), depth, decor, 2);
    }

    private static void Interior(PartPainter painter, Frame f, int width, int depth, int floors, int h)
    {
        for (int floor = 0; floor < floors; floor++)
        {
            painter.Put(f, width / 2, floor * h + h - 1, depth / 2, "lamp");
            if (floor == 0) continue;
            painter.Put(f, 1, floor * h, 1, "ladder", 1);
            for (int y = 1; y < h; y++) painter.Put(f, 1, (floor - 1) * h + y, 1, "ladder", 1);
        }

        if (width < 6 || depth < 6) return;
        painter.Put(f, width - 2, 1, 1, "table");
        painter.Put(f, width - 2, 1, 2, "chair");
        painter.Put(f, width - 2, 1, depth - 2, "crate");
    }

    private static void Chimney(PartPainter painter, Frame f, int width, int depth, int top, int seed)
    {
        int x = (Noise.Hash(seed, 3, 9) & 1) == 0 ? 1 : width - 2, z = depth / 3;
        for (int y = 1; y < top; y++) painter.Put(f, x, y, z, "chimney");
        painter.Put(f, x, top, z, "chimney_top");
    }
}
