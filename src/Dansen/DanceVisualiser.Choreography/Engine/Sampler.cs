using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Engine;

/// <summary>Where a foot is at a moment: position, heading, how far it is lifted (0 to 1) and whether it is on the ball.</summary>
public readonly record struct FootPose(double X, double Y, double A, double Up, bool Half);

/// <summary>A dancer at a moment.</summary>
/// <param name="Weight">The share of the weight on the left foot.</param>
/// <param name="Hx">The balance point (the hips, seen from above).</param>
/// <param name="H">The heading of the body: the mean of the feet.</param>
public readonly record struct DancerPose(FootPose Left, FootPose Right, double Weight, double Hx, double Hy, double H);

/// <summary>Samples a timeline at any moment. wwwroot/js/stage.js does the same for drawing; keep both in step.</summary>
public static class Sampler
{
    public static DancerPose Pose(Timeline timeline, Role role, double t)
    {
        DancerTrack track = timeline.Dancer(role);
        FootPose l = Foot(track.Left, t), r = Foot(track.Right, t);
        double w = Weight(track, t);
        double ax = r.X + (l.X - r.X) * w, ay = r.Y + (l.Y - r.Y) * w;
        double hx = ax, hy = ay;

        // The balance point is its own track: following the weight, or held at a point (leaning on the partner).
        int i = Index(track.Balance, t, m => m.T0);
        if (i >= 0)
        {
            BalanceMove move = track.Balance[i];
            Vec2 to = move.To ?? new Vec2(ax, ay);
            if (t >= move.T1)
            {
                (hx, hy) = (to.X, to.Y);
            }
            else
            {
                Vec2 from = move.From ?? new Vec2(ax, ay);
                double e = Geometry.Ease((t - move.T0) / (move.T1 - move.T0));
                hx = from.X + (to.X - from.X) * e;
                hy = from.Y + (to.Y - from.Y) * e;
            }
        }

        foreach (HipPulse pulse in track.Hips)
        {
            double s = t - pulse.T;
            if (s is > -0.6 and < 0.6)
            {
                double b = 0.5 + 0.5 * Math.Cos(Math.PI * s / 0.6);
                hx += pulse.X * b;
                hy += pulse.Y * b;
            }
        }

        return new DancerPose(l, r, w, hx, hy, (l.A + r.A) / 2);
    }

    public static FootPose Foot(FootTrack track, double t)
    {
        int i = Index(track.Moves, t, m => m.T0);
        if (i < 0)
        {
            return new FootPose(track.Start.X, track.Start.Y, track.Start.A, 0, false);
        }

        Move q = track.Moves[i];
        if (t >= q.T1)
        {
            return new FootPose(q.X1, q.Y1, q.A1, 0, q.Half1);
        }

        double u = (t - q.T0) / (q.T1 - q.T0), e = Geometry.Ease(u), x, y;
        if (q.Vx is { } vx && q.Vy is { } vy)
        {
            double s = 1 - e;
            x = s * s * q.X0 + 2 * s * e * vx + e * e * q.X1;
            y = s * s * q.Y0 + 2 * s * e * vy + e * e * q.Y1;
        }
        else
        {
            x = q.X0 + (q.X1 - q.X0) * e;
            y = q.Y0 + (q.Y1 - q.Y0) * e;
        }

        double up = q.Kind switch
        {
            FootActionKind.Step or FootActionKind.Tap => Math.Sin(Math.PI * u),
            FootActionKind.Replace => 0.3 * Math.Sin(Math.PI * u),
            _ => 0,
        };
        return new FootPose(x, y, q.A0 + (q.A1 - q.A0) * e, up, u < 0.5 ? q.Half0 : q.Half1);
    }

    public static double Weight(DancerTrack track, double t)
    {
        int i = Index(track.Weight, t, m => m.T0);
        if (i < 0)
        {
            return track.StartWeight;
        }

        WeightMove q = track.Weight[i];
        return t >= q.T1 ? q.W1 : q.W0 + (q.W1 - q.W0) * Geometry.Ease((t - q.T0) / (q.T1 - q.T0));
    }

    /// <summary>The last item that started at or before <paramref name="t"/>, or -1.</summary>
    internal static int Index<T>(List<T> items, double t, Func<T, double> start)
    {
        int lo = 0, hi = items.Count - 1, found = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            if (start(items[mid]) <= t)
            {
                found = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return found;
    }
}
