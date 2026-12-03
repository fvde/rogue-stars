using System;
using UnityEngine;

namespace RogueStars.Client.World
{
    /// <summary>
    /// The 3D run board's camera geometry (owner 2026-12-03), solved for the planet's curvature and the camera's place:
    /// <list type="bullet">
    /// <item>an asset standing straight up on the planet's top point (the worm's spot) is seen at <see cref="TopAngle"/> (45°);</item>
    /// <item>one at the screen's lower edge at <see cref="EdgeAngle"/> (35°);</item>
    /// <item>the planet covers the screen from the bottom to <see cref="Fill"/> (80%) of its height, the sky above.</item>
    /// </list>
    /// Angles are measured between the view ray and the asset's up axis (0° = straight down on it). Nearer ground is always seen
    /// more from above on a convex planet, so the lower edge has the smaller angle. Two setups fit; the gentle one is taken (a
    /// big planet, the camera close to it), never the small, strongly curved one. All in units of the camera's distance to the spot;
    /// the board scales it by the view width. The dev panel on the run screen changes <see cref="EdgeAngle"/>, <see cref="Fill"/> and
    /// <see cref="VerticalFov"/> live.
    /// </summary>
    public static class GlobeCamera
    {
        public const float TopAngle = 45f;
        public static float EdgeAngle = 35f, Fill = 0.8f, VerticalFov = 40f;

        private static bool _loaded;

        /// <summary>The dev panel's last values (PlayerPrefs), once per launch.</summary>
        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            EdgeAngle = PlayerPrefs.GetFloat("globe_edge", EdgeAngle);
            Fill = PlayerPrefs.GetFloat("globe_fill", Fill);
            VerticalFov = PlayerPrefs.GetFloat("globe_fov", VerticalFov);
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("globe_edge", EdgeAngle); PlayerPrefs.SetFloat("globe_fill", Fill); PlayerPrefs.SetFloat("globe_fov", VerticalFov);
            PlayerPrefs.Save();
        }

        public struct Solution
        {
            /// <summary>Planet radius ÷ camera distance to the spot.</summary>
            public float RadiusPerDistance;
            /// <summary>The camera's look below the spot's horizontal plane (degrees).</summary>
            public float Pitch;
            /// <summary>Where the spot shows, fraction of the screen's height from the bottom.</summary>
            public float SpotOnScreen;
            public bool Ok;
        }

        private static (float, float, float) _key;
        private static Solution _last;

        public static Solution Current()
        {
            Load();
            var key = (EdgeAngle, Fill, VerticalFov);
            if (key.Equals(_key) && _last.Ok) return _last;
            _key = key;
            return _last = Solve(TopAngle, EdgeAngle, Fill, VerticalFov);
        }

        /// <summary>The setup (2D: the vertical plane through the camera and the planet's centre; the spot S on top, the camera at distance 1).</summary>
        public static Solution Solve(float topDeg, float edgeDeg, float fill, float vfovDeg)
        {
            double e = (90 - topDeg) * Math.PI / 180; // the camera's elevation over S
            double phi = vfovDeg * Math.PI / 360, yh = 2 * fill - 1;
            Func<double, double> pitch = k => Math.Atan(yh * Math.Tan(phi)) - HorizonElevation(k, e);
            Func<double, double> f = k => EdgeAngleAt(k, e, pitch(k), phi) - edgeDeg;
            // scan from flat (large k) to curved: the first sign change is the gentle setup
            double prevK = 1e5, prevV = f(prevK);
            for (int i = 1; i <= 240; i++)
            {
                double k = 1e5 * Math.Pow(10, -i / 30.0);
                double v = f(k);
                if (prevV * v < 0)
                {
                    double a = k, b = prevK;
                    for (int it = 0; it < 80; it++) { double m = Math.Sqrt(a * b); if (f(a) * f(m) <= 0) b = m; else a = m; }
                    double kk = Math.Sqrt(a * b), p = pitch(kk);
                    var cam = Cam(kk, e);
                    double dx = -cam.x, dy = kk - cam.y, n = Math.Sqrt(dx * dx + dy * dy);
                    double sy = ScreenY(p, phi, dx / n, dy / n);
                    return new Solution { RadiusPerDistance = (float)kk, Pitch = (float)(p * 180 / Math.PI), SpotOnScreen = (float)((sy + 1) / 2), Ok = true };
                }
                prevK = k; prevV = v;
            }
            return new Solution { Ok = false };
        }

        private static (double x, double y) Cam(double k, double e) => (-Math.Cos(e), k + Math.Sin(e));

        private static (double x, double y) Ray(double p, double phi, double y)
        {
            double fx = Math.Cos(p), fy = -Math.Sin(p), ux = Math.Sin(p), uy = Math.Cos(p), t = y * Math.Tan(phi);
            double dx = fx + t * ux, dy = fy + t * uy, n = Math.Sqrt(dx * dx + dy * dy);
            return (dx / n, dy / n);
        }

        private static double ScreenY(double p, double phi, double dx, double dy)
        {
            double fx = Math.Cos(p), fy = -Math.Sin(p), ux = Math.Sin(p), uy = Math.Cos(p);
            return (dx * ux + dy * uy) / (dx * fx + dy * fy) / Math.Tan(phi);
        }

        /// <summary>The angle between the lower edge's ray and the up axis of the ground it meets (90° when it misses).</summary>
        private static double EdgeAngleAt(double k, double e, double p, double phi)
        {
            var c = Cam(k, e); var d = Ray(p, phi, -1);
            double b = c.x * d.x + c.y * d.y, cc = c.x * c.x + c.y * c.y - k * k, disc = b * b - cc;
            if (disc < 0) return 90;
            double t = -b - Math.Sqrt(disc), px = c.x + t * d.x, py = c.y + t * d.y;
            double dot = -(d.x * px + d.y * py) / k;
            return Math.Acos(Math.Max(-1, Math.Min(1, dot))) * 180 / Math.PI;
        }

        /// <summary>Elevation (radians, from the spot's horizontal) of the camera's far tangent to the planet: the horizon.</summary>
        private static double HorizonElevation(double k, double e)
        {
            var c = Cam(k, e); double D = Math.Sqrt(c.x * c.x + c.y * c.y), a = Math.Asin(Math.Min(1, k / D));
            double ox = -c.x / D, oy = -c.y / D, best = double.MinValue, bx = 0;
            foreach (int s in new[] { 1, -1 })
            {
                double ca = Math.Cos(s * a), sa = Math.Sin(s * a), tx = ox * ca - oy * sa, ty = ox * sa + oy * ca;
                if (ty > best) { best = ty; bx = tx; }
            }
            return Math.Atan2(best, bx);
        }
    }
}
