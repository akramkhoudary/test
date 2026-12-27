using Autodesk.Revit.DB;

namespace SmartClash;

/// Minimum distance between two tessellated surfaces (internal units).
public static class MeshDistance
{
    public record Tri(XYZ A, XYZ B, XYZ C)
    {
        public XYZ Min { get; } = new(Math.Min(A.X, Math.Min(B.X, C.X)),
            Math.Min(A.Y, Math.Min(B.Y, C.Y)), Math.Min(A.Z, Math.Min(B.Z, C.Z)));
        public XYZ Max { get; } = new(Math.Max(A.X, Math.Max(B.X, C.X)),
            Math.Max(A.Y, Math.Max(B.Y, C.Y)), Math.Max(A.Z, Math.Max(B.Z, C.Z)));
        public XYZ[] Points => new[] { A, B, C };
    }

    public static IEnumerable<Tri> Triangles(Solid solid)
    {
        foreach (Face face in solid.Faces)
        {
            var mesh = face.Triangulate(1.0); // finest level of detail
            if (mesh == null) continue;
            for (int i = 0; i < mesh.NumTriangles; i++)
            {
                var t = mesh.get_Triangle(i);
                yield return new Tri(t.get_Vertex(0), t.get_Vertex(1), t.get_Vertex(2));
            }
        }
    }

    // Returns the smallest distance found within limit, or a larger value if none.
    public static double Minimum(List<Tri> first, List<Tri> second, double limit)
    {
        double reach = Math.Max(limit, 1e-6), best = double.MaxValue;
        foreach (var s in first)
        foreach (var t in second)
        {
            if (s.Min.X - t.Max.X > reach || t.Min.X - s.Max.X > reach ||
                s.Min.Y - t.Max.Y > reach || t.Min.Y - s.Max.Y > reach ||
                s.Min.Z - t.Max.Z > reach || t.Min.Z - s.Max.Z > reach) continue;

            best = Math.Min(best, Between(s, t));
            if (best < 1e-9) return 0;
        }
        return best;
    }

    private static double Between(Tri s, Tri t)
    {
        var p = s.Points;
        var q = t.Points;
        double best = double.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            if (Pierces(p[i], p[(i + 1) % 3], t) || Pierces(q[i], q[(i + 1) % 3], s)) return 0;
            best = Math.Min(best, PointTriangle(p[i], t));
            best = Math.Min(best, PointTriangle(q[i], s));
            for (int j = 0; j < 3; j++)
                best = Math.Min(best, Segments(p[i], p[(i + 1) % 3], q[j], q[(j + 1) % 3]));
        }
        return best;
    }

    private static double PointTriangle(XYZ p, Tri t)
    {
        var n = (t.B - t.A).CrossProduct(t.C - t.A);
        if (n.GetLength() < 1e-12) return double.MaxValue; // edges cover slivers
        n = n.Normalize();
        var height = (p - t.A).DotProduct(n);
        var foot = p - n * height;
        bool inside =
            (t.B - t.A).CrossProduct(foot - t.A).DotProduct(n) >= 0 &&
            (t.C - t.B).CrossProduct(foot - t.B).DotProduct(n) >= 0 &&
            (t.A - t.C).CrossProduct(foot - t.C).DotProduct(n) >= 0;
        return inside ? Math.Abs(height) : double.MaxValue;
    }

    private static double Segments(XYZ p1, XYZ q1, XYZ p2, XYZ q2)
    {
        XYZ d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        double a = d1.DotProduct(d1), e = d2.DotProduct(d2), f = d2.DotProduct(r);
        if (a < 1e-18 || e < 1e-18) return p1.DistanceTo(p2);
        double c = d1.DotProduct(r), b = d1.DotProduct(d2), den = a * e - b * b;
        double s = den > 1e-12 * a * e ? Math.Clamp((b * f - c * e) / den, 0, 1) : 0;
        double t = (b * s + f) / e;
        if (t < 0) { t = 0; s = Math.Clamp(-c / a, 0, 1); }
        else if (t > 1) { t = 1; s = Math.Clamp((b - c) / a, 0, 1); }
        return (p1 + d1 * s).DistanceTo(p2 + d2 * t);
    }

    private static bool Pierces(XYZ from, XYZ to, Tri t)
    {
        XYZ d = to - from, e1 = t.B - t.A, e2 = t.C - t.A, h = d.CrossProduct(e2);
        double det = e1.DotProduct(h);
        if (Math.Abs(det) < 1e-12) return false;
        XYZ s = from - t.A, q = s.CrossProduct(e1);
        double u = s.DotProduct(h) / det, v = d.DotProduct(q) / det, w = e2.DotProduct(q) / det;
        return u >= 0 && v >= 0 && u + v <= 1 && w >= 0 && w <= 1;
    }
}
