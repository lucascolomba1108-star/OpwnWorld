using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpwnWorld.EditorTools
{
    /// <summary>
    /// One-time project configuration, run automatically the first time the project is opened and available
    /// at any time in the menu "OpwnWorld/Configurar projeto":
    ///  - creates Assets/Scenes/Main.unity (empty: the game builds itself at runtime) and adds it to the build;
    ///  - sets player settings (names, portrait orientation, bundle id, linear color space);
    ///  - creates and assigns a URP pipeline asset tuned for phones, and trims the quality levels;
    ///  - creates the base material used by the procedural world (so its shader is included in builds).
    /// URP is configured exclusively through reflection: this file has no compile-time dependency on the URP
    /// package, so an API change there can never stop the project from compiling. Every step is idempotent
    /// and wrapped in try/catch.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string SettingsFolder = "Assets/Settings";
        const string PipelinePath = SettingsFolder + "/OpwnWorld_URP.asset";
        const string RendererPath = SettingsFolder + "/OpwnWorld_URP_Renderer.asset";
        const string MaterialFolder = "Assets/OpwnWorld/Resources/Materials";
        const string MaterialPath = MaterialFolder + "/OpwnLit.mat";
        const string BundleId = "com.opwnworld.game";
        const string Tag = "[OpwnWorld] ";

        static string PrefKey => "OpwnWorld.ProjectSetup.v2." + Application.dataPath.GetHashCode();

        static ProjectSetup()
        {
            EditorApplication.delayCall += AutoRun;
        }

        static void AutoRun()
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
                if (EditorPrefs.GetBool(PrefKey, false) && Complete()) return;
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    EditorApplication.delayCall += AutoRun;   // try again once the editor is idle
                    return;
                }
                Run(true);
                if (Complete()) EditorPrefs.SetBool(PrefKey, true);   // otherwise it tries again on the next reload
            }
            catch (Exception e)
            {
                Debug.LogWarning(Tag + "Configuração automática falhou: " + e.Message + ". Use o menu OpwnWorld > Configurar projeto.");
            }
        }

        [MenuItem("OpwnWorld/Configurar projeto")]
        public static void RunFromMenu()
        {
            Run(false);
            try { EditorPrefs.SetBool(PrefKey, true); } catch { }
        }

        /// <summary>The generated assets are not in git: the automatic setup is only "done" while they exist.</summary>
        [MenuItem("OpwnWorld/Gerar APK Android")]
        public static void BuildAndroid()
        {
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new InvalidOperationException("Instale Android Build Support, SDK, NDK e OpenJDK pelo Unity Hub.");
            RunFromMenu();
            ValidateBuild(true);
            Directory.CreateDirectory("Builds");
            const string output = "Builds/OpwnWorld.apk";
            bool bundle=EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle=false;
                var report=BuildPipeline.BuildPlayer(new[]{ScenePath},output,BuildTarget.Android,BuildOptions.None);
                if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new InvalidOperationException("Falha ao gerar o APK. Consulte o Console.");
                Debug.Log(Tag+Path.GetFullPath(output));
            }
            finally { EditorUserBuildSettings.buildAppBundle=bundle; }
        }

        [MenuItem("OpwnWorld/Gerar jogo Windows x64")]
        public static void BuildWindows()
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new InvalidOperationException("Instale Windows Build Support (Mono) no editor Unity.");
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new InvalidOperationException("Selecione Windows x64 em Build Profiles antes de gerar o jogo.");

            RunFromMenu();
            ValidateBuild(false);
            const string folder = "Builds/Windows";
            const string output = folder + "/OpwnWorld.exe";
            Directory.CreateDirectory(folder);
            SetPerTarget("ScriptingBackend", BuildTargetGroup.Standalone, "Standalone", ScriptingImplementation.Mono2x);
            var mode = PlayerSettings.fullScreenMode;
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            bool resizable = PlayerSettings.resizableWindow;
            try
            {
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                PlayerSettings.resizableWindow = true;
                var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, output, target, BuildOptions.None);
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded ||
                    !File.Exists(output) || !File.Exists(folder + "/UnityPlayer.dll") ||
                    !File.Exists(folder + "/OpwnWorld_Data/Managed/OpwnWorld.Game.dll"))
                    throw new InvalidOperationException("Build Windows incompleto. Consulte o log do Unity.");
                Debug.Log(Tag + Path.GetFullPath(output));
            }
            finally
            {
                PlayerSettings.fullScreenMode = mode;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.resizableWindow = resizable;
            }
        }

        static void ValidateBuild(bool android)
        {
            var errors=new List<string>();
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)==null) errors.Add(ScenePath);
            var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if(material==null || material.shader==null || material.shader.name=="Hidden/InternalErrorShader")
                errors.Add(MaterialPath);
            var pipeline=GetDefaultPipeline();
            if(pipeline==null || pipeline.GetType().Name!="UniversalRenderPipelineAsset")
                errors.Add("URP em Graphics Settings");
            if(Resources.Load<TextAsset>("Content/world")==null) errors.Add("Content/world");
            if(Resources.Load<Texture2D>("Phone/Entardecer")==null) errors.Add("Phone/Entardecer");
            if(Resources.Load<Shader>("Shaders/OpwnText3D")==null) errors.Add("Shaders/OpwnText3D");
            if(android && (PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64)==0) errors.Add("ARM64");
            if(errors.Count>0)
                throw new InvalidOperationException("Verifique antes de compilar: "+string.Join(", ",errors));
        }

        static bool Complete() => File.Exists(ScenePath) && File.Exists(PipelinePath) && File.Exists(MaterialPath);

        /// <summary>The game reads touches with UnityEngine.Input: make sure the legacy Input Manager is active.</summary>
        static void EnsureLegacyInput()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0 || assets[0] == null) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null || prop.intValue == 0 || prop.intValue == 2) return;   // 0 = Input Manager, 2 = both
            prop.intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.LogWarning(Tag + "'Active Input Handling' foi trocado para Input Manager (o jogo usa UnityEngine.Input). Reinicie o editor para a troca valer.");
        }

        static void Run(bool automatic)
        {
            Step("cena principal", () => EnsureScene(automatic));
            Step("configurações do player", EnsurePlayerSettings);
            Step("build para celular", EnsureMobileBuild);
            Step("entrada por toque", EnsureLegacyInput);
            Step("URP", EnsureUrp);
            Step("material base", EnsureMaterial);
            Step("salvar", () => AssetDatabase.SaveAssets());
            Debug.Log(Tag + "Projeto configurado. Abra a cena " + ScenePath + " e aperte Play.");
        }

        static void Step(string name, Action action)
        {
            try { action(); }
            catch (Exception e) { Debug.LogWarning(Tag + "Etapa '" + name + "' falhou: " + e.GetType().Name + ": " + e.Message); }
        }

        // ------------------------------------------------------------------ helpers

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = asm.GetType(fullName, false); } catch { }
                if (t != null) return t;
            }
            return null;
        }

        // ------------------------------------------------------------------ scene

        static void EnsureScene(bool automatic)
        {
            bool created = false;
            if (!File.Exists(ScenePath))
            {
                EnsureFolder("Assets/Scenes");
                var active = SceneManager.GetActiveScene();
                bool untitled = string.IsNullOrEmpty(active.path);
                if (untitled && active.isDirty)
                {
                    Debug.LogWarning(Tag + "A cena atual tem alterações não salvas; a cena principal não foi criada. Salve e use OpwnWorld > Configurar projeto.");
                }
                else if (untitled)
                {
                    // Additive creation is not allowed while an untitled scene is open: replace it.
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                    created = true;
                }
                else
                {
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                    EditorSceneManager.CloseScene(scene, true);
                    created = true;
                }
                if (created) Debug.Log(Tag + "Cena criada: " + ScenePath);
            }

            if (File.Exists(ScenePath))
            {
                var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
                bool alreadyFirst = EditorBuildSettings.scenes.Length > 0 && EditorBuildSettings.scenes[0].path == ScenePath && EditorBuildSettings.scenes[0].enabled;
                foreach (var s in EditorBuildSettings.scenes)
                    if (s.path != ScenePath) list.Add(s);
                if (!alreadyFirst) EditorBuildSettings.scenes = list.ToArray();

                // First setup: leave the main scene open so pressing Play just works.
                var active = SceneManager.GetActiveScene();
                if (automatic && active.path != ScenePath && string.IsNullOrEmpty(active.path) && !active.isDirty)
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
        }

        // ------------------------------------------------------------------ player settings

        static void EnsurePlayerSettings()
        {
            string folderName = new DirectoryInfo(Path.GetDirectoryName(Application.dataPath)).Name;
            if (string.IsNullOrEmpty(PlayerSettings.companyName) || PlayerSettings.companyName == "DefaultCompany")
                PlayerSettings.companyName = "OpwnWorld";
            if (string.IsNullOrEmpty(PlayerSettings.productName) || PlayerSettings.productName == folderName || PlayerSettings.productName.StartsWith("New Unity Project"))
                PlayerSettings.productName = "OpwnWorld";

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // The lighting and the procedural textures are tuned for linear color space.
            try
            {
                if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
            }
            catch (Exception e) { Debug.LogWarning(Tag + "Não foi possível definir o espaço de cor Linear: " + e.Message); }
            // The game never reads the accelerometer: polling it costs battery on phones.
            try { PlayerSettings.accelerometerFrequency = 0; } catch { }

            SetBundleId(BuildTargetGroup.Android, "Android");
            SetBundleId(BuildTargetGroup.iOS, "iOS");
        }

        /// <summary>Uses the NamedBuildTarget API when it exists (Unity 2021.2+), otherwise the BuildTargetGroup one. All by reflection.</summary>
        static void SetBundleId(BuildTargetGroup group, string namedTargetField)
        {
            try
            {
                var ps = typeof(PlayerSettings);
                var namedType = FindType("UnityEditor.Build.NamedBuildTarget");
                object named = null;
                if (namedType != null)
                {
                    var prop = namedType.GetProperty(namedTargetField, BindingFlags.Public | BindingFlags.Static);
                    var field = namedType.GetField(namedTargetField, BindingFlags.Public | BindingFlags.Static);
                    named = prop != null ? prop.GetValue(null, null) : field != null ? field.GetValue(null) : null;
                }
                MethodInfo get = null, set = null;
                object key = group;
                if (named != null)
                {
                    get = ps.GetMethod("GetApplicationIdentifier", new[] { namedType });
                    set = ps.GetMethod("SetApplicationIdentifier", new[] { namedType, typeof(string) });
                    if (get != null && set != null) key = named;
                }
                if (get == null || set == null)
                {
                    get = ps.GetMethod("GetApplicationIdentifier", new[] { typeof(BuildTargetGroup) });
                    set = ps.GetMethod("SetApplicationIdentifier", new[] { typeof(BuildTargetGroup), typeof(string) });
                    key = group;
                }
                if (get == null || set == null) return;
                string current = get.Invoke(null, new[] { key }) as string;
                bool isDefault = string.IsNullOrEmpty(current) || current.StartsWith("com.DefaultCompany") || current.StartsWith("com.Company.") || current.StartsWith("com.unity3d.player");
                if (isDefault) set.Invoke(null, new[] { key, (object)BundleId });
            }
            catch (Exception e)
            {
                Debug.LogWarning(Tag + "Não foi possível definir o identificador do app (" + namedTargetField + "): " + e.Message);
            }
        }

        /// <summary>
        /// What decides the speed on a phone before a line of the game runs: Android code compiled ahead of time (IL2CPP)
        /// for 64-bit and for old 32-bit phones, a garbage collector that works in small slices instead of stopping a
        /// frame, and rendering on its own thread. Only what is still on a slower setting is changed.
        /// </summary>
        static void EnsureMobileBuild()
        {
            SetPerTarget("ScriptingBackend", BuildTargetGroup.Android, "Android", ScriptingImplementation.IL2CPP);
            try
            {
                var both = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
                if ((PlayerSettings.Android.targetArchitectures & both) != both) PlayerSettings.Android.targetArchitectures |= both;
            }
            catch (Exception e) { Debug.LogWarning(Tag + "Não foi possível definir as arquiteturas do Android: " + e.Message); }
            try { if (!PlayerSettings.gcIncremental) PlayerSettings.gcIncremental = true; } catch { }
            SetPerTarget("MobileMTRendering", BuildTargetGroup.Android, "Android", true);
            SetPerTarget("MobileMTRendering", BuildTargetGroup.iOS, "iOS", true);
        }

        /// <summary>PlayerSettings.Get/Set&lt;name&gt; for one platform, by NamedBuildTarget when this Unity has it, else by BuildTargetGroup.</summary>
        static void SetPerTarget(string name, BuildTargetGroup group, string namedTargetField, object value)
        {
            try
            {
                var ps = typeof(PlayerSettings);
                var namedType = FindType("UnityEditor.Build.NamedBuildTarget");
                MethodInfo get = null, set = null;
                object key = null;
                if (namedType != null)
                {
                    var prop = namedType.GetProperty(namedTargetField, BindingFlags.Public | BindingFlags.Static);
                    var field = namedType.GetField(namedTargetField, BindingFlags.Public | BindingFlags.Static);
                    key = prop != null ? prop.GetValue(null, null) : field != null ? field.GetValue(null) : null;
                    if (key != null)
                    {
                        get = ps.GetMethod("Get" + name, new[] { namedType });
                        set = ps.GetMethod("Set" + name, new[] { namedType, value.GetType() });
                    }
                }
                if (set == null)
                {
                    get = ps.GetMethod("Get" + name, new[] { typeof(BuildTargetGroup) });
                    set = ps.GetMethod("Set" + name, new[] { typeof(BuildTargetGroup), value.GetType() });
                    key = group;
                }
                if (set == null) return;
                if (get != null && Equals(get.Invoke(null, new[] { key }), value)) return;
                set.Invoke(null, new[] { key, value });
            }
            catch (Exception e)
            {
                Debug.LogWarning(Tag + "Não foi possível definir " + name + " (" + namedTargetField + "): " + e.Message);
            }
        }

        // ------------------------------------------------------------------ URP (reflection only)

        static RenderPipelineAsset GetDefaultPipeline()
        {
            var gs = typeof(GraphicsSettings);
            var p = gs.GetProperty("defaultRenderPipeline", BindingFlags.Public | BindingFlags.Static) ?? gs.GetProperty("renderPipelineAsset", BindingFlags.Public | BindingFlags.Static);
            return p != null ? p.GetValue(null, null) as RenderPipelineAsset : null;
        }

        static bool SetDefaultPipeline(RenderPipelineAsset asset)
        {
            var gs = typeof(GraphicsSettings);
            var p = gs.GetProperty("defaultRenderPipeline", BindingFlags.Public | BindingFlags.Static) ?? gs.GetProperty("renderPipelineAsset", BindingFlags.Public | BindingFlags.Static);
            if (p == null || !p.CanWrite) return false;
            p.SetValue(null, asset, null);
            return true;
        }

        static void EnsureUrp()
        {
            var assetType = FindType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset");
            if (assetType == null)
            {
                Debug.LogWarning(Tag + "Pacote URP não encontrado (com.unity.render-pipelines.universal). O jogo funciona no pipeline embutido, mas o alvo do projeto é URP: confira o Package Manager.");
                return;
            }
            var current = GetDefaultPipeline();
            if (current != null)
            {
                // Our own asset is re-tuned on every run (settings may have been added since it was created);
                // a pipeline asset chosen by someone else is left alone.
                if (AssetDatabase.GetAssetPath(current) == PipelinePath)
                {
                    TuneForMobile(current);
                    EditorUtility.SetDirty(current);
                    TuneQualityLevels(null);
                }
                Debug.Log(Tag + "Render pipeline já configurado: " + current.name);
                return;
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                var rendererType = FindType("UnityEngine.Rendering.Universal.UniversalRendererData") ?? FindType("UnityEngine.Rendering.Universal.ForwardRendererData");
                var rendererBase = FindType("UnityEngine.Rendering.Universal.ScriptableRendererData");
                if (rendererType == null || rendererBase == null)
                {
                    Debug.LogWarning(Tag + "Tipos do renderer URP não encontrados. Crie o asset manualmente: Assets > Create > Rendering > URP Asset (with Universal Renderer) e atribua em Project Settings > Graphics.");
                    return;
                }
                EnsureFolder(SettingsFolder);

                var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableObject>(RendererPath);
                if (rendererData == null)
                {
                    rendererData = ScriptableObject.CreateInstance(rendererType);
                    AssetDatabase.CreateAsset(rendererData, RendererPath);
                    TryFillRendererResources(rendererData, rendererType);
                    EditorUtility.SetDirty(rendererData);
                }

                MethodInfo create = null;
                foreach (var m in assetType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                {
                    if (m.Name != "Create") continue;
                    var ps = m.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType.IsAssignableFrom(rendererType)) { create = m; break; }
                }
                if (create == null)
                {
                    Debug.LogWarning(Tag + "UniversalRenderPipelineAsset.Create não encontrado nesta versão do URP. Crie o asset manualmente (Assets > Create > Rendering > URP Asset) e atribua em Project Settings > Graphics.");
                    return;
                }
                pipeline = create.Invoke(null, new object[] { rendererData }) as RenderPipelineAsset;
                if (pipeline == null)
                {
                    Debug.LogWarning(Tag + "Não foi possível criar o asset do URP.");
                    return;
                }
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                TuneForMobile(pipeline);
                EditorUtility.SetDirty(pipeline);
                AssetDatabase.SaveAssets();
            }

            if (!SetDefaultPipeline(pipeline))
            {
                Debug.LogWarning(Tag + "Não foi possível atribuir o URP em Graphics Settings. Atribua manualmente o asset " + PipelinePath + ".");
                return;
            }
            TuneQualityLevels(pipeline);
            Debug.Log(Tag + "URP configurado: " + PipelinePath);
        }

        /// <summary>
        /// Same lean settings on every quality level (phones use whichever is the default for their platform):
        /// no vSync wait (the game paces itself with Application.targetFrameRate), per-texture anisotropy only,
        /// no realtime reflection probes or soft particles. Assigns the pipeline too when one is given.
        /// </summary>
        static void TuneQualityLevels(RenderPipelineAsset pipeline)
        {
            int level = QualitySettings.GetQualityLevel();
            int count = QualitySettings.names.Length;
            for (int i = 0; i < count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                if (pipeline != null) QualitySettings.renderPipeline = pipeline;
                try
                {
                    QualitySettings.vSyncCount = 0;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                    QualitySettings.realtimeReflectionProbes = false;
                    QualitySettings.softParticles = false;
                }
                catch { }
            }
            QualitySettings.SetQualityLevel(level, false);
        }

        /// <summary>Older URP versions keep shader references inside the renderer data; fill them like the package's own menu does.</summary>
        static void TryFillRendererResources(ScriptableObject rendererData, Type rendererType)
        {
            try
            {
                var reloader = FindType("UnityEngine.Rendering.ResourceReloader");
                var reload = reloader != null ? reloader.GetMethod("ReloadAllNullIn", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(object), typeof(string) }, null) : null;
                if (reload != null) reload.Invoke(null, new object[] { rendererData, "Packages/com.unity.render-pipelines.universal" });
            }
            catch { }
            try
            {
                var ppType = FindType("UnityEngine.Rendering.Universal.PostProcessData");
                var field = rendererType.GetField("postProcessData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var getDefault = ppType != null ? ppType.GetMethod("GetDefaultPostProcessData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) : null;
                if (field != null && getDefault != null && field.GetValue(rendererData) == null)
                    field.SetValue(rendererData, getDefault.Invoke(null, null));
            }
            catch { }
        }

        /// <summary>
        /// Mobile-friendly defaults. Every value is optional: public properties are set by reflection when they
        /// exist in this URP version, the ones that only exist as serialized fields through SerializedObject.
        /// One directional light with one soft shadow cascade, no HDR, no depth/opaque copies, SRP Batcher on
        /// (the world is a few big combined meshes sharing one shader variant). Post-processing is not enabled.
        /// </summary>
        static void TuneForMobile(RenderPipelineAsset pipeline)
        {
            TrySet(pipeline, "supportsHDR", false);
            TrySet(pipeline, "msaaSampleCount", 2);
            TrySet(pipeline, "renderScale", 1f);
            TrySet(pipeline, "shadowDistance", 60f);
            TrySet(pipeline, "shadowCascadeCount", 1);
            TrySet(pipeline, "supportsSoftShadows", true);
            TrySet(pipeline, "supportsCameraDepthTexture", false);
            TrySet(pipeline, "supportsCameraOpaqueTexture", false);
            TrySet(pipeline, "useSRPBatcher", true);
            TrySet(pipeline, "supportsDynamicBatching", false);
            TrySet(pipeline, "maxAdditionalLightsCount", 4);
            TrySet(pipeline, "colorGradingLutSize", 16);
            try
            {
                var so = new SerializedObject(pipeline);
                SetInt(so, "m_MainLightShadowmapResolution", 2048);
                SetInt(so, "m_AdditionalLightsRenderingMode", 2);        // per vertex: free while the scene has only the sun
                SetBool(so, "m_AdditionalLightShadowsSupported", false);
                SetBool(so, "m_SoftShadowsSupported", true);
                SetInt(so, "m_SoftShadowQuality", 1);                    // low (URP 14+)
                SetBool(so, "m_SupportsLightCookies", false);
                SetBool(so, "m_ReflectionProbeBlending", false);
                SetBool(so, "m_ReflectionProbeBoxProjection", false);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            catch { }
        }

        static void SetInt(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null && (p.propertyType == SerializedPropertyType.Integer || p.propertyType == SerializedPropertyType.Enum)) p.intValue = value;
        }

        static void SetBool(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value;
        }

        static void TrySet(object target, string property, object value)
        {
            try
            {
                var p = target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.CanWrite && p.PropertyType.IsInstanceOfType(value)) p.SetValue(target, value, null);
            }
            catch { }
        }

        // ------------------------------------------------------------------ base material

        static void EnsureMaterial()
        {
            bool urp = GetDefaultPipeline() != null || GraphicsSettings.currentRenderPipeline != null;
            Shader shader = urp ? Shader.Find("Universal Render Pipeline/Lit") : null;
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogWarning(Tag + "Nenhum shader Lit encontrado para o material base.");
                return;
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                EnsureFolder(MaterialFolder);
                mat = new Material(shader) { name = "OpwnLit" };
                Configure(mat);
                AssetDatabase.CreateAsset(mat, MaterialPath);
                Debug.Log(Tag + "Material base criado: " + MaterialPath + " (" + shader.name + ")");
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
                Configure(mat);
                EditorUtility.SetDirty(mat);
                Debug.Log(Tag + "Material base atualizado para o shader " + shader.name);
            }
        }

        static void Configure(Material mat)
        {
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.08f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            mat.enableInstancing = true;
        }
    }
}
