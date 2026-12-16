// Minimal stand-in for the UnityEngine object model (GameObject / Transform / MonoBehaviour).
// Only used by tools/SceneExport to run the game's procedural builders outside the editor.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    [Flags] public enum HideFlags { None = 0, HideInHierarchy = 1, HideInInspector = 2, DontSaveInEditor = 4, NotEditable = 8, DontSaveInBuild = 16, DontUnloadUnusedAsset = 32, DontSave = 52, HideAndDontSave = 61 }
    public enum Space { World, Self }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, AfterAssembliesLoaded, BeforeSplashScreen, SubsystemRegistration }
    public enum RuntimePlatform { OSXEditor, WindowsEditor, LinuxEditor, IPhonePlayer, Android, LinuxPlayer, WindowsPlayer, OSXPlayer, WebGLPlayer }

    [AttributeUsage(AttributeTargets.All)] public class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class DisallowMultipleComponent : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class ExecuteAlways : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class ExecuteInEditMode : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class ContextMenu : Attribute { public ContextMenu(string name) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class HeaderAttribute : Attribute { public HeaderAttribute(string h) { } }
    [AttributeUsage(AttributeTargets.All)] public class TooltipAttribute : Attribute { public TooltipAttribute(string t) { } }
    [AttributeUsage(AttributeTargets.All)] public class RangeAttribute : Attribute { public RangeAttribute(float min, float max) { } }
    [AttributeUsage(AttributeTargets.All)] public class MinAttribute : Attribute { public MinAttribute(float min) { } }
    [AttributeUsage(AttributeTargets.All)] public class SpaceAttribute : Attribute { public SpaceAttribute() { } public SpaceAttribute(float h) { } }
    [AttributeUsage(AttributeTargets.All)] public class TextAreaAttribute : Attribute { public TextAreaAttribute() { } public TextAreaAttribute(int a, int b) { } }
    [AttributeUsage(AttributeTargets.All)] public class AddComponentMenu : Attribute { public AddComponentMenu(string n) { } }
    [AttributeUsage(AttributeTargets.All)] public class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int o) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class RequireComponent : Attribute
    {
        public readonly Type[] types;
        public RequireComponent(Type a) { types = new[] { a }; }
        public RequireComponent(Type a, Type b) { types = new[] { a, b }; }
        public RequireComponent(Type a, Type b, Type c) { types = new[] { a, b, c }; }
    }
    [AttributeUsage(AttributeTargets.Method)] public class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute() { }
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { }
    }

    /// <summary>Exporter-side controls of the fake engine (not part of the real API).</summary>
    public static class Shim
    {
        public static readonly List<GameObject> Roots = new List<GameObject>();
        public static readonly List<MonoBehaviour> Behaviours = new List<MonoBehaviour>();
        public static readonly List<string> Warnings = new List<string>();
        static readonly List<Object> PendingDestroy = new List<Object>();
        static readonly HashSet<string> Warned = new HashSet<string>();
        /// <summary>Folder that plays the role of the project's Resources folders (for shader lookups).</summary>
        public static string ResourcesRoot = "";

        public static void WarnOnce(string message)
        {
            if (Warned.Add(message)) { Warnings.Add(message); Console.Error.WriteLine("[shim] " + message); }
        }

        internal static void QueueDestroy(Object o) { if (o != null && !PendingDestroy.Contains(o)) PendingDestroy.Add(o); }

        public static void FlushDestroy()
        {
            for (int i = 0; i < PendingDestroy.Count; i++) Object.DestroyNow(PendingDestroy[i]);
            PendingDestroy.Clear();
        }

        /// <summary>Advances one frame: Start (once), Update, LateUpdate on enabled behaviours of active objects.</summary>
        public static void Tick(float dt)
        {
            Time.deltaTime = dt; Time.unscaledDeltaTime = dt; Time.smoothDeltaTime = dt;
            Time.time += dt; Time.unscaledTime += dt; Time.realtimeSinceStartup += dt; Time.frameCount++;
            var snapshot = Behaviours.ToArray();
            foreach (var b in snapshot) if (Alive(b)) b.ShimStartIfNeeded();
            foreach (var b in snapshot) if (Alive(b) && b.started) b.ShimCall("Update");
            foreach (var b in snapshot) if (Alive(b) && b.started) b.ShimCall("LateUpdate");
            FlushDestroy();
        }

        static bool Alive(MonoBehaviour b) => b != null && b.enabled && b.gameObject != null && b.gameObject.activeInHierarchy;

        public static void Reset()
        {
            Roots.Clear(); Behaviours.Clear(); PendingDestroy.Clear();
            Time.time = 0f; Time.unscaledTime = 0f; Time.frameCount = 0;
        }
    }

    public static class Time
    {
        public static float deltaTime = 1f / 60f, unscaledDeltaTime = 1f / 60f, smoothDeltaTime = 1f / 60f, fixedDeltaTime = 0.02f;
        public static float time, unscaledTime, realtimeSinceStartup, timeSinceLevelLoad;
        public static float timeScale = 1f;
        public static int frameCount;
    }

    public static class Debug
    {
        public static bool isDebugBuild => true;
        public static void Log(object m) => Console.Error.WriteLine("[log] " + m);
        public static void Log(object m, Object ctx) => Log(m);
        public static void LogWarning(object m) => Console.Error.WriteLine("[warning] " + m);
        public static void LogWarning(object m, Object ctx) => LogWarning(m);
        public static void LogError(object m) => Console.Error.WriteLine("[error] " + m);
        public static void LogError(object m, Object ctx) => LogError(m);
        public static void LogException(Exception e) => Console.Error.WriteLine("[exception] " + e);
        public static void LogFormat(string f, params object[] a) => Log(string.Format(f, a));
        public static void LogWarningFormat(string f, params object[] a) => LogWarning(string.Format(f, a));
        public static void LogErrorFormat(string f, params object[] a) => LogError(string.Format(f, a));
        public static void Assert(bool c) { if (!c) LogError("Assertion failed"); }
        public static void Assert(bool c, string m) { if (!c) LogError("Assertion failed: " + m); }
        public static void DrawLine(Vector3 a, Vector3 b) { }
        public static void DrawLine(Vector3 a, Vector3 b, Color c) { }
        public static void DrawLine(Vector3 a, Vector3 b, Color c, float d) { }
        public static void DrawRay(Vector3 a, Vector3 b, Color c) { }
    }

    public static class Application
    {
        public static int targetFrameRate = -1;
        public static bool isPlaying => true;
        public static bool isEditor => false;
        public static bool isMobilePlatform => true;
        public static RuntimePlatform platform => RuntimePlatform.Android;
        public static string dataPath => ".";
        public static string persistentDataPath => ".";
        public static string version => "0";
    }

    public static class Screen
    {
        public static int width => 1080;
        public static int height => 1920;
        public static float dpi => 420f;
    }

    public static class SystemInfo
    {
        public static int systemMemorySize => 4096;
        public static int graphicsMemorySize => 2048;
        public static int processorCount => 8;
        public static int maxTextureSize => 4096;
        public static bool supportsInstancing => true;
        public static bool supports32bitsIndexBuffer => true;
        public static int graphicsShaderLevel => 45;
    }

    public class Object
    {
        string objectName = "";
        public virtual string name { get => objectName; set => objectName = value; }
        public HideFlags hideFlags;
        internal bool destroyed;
        static int nextId = 1;
        readonly int id = nextId++;

        public int GetInstanceID() => id;
        public override int GetHashCode() => id;
        public override bool Equals(object o) => ReferenceEquals(this, o) || (o == null && destroyed);
        public override string ToString() => name + " (" + GetType().Name + ")";

        static bool IsNull(Object o) => ReferenceEquals(o, null) || o.destroyed;
        public static bool operator ==(Object a, Object b) => IsNull(a) ? IsNull(b) : (!IsNull(b) && ReferenceEquals(a, b));
        public static bool operator !=(Object a, Object b) => !(a == b);
        public static implicit operator bool(Object o) => !IsNull(o);

        public static void Destroy(Object o) => Shim.QueueDestroy(o);
        public static void Destroy(Object o, float delay) => Shim.QueueDestroy(o);
        public static void DestroyImmediate(Object o) => DestroyNow(o);
        public static void DestroyImmediate(Object o, bool allowDestroyingAssets) => DestroyNow(o);
        public static void DontDestroyOnLoad(Object o) { }

        internal static void DestroyNow(Object o)
        {
            if (ReferenceEquals(o, null) || o.destroyed) return;
            if (o is GameObject go) go.ShimDestroy();
            else if (o is Transform t) t.gameObject.ShimDestroy();
            else if (o is Component c) { if (!ReferenceEquals(c.gameObject, null)) c.gameObject.ShimRemove(c); c.ShimOnDestroyed(); o.destroyed = true; }
            else o.destroyed = true;
        }

        public static T Instantiate<T>(T original) where T : Object
        {
            if (original is Material m) return new Material(m) as T;
            if (original is Mesh mesh) return mesh.ShimClone() as T;
            Shim.WarnOnce("Object.Instantiate is only supported for Material and Mesh in the exporter shim (" + typeof(T).Name + ")");
            return null;
        }
        public static T Instantiate<T>(T original, Transform parent) where T : Object => Instantiate(original);

        public static T FindObjectOfType<T>() where T : Object
        {
            foreach (var r in Shim.Roots) { var c = r.GetComponentInChildren<T>(true); if (c != null) return c; }
            return null;
        }
        public static T[] FindObjectsOfType<T>() where T : Object
        {
            var list = new List<T>();
            foreach (var r in Shim.Roots) list.AddRange(r.GetComponentsInChildren<T>(true));
            return list.ToArray();
        }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new T();
    }

    public class TextAsset : Object
    {
        public string text = "";
        public byte[] bytes => System.Text.Encoding.UTF8.GetBytes(text);
    }

    public static class Resources
    {
        public static T Load<T>(string path) where T : Object
        {
            if (typeof(T) == typeof(Shader)) return Shader.ShimLoadFromResources(path) as T;
            if (typeof(T) == typeof(TextAsset))
            {
                foreach (var ext in new[] { ".json", ".txt" })
                {
                    string file = System.IO.Path.Combine(Shim.ResourcesRoot, path + ext);
                    if (System.IO.File.Exists(file)) return new TextAsset { name = System.IO.Path.GetFileName(path), text = System.IO.File.ReadAllText(file) } as T;
                }
            }
            return null; // materials, textures, prefabs: never present outside the editor
        }
        public static Object Load(string path) => null;
        public static T GetBuiltinResource<T>(string path) where T : Object
        {
            if (typeof(T) == typeof(Font)) return Font.ShimBuiltin as T;
            return null;
        }
        public static T[] LoadAll<T>(string path) where T : Object => new T[0];
        public static void UnloadUnusedAssets() { }
    }

    public sealed class GameObject : Object
    {
        public readonly Transform transform;
        internal readonly List<Component> components = new List<Component>();
        bool active = true;
        public int layer;
        public string tag = "Untagged";
        public bool isStatic;

        public GameObject() : this("GameObject") { }
        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform();
            Attach(transform);
            Shim.Roots.Add(this);
        }
        public GameObject(string name, params Type[] componentTypes) : this(name)
        {
            foreach (var t in componentTypes) AddComponent(t);
        }

        public GameObject gameObject => this;
        public bool activeSelf => active;
        public bool activeInHierarchy
        {
            get
            {
                for (var t = transform; t != null; t = t.parent) if (!t.gameObject.active) return false;
                return true;
            }
        }
        public void SetActive(bool value)
        {
            if (active == value) return;
            active = value;
        }
        public bool CompareTag(string t) => tag == t;

        void Attach(Component c) { c.ShimBind(this); components.Add(c); }

        public T AddComponent<T>() where T : Component => (T)AddComponent(typeof(T));

        public Component AddComponent(Type type)
        {
            if (type == typeof(Transform)) return transform;
            foreach (RequireComponent rc in type.GetCustomAttributes(typeof(RequireComponent), true))
                foreach (var t in rc.types) if (t != null && GetComponent(t) == null) AddComponent(t);
            if (type == typeof(TextMesh) && GetComponent<MeshRenderer>() == null) AddComponent<MeshRenderer>();
            var c = (Component)Activator.CreateInstance(type, true);
            Attach(c);
            if (c is MonoBehaviour mb)
            {
                Shim.Behaviours.Add(mb);
                mb.ShimCall("Awake");
                if (mb.enabled) mb.ShimCall("OnEnable");
            }
            return c;
        }

        internal void ShimRemove(Component c) { components.Remove(c); }

        public Component GetComponent(Type type)
        {
            for (int i = 0; i < components.Count; i++) if (type.IsInstanceOfType(components[i])) return components[i];
            return null;
        }
        public T GetComponent<T>()
        {
            for (int i = 0; i < components.Count; i++) if (components[i] is T t) return t;
            return default;
        }
        public bool TryGetComponent<T>(out T component) { component = GetComponent<T>(); return component != null; }
        public T[] GetComponents<T>()
        {
            var list = new List<T>();
            for (int i = 0; i < components.Count; i++) if (components[i] is T t) list.Add(t);
            return list.ToArray();
        }
        public void GetComponents<T>(List<T> results) { results.Clear(); results.AddRange(GetComponents<T>()); }
        public T GetComponentInChildren<T>(bool includeInactive = false)
        {
            var list = new List<T>();
            Collect(transform, includeInactive, list, true);
            return list.Count > 0 ? list[0] : default;
        }
        public T[] GetComponentsInChildren<T>(bool includeInactive = false)
        {
            var list = new List<T>();
            Collect(transform, includeInactive, list, false);
            return list.ToArray();
        }
        public void GetComponentsInChildren<T>(bool includeInactive, List<T> results) { results.Clear(); Collect(transform, includeInactive, results, false); }
        public void GetComponentsInChildren<T>(List<T> results) => GetComponentsInChildren(false, results);
        static void Collect<T>(Transform t, bool includeInactive, List<T> list, bool firstOnly)
        {
            if (!includeInactive && !t.gameObject.active) return;
            var comps = t.gameObject.components;
            for (int i = 0; i < comps.Count; i++) if (comps[i] is T c) { list.Add(c); if (firstOnly) return; }
            for (int i = 0; i < t.childCount; i++)
            {
                Collect(t.GetChild(i), includeInactive, list, firstOnly);
                if (firstOnly && list.Count > 0) return;
            }
        }
        public T GetComponentInParent<T>()
        {
            for (var t = transform; t != null; t = t.parent) { var c = t.gameObject.GetComponent<T>(); if (c != null) return c; }
            return default;
        }
        public T GetComponentInParent<T>(bool includeInactive) => GetComponentInParent<T>();

        internal void ShimDestroy()
        {
            if (destroyed) return;
            for (int i = transform.childCount - 1; i >= 0; i--) transform.GetChild(i).gameObject.ShimDestroy();
            foreach (var c in components.ToArray()) { c.ShimOnDestroyed(); c.destroyed = true; }
            transform.ShimDetach();
            Shim.Roots.Remove(this);
            destroyed = true;
        }

        public static GameObject Find(string name)
        {
            foreach (var r in Shim.Roots) if (r.name == name) return r;
            return null;
        }
    }

    public class Component : Object
    {
        GameObject go;
        internal void ShimBind(GameObject owner) { go = owner; }
        internal virtual void ShimOnDestroyed() { }
        public GameObject gameObject => go;
        public Transform transform => go.transform;
        public override string name
        {
            get => ReferenceEquals(go, null) ? base.name : go.name;
            set { if (ReferenceEquals(go, null)) base.name = value; else go.name = value; }
        }
        public string tag { get => go.tag; set => go.tag = value; }
        public T GetComponent<T>() => go.GetComponent<T>();
        public Component GetComponent(Type t) => go.GetComponent(t);
        public bool TryGetComponent<T>(out T c) => go.TryGetComponent(out c);
        public T[] GetComponents<T>() => go.GetComponents<T>();
        public T GetComponentInChildren<T>(bool includeInactive = false) => go.GetComponentInChildren<T>(includeInactive);
        public T[] GetComponentsInChildren<T>(bool includeInactive = false) => go.GetComponentsInChildren<T>(includeInactive);
        public void GetComponentsInChildren<T>(bool includeInactive, List<T> results) => go.GetComponentsInChildren(includeInactive, results);
        public T GetComponentInParent<T>() => go.GetComponentInParent<T>();
        public bool CompareTag(string t) => go.tag == t;
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy;
    }

    public class Coroutine { }
    public class YieldInstruction { }
    public class WaitForSeconds : YieldInstruction { public float seconds; public WaitForSeconds(float s) { seconds = s; } }
    public class WaitForEndOfFrame : YieldInstruction { }
    public class WaitForSecondsRealtime { public WaitForSecondsRealtime(float s) { } }

    public class MonoBehaviour : Behaviour
    {
        internal bool started;
        static readonly Dictionary<(Type, string), MethodInfo> Methods = new Dictionary<(Type, string), MethodInfo>();

        internal void ShimCall(string method)
        {
            var key = (GetType(), method);
            if (!Methods.TryGetValue(key, out var mi))
            {
                for (var t = GetType(); t != null && t != typeof(MonoBehaviour) && mi == null; t = t.BaseType)
                    mi = t.GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                Methods[key] = mi;
            }
            if (mi == null) return;
            try { mi.Invoke(this, null); }
            catch (TargetInvocationException e) { throw new Exception(GetType().Name + "." + method + " threw: " + e.InnerException, e.InnerException); }
        }

        internal void ShimStartIfNeeded()
        {
            if (started) return;
            started = true;
            ShimCall("Start");
        }

        internal override void ShimOnDestroyed()
        {
            ShimCall("OnDisable");
            ShimCall("OnDestroy");
            Shim.Behaviours.Remove(this);
        }

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            Shim.WarnOnce("Coroutines do not run in the exporter shim (" + GetType().Name + ")");
            return new Coroutine();
        }
        public void StopCoroutine(Coroutine c) { }
        public void StopCoroutine(IEnumerator c) { }
        public void StopAllCoroutines() { }
        public void Invoke(string method, float time) { }
        public void CancelInvoke() { }
        public static void print(object m) => Debug.Log(m);
    }

    public sealed class Transform : Component, IEnumerable
    {
        Transform parentT;
        readonly List<Transform> children = new List<Transform>();
        public Vector3 localPosition = Vector3.zero;
        public Quaternion localRotation = Quaternion.identity;
        public Vector3 localScale = Vector3.one;
        public bool hasChanged;

        internal Transform() { }

        public Transform parent { get => parentT; set => SetParent(value, true); }
        public Transform root { get { var t = this; while (t.parentT != null) t = t.parentT; return t; } }
        public int childCount => children.Count;
        public Transform GetChild(int i) => children[i];
        public IEnumerator GetEnumerator() => children.ToArray().GetEnumerator();
        public int GetSiblingIndex() => parentT == null ? Shim.Roots.IndexOf(gameObject) : parentT.children.IndexOf(this);
        public void SetSiblingIndex(int i)
        {
            if (parentT == null) return;
            parentT.children.Remove(this);
            parentT.children.Insert(Mathf.Clamp(i, 0, parentT.children.Count), this);
        }
        public void SetAsLastSibling() { if (parentT != null) { parentT.children.Remove(this); parentT.children.Add(this); } }
        public void SetAsFirstSibling() => SetSiblingIndex(0);
        public bool IsChildOf(Transform p) { for (var t = this; t != null; t = t.parentT) if (ReferenceEquals(t, p)) return true; return false; }
        public void DetachChildren() { foreach (var c in children.ToArray()) c.SetParent(null, true); }

        internal void ShimDetach()
        {
            if (parentT != null) parentT.children.Remove(this);
            parentT = null;
        }

        public void SetParent(Transform p) => SetParent(p, true);
        public void SetParent(Transform p, bool worldPositionStays)
        {
            if (ReferenceEquals(p, parentT)) return;
            Vector3 wp = position; Quaternion wr = rotation; Vector3 ws = lossyScale;
            if (parentT != null) parentT.children.Remove(this); else Shim.Roots.Remove(gameObject);
            parentT = ReferenceEquals(p, null) || p.destroyed ? null : p;
            if (parentT != null) parentT.children.Add(this); else Shim.Roots.Add(gameObject);
            if (worldPositionStays)
            {
                position = wp; rotation = wr;
                var ps = parentT != null ? parentT.lossyScale : Vector3.one;
                localScale = new Vector3(Div(ws.x, ps.x), Div(ws.y, ps.y), Div(ws.z, ps.z));
            }
        }
        static float Div(float a, float b) => Mathf.Abs(b) < 1e-9f ? a : a / b;

        public Matrix4x4 localToWorldMatrix
        {
            get
            {
                var m = Matrix4x4.TRS(localPosition, localRotation, localScale);
                return parentT != null ? parentT.localToWorldMatrix * m : m;
            }
        }
        public Matrix4x4 worldToLocalMatrix => localToWorldMatrix.inverse;

        public Vector3 position
        {
            get => parentT != null ? parentT.localToWorldMatrix.MultiplyPoint3x4(localPosition) : localPosition;
            set => localPosition = parentT != null ? parentT.worldToLocalMatrix.MultiplyPoint3x4(value) : value;
        }
        public Quaternion rotation
        {
            get => parentT != null ? parentT.rotation * localRotation : localRotation;
            set => localRotation = parentT != null ? Quaternion.Inverse(parentT.rotation) * value : value;
        }
        public Vector3 lossyScale => parentT != null ? Vector3.Scale(parentT.lossyScale, localScale) : localScale;
        public Vector3 localEulerAngles { get => localRotation.eulerAngles; set => localRotation = Quaternion.Euler(value); }
        public Vector3 eulerAngles { get => rotation.eulerAngles; set => rotation = Quaternion.Euler(value); }
        public Vector3 forward { get => rotation * Vector3.forward; set => rotation = Quaternion.LookRotation(value); }
        public Vector3 right { get => rotation * Vector3.right; set => rotation = Quaternion.FromToRotation(Vector3.right, value); }
        public Vector3 up { get => rotation * Vector3.up; set => rotation = Quaternion.FromToRotation(Vector3.up, value); }

        public void SetPositionAndRotation(Vector3 p, Quaternion r) { position = p; rotation = r; }
        public void SetLocalPositionAndRotation(Vector3 p, Quaternion r) { localPosition = p; localRotation = r; }
        public void GetPositionAndRotation(out Vector3 p, out Quaternion r) { p = position; r = rotation; }

        public Vector3 TransformPoint(Vector3 p) => localToWorldMatrix.MultiplyPoint3x4(p);
        public Vector3 TransformPoint(float x, float y, float z) => TransformPoint(new Vector3(x, y, z));
        public Vector3 InverseTransformPoint(Vector3 p) => worldToLocalMatrix.MultiplyPoint3x4(p);
        public Vector3 TransformDirection(Vector3 d) => rotation * d;
        public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d;
        public Vector3 TransformVector(Vector3 v) => localToWorldMatrix.MultiplyVector(v);
        public Vector3 InverseTransformVector(Vector3 v) => worldToLocalMatrix.MultiplyVector(v);

        public void Translate(Vector3 t) => Translate(t, Space.Self);
        public void Translate(Vector3 t, Space space) { if (space == Space.World) position += t; else position += rotation * t; }
        public void Translate(float x, float y, float z) => Translate(new Vector3(x, y, z));
        public void Rotate(Vector3 euler) => Rotate(euler, Space.Self);
        public void Rotate(Vector3 euler, Space space)
        {
            var q = Quaternion.Euler(euler);
            if (space == Space.Self) localRotation = localRotation * q;
            else rotation = q * rotation;
        }
        public void Rotate(float x, float y, float z) => Rotate(new Vector3(x, y, z));
        public void Rotate(float x, float y, float z, Space space) => Rotate(new Vector3(x, y, z), space);
        public void Rotate(Vector3 axis, float angle) => Rotate(axis, angle, Space.Self);
        public void Rotate(Vector3 axis, float angle, Space space)
        {
            if (space == Space.Self) localRotation = localRotation * Quaternion.AngleAxis(angle, axis);
            else rotation = Quaternion.AngleAxis(angle, axis) * rotation;
        }
        public void RotateAround(Vector3 point, Vector3 axis, float angle)
        {
            var q = Quaternion.AngleAxis(angle, axis);
            position = point + q * (position - point);
            rotation = q * rotation;
        }
        public void LookAt(Vector3 worldPosition) => LookAt(worldPosition, Vector3.up);
        public void LookAt(Vector3 worldPosition, Vector3 worldUp)
        {
            var d = worldPosition - position;
            if (d.sqrMagnitude > 1e-10f) rotation = Quaternion.LookRotation(d, worldUp);
        }
        public void LookAt(Transform target) { if (target != null) LookAt(target.position); }

        public Transform Find(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int slash = path.IndexOf('/');
            string head = slash < 0 ? path : path.Substring(0, slash);
            foreach (var c in children)
                if (c.gameObject.name == head) return slash < 0 ? c : c.Find(path.Substring(slash + 1));
            return null;
        }
    }
}
