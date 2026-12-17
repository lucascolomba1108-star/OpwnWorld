using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.SceneExport
{
    /// <summary>
    /// Walks the fake scene graph and writes what a renderer needs: geometry baked to world space and merged per
    /// material, materials, textures (PNG), world-space texts and lights. Also collects numbers and geometry
    /// problems (bad winding, NaNs, missing normals) so they can be fixed without opening the editor.
    /// </summary>
    public class Exporter
    {
        class Batch
        {
            public int material; public bool cast, receive;
            public readonly List<float> pos = new List<float>(), nrm = new List<float>(), uv = new List<float>();
            public readonly List<int> idx = new List<int>();
        }

        readonly string outDir;
        readonly Dictionary<string, int> materialIds = new Dictionary<string, int>();
        readonly List<Dictionary<string, object>> materials = new List<Dictionary<string, object>>();
        readonly Dictionary<long, int> textureIds = new Dictionary<long, int>();
        readonly List<Dictionary<string, object>> textures = new List<Dictionary<string, object>>();
        long textureBytes;
        readonly List<long> textureSizes = new List<long>();

        public Exporter(string outDir) { this.outDir = outDir; Directory.CreateDirectory(outDir); }

        public Dictionary<string, object> Export(string sceneName, IEnumerable<GameObject> roots, Dictionary<string, object> extra)
        {
            Shim.FlushDestroy();
            var batches = new Dictionary<string, Batch>();
            var texts = new List<object>();
            var lights = new List<object>();
            var triByCategory = new SortedDictionary<string, long>();
            var problems = new SortedDictionary<string, int>();
            var meshesSeen = new HashSet<int>();
            var checkedMeshes = new HashSet<int>();
            int renderers = 0, textCount = 0, drawCalls = 0, shadowDraws = 0;
            long tris = 0, shadowTris = 0;
            // Use the requested view, falling back to spawn only for whole-city exports.
            var focus = extra != null && extra.TryGetValue("focus", out var focalPoint) && focalPoint is float[] center && center.Length >= 3
                ? new Vector3(center[0], center[1], center[2])
                : extra != null && extra.TryGetValue("spawn", out var sp) && sp is float[] spa && spa.Length >= 2 ? new Vector3(spa[0], 0f, spa[1]) : (Vector3?)null;
            var views = new[] { new ViewCount { size = 9f }, new ViewCount { size = 16f } };
            // Geometry that exists but is not drawn now (closed interiors, night overlays): costs memory and build time.
            long hiddenTris = 0, meshBytes = 0;
            var hiddenMeshes = new HashSet<int>();
            var sceneTextures = new HashSet<int>();

            foreach (var root in roots)
            {
                if (root == null) continue;
                var all = new List<Renderer>();
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false)) all.Add(mr);
                foreach (var sr in root.GetComponentsInChildren<SkinnedMeshRenderer>(false)) all.Add(sr);
                foreach (var r in all)
                {
                    if (!r.enabled || r.forceRenderingOff) continue;
                    var skinned = r as SkinnedMeshRenderer;
                    var tm = skinned != null ? null : r.GetComponent<TextMesh>();
                    if (tm != null)
                    {
                        if (string.IsNullOrEmpty(tm.text)) continue;
                        textCount++;
                        var mat = r.sharedMaterial;
                        texts.Add(new Dictionary<string, object>
                        {
                            ["text"] = tm.text, ["m"] = Mat(r.transform.localToWorldMatrix), ["charSize"] = tm.characterSize, ["fontSize"] = tm.fontSize,
                            ["anchor"] = tm.anchor.ToString(), ["align"] = tm.alignment.ToString(), ["bold"] = tm.fontStyle == FontStyle.Bold || tm.fontStyle == FontStyle.BoldAndItalic,
                            ["color"] = Col(tm.color), ["depthTested"] = mat != null && mat.shader != null && mat.shader.name != "GUI/Text Shader",
                        });
                        continue;
                    }
                    var mf = skinned != null ? null : r.GetComponent<MeshFilter>();
                    var mesh = skinned != null ? skinned.sharedMesh : mf != null ? mf.sharedMesh : null;
                    if (mesh == null || mesh.vertexCount == 0) continue;
                    renderers++;
                    if (meshesSeen.Add(mesh.GetInstanceID())) meshBytes += MeshBytes(mesh);
                    int subCount = 0;
                    long rendererTris = 0;
                    foreach (var sub in mesh.RawSubMeshes) if (sub.Length > 0) { subCount++; rendererTris += sub.Length / 3; }
                    drawCalls += subCount;
                    if (r.shadowCastingMode != ShadowCastingMode.Off) { shadowDraws += subCount; shadowTris += rendererTris; }
                    if (checkedMeshes.Add(mesh.GetInstanceID())) CheckMesh(mesh, problems);

                    var l2w = r.transform.localToWorldMatrix;
                    var verts = mesh.RawVertices; var norms = mesh.RawNormals; var uvs = mesh.RawUv;
                    if (skinned != null)
                    {
                        // Bake the pose: world position = sum of weight * bone.localToWorld * bindpose * vertex.
                        var bw = mesh.RawBoneWeights; var bp = mesh.RawBindposes;
                        if (bw == null || bp == null || bw.Length != verts.Length) { Bump(problems, "skinned mesh without weights/bindposes: " + mesh.name); continue; }
                        var pal = new Matrix4x4[bp.Length];
                        bool badBone = false;
                        for (int i = 0; i < bp.Length; i++)
                        {
                            if (i >= skinned.bones.Length || skinned.bones[i] == null) { badBone = true; break; }
                            pal[i] = skinned.bones[i].localToWorldMatrix * bp[i];
                        }
                        if (badBone) { Bump(problems, "skinned renderer with missing bones: " + Path(r.transform)); continue; }
                        var sv = new Vector3[verts.Length]; var sn = new Vector3[verts.Length];
                        for (int i = 0; i < verts.Length; i++)
                        {
                            var w = bw[i];
                            float total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                            if (total < 0.999f || total > 1.001f) Bump(problems, "bone weights do not sum to 1 in mesh '" + mesh.name + "'");
                            Vector3 p = Vector3.zero, n = Vector3.zero;
                            Vector3 n0 = norms != null && i < norms.Length ? norms[i] : Vector3.up;
                            if (w.weight0 > 0f) { p += pal[w.boneIndex0].MultiplyPoint3x4(verts[i]) * w.weight0; n += pal[w.boneIndex0].MultiplyVector(n0) * w.weight0; }
                            if (w.weight1 > 0f) { p += pal[w.boneIndex1].MultiplyPoint3x4(verts[i]) * w.weight1; n += pal[w.boneIndex1].MultiplyVector(n0) * w.weight1; }
                            if (w.weight2 > 0f) { p += pal[w.boneIndex2].MultiplyPoint3x4(verts[i]) * w.weight2; n += pal[w.boneIndex2].MultiplyVector(n0) * w.weight2; }
                            if (w.weight3 > 0f) { p += pal[w.boneIndex3].MultiplyPoint3x4(verts[i]) * w.weight3; n += pal[w.boneIndex3].MultiplyVector(n0) * w.weight3; }
                            sv[i] = p; sn[i] = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                        }
                        verts = sv; norms = sn; l2w = Matrix4x4.identity;
                    }
                    if (focus.HasValue)
                    {
                        Vector3 bmin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), bmax = -bmin;
                        for (int i = 0; i < verts.Length; i++) { var wp = l2w.MultiplyPoint3x4(verts[i]); bmin = Vector3.Min(bmin, wp); bmax = Vector3.Max(bmax, wp); }
                        foreach (var v in views) v.Add(focus.Value, bmin, bmax, rendererTris, subCount);
                    }
                    bool flip = l2w.Determinant3x3 < 0f;
                    var normalMat = l2w.inverse.transpose;
                    var mats = r.sharedMaterials;
                    var subs = mesh.RawSubMeshes;
                    string category = Category(r.transform);
                    for (int s = 0; s < subs.Count; s++)
                    {
                        var indices = subs[s];
                        if (indices.Length == 0) continue;
                        var material = mats.Length == 0 ? null : mats[Math.Min(s, mats.Length - 1)];
                        if (material == null) { Bump(problems, "renderer without material: " + Path(r.transform)); continue; }
                        if (mesh.RawColors != null && material.shader.name == "Universal Render Pipeline/Lit")
                            Bump(problems, "vertex colours on a URP/Lit material are ignored by the shader (mesh '" + mesh.name + "')");
                        int matId = MaterialId(material, r.block);
                        if (materials[matId].TryGetValue("tex", out var texRef)) sceneTextures.Add((int)texRef);
                        if (materials[matId].TryGetValue("bump", out var bumpRef)) sceneTextures.Add((int)bumpRef);
                        bool cast = r.shadowCastingMode != ShadowCastingMode.Off;
                        string key = matId + (cast ? "c" : "-") + (r.receiveShadows ? "r" : "-");
                        if (!batches.TryGetValue(key, out var batch)) { batch = new Batch { material = matId, cast = cast, receive = r.receiveShadows }; batches[key] = batch; }

                        // Only the vertices this submesh uses are copied.
                        var remap = new Dictionary<int, int>();
                        for (int i = 0; i + 2 < indices.Length; i += 3)
                        {
                            int a = indices[i], b = indices[flip ? i + 2 : i + 1], c = indices[flip ? i + 1 : i + 2];
                            if (a >= verts.Length || b >= verts.Length || c >= verts.Length || a < 0 || b < 0 || c < 0) { Bump(problems, "index out of range in mesh '" + mesh.name + "'"); continue; }
                            batch.idx.Add(Vertex(a)); batch.idx.Add(Vertex(b)); batch.idx.Add(Vertex(c));
                        }
                        long t = indices.Length / 3;
                        tris += t;
                        triByCategory[category] = (triByCategory.TryGetValue(category, out var old) ? old : 0) + t;

                        int Vertex(int i)
                        {
                            if (remap.TryGetValue(i, out int o)) return o;
                            o = batch.pos.Count / 3;
                            var p = l2w.MultiplyPoint3x4(verts[i]);
                            var n = norms != null && i < norms.Length ? normalMat.MultiplyVector(norms[i]).normalized : Vector3.up;
                            batch.pos.Add(p.x); batch.pos.Add(p.y); batch.pos.Add(p.z);
                            batch.nrm.Add(n.x); batch.nrm.Add(n.y); batch.nrm.Add(n.z);
                            var u = uvs != null && i < uvs.Length ? uvs[i] : Vector2.zero;
                            batch.uv.Add(u.x); batch.uv.Add(u.y);
                            remap[i] = o;
                            return o;
                        }
                    }
                }

                foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var hr = f.GetComponent<MeshRenderer>();
                    if (hr == null || f.sharedMesh == null || f.GetComponent<TextMesh>() != null) continue;
                    if (hr.enabled && !hr.forceRenderingOff && f.gameObject.activeInHierarchy) continue;
                    if (!hiddenMeshes.Add(f.sharedMesh.GetInstanceID()) || meshesSeen.Contains(f.sharedMesh.GetInstanceID())) continue;
                    foreach (var sub in f.sharedMesh.RawSubMeshes) hiddenTris += sub.Length / 3;
                    meshBytes += MeshBytes(f.sharedMesh);
                }

                foreach (var l in root.GetComponentsInChildren<Light>(false))
                {
                    if (!l.enabled) continue;
                    lights.Add(new Dictionary<string, object>
                    {
                        ["type"] = l.type.ToString(), ["color"] = Col(l.color), ["intensity"] = l.intensity, ["range"] = l.range, ["spotAngle"] = l.spotAngle,
                        ["pos"] = Vec(l.transform.position), ["dir"] = Vec(l.transform.forward), ["path"] = Path(l.transform),
                    });
                }
            }

            // Binary payload: every buffer back to back, 4-byte aligned by construction (floats and uint32 only).
            string binName = sceneName + ".bin";
            var batchList = new List<object>();
            using (var bin = new BinaryWriter(File.Create(System.IO.Path.Combine(outDir, binName))))
            {
                foreach (var b in batches.Values)
                {
                    if (b.idx.Count == 0) continue;
                    var entry = new Dictionary<string, object> { ["material"] = b.material, ["cast"] = b.cast, ["receive"] = b.receive, ["vertices"] = b.pos.Count / 3, ["triangles"] = b.idx.Count / 3 };
                    entry["pos"] = WriteFloats(bin, b.pos);
                    entry["nrm"] = WriteFloats(bin, b.nrm);
                    entry["uv"] = WriteFloats(bin, b.uv);
                    long off = bin.BaseStream.Position;
                    foreach (int i in b.idx) bin.Write((uint)i);
                    entry["idx"] = new[] { off, (long)b.idx.Count };
                    batchList.Add(entry);
                }
            }

            var stats = new Dictionary<string, object>
            {
                ["triangles"] = tris, ["renderers"] = renderers, ["uniqueMeshes"] = meshesSeen.Count, ["batches"] = batchList.Count,
                ["materials"] = materials.Count, ["textures"] = textures.Count, ["textureBytes"] = textureBytes, ["texts"] = textCount, ["lights"] = lights.Count,
                ["trianglesByCategory"] = triByCategory, ["problems"] = problems,
                ["drawCalls"] = drawCalls, ["shadowDrawCalls"] = shadowDraws, ["shadowTriangles"] = shadowTris,
                ["hiddenTriangles"] = hiddenTris, ["meshBytes"] = meshBytes,
                ["sceneTextures"] = sceneTextures.Count, ["sceneTextureBytes"] = SumSizes(sceneTextures),
            };
            if (focus.HasValue)
                foreach (var v in views) { stats["viewTriangles" + v.size] = v.tris; stats["viewDrawCalls" + v.size] = v.draws; }
            var scene = new Dictionary<string, object>
            {
                ["name"] = sceneName, ["bin"] = binName, ["materials"] = materials, ["textures"] = textures, ["batches"] = batchList,
                ["texts"] = texts, ["lights"] = lights, ["stats"] = stats,
            };
            if (extra != null) foreach (var kv in extra) scene[kv.Key] = kv.Value;
            File.WriteAllText(System.IO.Path.Combine(outDir, sceneName + ".json"), JsonSerializer.Serialize(scene));
            return stats;
        }

        /// <summary>Renderers whose bounds touch an orthographic portrait view (pitch 50, yaw 45) around a ground point.</summary>
        sealed class ViewCount
        {
            public float size;
            public long tris;
            public int draws;
            static readonly Vector3 Right = Quaternion.Euler(50f, 45f, 0f) * Vector3.right, Up = Quaternion.Euler(50f, 45f, 0f) * Vector3.up;

            public void Add(Vector3 focus, Vector3 min, Vector3 max, long t, int d)
            {
                float halfH = size, halfW = size * 0.5f;
                float rMin = float.MaxValue, rMax = float.MinValue, uMin = float.MaxValue, uMax = float.MinValue;
                for (int c = 0; c < 8; c++)
                {
                    var p = new Vector3((c & 1) != 0 ? max.x : min.x, (c & 2) != 0 ? max.y : min.y, (c & 4) != 0 ? max.z : min.z) - focus;
                    float r = Vector3.Dot(p, Right), u = Vector3.Dot(p, Up);
                    rMin = Math.Min(rMin, r); rMax = Math.Max(rMax, r); uMin = Math.Min(uMin, u); uMax = Math.Max(uMax, u);
                }
                if (rMax < -halfW || rMin > halfW || uMax < -halfH || uMin > halfH) return;
                tris += t;
                draws += d;
            }
        }

        long SumSizes(HashSet<int> ids)
        {
            long sum = 0;
            foreach (int id in ids) sum += textureSizes[id];
            return sum;
        }

        /// <summary>GPU size of a mesh as Unity lays it out here: position, normal and uv (plus skin weights), 16- or 32-bit indices.</summary>
        static long MeshBytes(Mesh mesh)
        {
            long stride = 12 + (mesh.RawNormals != null ? 12 : 0) + (mesh.RawUv != null ? 8 : 0) + (mesh.RawColors != null ? 16 : 0) + (mesh.RawBoneWeights != null ? 32 : 0);
            long indices = 0;
            foreach (var sub in mesh.RawSubMeshes) indices += sub.Length;
            return mesh.vertexCount * stride + indices * (mesh.indexFormat == IndexFormat.UInt32 ? 4 : 2);
        }

        static long[] WriteFloats(BinaryWriter bin, List<float> data)
        {
            long off = bin.BaseStream.Position;
            foreach (float f in data) bin.Write(f);
            return new[] { off, (long)data.Count };
        }

        // ------------------------------------------------------------------ checks

        static void Bump(SortedDictionary<string, int> problems, string key) { problems[key] = (problems.TryGetValue(key, out int n) ? n : 0) + 1; }

        static void CheckMesh(Mesh mesh, SortedDictionary<string, int> problems)
        {
            var v = mesh.RawVertices; var n = mesh.RawNormals;
            string label = "mesh '" + mesh.name + "'";
            for (int i = 0; i < v.Length; i++)
                if (float.IsNaN(v[i].x) || float.IsNaN(v[i].y) || float.IsNaN(v[i].z) || float.IsInfinity(v[i].x) || float.IsInfinity(v[i].y) || float.IsInfinity(v[i].z))
                { Bump(problems, "NaN/Infinity vertex in " + label); break; }
            if (n == null) { Bump(problems, "no normals in " + label); return; }
            if (n.Length != v.Length) { Bump(problems, "normal count != vertex count in " + label); return; }
            if (mesh.RawUv != null && mesh.RawUv.Length != v.Length) Bump(problems, "uv count != vertex count in " + label);
            if (v.Length > 65535 && mesh.indexFormat == IndexFormat.UInt16) Bump(problems, "more than 65535 vertices with 16-bit indices in " + label);
            int inverted = 0, total = 0, degenerate = 0, zeroNormals = 0;
            for (int i = 0; i < n.Length; i++) if (n[i].sqrMagnitude < 0.25f || float.IsNaN(n[i].x)) zeroNormals++;
            foreach (var sub in mesh.RawSubMeshes)
                for (int i = 0; i + 2 < sub.Length; i += 3)
                {
                    int a = sub[i], b = sub[i + 1], c = sub[i + 2];
                    if (a < 0 || b < 0 || c < 0 || a >= v.Length || b >= v.Length || c >= v.Length) continue;
                    var face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);   // points outwards for clockwise triangles
                    total++;
                    if (face.sqrMagnitude < 1e-16f) { degenerate++; continue; }
                    if (Vector3.Dot(face, n[a] + n[b] + n[c]) < 0f) inverted++;
                }
            if (zeroNormals > 0) Bump(problems, zeroNormals + " zero/short normals in " + label);
            if (total > 0 && inverted * 50 > total) Bump(problems, inverted + "/" + total + " triangles wound against their normals in " + label);
            if (total > 0 && degenerate * 5 > total) Bump(problems, degenerate + "/" + total + " degenerate triangles in " + label);
        }

        // ------------------------------------------------------------------ materials and textures

        int MaterialId(Material m, MaterialPropertyBlock block)
        {
            string key = m.GetInstanceID().ToString();
            Color baseColor = m.shader.ShimHasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.GetColor("_Color");
            if (block != null)
            {
                if (block.colors.TryGetValue("_BaseColor", out var bc) || block.colors.TryGetValue("_Color", out bc)) { baseColor = bc; key += "/" + ColorUtility.ToHtmlStringRGBA(bc); }
            }
            string texProp = m.shader.ShimHasProperty("_BaseMap") && m.textures.ContainsKey("_BaseMap") ? "_BaseMap" : "_MainTex";
            var tex = m.GetTexture(texProp) as Texture2D;
            if (tex != null) key += "/t" + tex.version;
            if (materialIds.TryGetValue(key, out int id)) return id;
            id = materials.Count;
            materialIds[key] = id;
            string shader = m.shader.name;
            bool urp = shader.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal);
            bool unlit = !urp || shader.EndsWith("Unlit", StringComparison.Ordinal);
            bool transparent = shader == "Sprites/Default" || shader == "UI/Default" || shader == "Unlit/Transparent" || m.GetFloat("_Surface") > 0.5f || m.renderQueue >= 3000;
            var d = new Dictionary<string, object>
            {
                ["name"] = m.name, ["shader"] = shader, ["color"] = Col(baseColor), ["unlit"] = unlit, ["transparent"] = transparent,
                ["smoothness"] = urp ? m.GetFloat("_Smoothness") : 0f, ["metallic"] = urp ? m.GetFloat("_Metallic") : 0f,
                ["cull"] = m.floats.TryGetValue("_Cull", out float cull) ? (int)cull : 2,
                ["alphaClip"] = m.GetFloat("_AlphaClip") > 0.5f || m.IsKeywordEnabled("_ALPHATEST_ON") ? m.GetFloat("_Cutoff") : -1f,
            };
            if (tex != null)
            {
                d["tex"] = TextureId(tex);
                var so = m.scaleOffsets.TryGetValue(texProp, out var st) ? st : new Vector4(1, 1, 0, 0);
                d["texST"] = new[] { so.x, so.y, so.z, so.w };
            }
            if (urp && m.IsKeywordEnabled("_EMISSION") && m.colors.TryGetValue("_EmissionColor", out var em) && em.maxColorComponent > 0.001f) d["emission"] = Col(em);
            if (urp && m.GetTexture("_BumpMap") is Texture2D bump && m.IsKeywordEnabled("_NORMALMAP")) { d["bump"] = TextureId(bump); d["bumpScale"] = m.floats.TryGetValue("_BumpScale", out float bs) ? bs : 1f; }
            materials.Add(d);
            return id;
        }

        int TextureId(Texture2D t)
        {
            // Keyed by content version too: the character palette keeps gaining rows between scenes.
            long key = ((long)t.GetInstanceID() << 32) | (uint)t.version;
            if (textureIds.TryGetValue(key, out int id)) return id;
            id = textures.Count;
            textureIds[key] = id;
            // Separate exports share a preview directory. IDs restart at zero
            // in each process, so use the PNG contents as the on-disk key.
            byte[] png=Png.Encode(t.width,t.height,t.pixels);
            string file="tex_"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png))+".png";
            File.WriteAllBytes(System.IO.Path.Combine(outDir,file),png);
            long bytes = (long)t.width * t.height * 4 * (t.mipChain ? 4 : 3) / 3;
            textureBytes += bytes;
            textureSizes.Add(bytes);
            textures.Add(new Dictionary<string, object>
            {
                ["name"] = t.name, ["file"] = file, ["w"] = t.width, ["h"] = t.height, ["wrap"] = t.wrapMode.ToString(), ["filter"] = t.filterMode.ToString(),
                ["mips"] = t.mipChain, ["linear"] = t.linear, ["aniso"] = t.anisoLevel,
            });
            return id;
        }

        // ------------------------------------------------------------------ helpers

        static string Category(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent) parts.Add(p.gameObject.name);
            parts.Reverse();
            int take = Math.Min(parts.Count - 1, 3);
            return take <= 0 ? parts[0] : string.Join("/", parts.GetRange(0, take));
        }

        static string Path(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent) parts.Add(p.gameObject.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static float[] Mat(Matrix4x4 m)
        {
            var a = new float[16];
            for (int i = 0; i < 16; i++) a[i] = m[i];   // column-major, as three.js expects
            return a;
        }
        static float[] Col(Color c) => new[] { c.r, c.g, c.b, c.a };
        static float[] Vec(Vector3 v) => new[] { v.x, v.y, v.z };
    }

    /// <summary>Tiny PNG writer (RGBA8). Rows are flipped: texture row 0 is the bottom row, PNG row 0 the top.</summary>
    static class Png
    {
        static readonly uint[] Table = BuildTable();
        static uint[] BuildTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[n] = c; }
            return t;
        }

        public static byte[] Encode(int w, int h, Color32[] px)
        {
            var raw = new byte[(w * 4 + 1) * h];
            int o = 0;
            for (int y = h - 1; y >= 0; y--)
            {
                raw[o++] = 0;
                for (int x = 0; x < w; x++) { var c = px[y * w + x]; raw[o++] = c.r; raw[o++] = c.g; raw[o++] = c.b; raw[o++] = c.a; }
            }
            using var ms = new MemoryStream();
            ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var ihdr = new byte[13];
            WriteBE(ihdr, 0, (uint)w); WriteBE(ihdr, 4, (uint)h);
            ihdr[8] = 8; ihdr[9] = 6;
            Chunk(ms, "IHDR", ihdr);
            using (var z = new MemoryStream())
            {
                using (var zs = new ZLibStream(z, CompressionLevel.Fastest, true)) zs.Write(raw, 0, raw.Length);
                Chunk(ms, "IDAT", z.ToArray());
            }
            Chunk(ms, "IEND", new byte[0]);
            return ms.ToArray();
        }

        static void WriteBE(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

        static void Chunk(Stream s, string type, byte[] data)
        {
            var len = new byte[4]; WriteBE(len, 0, (uint)data.Length); s.Write(len);
            var tb = System.Text.Encoding.ASCII.GetBytes(type);
            s.Write(tb); s.Write(data);
            uint crc = 0xFFFFFFFF;
            foreach (byte b in tb) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            foreach (byte b in data) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            crc ^= 0xFFFFFFFF;
            var cb = new byte[4]; WriteBE(cb, 0, crc); s.Write(cb);
        }
    }
}
