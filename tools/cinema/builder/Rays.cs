using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

/// <summary>Finds what a ray hits first. A tree of boxes, eight to a node.</summary>
sealed unsafe class Rays
{
    // Triangles, in the order of the leaves.
    readonly Vector3[] a, e1, e2;
    readonly int[] id;
    readonly List<float[]> bounds = new();      // 48 floats a node: min x*8, max x*8, min y*8...
    readonly List<int[]> child = new();         // 8 a node: node, or ~(first << 4 | count) for triangles; 0 for none
    float[] nodeBounds; int[] nodeChild;

    public Rays(Vector3[] a, Vector3[] b, Vector3[] c)
    {
        int n = a.Length;
        var order = Enumerable.Range(0, n).ToArray();
        var lo = new Vector3[n]; var hi = new Vector3[n]; var mid = new Vector3[n];
        for (int i = 0; i < n; i++) { lo[i] = Vector3.Min(a[i], Vector3.Min(b[i], c[i])); hi[i] = Vector3.Max(a[i], Vector3.Max(b[i], c[i])); mid[i] = (lo[i] + hi[i]) / 2f; }
        bounds.Add(new float[48]); child.Add(new int[8]);
        Build(0, 0, n, order, lo, hi, mid);
        nodeBounds = new float[bounds.Count * 48]; nodeChild = new int[child.Count * 8];
        for (int i = 0; i < bounds.Count; i++) { bounds[i].CopyTo(nodeBounds, i * 48); child[i].CopyTo(nodeChild, i * 8); }
        this.a = new Vector3[n]; e1 = new Vector3[n]; e2 = new Vector3[n]; id = order;
        for (int i = 0; i < n; i++) { int t = order[i]; this.a[i] = a[t]; e1[i] = b[t] - a[t]; e2[i] = c[t] - a[t]; }
    }

    void Build(int node, int first, int count, int[] order, Vector3[] lo, Vector3[] hi, Vector3[] mid)
    {
        // Halve the largest until there are eight.
        var parts = new List<(int first, int count)> { (first, count) };
        while (parts.Count < 8)
        {
            int widest = -1; float most = 0f;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].count <= 4) continue;
                float cost = Area(parts[i], order, lo, hi) * parts[i].count;
                if (cost > most) { most = cost; widest = i; }
            }
            if (widest < 0) break;
            var part = parts[widest];
            int cut = Split(part.first, part.count, order, lo, hi, mid);
            parts[widest] = (part.first, cut - part.first);
            parts.Add((cut, part.first + part.count - cut));
        }
        for (int i = 0; i < 8; i++)
        {
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            if (i < parts.Count)
            {
                for (int k = 0; k < parts[i].count; k++) { int t = order[parts[i].first + k]; min = Vector3.Min(min, lo[t]); max = Vector3.Max(max, hi[t]); }
                min -= new Vector3(1e-5f); max += new Vector3(1e-5f);
            }
            var box = bounds[node];
            box[i] = min.X; box[8 + i] = max.X; box[16 + i] = min.Y; box[24 + i] = max.Y; box[32 + i] = min.Z; box[40 + i] = max.Z;
        }
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].count <= 4) { child[node][i] = ~(parts[i].first << 4 | parts[i].count); continue; }
            int made = bounds.Count;
            bounds.Add(new float[48]); child.Add(new int[8]);
            child[node][i] = made;
            Build(made, parts[i].first, parts[i].count, order, lo, hi, mid);
        }
    }

    static float Area((int first, int count) part, int[] order, Vector3[] lo, Vector3[] hi)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        for (int k = 0; k < part.count; k++) { int t = order[part.first + k]; min = Vector3.Min(min, lo[t]); max = Vector3.Max(max, hi[t]); }
        return Half(max - min);
    }

    static float Half(Vector3 d) => d.X < 0f ? 0f : d.X * d.Y + d.Y * d.Z + d.Z * d.X;

    static int Split(int first, int count, int[] order, Vector3[] lo, Vector3[] hi, Vector3[] mid)
    {
        const int bins = 16;
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        for (int k = 0; k < count; k++) { var m = mid[order[first + k]]; min = Vector3.Min(min, m); max = Vector3.Max(max, m); }
        float best = float.MaxValue; int bestAxis = -1, bestBin = 0;
        var binLo = new Vector3[bins]; var binHi = new Vector3[bins]; var binCount = new int[bins];
        for (int axis = 0; axis < 3; axis++)
        {
            float from = min[axis], size = max[axis] - from;
            if (size < 1e-6f) continue;
            for (int i = 0; i < bins; i++) { binLo[i] = new(float.MaxValue); binHi[i] = new(float.MinValue); binCount[i] = 0; }
            for (int k = 0; k < count; k++)
            {
                int t = order[first + k], bin = Math.Min(bins - 1, (int)((mid[t][axis] - from) / size * bins));
                binLo[bin] = Vector3.Min(binLo[bin], lo[t]); binHi[bin] = Vector3.Max(binHi[bin], hi[t]); binCount[bin]++;
            }
            var right = new float[bins];
            Vector3 l = new(float.MaxValue), h = new(float.MinValue); int c = 0;
            for (int i = bins - 1; i > 0; i--) { l = Vector3.Min(l, binLo[i]); h = Vector3.Max(h, binHi[i]); c += binCount[i]; right[i] = c * Half(h - l); }
            l = new(float.MaxValue); h = new(float.MinValue); c = 0;
            for (int i = 0; i < bins - 1; i++)
            {
                l = Vector3.Min(l, binLo[i]); h = Vector3.Max(h, binHi[i]); c += binCount[i];
                float cost = c * Half(h - l) + right[i + 1];
                if (c > 0 && c < count && cost < best) { best = cost; bestAxis = axis; bestBin = i; }
            }
        }
        if (bestAxis < 0) return first + count / 2;
        {
            float from = min[bestAxis], size = max[bestAxis] - from;
            int i = first, j = first + count - 1;
            while (i <= j)
            {
                int bin = Math.Min(bins - 1, (int)((mid[order[i]][bestAxis] - from) / size * bins));
                if (bin <= bestBin) i++; else { (order[i], order[j]) = (order[j], order[i]); j--; }
            }
            return i == first || i == first + count ? first + count / 2 : i;
        }
    }

    /// <summary>The triangle hit first, or -1. any: whichever comes to hand, to see if there is one. cull: only those that face where the ray comes from, as the game draws them.</summary>
    [SkipLocalsInit]
    public int Hit(Vector3 origin, Vector3 direction, ref float distance, out float u, out float v, bool any = false, bool cull = false)
    {
        u = v = 0f;
        int found = -1;
        var inverse = new Vector3(1f / (MathF.Abs(direction.X) < 1e-9f ? 1e-9f : direction.X), 1f / (MathF.Abs(direction.Y) < 1e-9f ? 1e-9f : direction.Y), 1f / (MathF.Abs(direction.Z) < 1e-9f ? 1e-9f : direction.Z));
        var ox = Vector256.Create(origin.X); var oy = Vector256.Create(origin.Y); var oz = Vector256.Create(origin.Z);
        var ix = Vector256.Create(inverse.X); var iy = Vector256.Create(inverse.Y); var iz = Vector256.Create(inverse.Z);
        int nx = inverse.X < 0f ? 8 : 0, ny = inverse.Y < 0f ? 8 : 0, nz = inverse.Z < 0f ? 8 : 0;
        int* stack = stackalloc int[256];
        float* near = stackalloc float[256];
        float* entry = stackalloc float[8];
        int top = 0;
        stack[top] = 0; near[top++] = 0f;
        fixed (float* boxes = nodeBounds) fixed (int* children = nodeChild)
        while (top > 0)
        {
            int node = stack[--top];
            if (near[top] >= distance) continue;
            if (node < 0)
            {
                int leaf = ~node, start = leaf >> 4, n = leaf & 15;
                for (int t = start; t < start + n; t++)
                {
                    var p = Vector3.Cross(direction, e2[t]);
                    float det = Vector3.Dot(e1[t], p);
                    if (det > -1e-12f && det < 1e-12f || cull && det < 0f) continue;
                    float inv = 1f / det;
                    var s = origin - a[t];
                    float uu = Vector3.Dot(s, p) * inv;
                    if (uu < 0f || uu > 1f) continue;
                    var q = Vector3.Cross(s, e1[t]);
                    float vv = Vector3.Dot(direction, q) * inv;
                    if (vv < 0f || uu + vv > 1f) continue;
                    float d = Vector3.Dot(e2[t], q) * inv;
                    if (d <= 1e-4f || d >= distance) continue;
                    distance = d; u = uu; v = vv; found = id[t];
                    if (any) return found;
                }
                continue;
            }
            float* b = boxes + node * 48;
            var t0 = Avx.Multiply(Avx.Subtract(Avx.LoadVector256(b + nx), ox), ix);
            var t1 = Avx.Multiply(Avx.Subtract(Avx.LoadVector256(b + 8 - nx), ox), ix);
            t0 = Avx.Max(t0, Avx.Multiply(Avx.Subtract(Avx.LoadVector256(b + 16 + ny), oy), iy));
            t1 = Avx.Min(t1, Avx.Multiply(Avx.Subtract(Avx.LoadVector256(b + 24 - ny), oy), iy));
            t0 = Avx.Max(t0, Avx.Multiply(Avx.Subtract(Avx.LoadVector256(b + 32 + nz), oz), iz));
            t1 = Avx.Min(t1, Avx.Multiply(Avx.Subtract(Avx.LoadVector256(b + 40 - nz), oz), iz));
            t0 = Avx.Max(t0, Vector256<float>.Zero);
            t1 = Avx.Min(t1, Vector256.Create(distance));
            int mask = Avx.MoveMask(Avx.Compare(t0, t1, FloatComparisonMode.OrderedLessThanOrEqualSignaling));
            if (mask == 0) continue;
            Avx.Store(entry, t0);
            int* c = children + node * 8;
            int from = top;
            while (mask != 0)
            {
                int i = BitOperations.TrailingZeroCount(mask); mask &= mask - 1;
                if (c[i] == 0) continue;
                // Kept in order, so that the nearest is on top.
                int at = top++;
                while (at > from && near[at - 1] < entry[i]) { near[at] = near[at - 1]; stack[at] = stack[at - 1]; at--; }
                near[at] = entry[i]; stack[at] = c[i];
            }
        }
        return found;
    }

    public bool Blocked(Vector3 from, Vector3 to)
    {
        var d = to - from;
        float length = d.Length();
        float distance = length - 0.01f;
        return Hit(from, d / length, ref distance, out _, out _, true) >= 0;
    }
}
