#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // Editor only. Builds the lighter meshes of the town models (checklist 4-8) from the index lists of
    // Tools/Migration/derive_town_detail.mjs. A lighter mesh joins some of the model's own corners
    // anew, so each one is cut from the imported mesh itself: positions, normals and picture
    // coordinates are the importer's, and no vertex is moved or made up. A build copy of the town
    // scene keeps the meshes; the index lists never reach the player.
    public static class TownDetailBake
    {
        public const string Lists = "Editor/TownDetail.bytes";
        const float Near = 1e-4f;

        static bool Same(int a, int b, int c, int x, int y, int z) =>
            a == x && b == y && c == z || a == y && b == z && c == x || a == z && b == x && c == y;

        static InvalidOperationException Wrong(string name, string what) =>
            new InvalidOperationException($"Town detail does not fit the imported model {name}: {what}. Run Tools/Migration/derive_town_detail.mjs.");

        public static Mesh[] Build(Mesh[] full, byte[] lists)
        {
            using (var reader = new BinaryReader(new MemoryStream(lists, false), Encoding.ASCII))
            {
                string mark = new string(reader.ReadChars(4));
                int version = reader.ReadUInt16(), models = reader.ReadUInt16(), levels = reader.ReadUInt16(), samples = reader.ReadUInt16();
                if (mark != "CCTD" || version != 1 || models != TownPlan.ModelCount || levels != TownDetail.Levels || full.Length != models)
                    throw Wrong("list", $"{mark} v{version} holds {models} models at {levels} levels");
                var lighter = new Mesh[models * levels];
                for (int m = 0; m < models; m++)
                {
                    string name = new string(reader.ReadChars(reader.ReadUInt16()));
                    if (name != TownPlan.Model(m).Name) throw Wrong(TownPlan.Model(m).Name, "the list has " + name);
                    Vector3[] points = full[m].vertices, normals = full[m].normals;
                    Vector2[] coords = full[m].uv;
                    int[] corners = full[m].triangles;
                    int vertexCount = (int)reader.ReadUInt32(), triangleCount = (int)reader.ReadUInt32();
                    if (points.Length != vertexCount || normals.Length != vertexCount || coords.Length != vertexCount
                        || corners.Length != triangleCount * 3)
                        throw Wrong(name, $"{points.Length} vertices and {corners.Length / 3} triangles, the model file has {vertexCount} and {triangleCount}");

                    // The importer mirrors x and so turns every triangle over. Three whole triangles of
                    // the model file show whether it did, and that it kept the order of the corners.
                    int kept = 0, turned = 0;
                    for (int k = 0; k < 3; k++)
                    {
                        int t = (int)reader.ReadUInt32();
                        int a = reader.ReadUInt16(), b = reader.ReadUInt16(), c = reader.ReadUInt16();
                        int x = corners[t * 3], y = corners[t * 3 + 1], z = corners[t * 3 + 2];
                        bool same = Same(a, b, c, x, y, z), over = Same(a, c, b, x, y, z);
                        if (!same && !over) throw Wrong(name, $"triangle {t} joins other corners");
                        if (same && !over) kept++;
                        if (over && !same) turned++;
                    }
                    if (kept > 0 == turned > 0) throw Wrong(name, "cannot tell which way its triangles face");
                    for (int k = 0; k < samples; k++)
                    {
                        int i = (int)reader.ReadUInt32();
                        float x = reader.ReadSingle(), y = reader.ReadSingle(), z = reader.ReadSingle();
                        if (i >= vertexCount || (points[i] - new Vector3(-x, y, z)).sqrMagnitude > Near * Near)
                            throw Wrong(name, $"corner {i} is elsewhere");
                    }

                    var place = new int[vertexCount];
                    for (int level = 0; level < levels; level++)
                    {
                        int count = (int)reader.ReadUInt32();
                        if (count != TownDetail.Triangles(m, level + 1)) throw Wrong(name, $"level {level + 1} has {count} triangles");
                        Array.Clear(place, 0, place.Length);
                        var list = new int[count * 3];
                        int used = 0;
                        for (int i = 0; i < list.Length; i++)
                        {
                            int corner = reader.ReadUInt16();
                            if (corner >= vertexCount) throw Wrong(name, "a corner past the end");
                            if (place[corner] == 0) place[corner] = ++used;
                            list[i] = place[corner] - 1;
                        }
                        if (turned > 0)
                            for (int i = 0; i < list.Length; i += 3)
                            {
                                int swap = list[i + 1];
                                list[i + 1] = list[i + 2];
                                list[i + 2] = swap;
                            }
                        var p = new Vector3[used];
                        var n = new Vector3[used];
                        var c = new Vector2[used];
                        for (int i = 0; i < vertexCount; i++)
                        {
                            if (place[i] == 0) continue;
                            p[place[i] - 1] = points[i];
                            n[place[i] - 1] = normals[i];
                            c[place[i] - 1] = coords[i];
                        }
                        var mesh = new Mesh { name = $"{name} lighter {level + 1}" };
                        mesh.vertices = p;
                        mesh.normals = n;
                        mesh.uv = c;
                        mesh.triangles = list;
                        mesh.RecalculateBounds();
                        lighter[m * levels + level] = mesh;
                    }
                }
                if (reader.BaseStream.Position != reader.BaseStream.Length) throw Wrong("list", "bytes left over");
                return lighter;
            }
        }
    }
}
#endif
