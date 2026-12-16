using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Engine;

/// <summary>A dancer's frame on the floor: a position and a heading in degrees, clockwise.</summary>
public readonly record struct Frame(double X, double Y, double H)
{
    /// <summary>A point given in this frame, on the floor.</summary>
    public Vec2 ToFloor(Vec2 local)
    {
        Vec2 r = Geometry.Rotate(local, H);
        return new Vec2(X + r.X, Y + r.Y);
    }

    /// <summary>The frame at an offset and turn from this one.</summary>
    public Frame Compose(double x, double y, double turn)
    {
        Vec2 r = Geometry.Rotate(new Vec2(x, y), H);
        return new Frame(X + r.X, Y + r.Y, H + turn);
    }
}

public static class Geometry
{
    public const double DegreesToRadians = Math.PI / 180;

    /// <summary>Rotates clockwise by <paramref name="degrees"/>: (0, 1) turned by 90 is (1, 0).</summary>
    public static Vec2 Rotate(Vec2 p, double degrees)
    {
        double c = Math.Cos(degrees * DegreesToRadians), s = Math.Sin(degrees * DegreesToRadians);
        return new Vec2(p.X * c + p.Y * s, -p.X * s + p.Y * c);
    }

    public static double Length(double x, double y) => Math.Sqrt(x * x + y * y);

    public static double Distance(Vec2 a, Vec2 b) => Length(a.X - b.X, a.Y - b.Y);

    /// <summary>Smoothstep: eases a fraction in and out.</summary>
    public static double Ease(double u) => u * u * (3 - 2 * u);
}

/// <summary>Seeded randomness for human variation: the same seed and figure index give the same steps, so
/// replaying and scrubbing show the same dance. Mulberry32 seeded with a hash of the two numbers.</summary>
internal static class SeededRandom
{
    public static Func<double> Create(int seed, int index)
    {
        int a = unchecked((int)Hash(seed, index));
        return () =>
        {
            unchecked
            {
                a += 0x6D2B79F5;
                int t = (a ^ (int)((uint)a >> 15)) * (1 | a);
                t = (t + (t ^ (int)((uint)t >> 7)) * (61 | t)) ^ t;
                return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
            }
        };
    }

    public static uint Hash(int a, int b)
    {
        unchecked
        {
            int h = (a ^ (int)0x9e3779b9) * (int)0x85ebca6b ^ (b + 0x632be5ab) * (int)0xc2b2ae35;
            h ^= (int)((uint)h >> 16);
            h *= 0x7feb352d;
            h ^= (int)((uint)h >> 15);
            return (uint)h;
        }
    }
}
