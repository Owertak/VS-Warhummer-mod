namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Градієнтний шум від цілих координат: однаковий на всіх машинах і в будь-якому порядку чанків.</summary>
public static class Noise
{
    /// <summary>Стабільний хеш клітинки. Без HashCode, бо той різний у кожному запуску.</summary>
    public static uint Hash(int x, int z, int seed)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)z * 668265263u + (uint)seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h = (h ^ (h >> 15)) * 2654435761u;
            return h ^ (h >> 16);
        }
    }

    /// <summary>Число 0..1 для клітинки.</summary>
    public static double Unit(int x, int z, int seed) => Hash(x, z, seed) / 4294967296.0;

    /// <summary>Стабільний хеш рядка.</summary>
    public static int Seed(string text)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (char c in text) h = (h ^ c) * 16777619;
            return (int)h;
        }
    }

    /// <summary>Шум Перліна, приблизно -1..1.</summary>
    public static double Perlin(double x, double z, int seed)
    {
        int x0 = (int)Math.Floor(x), z0 = (int)Math.Floor(z);
        double fx = x - x0, fz = z - z0, sx = Fade(fx), sz = Fade(fz);
        double top = Lerp(Corner(x0, z0, fx, fz, seed), Corner(x0 + 1, z0, fx - 1, fz, seed), sx);
        double bottom = Lerp(Corner(x0, z0 + 1, fx, fz - 1, seed), Corner(x0 + 1, z0 + 1, fx - 1, fz - 1, seed), sx);
        return Lerp(top, bottom, sz) * 1.5;
    }

    public static double Fbm(double x, double z, int seed, int octaves)
    {
        double total = 0, amplitude = 1, norm = 0;
        for (int i = 0; i < octaves; i++, x *= 2, z *= 2)
        {
            total += Perlin(x, z, seed + i * 101) * amplitude;
            norm += amplitude;
            amplitude *= 0.5;
        }

        return total / norm;
    }

    /// <summary>Ridged multifractal, 0..1: гострі гребені, на яких дрібні деталі ростуть лише поверх великих.</summary>
    public static double Ridged(double x, double z, int seed, int octaves)
    {
        double total = 0, amplitude = 1, norm = 0, weight = 1;
        for (int i = 0; i < octaves; i++, x *= 2.05, z *= 2.05)
        {
            double signal = 1 - Math.Abs(Perlin(x, z, seed + i * 101));
            signal *= signal * weight;
            weight = Math.Clamp(signal * 1.8, 0, 1);
            total += signal * amplitude;
            norm += amplitude;
            amplitude *= 0.5;
        }

        return total / norm;
    }

    /// <summary>Плавний перехід 0..1 між двома межами. Межі можна подати й у зворотному порядку.</summary>
    public static double Smooth(double from, double to, double value)
    {
        double t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static double Lerp(double a, double b, double share) => a + (b - a) * share;

    private static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);

    private static double Corner(int x, int z, double dx, double dz, int seed) => (Hash(x, z, seed) & 7) switch
    {
        0 => dx,
        1 => -dx,
        2 => dz,
        3 => -dz,
        4 => (dx + dz) * 0.7071,
        5 => (dx - dz) * 0.7071,
        6 => (dz - dx) * 0.7071,
        _ => -(dx + dz) * 0.7071
    };
}
