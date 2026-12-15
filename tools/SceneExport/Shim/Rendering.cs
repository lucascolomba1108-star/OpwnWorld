// Minimal stand-in for the UnityEngine rendering types (Mesh, Material, Texture2D, renderers, lights, colliders).
// They only hold data: tools/SceneExport reads them back and writes the scene for the browser preview.
using System;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
    public enum IndexFormat { UInt16, UInt32 }
    public enum CullMode { Off, Front, Back }
    public enum BlendMode { Zero, One, DstColor, SrcColor, OneMinusDstColor, SrcAlpha, OneMinusSrcColor, DstAlpha, OneMinusDstAlpha, SrcAlphaSaturate, OneMinusSrcAlpha }
    public enum CompareFunction { Disabled, Never, Less, Equal, LessEqual, Greater, NotEqual, GreaterEqual, Always }
    public enum LightProbeUsage { Off, BlendProbes, UseProxyVolume, CustomProvided }
    public enum ReflectionProbeUsage { Off, BlendProbes, BlendProbesAndSkybox, Simple }
    public enum AmbientMode { Skybox = 0, Trilight = 1, Flat = 3, Custom = 4 }
    public enum RenderQueue { Background = 1000, Geometry = 2000, AlphaTest = 2450, GeometryLast = 2500, Transparent = 3000, Overlay = 4000 }

    public class RenderPipelineAsset : ScriptableObject { }

    public static class GraphicsSettings
    {
        // The game targets URP: pretend a pipeline asset is active so URP shaders are picked.
        static readonly RenderPipelineAsset Asset = new RenderPipelineAsset { name = "ShimURP" };
        public static RenderPipelineAsset currentRenderPipeline => Asset;
        public static RenderPipelineAsset defaultRenderPipeline { get => Asset; set { } }
        public static RenderPipelineAsset renderPipelineAsset { get => Asset; set { } }
    }
}

namespace UnityEngine
{
    public enum TextureFormat { Alpha8 = 1, RGB24 = 3, RGBA32 = 4, ARGB32 = 5, R8 = 63, RGBAHalf = 17, RGBAFloat = 20 }
    public enum TextureWrapMode { Repeat, Clamp, Mirror, MirrorOnce }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum TextAlignment { Left, Center, Right }
    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum LightType { Spot, Directional, Point, Area }
    public enum LightShadows { None, Hard, Soft }
    public enum LightRenderMode { Auto, ForcePixel, ForceVertex }
    public enum MeshTopology { Triangles = 0, Quads = 2, Lines = 3, LineStrip = 4, Points = 5 }
    public enum ShadowQuality { Disable, HardOnly, All }
    public enum ColorSpace { Uninitialized = -1, Gamma, Linear }
    [Flags] public enum MaterialGlobalIlluminationFlags { None = 0, RealtimeEmissive = 1, BakedEmissive = 2, EmissiveIsBlack = 4 }

    public struct CombineInstance
    {
        public Mesh mesh;
        public int subMeshIndex;
        public Matrix4x4 transform;
    }

    public static class ColorUtility
    {
        public static string ToHtmlStringRGB(Color c) { Color32 k = c; return k.r.ToString("X2") + k.g.ToString("X2") + k.b.ToString("X2"); }
        public static string ToHtmlStringRGBA(Color c) { Color32 k = c; return ToHtmlStringRGB(c) + k.a.ToString("X2"); }
        public static bool TryParseHtmlString(string s, out Color color)
        {
            color = Color.white;
            if (string.IsNullOrEmpty(s)) return false;
            if (s[0] == '#') s = s.Substring(1);
            if (s.Length != 6 && s.Length != 8) return false;
            try
            {
                byte r = Convert.ToByte(s.Substring(0, 2), 16), g = Convert.ToByte(s.Substring(2, 2), 16), b = Convert.ToByte(s.Substring(4, 2), 16);
                byte a = s.Length == 8 ? Convert.ToByte(s.Substring(6, 2), 16) : (byte)255;
                color = new Color32(r, g, b, a);
                return true;
            }
            catch { return false; }
        }
    }

    public static class QualitySettings
    {
        public static int vSyncCount, antiAliasing, pixelLightCount = 4, shadowCascades = 1, globalTextureMipmapLimit, masterTextureLimit;
        public static float shadowDistance = 50f, lodBias = 1f;
        public static ShadowQuality shadows = ShadowQuality.All;
        public static ColorSpace activeColorSpace => ColorSpace.Linear;
        public static int GetQualityLevel() => 0;
        public static void SetQualityLevel(int i) { }
        public static void SetQualityLevel(int i, bool applyExpensiveChanges) { }
        public static string[] names => new[] { "Mobile" };
    }

    public static class RenderSettings
    {
        public static AmbientMode ambientMode = AmbientMode.Trilight;
        public static Color ambientSkyColor = Color.white, ambientEquatorColor = Color.gray, ambientGroundColor = Color.gray, ambientLight = Color.gray;
        public static float ambientIntensity = 1f, fogDensity, fogStartDistance, fogEndDistance, reflectionIntensity = 1f;
        public static bool fog;
        public static Color fogColor = Color.gray;
        public static Material skybox;
        public static Light sun;
    }

    public static class StaticBatchingUtility
    {
        public static int Calls;
        public static void Combine(GameObject root) { Calls++; }
        public static void Combine(GameObject[] objects, GameObject root) { Calls++; }
    }

    // ------------------------------------------------------------------ shaders, textures, materials

    public sealed class Shader : Object
    {
        static readonly Dictionary<string, int> Ids = new Dictionary<string, int>();
        static readonly List<string> Names = new List<string>();
        static readonly Dictionary<string, Shader> Cache = new Dictionary<string, Shader>();
        static readonly HashSet<string> Known = new HashSet<string>
        {
            "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Particles/Unlit", "Sprites/Default", "GUI/Text Shader", "UI/Default", "Unlit/Color", "Unlit/Texture", "Unlit/Transparent",
        };
        static readonly string[] LitProps =
        {
            "_BaseColor", "_BaseMap", "_Color", "_MainTex", "_Smoothness", "_Metallic", "_EmissionColor", "_EmissionMap", "_BumpMap", "_BumpScale",
            "_OcclusionStrength", "_OcclusionMap", "_Cull", "_Surface", "_Blend", "_SrcBlend", "_DstBlend", "_ZWrite", "_AlphaClip", "_Cutoff",
            "_SpecularHighlights", "_EnvironmentReflections", "_ReceiveShadows", "_WorkflowMode", "_QueueOffset",
        };

        public bool isSupported = true;
        public int renderQueue = 2000;

        public static int PropertyToID(string name)
        {
            if (Ids.TryGetValue(name, out int id)) return id;
            id = Names.Count; Names.Add(name); Ids[name] = id;
            return id;
        }
        internal static string PropertyName(int id) => id >= 0 && id < Names.Count ? Names[id] : "?";

        public static Shader Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (Cache.TryGetValue(name, out var s)) return s;
            if (!Known.Contains(name))
            {
                // "Standard", "Diffuse"... exist in the editor but are not what a URP mobile build should end up using.
                Shim.WarnOnce("Shader.Find(\"" + name + "\") returned null in the exporter shim");
                return null;
            }
            s = new Shader { name = name };
            Cache[name] = s;
            return s;
        }

        internal static Shader ShimLoadFromResources(string path)
        {
            string file = System.IO.Path.Combine(Shim.ResourcesRoot, path + ".shader");
            if (!System.IO.File.Exists(file)) return null;
            string text = System.IO.File.ReadAllText(file);
            int a = text.IndexOf("Shader \"", StringComparison.Ordinal);
            string name = path;
            if (a >= 0) { int b = text.IndexOf('"', a + 8); if (b > a) name = text.Substring(a + 8, b - a - 8); }
            if (!Cache.TryGetValue(name, out var s)) { s = new Shader { name = name }; Cache[name] = s; }
            return s;
        }

        internal bool ShimHasProperty(string prop)
        {
            if (name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal))
            {
                if (name.EndsWith("Unlit", StringComparison.Ordinal))
                    return prop == "_BaseColor" || prop == "_BaseMap" || prop == "_Color" || prop == "_MainTex" || prop == "_Cull" || prop == "_Surface" || prop == "_Blend" || prop == "_Cutoff" || prop == "_AlphaClip" || prop == "_SrcBlend" || prop == "_DstBlend" || prop == "_ZWrite";
                return Array.IndexOf(LitProps, prop) >= 0;
            }
            if (name == "Sprites/Default" || name == "GUI/Text Shader" || name == "UI/Default" || name.StartsWith("Unlit/", StringComparison.Ordinal))
                return prop == "_Color" || prop == "_MainTex";
            return true; // project shaders: assume the property exists
        }

        public static void EnableKeyword(string k) { }
        public static void DisableKeyword(string k) { }
        public static void SetGlobalColor(string n, Color c) { }
        public static void SetGlobalColor(int n, Color c) { }
        public static void SetGlobalFloat(string n, float f) { }
        public static void SetGlobalFloat(int n, float f) { }
        public static void SetGlobalVector(string n, Vector4 v) { }
        public static void SetGlobalVector(int n, Vector4 v) { }
        public static void SetGlobalTexture(string n, Texture t) { }
        public static void SetGlobalTexture(int n, Texture t) { }
    }

    public class Texture : Object
    {
        public TextureWrapMode wrapMode = TextureWrapMode.Repeat;
        public TextureWrapMode wrapModeU { get => wrapMode; set => wrapMode = value; }
        public TextureWrapMode wrapModeV { get => wrapMode; set => wrapMode = value; }
        public FilterMode filterMode = FilterMode.Bilinear;
        public int anisoLevel = 1;
        public float mipMapBias;
        public virtual int width { get; set; }
        public virtual int height { get; set; }
        public Vector2 texelSize => new Vector2(1f / Mathf.Max(1, width), 1f / Mathf.Max(1, height));
    }

    public sealed class Texture2D : Texture
    {
        internal Color32[] pixels;
        public readonly TextureFormat format;
        public readonly bool mipChain;
        public readonly bool linear;
        public bool isReadable = true;
        internal int version;

        public Texture2D(int width, int height) : this(width, height, TextureFormat.RGBA32, true, false) { }
        public Texture2D(int width, int height, TextureFormat format, bool mipChain) : this(width, height, format, mipChain, false) { }
        public Texture2D(int width, int height, TextureFormat format, bool mipChain, bool linear)
        {
            this.width = Mathf.Max(1, width); this.height = Mathf.Max(1, height);
            this.format = format; this.mipChain = mipChain; this.linear = linear;
            pixels = new Color32[this.width * this.height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(205, 205, 205, 205);
        }

        static Texture2D white, black, gray;
        public static Texture2D whiteTexture => white ?? (white = Solid("white", new Color32(255, 255, 255, 255)));
        public static Texture2D blackTexture => black ?? (black = Solid("black", new Color32(0, 0, 0, 255)));
        public static Texture2D grayTexture => gray ?? (gray = Solid("gray", new Color32(128, 128, 128, 255)));
        static Texture2D Solid(string n, Color32 c)
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = n };
            for (int i = 0; i < t.pixels.Length; i++) t.pixels[i] = c;
            return t;
        }

        public void SetPixel(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < width && y < height) pixels[y * width + x] = c; }
        public Color GetPixel(int x, int y) => pixels[Mathf.Clamp(y, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1)];
        public Color GetPixelBilinear(float u, float v)
        {
            float fx = Mathf.Repeat(u, 1f) * width - 0.5f, fy = Mathf.Repeat(v, 1f) * height - 0.5f;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            Color a = Wrapped(x0, y0), b = Wrapped(x0 + 1, y0), c = Wrapped(x0, y0 + 1), d = Wrapped(x0 + 1, y0 + 1);
            return Color.LerpUnclamped(Color.LerpUnclamped(a, b, tx), Color.LerpUnclamped(c, d, tx), ty);
        }
        Color Wrapped(int x, int y) => pixels[((y % height + height) % height) * width + ((x % width + width) % width)];
        public void SetPixels(Color[] colors) { Check(colors.Length); for (int i = 0; i < colors.Length; i++) pixels[i] = colors[i]; }
        public void SetPixels(Color[] colors, int mip) { if (mip == 0) SetPixels(colors); }
        public void SetPixels(int x, int y, int w, int h, Color[] colors)
        {
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) SetPixel(x + i, y + j, colors[j * w + i]);
        }
        public void SetPixels32(Color32[] colors) { Check(colors.Length); Array.Copy(colors, pixels, colors.Length); }
        public void SetPixels32(Color32[] colors, int mip) { if (mip == 0) SetPixels32(colors); }
        public void SetPixels32(int x, int y, int w, int h, Color32[] colors)
        {
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) SetPixel(x + i, y + j, colors[j * w + i]);
        }
        void Check(int n) { if (n != pixels.Length) throw new ArgumentException("Texture2D.SetPixels: array has " + n + " entries, texture needs " + pixels.Length); }
        public Color[] GetPixels() { var r = new Color[pixels.Length]; for (int i = 0; i < r.Length; i++) r[i] = pixels[i]; return r; }
        public Color32[] GetPixels32() => (Color32[])pixels.Clone();
        public void Apply() { version++; }
        public void Apply(bool updateMipmaps) { version++; }
        public void Apply(bool updateMipmaps, bool makeNoLongerReadable) { version++; if (makeNoLongerReadable) isReadable = false; }
        public void Compress(bool highQuality) { }
        public bool Reinitialize(int w, int h) { width = w; height = h; pixels = new Color32[w * h]; return true; }
    }

    public sealed class Material : Object
    {
        public Shader shader;
        internal readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
        internal readonly Dictionary<string, float> floats = new Dictionary<string, float>();
        internal readonly Dictionary<string, Texture> textures = new Dictionary<string, Texture>();
        internal readonly Dictionary<string, Vector4> scaleOffsets = new Dictionary<string, Vector4>();
        internal readonly HashSet<string> keywords = new HashSet<string>();
        internal readonly Dictionary<string, string> tags = new Dictionary<string, string>();
        public int renderQueue = -1;
        public bool enableInstancing;
        public bool doubleSidedGI;
        public MaterialGlobalIlluminationFlags globalIlluminationFlags;

        public Material(Shader shader)
        {
            if (shader == null) throw new ArgumentNullException(nameof(shader), "new Material(null shader)");
            this.shader = shader;
            name = shader.name;
            if (shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal))
            {
                colors["_BaseColor"] = Color.white; colors["_Color"] = Color.white;
                floats["_Smoothness"] = 0.5f; floats["_Metallic"] = 0f;
            }
            else colors["_Color"] = Color.white;
        }

        public Material(Material source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source), "new Material(null material)");
            shader = source.shader;
            name = source.name;
            CopyPropertiesFromMaterial(source);
        }

        public void CopyPropertiesFromMaterial(Material m)
        {
            colors.Clear(); floats.Clear(); textures.Clear(); scaleOffsets.Clear(); keywords.Clear();
            foreach (var kv in m.colors) colors[kv.Key] = kv.Value;
            foreach (var kv in m.floats) floats[kv.Key] = kv.Value;
            foreach (var kv in m.textures) textures[kv.Key] = kv.Value;
            foreach (var kv in m.scaleOffsets) scaleOffsets[kv.Key] = kv.Value;
            foreach (var k in m.keywords) keywords.Add(k);
            renderQueue = m.renderQueue; enableInstancing = m.enableInstancing;
        }

        string MainColorName => shader.ShimHasProperty("_BaseColor") ? "_BaseColor" : "_Color";
        string MainTexName => shader.ShimHasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";

        public Color color { get => GetColor(MainColorName); set => SetColor(MainColorName, value); }
        public Texture mainTexture { get => GetTexture(MainTexName); set => SetTexture(MainTexName, value); }
        public Vector2 mainTextureScale { get => GetTextureScale(MainTexName); set => SetTextureScale(MainTexName, value); }
        public Vector2 mainTextureOffset { get => GetTextureOffset(MainTexName); set => SetTextureOffset(MainTexName, value); }

        public bool HasProperty(string n) => shader.ShimHasProperty(n);
        public bool HasProperty(int id) => HasProperty(Shader.PropertyName(id));
        public bool HasColor(string n) => HasProperty(n);
        public bool HasFloat(string n) => HasProperty(n);
        public bool HasTexture(string n) => HasProperty(n);

        public void SetColor(string n, Color c) { colors[n] = c; }
        public void SetColor(int id, Color c) => SetColor(Shader.PropertyName(id), c);
        public Color GetColor(string n) => colors.TryGetValue(n, out var c) ? c : Color.white;
        public Color GetColor(int id) => GetColor(Shader.PropertyName(id));
        public void SetVector(string n, Vector4 v) { colors[n] = v; }
        public void SetVector(int id, Vector4 v) => SetVector(Shader.PropertyName(id), v);
        public Vector4 GetVector(string n) => GetColor(n);
        public void SetFloat(string n, float f) { floats[n] = f; }
        public void SetFloat(int id, float f) => SetFloat(Shader.PropertyName(id), f);
        public float GetFloat(string n) => floats.TryGetValue(n, out var f) ? f : 0f;
        public float GetFloat(int id) => GetFloat(Shader.PropertyName(id));
        public void SetInt(string n, int v) { floats[n] = v; }
        public void SetInt(int id, int v) => SetInt(Shader.PropertyName(id), v);
        public void SetInteger(string n, int v) { floats[n] = v; }
        public int GetInt(string n) => (int)GetFloat(n);
        public void SetTexture(string n, Texture t) { if (t == null) textures.Remove(n); else textures[n] = t; }
        public void SetTexture(int id, Texture t) => SetTexture(Shader.PropertyName(id), t);
        public Texture GetTexture(string n) => textures.TryGetValue(n, out var t) ? t : null;
        public Texture GetTexture(int id) => GetTexture(Shader.PropertyName(id));
        Vector4 ScaleOffset(string n) => scaleOffsets.TryGetValue(n, out var v) ? v : new Vector4(1, 1, 0, 0);
        public void SetTextureScale(string n, Vector2 s) { var v = ScaleOffset(n); scaleOffsets[n] = new Vector4(s.x, s.y, v.z, v.w); }
        public void SetTextureScale(int id, Vector2 s) => SetTextureScale(Shader.PropertyName(id), s);
        public void SetTextureOffset(string n, Vector2 o) { var v = ScaleOffset(n); scaleOffsets[n] = new Vector4(v.x, v.y, o.x, o.y); }
        public void SetTextureOffset(int id, Vector2 o) => SetTextureOffset(Shader.PropertyName(id), o);
        public Vector2 GetTextureScale(string n) { var v = ScaleOffset(n); return new Vector2(v.x, v.y); }
        public Vector2 GetTextureOffset(string n) { var v = ScaleOffset(n); return new Vector2(v.z, v.w); }
        public void EnableKeyword(string k) { keywords.Add(k); }
        public void DisableKeyword(string k) { keywords.Remove(k); }
        public bool IsKeywordEnabled(string k) => keywords.Contains(k);
        public void SetOverrideTag(string tag, string val) { tags[tag] = val; }
        public string GetTag(string tag, bool searchFallbacks) => tags.TryGetValue(tag, out var v) ? v : "";
        public void SetShaderPassEnabled(string pass, bool enabled) { }
        public void SetPass(int pass) { }
    }

    public sealed class MaterialPropertyBlock
    {
        internal readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
        internal readonly Dictionary<string, float> floats = new Dictionary<string, float>();
        internal readonly Dictionary<string, Texture> textures = new Dictionary<string, Texture>();
        public bool isEmpty => colors.Count == 0 && floats.Count == 0 && textures.Count == 0;
        public void Clear() { colors.Clear(); floats.Clear(); textures.Clear(); }
        public void SetColor(string n, Color c) { colors[n] = c; }
        public void SetColor(int id, Color c) => SetColor(Shader.PropertyName(id), c);
        public void SetVector(string n, Vector4 v) { colors[n] = v; }
        public void SetVector(int id, Vector4 v) => SetVector(Shader.PropertyName(id), v);
        public void SetFloat(string n, float f) { floats[n] = f; }
        public void SetFloat(int id, float f) => SetFloat(Shader.PropertyName(id), f);
        public void SetTexture(string n, Texture t) { textures[n] = t; }
        public void SetTexture(int id, Texture t) => SetTexture(Shader.PropertyName(id), t);
        public Color GetColor(string n) => colors.TryGetValue(n, out var c) ? c : Color.clear;
        public float GetFloat(string n) => floats.TryGetValue(n, out var f) ? f : 0f;
        internal MaterialPropertyBlock ShimCopy()
        {
            var b = new MaterialPropertyBlock();
            foreach (var kv in colors) b.colors[kv.Key] = kv.Value;
            foreach (var kv in floats) b.floats[kv.Key] = kv.Value;
            foreach (var kv in textures) b.textures[kv.Key] = kv.Value;
            return b;
        }
    }

    // ------------------------------------------------------------------ mesh

    public sealed class Mesh : Object
    {
        Vector3[] verts = new Vector3[0];
        Vector3[] norms;
        Vector4[] tans;
        Color[] cols;
        readonly Vector2[][] uvs = new Vector2[8][];
        List<int[]> subs = new List<int[]> { new int[0] };
        public IndexFormat indexFormat = IndexFormat.UInt16;
        public Bounds bounds;
        public bool isReadable = true;
        BoneWeight[] weights;
        Matrix4x4[] binds;
        public BoneWeight[] boneWeights { get => weights != null ? (BoneWeight[])weights.Clone() : new BoneWeight[0]; set => weights = Copy(value); }
        public Matrix4x4[] bindposes { get => binds != null ? (Matrix4x4[])binds.Clone() : new Matrix4x4[0]; set => binds = Copy(value); }
        internal BoneWeight[] RawBoneWeights => weights;
        internal Matrix4x4[] RawBindposes => binds;

        public int vertexCount => verts.Length;
        public int subMeshCount
        {
            get => subs.Count;
            set { while (subs.Count < value) subs.Add(new int[0]); while (subs.Count > Mathf.Max(1, value)) subs.RemoveAt(subs.Count - 1); }
        }

        public Vector3[] vertices { get => (Vector3[])verts.Clone(); set { verts = value != null ? (Vector3[])value.Clone() : new Vector3[0]; RecalculateBounds(); } }
        public Vector3[] normals { get => norms != null ? (Vector3[])norms.Clone() : new Vector3[0]; set => norms = Copy(value); }
        public Vector4[] tangents { get => tans != null ? (Vector4[])tans.Clone() : new Vector4[0]; set => tans = Copy(value); }
        public Color[] colors { get => cols != null ? (Color[])cols.Clone() : new Color[0]; set => cols = Copy(value); }
        public Color32[] colors32
        {
            get { var r = new Color32[cols != null ? cols.Length : 0]; for (int i = 0; i < r.Length; i++) r[i] = cols[i]; return r; }
            set { if (value == null || value.Length == 0) { cols = null; return; } cols = new Color[value.Length]; for (int i = 0; i < value.Length; i++) cols[i] = value[i]; }
        }
        public Vector2[] uv { get => GetUv(0); set => uvs[0] = Copy(value); }
        public Vector2[] uv2 { get => GetUv(1); set => uvs[1] = Copy(value); }
        public Vector2[] uv3 { get => GetUv(2); set => uvs[2] = Copy(value); }
        public Vector2[] uv4 { get => GetUv(3); set => uvs[3] = Copy(value); }
        Vector2[] GetUv(int c) => uvs[c] != null ? (Vector2[])uvs[c].Clone() : new Vector2[0];
        static T[] Copy<T>(T[] a) => a == null || a.Length == 0 ? null : (T[])a.Clone();

        public int[] triangles
        {
            get
            {
                if (subs.Count == 1) return (int[])subs[0].Clone();
                var all = new List<int>();
                foreach (var s in subs) all.AddRange(s);
                return all.ToArray();
            }
            set { subs = new List<int[]> { value != null ? (int[])value.Clone() : new int[0] }; }
        }

        public void SetVertices(List<Vector3> v) { verts = v.ToArray(); RecalculateBounds(); }
        public void SetVertices(Vector3[] v) { vertices = v; }
        public void SetVertices(List<Vector3> v, int start, int length) { verts = v.GetRange(start, length).ToArray(); RecalculateBounds(); }
        public void GetVertices(List<Vector3> v) { v.Clear(); v.AddRange(verts); }
        public void SetNormals(List<Vector3> n) { norms = n.Count == 0 ? null : n.ToArray(); }
        public void SetNormals(Vector3[] n) { normals = n; }
        public void GetNormals(List<Vector3> n) { n.Clear(); if (norms != null) n.AddRange(norms); }
        public void SetTangents(List<Vector4> t) { tans = t.Count == 0 ? null : t.ToArray(); }
        public void SetTangents(Vector4[] t) { tangents = t; }
        public void SetColors(List<Color> c) { cols = c.Count == 0 ? null : c.ToArray(); }
        public void SetColors(Color[] c) { colors = c; }
        public void SetColors(List<Color32> c) { colors32 = c.ToArray(); }
        public void SetColors(Color32[] c) { colors32 = c; }
        public void GetColors(List<Color> c) { c.Clear(); if (cols != null) c.AddRange(cols); }
        public void SetUVs(int channel, List<Vector2> u) { uvs[channel] = u.Count == 0 ? null : u.ToArray(); }
        public void SetUVs(int channel, Vector2[] u) { uvs[channel] = Copy(u); }
        public void GetUVs(int channel, List<Vector2> u) { u.Clear(); if (uvs[channel] != null) u.AddRange(uvs[channel]); }

        public void SetTriangles(List<int> t, int submesh) => SetTriangles(t.ToArray(), submesh);
        public void SetTriangles(List<int> t, int submesh, bool calculateBounds) => SetTriangles(t.ToArray(), submesh);
        public void SetTriangles(int[] t, int submesh, bool calculateBounds) => SetTriangles(t, submesh);
        public void SetTriangles(int[] t, int submesh)
        {
            if (submesh >= subs.Count) subMeshCount = submesh + 1;
            if (t.Length % 3 != 0) throw new ArgumentException("Mesh.SetTriangles: index count " + t.Length + " is not a multiple of 3 (mesh '" + name + "')");
            subs[submesh] = (int[])t.Clone();
        }
        public void SetIndices(int[] indices, MeshTopology topology, int submesh)
        {
            if (topology != MeshTopology.Triangles) { Shim.WarnOnce("Mesh.SetIndices: only triangles are exported (" + topology + ")"); if (submesh >= subs.Count) subMeshCount = submesh + 1; subs[submesh] = new int[0]; return; }
            SetTriangles(indices, submesh);
        }
        public void SetIndices(List<int> indices, MeshTopology topology, int submesh) => SetIndices(indices.ToArray(), topology, submesh);
        public void SetIndices(int[] indices, MeshTopology topology, int submesh, bool calculateBounds) => SetIndices(indices, topology, submesh);
        public int[] GetTriangles(int submesh) => (int[])subs[submesh].Clone();
        public void GetTriangles(List<int> t, int submesh) { t.Clear(); t.AddRange(subs[submesh]); }
        public int[] GetIndices(int submesh) => GetTriangles(submesh);
        public uint GetIndexCount(int submesh) => (uint)subs[submesh].Length;

        public void Clear() { Clear(true); }
        public void Clear(bool keepVertexLayout)
        {
            verts = new Vector3[0]; norms = null; tans = null; cols = null;
            for (int i = 0; i < uvs.Length; i++) uvs[i] = null;
            subs = new List<int[]> { new int[0] };
            bounds = new Bounds();
        }

        public void RecalculateBounds()
        {
            if (verts.Length == 0) { bounds = new Bounds(); return; }
            Vector3 mn = verts[0], mx = verts[0];
            for (int i = 1; i < verts.Length; i++) { mn = Vector3.Min(mn, verts[i]); mx = Vector3.Max(mx, verts[i]); }
            var b = new Bounds(); b.SetMinMax(mn, mx); bounds = b;
        }

        /// <summary>Angle-weighted-free smooth normals over shared vertices (clockwise triangles face outwards).</summary>
        public void RecalculateNormals()
        {
            var n = new Vector3[verts.Length];
            foreach (var s in subs)
                for (int i = 0; i + 2 < s.Length; i += 3)
                {
                    int a = s[i], b = s[i + 1], c = s[i + 2];
                    var face = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    n[a] += face; n[b] += face; n[c] += face;
                }
            for (int i = 0; i < n.Length; i++) n[i] = n[i].sqrMagnitude > 1e-20f ? n[i].normalized : Vector3.up;
            norms = n;
        }
        public void RecalculateTangents() { }
        public void Optimize() { }
        public void OptimizeIndexBuffers() { }
        public void OptimizeReorderVertexBuffer() { }
        public void MarkDynamic() { }
        public void UploadMeshData(bool markNoLongerReadable) { if (markNoLongerReadable) isReadable = false; }

        public void CombineMeshes(CombineInstance[] combine) => CombineMeshes(combine, true, true);
        public void CombineMeshes(CombineInstance[] combine, bool mergeSubMeshes) => CombineMeshes(combine, mergeSubMeshes, true);
        public void CombineMeshes(CombineInstance[] combine, bool mergeSubMeshes, bool useMatrices) => CombineMeshes(combine, mergeSubMeshes, useMatrices, false);
        public void CombineMeshes(CombineInstance[] combine, bool mergeSubMeshes, bool useMatrices, bool hasLightmapData)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var u0 = new List<Vector2>(); var u1 = new List<Vector2>();
            var outSubs = new List<List<int>>();
            bool anyNormals = false, anyColors = false, anyUv = false, anyUv1 = false;
            foreach (var ci in combine) if (ci.mesh != null) { anyNormals |= ci.mesh.norms != null; anyColors |= ci.mesh.cols != null; anyUv |= ci.mesh.uvs[0] != null; anyUv1 |= ci.mesh.uvs[1] != null; }
            foreach (var ci in combine)
            {
                var m = ci.mesh;
                if (m == null) continue;
                if (ci.subMeshIndex < 0 || ci.subMeshIndex >= m.subs.Count) throw new ArgumentException("CombineMeshes: submesh " + ci.subMeshIndex + " out of range in '" + m.name + "'");
                var mat = useMatrices ? ci.transform : Matrix4x4.identity;
                bool flip = mat.Determinant3x3 < 0f;
                var normalMat = mat.inverse.transpose;
                int baseIndex = v.Count;
                for (int i = 0; i < m.verts.Length; i++)
                {
                    v.Add(mat.MultiplyPoint3x4(m.verts[i]));
                    if (anyNormals) n.Add(m.norms != null && i < m.norms.Length ? normalMat.MultiplyVector(m.norms[i]).normalized : Vector3.up);
                    if (anyColors) c.Add(m.cols != null && i < m.cols.Length ? m.cols[i] : Color.white);
                    if (anyUv) u0.Add(m.uvs[0] != null && i < m.uvs[0].Length ? m.uvs[0][i] : Vector2.zero);
                    if (anyUv1) u1.Add(m.uvs[1] != null && i < m.uvs[1].Length ? m.uvs[1][i] : Vector2.zero);
                }
                List<int> target;
                if (mergeSubMeshes) { if (outSubs.Count == 0) outSubs.Add(new List<int>()); target = outSubs[0]; }
                else { target = new List<int>(); outSubs.Add(target); }
                var src = m.subs[ci.subMeshIndex];
                for (int i = 0; i + 2 < src.Length; i += 3)
                {
                    target.Add(baseIndex + src[i]);
                    if (flip) { target.Add(baseIndex + src[i + 2]); target.Add(baseIndex + src[i + 1]); }
                    else { target.Add(baseIndex + src[i + 1]); target.Add(baseIndex + src[i + 2]); }
                }
            }
            if (v.Count > 65535 && indexFormat == IndexFormat.UInt16)
                throw new InvalidOperationException("CombineMeshes: " + v.Count + " vertices do not fit 16-bit indices (set mesh.indexFormat = IndexFormat.UInt32 first) in '" + name + "'");
            verts = v.ToArray(); norms = anyNormals ? n.ToArray() : null; cols = anyColors ? c.ToArray() : null; tans = null;
            for (int i = 0; i < uvs.Length; i++) uvs[i] = null;
            uvs[0] = anyUv ? u0.ToArray() : null; uvs[1] = anyUv1 ? u1.ToArray() : null;
            subs = new List<int[]>();
            foreach (var s in outSubs) subs.Add(s.ToArray());
            if (subs.Count == 0) subs.Add(new int[0]);
            RecalculateBounds();
        }

        internal Mesh ShimClone()
        {
            var m = new Mesh { name = name, indexFormat = indexFormat, bounds = bounds };
            m.weights = Copy(weights); m.binds = Copy(binds);
            m.verts = (Vector3[])verts.Clone(); m.norms = Copy(norms); m.tans = Copy(tans); m.cols = Copy(cols);
            for (int i = 0; i < uvs.Length; i++) m.uvs[i] = Copy(uvs[i]);
            m.subs = new List<int[]>();
            foreach (var s in subs) m.subs.Add((int[])s.Clone());
            return m;
        }

        // Raw access for the exporter (no copies).
        internal Vector3[] RawVertices => verts;
        internal Vector3[] RawNormals => norms;
        internal Color[] RawColors => cols;
        internal Vector2[] RawUv => uvs[0];
        internal List<int[]> RawSubMeshes => subs;
    }

    // ------------------------------------------------------------------ renderers and friends

    public sealed class MeshFilter : Component
    {
        public Mesh sharedMesh;
        public Mesh mesh
        {
            get { if (sharedMesh != null && !sharedMesh.name.EndsWith(" Instance", StringComparison.Ordinal)) { sharedMesh = sharedMesh.ShimClone(); sharedMesh.name += " Instance"; } return sharedMesh; }
            set => sharedMesh = value;
        }
    }

    public class Renderer : Component
    {
        public bool enabled = true;
        Material[] mats = new Material[1];
        public ShadowCastingMode shadowCastingMode = ShadowCastingMode.On;
        public bool receiveShadows = true;
        public LightProbeUsage lightProbeUsage = LightProbeUsage.BlendProbes;
        public ReflectionProbeUsage reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        public bool allowOcclusionWhenDynamic = true, staticShadowCaster, forceRenderingOff;
        public int sortingOrder, sortingLayerID, rendererPriority;
        public uint renderingLayerMask = 1;
        internal MaterialPropertyBlock block;
        public bool isVisible => true;

        public Material sharedMaterial { get => mats.Length > 0 ? mats[0] : null; set { if (mats.Length == 0) mats = new Material[1]; mats[0] = value; } }
        public Material[] sharedMaterials { get => (Material[])mats.Clone(); set => mats = value != null ? (Material[])value.Clone() : new Material[0]; }
        public Material material
        {
            get
            {
                var m = sharedMaterial;
                if (m == null) return null;
                if (!m.name.EndsWith(" (Instance)", StringComparison.Ordinal)) { m = new Material(m); m.name += " (Instance)"; mats[0] = m; }
                return m;
            }
            set => sharedMaterial = value;
        }
        public Material[] materials { get => sharedMaterials; set => sharedMaterials = value; }
        public void SetPropertyBlock(MaterialPropertyBlock b) { block = b == null || b.isEmpty ? null : b.ShimCopy(); }
        public void SetPropertyBlock(MaterialPropertyBlock b, int materialIndex) => SetPropertyBlock(b);
        public void GetPropertyBlock(MaterialPropertyBlock b) { b.Clear(); if (block != null) { foreach (var kv in block.colors) b.colors[kv.Key] = kv.Value; foreach (var kv in block.floats) b.floats[kv.Key] = kv.Value; foreach (var kv in block.textures) b.textures[kv.Key] = kv.Value; } }
        public bool HasPropertyBlock() => block != null;

        public Bounds bounds
        {
            get
            {
                var mf = GetComponent<MeshFilter>();
                var m = mf != null ? mf.sharedMesh : null;
                if (m == null) return new Bounds(transform.position, Vector3.zero);
                var l2w = transform.localToWorldMatrix;
                Bounds lb = m.bounds;
                var b = new Bounds(l2w.MultiplyPoint3x4(lb.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    b.Encapsulate(l2w.MultiplyPoint3x4(corner));
                }
                return b;
            }
        }
        public Bounds localBounds
        {
            get { var mf = GetComponent<MeshFilter>(); return mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(); }
            set { }
        }
    }

    public sealed class MeshRenderer : Renderer { }

    public struct BoneWeight
    {
        public int boneIndex0, boneIndex1, boneIndex2, boneIndex3;
        public float weight0, weight1, weight2, weight3;
    }

    public enum SkinQuality { Auto = 0, Bone1 = 1, Bone2 = 2, Bone4 = 4 }

    /// <summary>Skinned renderer: the exporter bakes the current pose on the CPU (linear blend skinning).</summary>
    public sealed class SkinnedMeshRenderer : Renderer
    {
        public Mesh sharedMesh;
        public Transform[] bones = new Transform[0];
        public Transform rootBone;
        public bool updateWhenOffscreen;
        public SkinQuality quality = SkinQuality.Auto;
        public new Bounds localBounds { get; set; }
    }

    public sealed class Font : Object
    {
        public Material material;
        public int fontSize = 32;
        public bool dynamic = true;
        static Font builtin;
        internal static Font ShimBuiltin
        {
            get
            {
                if (builtin != null) return builtin;
                builtin = new Font { name = "LegacyRuntime" };
                builtin.material = new Material(Shader.Find("GUI/Text Shader")) { name = "Font Material" };
                return builtin;
            }
        }
        public static Font CreateDynamicFontFromOSFont(string fontname, int size) => ShimBuiltin;
        public static Font CreateDynamicFontFromOSFont(string[] fontnames, int size) => ShimBuiltin;
        public static string[] GetOSInstalledFontNames() => new[] { "DejaVu Sans" };
    }

    public sealed class TextMesh : Component
    {
        public string text = "";
        public Font font;
        public int fontSize;
        public float characterSize = 1f, lineSpacing = 1f, offsetZ, tabSize = 4f;
        public TextAnchor anchor = TextAnchor.UpperLeft;
        public TextAlignment alignment = TextAlignment.Left;
        public FontStyle fontStyle = FontStyle.Normal;
        public Color color = Color.white;
        public bool richText = true;
    }

    public sealed class Light : Behaviour
    {
        public LightType type = LightType.Point;
        public Color color = Color.white;
        public float intensity = 1f, range = 10f, spotAngle = 30f, innerSpotAngle = 21.8f, bounceIntensity = 1f, shadowStrength = 1f, shadowBias = 0.05f, shadowNormalBias = 0.4f, shadowNearPlane = 0.2f;
        public LightShadows shadows = LightShadows.None;
        public LightRenderMode renderMode = LightRenderMode.Auto;
        public int cullingMask = -1;
        public bool useColorTemperature;
        public float colorTemperature = 6570f;
    }

    public sealed class Camera : Behaviour
    {
        public static Camera main;
        public bool orthographic;
        public float orthographicSize = 5f, fieldOfView = 60f, nearClipPlane = 0.3f, farClipPlane = 1000f, aspect = 9f / 16f;
        public Color backgroundColor = Color.black;
        public int cullingMask = -1;
        public float pixelWidth => Screen.width;
        public float pixelHeight => Screen.height;
    }

    public sealed class LODGroup : Component
    {
        LOD[] lods = new LOD[0];
        public float size = 1f;
        public bool enabled = true;
        public void SetLODs(LOD[] l) { lods = l ?? new LOD[0]; }
        public LOD[] GetLODs() => lods;
        public void RecalculateBounds() { }
        public void ForceLOD(int index) { }
        public int lodCount => lods.Length;
    }

    public struct LOD
    {
        public float screenRelativeTransitionHeight, fadeTransitionWidth;
        public Renderer[] renderers;
        public LOD(float screenRelativeTransitionHeight, Renderer[] renderers) { this.screenRelativeTransitionHeight = screenRelativeTransitionHeight; this.renderers = renderers; fadeTransitionWidth = 0f; }
    }

    // ------------------------------------------------------------------ colliders (data only)

    public class Collider : Component
    {
        public bool enabled = true;
        public bool isTrigger;
        public virtual Bounds bounds => new Bounds(transform.position, Vector3.zero);
    }

    public sealed class BoxCollider : Collider
    {
        public Vector3 center = Vector3.zero, size = Vector3.one;
        public override Bounds bounds
        {
            get
            {
                var l2w = transform.localToWorldMatrix;
                var b = new Bounds(l2w.MultiplyPoint3x4(center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    b.Encapsulate(l2w.MultiplyPoint3x4(center + Vector3.Scale(size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                return b;
            }
        }
    }

    public sealed class SphereCollider : Collider
    {
        public Vector3 center = Vector3.zero;
        public float radius = 0.5f;
    }

    public sealed class CapsuleCollider : Collider
    {
        public Vector3 center = Vector3.zero;
        public float radius = 0.5f, height = 2f;
        public int direction = 1;
    }

    public sealed class MeshCollider : Collider
    {
        public Mesh sharedMesh;
        public bool convex;
    }

    public struct RaycastHit
    {
        public Vector3 point, normal;
        public float distance;
        public Collider collider;
        public Transform transform => collider != null ? collider.transform : null;
    }

    public static class Physics
    {
        public static bool Raycast(Ray ray, out RaycastHit hit, float maxDistance = Mathf.Infinity, int layerMask = -1) { hit = new RaycastHit(); return false; }
        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit, float maxDistance = Mathf.Infinity, int layerMask = -1) { hit = new RaycastHit(); return false; }
    }
}
