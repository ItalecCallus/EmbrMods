// Small procedural mesh helpers shared by the plugin (holiday hats and scarves on clients)
// and the Unity editor tools (Christmas trees, snowmen, wreaths, string lights).
// The same file is copied into the Unity project's Assets/Editor folder.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmbrCustomMaps
{
    public static class MeshKit
    {
        // Cone with its base centred on the origin and the tip at (0, height, 0).
        public static Mesh Cone(float radius, float height, int segments = 16, bool cap = true)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float slope = radius / height;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var normal = new Vector3(dir.x, slope, dir.z).normalized;
                v.Add(dir * radius); n.Add(normal); uv.Add(new Vector2(i / (float)segments, 0f));
                v.Add(new Vector3(0f, height, 0f)); n.Add(normal); uv.Add(new Vector2(i / (float)segments, 1f));
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
            }
            if (cap) AddDisc(v, n, uv, t, 0f, radius, segments, false);
            return Build("Cone", v, n, uv, t);
        }

        // Open-ended or capped cylinder from y = 0 to y = height.
        public static Mesh Cylinder(float radius, float height, int segments = 16, bool caps = true)
        {
            return Frustum(radius, radius, height, segments, caps);
        }

        public static Mesh Frustum(float bottomRadius, float topRadius, float height, int segments = 16, bool caps = true)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float slope = (bottomRadius - topRadius) / Mathf.Max(height, 0.0001f);
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var normal = new Vector3(dir.x, slope, dir.z).normalized;
                v.Add(dir * bottomRadius); n.Add(normal); uv.Add(new Vector2(i / (float)segments, 0f));
                v.Add(dir * topRadius + Vector3.up * height); n.Add(normal); uv.Add(new Vector2(i / (float)segments, 1f));
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
                t.Add(b + 1); t.Add(b + 3); t.Add(b + 2);
            }
            if (caps)
            {
                AddDisc(v, n, uv, t, 0f, bottomRadius, segments, false);
                AddDisc(v, n, uv, t, height, topRadius, segments, true);
            }
            return Build("Cylinder", v, n, uv, t);
        }

        static void AddDisc(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, float y, float radius, int segments, bool up)
        {
            int centre = v.Count;
            var normal = up ? Vector3.up : Vector3.down;
            v.Add(new Vector3(0f, y, 0f)); n.Add(normal); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                v.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius)); n.Add(normal);
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < segments; i++)
            {
                if (up) { t.Add(centre); t.Add(centre + i + 2); t.Add(centre + i + 1); }
                else { t.Add(centre); t.Add(centre + i + 1); t.Add(centre + i + 2); }
            }
        }

        // Torus lying in the XZ plane (its axis is Y).
        public static Mesh Torus(float majorRadius, float minorRadius, int majorSegments = 24, int minorSegments = 10)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= majorSegments; i++)
            {
                float a = i * Mathf.PI * 2f / majorSegments;
                var ring = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= minorSegments; j++)
                {
                    float b = j * Mathf.PI * 2f / minorSegments;
                    var normal = ring * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(ring * majorRadius + normal * minorRadius); n.Add(normal);
                    uv.Add(new Vector2(i / (float)majorSegments, j / (float)minorSegments));
                }
            }
            int stride = minorSegments + 1;
            for (int i = 0; i < majorSegments; i++)
                for (int j = 0; j < minorSegments; j++)
                {
                    int a0 = i * stride + j, a1 = (i + 1) * stride + j;
                    t.Add(a0); t.Add(a0 + 1); t.Add(a1);
                    t.Add(a1); t.Add(a0 + 1); t.Add(a1 + 1);
                }
            return Build("Torus", v, n, uv, t);
        }

        // UV sphere. maxLatitude below 1 cuts it off (0.5 = hemisphere, dome pointing up).
        public static Mesh Sphere(float radius, int segments = 12, int rings = 8, float maxLatitude = 1f)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                // polar angle from the top (0) down to maxLatitude * PI
                float p = r * Mathf.PI * maxLatitude / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float a = s * Mathf.PI * 2f / segments;
                    var normal = new Vector3(Mathf.Sin(p) * Mathf.Cos(a), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(a));
                    v.Add(normal * radius); n.Add(normal); uv.Add(new Vector2(s / (float)segments, 1f - r / (float)rings));
                }
            }
            int stride = segments + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    int a0 = r * stride + s, a1 = (r + 1) * stride + s;
                    t.Add(a0); t.Add(a0 + 1); t.Add(a1);
                    t.Add(a1); t.Add(a0 + 1); t.Add(a1 + 1);
                }
            return Build("Sphere", v, n, uv, t);
        }

        public static Mesh Box(Vector3 size)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 h = size * 0.5f;
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var normal in normals)
            {
                Vector3 u = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(normal, u);
                int b = v.Count;
                Vector3 c = Vector3.Scale(normal, h);
                Vector3 du = Vector3.Scale(u, h), dw = Vector3.Scale(w, h);
                v.Add(c - du - dw); v.Add(c + du - dw); v.Add(c + du + dw); v.Add(c - du + dw);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
                t.Add(b); t.Add(b + 2); t.Add(b + 3);
            }
            return Build("Box", v, n, uv, t);
        }

        // Flat five-pointed star facing +Z and -Z, centred on the origin.
        public static Mesh Star(float outerRadius, float innerRadius, float depth)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var rim = new List<Vector3>();
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float r = (i % 2 == 0) ? outerRadius : innerRadius;
                rim.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            foreach (float side in new[] { 1f, -1f })
            {
                int c = v.Count;
                v.Add(new Vector3(0f, 0f, side * depth * 0.5f)); n.Add(new Vector3(0, 0, side)); uv.Add(new Vector2(0.5f, 0.5f));
                foreach (var p in rim)
                {
                    v.Add(p); n.Add((new Vector3(0, 0, side) + p.normalized * 0.4f).normalized); uv.Add(new Vector2(0.5f + p.x, 0.5f + p.y));
                }
                for (int i = 0; i < 10; i++)
                {
                    int a = c + 1 + i, b = c + 1 + (i + 1) % 10;
                    if (side > 0) { t.Add(c); t.Add(a); t.Add(b); }
                    else { t.Add(c); t.Add(b); t.Add(a); }
                }
            }
            return Build("Star", v, n, uv, t);
        }


        // ---- Low-poly, flat-shaded pieces (the look of Embr's own toon props) ----

        // Builds a flat-shaded mesh from a triangle list (every 3 points = one face, clockwise from outside).
        public static Mesh Faceted(string name, List<Vector3> tris)
        {
            var v = new List<Vector3>(tris.Count); var n = new List<Vector3>(tris.Count);
            var uv = new List<Vector2>(tris.Count); var t = new List<int>(tris.Count);
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                for (int k = 0; k < 3; k++)
                {
                    var p = tris[i + k];
                    t.Add(v.Count); v.Add(p); n.Add(normal);
                    uv.Add(new Vector2(p.x + p.z, p.y));
                }
            }
            return Build(name, v, n, uv, t);
        }

        static void Quad(List<Vector3> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }

        // One stylised pine tier: a star-shaped, slightly drooping skirt of `points` tips around a peak.
        public static void AddPineTier(List<Vector3> tris, float baseY, float radius, float height, int points, float innerRatio, float droop, float twist)
        {
            int ring = points * 2;
            var rim = new Vector3[ring];
            for (int k = 0; k < ring; k++)
            {
                float a = twist + k * Mathf.PI * 2f / ring;
                bool tip = k % 2 == 0;
                float r = tip ? radius : radius * innerRatio;
                rim[k] = new Vector3(Mathf.Cos(a) * r, baseY + (tip ? -droop : 0f), Mathf.Sin(a) * r);
            }
            Vector3 apex = new Vector3(0f, baseY + height, 0f);
            Vector3 under = new Vector3(0f, baseY + height * 0.18f, 0f);
            for (int k = 0; k < ring; k++)
            {
                Vector3 a = rim[k], b = rim[(k + 1) % ring];
                tris.Add(a); tris.Add(apex); tris.Add(b);      // outside
                tris.Add(a); tris.Add(b); tris.Add(under);     // underside
            }
        }

        // Faceted frustum (pot, trunk, post) from y = 0 to y = height.
        public static void AddFacetedFrustum(List<Vector3> tris, Vector3 offset, float bottomRadius, float topRadius, float height, int sides, bool caps = true)
        {
            for (int k = 0; k < sides; k++)
            {
                float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = offset + d0 * bottomRadius, b1 = offset + d1 * bottomRadius;
                Vector3 t0 = offset + d0 * topRadius + Vector3.up * height, t1 = offset + d1 * topRadius + Vector3.up * height;
                Quad(tris, b0, t0, t1, b1);
                if (caps)
                {
                    tris.Add(offset + Vector3.up * height); tris.Add(t1); tris.Add(t0);
                    tris.Add(offset); tris.Add(b0); tris.Add(b1);
                }
            }
        }

        // Faceted low-poly ball.
        public static Mesh LowPolyBall(string name, float radius, int segments = 6, int rings = 4)
        {
            var tris = new List<Vector3>();
            for (int r = 0; r < rings; r++)
            {
                float p0 = r * Mathf.PI / rings, p1 = (r + 1) * Mathf.PI / rings;
                for (int s = 0; s < segments; s++)
                {
                    float a0 = s * Mathf.PI * 2f / segments, a1 = (s + 1) * Mathf.PI * 2f / segments;
                    Vector3 A = Pt(p0, a0, radius), B = Pt(p0, a1, radius), C = Pt(p1, a1, radius), D = Pt(p1, a0, radius);
                    if (r == 0) { tris.Add(A); tris.Add(C); tris.Add(D); }
                    else if (r == rings - 1) { tris.Add(A); tris.Add(B); tris.Add(D); }
                    else { tris.Add(A); tris.Add(B); tris.Add(C); tris.Add(A); tris.Add(C); tris.Add(D); }
                }
            }
            return Faceted(name, tris);
        }

        static Vector3 Pt(float polar, float azimuth, float r)
        {
            return new Vector3(Mathf.Sin(polar) * Mathf.Cos(azimuth), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(azimuth)) * r;
        }

        // Chunky bevelled five-pointed star facing +Z/-Z (each face rises to a point at the centre).
        public static Mesh ChunkyStar(string name, float outerRadius, float innerRadius, float depth)
        {
            var tris = new List<Vector3>();
            var rim = new Vector3[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float r = (i % 2 == 0) ? outerRadius : innerRadius;
                rim[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
            }
            Vector3 front = new Vector3(0f, 0f, depth), back = new Vector3(0f, 0f, -depth);
            for (int i = 0; i < 10; i++)
            {
                Vector3 a = rim[i], b = rim[(i + 1) % 10];
                tris.Add(front); tris.Add(a); tris.Add(b);
                tris.Add(back); tris.Add(b); tris.Add(a);
            }
            return Faceted(name, tris);
        }


        // Flat-shaded convex solid from a triangle list; flips any face that points inward
        // (towards the solid's centre), so winding in the input does not matter.
        public static Mesh FacetedConvex(string name, List<Vector3> tris)
        {
            Vector3 c = Vector3.zero;
            foreach (var p in tris) c += p;
            c /= Mathf.Max(1, tris.Count);
            var fixedTris = new List<Vector3>(tris.Count);
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], d = tris[i + 2];
                Vector3 n = Vector3.Cross(b - a, d - a);
                if (Vector3.Dot(n, (a + b + d) / 3f - c) < 0f) { var t = b; b = d; d = t; }
                fixedTris.Add(a); fixedTris.Add(b); fixedTris.Add(d);
            }
            return Faceted(name, fixedTris);
        }

        // Triangles of a prism: a convex polygon in the XY plane, extruded from z0 to z1.
        public static List<Vector3> PrismTriangles(Vector2[] poly, float z0, float z1)
        {
            var tris = new List<Vector3>();
            for (int i = 1; i + 1 < poly.Length; i++)
            {
                tris.Add(new Vector3(poly[0].x, poly[0].y, z0)); tris.Add(new Vector3(poly[i].x, poly[i].y, z0)); tris.Add(new Vector3(poly[i + 1].x, poly[i + 1].y, z0));
                tris.Add(new Vector3(poly[0].x, poly[0].y, z1)); tris.Add(new Vector3(poly[i].x, poly[i].y, z1)); tris.Add(new Vector3(poly[i + 1].x, poly[i + 1].y, z1));
            }
            for (int i = 0; i < poly.Length; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Length];
                Vector3 a0 = new Vector3(a.x, a.y, z0), b0 = new Vector3(b.x, b.y, z0), a1 = new Vector3(a.x, a.y, z1), b1 = new Vector3(b.x, b.y, z1);
                tris.Add(a0); tris.Add(b0); tris.Add(b1);
                tris.Add(a0); tris.Add(b1); tris.Add(a1);
            }
            return tris;
        }

        // Combines meshes placed by matrices into one mesh (32-bit indices when needed).
        public static Mesh Combine(string name, List<KeyValuePair<Mesh, Matrix4x4>> parts)
        {
            var combine = new CombineInstance[parts.Count];
            int verts = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                combine[i] = new CombineInstance { mesh = parts[i].Key, transform = parts[i].Value };
                verts += parts[i].Key.vertexCount;
            }
            var mesh = new Mesh { name = name };
            if (verts > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(combine, true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Build(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A tiny solid-colour texture.
        public static Texture2D ColorTexture(Color c, string name = null)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = name ?? ("Color_" + ColorUtility.ToHtmlStringRGB(c)) };
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
