using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.U2D;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace AirportFlow.Editor
{
    [InitializeOnLoad]
    public static class AirportFlowSetup
    {
        internal const string Root = "Assets/AirportFlow";
        internal const string ScenePath = Root + "/Scenes/Operations.unity";
        internal const string ProfilePath = Root + "/Settings/iPhone Device.asset";
        internal const string PlaceholderBundleId = "com.airportflow.mobile";
        private const string PipelinePath = Root + "/Settings/AirportFlow2D.asset";
        private const string RendererPath = Root + "/Settings/AirportFlowRenderer.asset";
        private const string SetupStamp = Root + "/Settings/SetupVersion.txt";

        static AirportFlowSetup()
        {
            if (!Application.isBatchMode && !File.Exists(SetupStamp))
                EditorApplication.delayCall += OpenFirstTime;
        }

        private static void OpenFirstTime()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || AssetDatabase.IsAssetImportWorkerProcess()) return;
            if (File.Exists(SetupStamp)) return;
            var current = SceneManager.GetActiveScene();
            if (current.isDirty) return;
            SetupGame();
        }

        [MenuItem("Tools/Airport Flow/Setup Game", priority = 0)]
        public static void SetupGame()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode before configuring Airport Flow.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Root + "/Settings");
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();
            ImportSprites();
            ConfigureSpriteAtlas();
            Material unlit = ConfigurePipeline();
            SpriteRenderer small = Prefab("Aircraft Small", "Aircraft", unlit, 9);
            SpriteRenderer medium = Prefab("Aircraft Medium", "AircraftMedium", unlit, 9);
            SpriteRenderer runway = Prefab("Runway 09-27", "Runway", unlit, 1);
            SpriteRenderer taxiway = Prefab("Taxiway Segment", "Taxiway", unlit, 3);
            SpriteRenderer gate = Prefab("Gate Stand", "Gate", unlit, 5);
            ConfigurePlayer();
            ConfigureScene(small, medium, runway, taxiway, gate, unlit);
            RegisterScene();
            if (!File.Exists(SetupStamp))
            {
                File.WriteAllText(SetupStamp, "1\n");
                AssetDatabase.ImportAsset(SetupStamp);
            }
            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                EnsureIosProfile();
            else
                Debug.Log("Airport Flow scene is ready. Install iOS Build Support on macOS to create the iPhone profile and export Xcode.");
            AssetDatabase.SaveAssets();
            Debug.Log("Airport Flow setup complete. Open Operations and press Play.");
        }

        private static void ImportSprites()
        {
            const string folder = Root + "/Resources/AirportFlow";
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] {folder}))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                bool rounded = Path.GetFileNameWithoutExtension(path) == "Rounded";
                Vector4 border = rounded ? new Vector4(11, 11, 11, 11) : Vector4.zero;
                float ppu = rounded ? 100 : 60;
                bool spriteChanged = importer.textureType != TextureImporterType.Sprite ||
                    importer.spritePixelsPerUnit != ppu || importer.spriteBorder != border ||
                    importer.npotScale != TextureImporterNPOTScale.None;
                if (spriteChanged)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = ppu;
                    importer.spriteBorder = border;
                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    importer.SetTextureSettings(settings);
                    importer.alphaIsTransparency = true;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.mipmapEnabled = false;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.wrapMode = TextureWrapMode.Clamp;
                }
                var device = importer.GetPlatformTextureSettings("iPhone");
                var format = Path.GetFileNameWithoutExtension(path).StartsWith("Field", StringComparison.Ordinal)
                    ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4;
                bool deviceChanged = !device.overridden || device.maxTextureSize != 2048 || device.format != format;
                if (deviceChanged)
                {
                    device.overridden = true;
                    device.maxTextureSize = 2048;
                    device.format = format;
                    importer.SetPlatformTextureSettings(device);
                }
                if (spriteChanged || deviceChanged) importer.SaveAndReimport();
            }
        }

        internal const string AtlasPath = Root + "/Settings/AirportWorld.spriteatlasv2";

        private static void ConfigureSpriteAtlas()
        {
            var world = new System.Collections.Generic.List<UnityEngine.Object>();
            const string folder = Root + "/Resources/AirportFlow";
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] {folder}))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                if (name.StartsWith("Field", StringComparison.Ordinal) || name == "Rounded" || name.StartsWith("Icon", StringComparison.Ordinal)) continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite && !world.Contains(sprite)) world.Add(sprite);
            }
            if (world.Count < 20) throw new InvalidOperationException("Airport world sprites have not finished importing.");
            var source = new SpriteAtlasAsset();
            source.Add(world.ToArray());
            SpriteAtlasAsset.Save(source, AtlasPath);
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceSynchronousImport);
            if (!(AssetImporter.GetAtPath(AtlasPath) is SpriteAtlasImporter importer))
                throw new InvalidOperationException("Could not import the Airport Flow Sprite Atlas V2.");
            importer.packingSettings = new SpriteAtlasPackingSettings { enableRotation = false, enableTightPacking = false, padding = 4 };
            importer.textureSettings = new SpriteAtlasTextureSettings { readable = false, generateMipMaps = false,
                sRGB = true, filterMode = FilterMode.Bilinear };
            importer.SetPlatformSettings(new TextureImporterPlatformSettings { name = "iPhone", overridden = true,
                maxTextureSize = 2048, format = TextureImporterFormat.ASTC_4x4 });
            importer.includeInBuild = true;
            importer.SaveAndReimport();
        }

        private static Material ConfigurePipeline()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererPath);
            if (!renderer)
            {
                renderer = ScriptableObject.CreateInstance<Renderer2DData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (!pipeline)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            pipeline.supportsHDR = false;
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.msaaSampleCount = 1;
            pipeline.shadowDistance = 0;
            pipeline.useSRPBatcher = true;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            EditorUtility.SetDirty(pipeline);

            const string materialPath = Root + "/Resources/AirportFlow/SpriteUnlit.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (!shader) throw new InvalidOperationException("Universal 2D Sprite Unlit shader could not be loaded. Verify the URP package resolved.");
                material = new Material(shader) { name = "Airport Flow Sprite Unlit" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            return material;
        }

        private static SpriteRenderer Prefab(string name, string texture, Material material, int order)
        {
            string path = Root + "/Prefabs/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing.GetComponent<SpriteRenderer>();
            var obj = new GameObject(name);
            try
            {
                var renderer = obj.AddComponent<SpriteRenderer>();
                renderer.sprite = LoadSprite(texture);
                renderer.sharedMaterial = material;
                renderer.sortingOrder = order;
                return PrefabUtility.SaveAsPrefabAsset(obj, path).GetComponent<SpriteRenderer>();
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        private static Sprite LoadSprite(string texture)
        {
            string path = Root + "/Resources/AirportFlow/" + texture + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite) throw new InvalidOperationException("Missing sprite " + path);
            return sprite;
        }

        private static T FindRoot<T>(Scene scene, string name) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == name && root.TryGetComponent<T>(out var component)) return component;
            return null;
        }

        private static void ConfigureScene(SpriteRenderer small, SpriteRenderer medium, SpriteRenderer runway,
            SpriteRenderer taxiway, SpriteRenderer gate, Material unlit)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = File.Exists(ScenePath)
                    ? EditorSceneManager.OpenScene(ScenePath)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            AirportSession session = null;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var candidate in root.GetComponentsInChildren<AirportSession>(true))
            {
                if (session) throw new InvalidOperationException("Operations contains multiple AirportSession components.");
                session = candidate;
            }
            if (!session) session = new GameObject("Airport Flow", typeof(AirportSession)).GetComponent<AirportSession>();
            if (!session.airportCamera)
            {
                session.airportCamera = FindRoot<Camera>(scene, "Airport Camera");
                if (!session.airportCamera)
                {
                    var camera = new GameObject("Airport Camera", typeof(Camera)).GetComponent<Camera>();
                    camera.gameObject.tag = "MainCamera";
                    camera.transform.position = new Vector3(12, 7, -10);
                    camera.orthographic = true;
                    camera.orthographicSize = 7.5f;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color32(241, 238, 231, 255);
                    camera.allowHDR = camera.allowMSAA = false;
                    session.airportCamera = camera;
                }
            }

            if (!session.fieldRoot)
            {
                session.fieldRoot = FindRoot<Transform>(scene, "Airfield");
                if (!session.fieldRoot) session.fieldRoot = new GameObject("Airfield").transform;
            }
            var field = session.fieldRoot;
            var fieldObject = field.Find("Field");
            if (!fieldObject)
            {
                var scenery = new GameObject("Field", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                scenery.transform.SetParent(field, false);
                scenery.transform.localPosition = new Vector3(12, 7);
                scenery.sprite = LoadSprite("FieldICN");
                scenery.sharedMaterial = unlit;
                scenery.sortingOrder = -10;
            }
            else if (fieldObject.TryGetComponent<SpriteRenderer>(out var existingScenery) && !existingScenery.sprite)
                existingScenery.sprite = LoadSprite("FieldICN");

            if (!field.Find("Runway 09-27"))
            {
                var runwayInstance = (GameObject)PrefabUtility.InstantiatePrefab(runway.gameObject, field);
                runwayInstance.name = "Runway 09-27";
                runwayInstance.transform.localPosition = new Vector3(12.5f, 10.22f);
            }

            if (!session.canvas)
            {
                session.canvas = FindRoot<Canvas>(scene, "Operations Canvas");
                if (!session.canvas)
                    session.canvas = new GameObject("Operations Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            }
            AirportSession.SetupCanvas(session.canvas);
            var events = FindRoot<EventSystem>(scene, "Input System");
            if (!events) events = FindRoot<EventSystem>(scene, "EventSystem");
            if (!events) events = new GameObject("Input System", typeof(EventSystem)).GetComponent<EventSystem>();
            if (!events.GetComponent<InputSystemUIInputModule>()) events.gameObject.AddComponent<InputSystemUIInputModule>();
            var legacy = events.GetComponent<StandaloneInputModule>();
            if (legacy) legacy.enabled = false;

            if (!session.runway) session.runway = runway;
            if (!session.smallAircraft) session.smallAircraft = small;
            if (!session.mediumAircraft) session.mediumAircraft = medium;
            if (!session.taxiway) session.taxiway = taxiway;
            if (!session.gate) session.gate = gate;
            if (!session.editorPreview)
            {
                var preview = FindRoot<Transform>(scene, "Editor Preview - Coastal");
                if (!preview) preview = FindRoot<Transform>(scene, "Editor Preview");
                if (preview && preview.CompareTag("EditorOnly")) session.editorPreview = preview.gameObject;
            }
            if (session.editorPreview && session.editorPreview.name == "Editor Preview" &&
                session.editorPreview.CompareTag("EditorOnly") &&
                session.editorPreview.transform.Find("Initial Operations HUD"))
            {
                UnityEngine.Object.DestroyImmediate(session.editorPreview);
                session.editorPreview = null;
            }
            if (!session.editorPreview) session.AuthorPreview();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save the Airport Flow Operations scene.");
        }

        private static void RegisterScene()
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var scene in EditorBuildSettings.scenes)
                if (scene.path != ScenePath) scenes.Add(scene);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void ConfigurePlayer()
        {
            if (string.IsNullOrWhiteSpace(PlayerSettings.iOS.applicationDisplayName))
                PlayerSettings.iOS.applicationDisplayName = "Airport Flow";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(NamedBuildTarget.iOS, (int)AppleMobileArchitecture.ARM64);
            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] {GraphicsDeviceType.Metal});
            }
            if (string.IsNullOrWhiteSpace(PlayerSettings.iOS.buildNumber)) PlayerSettings.iOS.buildNumber = "1";
            if (string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion)) PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.requiresPersistentWiFi = false;
            PlayerSettings.iOS.requiresFullScreen = true;
            string bundleId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            if (string.IsNullOrEmpty(bundleId) || bundleId.StartsWith("com.DefaultCompany.", StringComparison.OrdinalIgnoreCase) ||
                bundleId.StartsWith("com.unity.", StringComparison.OrdinalIgnoreCase))
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, PlaceholderBundleId);
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings.Length > 0)
            {
                var serialized = new SerializedObject(settings[0]);
                var input = serialized.FindProperty("activeInputHandler");
                if (input != null && input.intValue != 1)
                {
                    input.intValue = 1;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                var icon = RequireReleaseTexture("AppIcon", 1024);
                var launch = RequireReleaseTexture("LaunchMark", 512);
                PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundConstant);
                PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPhoneLandscapeImage);
                foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.iOS))
                {
                    var slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.iOS, kind);
                    foreach (var slot in slots)
                        if (!slot.GetTexture(0)) slot.SetTexture(icon, 0);
                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.iOS, kind, slots);
                }
            }
        }

        private static Texture2D RequireReleaseTexture(string name, int size)
        {
            string path = Root + "/Art/" + name + ".png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture || texture.width != size || texture.height != size)
                throw new InvalidOperationException("Missing or incorrectly sized release artwork: " + path);
            return texture;
        }

        private static BuildProfile EnsureIosProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if (profile) return profile;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                throw new InvalidOperationException("Install iOS Build Support for the current Unity Editor.");
            // Unity 6.3 exposes profile activation and build publicly but platform-specific creation is internal.
            var factory = typeof(BuildProfile).GetMethod("CreateInstance", BindingFlags.Static | BindingFlags.NonPublic,
                null, new[] {typeof(BuildTarget), typeof(StandaloneBuildSubtarget)}, null);
            if (factory == null)
            {
                Debug.LogWarning("This Unity patch has a different Build Profile API. Use File > Build Profiles to add iOS.");
                return null;
            }
            try
            {
                profile = factory.Invoke(null, new object[] {BuildTarget.iOS, StandaloneBuildSubtarget.Player}) as BuildProfile;
                if (!profile) return null;
                profile.name = "iPhone Device";
                profile.overrideGlobalScenes = true;
                profile.scenes = new[] {new EditorBuildSettingsScene(ScenePath, true)};
                AssetDatabase.CreateAsset(profile, ProfilePath);
                AssetDatabase.SaveAssets();
                return profile;
            }
            catch (TargetInvocationException ex)
            {
                Debug.LogWarning("Could not create iPhone Device profile automatically. Add iOS in File > Build Profiles. " +
                    (ex.InnerException?.Message ?? ex.Message));
                return null;
            }
        }

        [MenuItem("Tools/Airport Flow/iOS Settings", priority = 20)]
        public static void OpenIosSettings() => AirportIosSettings.ShowWindow();

        [MenuItem("Tools/Airport Flow/Prepare iPhone Build Profile", priority = 21)]
        public static void PrepareIosBuildProfile()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                throw new InvalidOperationException("Install iOS Build Support for the current Unity Editor.");
            if (!File.Exists(SetupStamp) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) SetupGame();
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException("Save the Operations scene before preparing the iPhone profile.");
            ConfigurePlayer();
            EnsureIosProfile();
            AssetDatabase.SaveAssets();
            Debug.Log("iPhone player settings prepared. Open File > Build Profiles to select the iOS profile.");
        }

        [MenuItem("Tools/Airport Flow/Export iOS Xcode Project", priority = 22)]
        public static void ExportIos()
        {
            if (Application.platform != RuntimePlatform.OSXEditor)
                throw new PlatformNotSupportedException("iOS export requires the macOS Unity Editor and Xcode.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                throw new InvalidOperationException("Install iOS Build Support for this Unity Editor.");
            CheckAppleSdk();
            if (!File.Exists(SetupStamp) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) SetupGame();
            if (!File.Exists(SetupStamp) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException("Run Setup Game and save the Operations scene before exporting.");
            ImportSprites();
            ConfigureSpriteAtlas();
            ConfigurePlayer();
            string folder = Environment.GetEnvironmentVariable("AIRPORT_FLOW_IOS_OUTPUT");
            if (string.IsNullOrWhiteSpace(folder)) folder = Path.GetFullPath("Builds/iOS");
            if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length > 0)
                throw new IOException("The export directory is not empty. Set AIRPORT_FLOW_IOS_OUTPUT to a fresh directory.");
            string bundleId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            if (!IsValidBundleId(bundleId) || bundleId == PlaceholderBundleId)
                throw new InvalidOperationException("Set your own iOS bundle identifier in Tools > Airport Flow > iOS Settings.");
            string buildOverride = Environment.GetEnvironmentVariable("AIRPORT_FLOW_IOS_BUILD_NUMBER");
            if (!string.IsNullOrEmpty(buildOverride))
            {
                if (!IsValidBuildNumber(buildOverride))
                    throw new InvalidOperationException("AIRPORT_FLOW_IOS_BUILD_NUMBER must be a positive integer.");
                PlayerSettings.iOS.buildNumber = buildOverride;
            }
            if (!IsValidAppVersion(PlayerSettings.bundleVersion) || !IsValidBuildNumber(PlayerSettings.iOS.buildNumber))
                throw new InvalidOperationException("Set a valid app version and build number in Tools > Airport Flow > iOS Settings.");
            var profile = EnsureIosProfile();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                if (Application.isBatchMode)
                    throw new InvalidOperationException("Pass -buildTarget iOS when starting the Editor in batch mode.");
                if (profile) BuildProfile.SetActiveBuildProfile(profile);
                else EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.iOS, BuildTarget.iOS);
                Debug.Log("Switching to iOS. Once Unity finishes importing, run Export iOS Xcode Project again.");
                return;
            }
            if (profile && BuildProfile.GetActiveBuildProfile() != profile)
            {
                BuildProfile.SetActiveBuildProfile(profile);
                if (!Application.isBatchMode)
                {
                    Debug.Log("iPhone Device profile selected. Export again when the profile finishes switching.");
                    return;
                }
            }
            if (profile)
            {
                var enabledScenes = Array.FindAll(profile.GetScenesForBuild(), scene => scene.enabled);
                if (enabledScenes.Length == 0 || enabledScenes[0].path != ScenePath)
                    throw new InvalidOperationException("In the iPhone Device Build Profile, enable Operations as the first scene.");
            }
            Directory.CreateDirectory(folder);
            BuildReport report = profile
                ? BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions {buildProfile = profile, locationPathName = folder, options = BuildOptions.StrictMode})
                : BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] {ScenePath}, locationPathName = folder, target = BuildTarget.iOS, options = BuildOptions.StrictMode
                });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("iOS export failed: " + report.summary.result + ". See the Editor log.");
            Debug.Log("Xcode project exported to " + folder);
        }

        private static void CheckAppleSdk()
        {
            using (var xcrun = Process.Start(new ProcessStartInfo
                   {
                       FileName = "/usr/bin/xcrun", Arguments = "--sdk iphoneos --show-sdk-version",
                       UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
                   }))
            {
                if (xcrun == null || !xcrun.WaitForExit(10000))
                    throw new InvalidOperationException("Could not query the iPhoneOS SDK using xcrun.");
                string value = xcrun.StandardOutput.ReadToEnd().Trim();
                string error = xcrun.StandardError.ReadToEnd().Trim();
                if (xcrun.ExitCode != 0 || !TryParseSdk(value, out var sdk))
                    throw new InvalidOperationException("Select an Xcode installation with an iPhoneOS SDK. xcrun reported: " + value + " " + error);
                string minimum = Environment.GetEnvironmentVariable("AIRPORT_FLOW_IOS_MIN_SDK");
                if (!string.IsNullOrWhiteSpace(minimum))
                {
                    if (!TryParseSdk(minimum, out var required))
                        throw new InvalidOperationException("AIRPORT_FLOW_IOS_MIN_SDK must be a version number.");
                    if (sdk < required)
                        throw new InvalidOperationException("Selected iPhoneOS SDK " + value + " is below the configured submission minimum " + minimum + ".");
                }
                else Debug.LogWarning("SDK detected for local export. Verify the current App Store minimum before archiving for distribution.");
                Debug.Log("Selected iPhoneOS SDK: " + value);
            }
        }

        private static bool TryParseSdk(string value, out Version version) =>
            Version.TryParse(value.Contains(".") ? value : value + ".0", out version);

        internal static bool IsValidBundleId(string bundleId) =>
            !string.IsNullOrWhiteSpace(bundleId) && Regex.IsMatch(bundleId, @"\A[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+\z");

        internal static bool IsValidAppVersion(string version) =>
            Regex.IsMatch(version ?? "", @"\A[0-9]+(?:\.[0-9]+){0,2}\z");

        internal static bool IsValidBuildNumber(string build) =>
            Regex.IsMatch(build ?? "", @"\A[1-9][0-9]*\z");
    }

    internal sealed class AirportIosSettings : EditorWindow
    {
        private string bundleId;
        private string buildNumber;
        private string marketingVersion;
        private string displayName;

        internal static void ShowWindow()
        {
            var window = GetWindow<AirportIosSettings>("Airport Flow iOS");
            window.bundleId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            window.buildNumber = PlayerSettings.iOS.buildNumber;
            window.marketingVersion = PlayerSettings.bundleVersion;
            window.displayName = PlayerSettings.iOS.applicationDisplayName;
            window.minSize = new Vector2(470, 230);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("iPhone Device", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Metal  •  ARM64  •  IL2CPP  •  iOS 15+  •  Landscape\nSelect your Apple development team in Xcode after export.", MessageType.Info);
            displayName = EditorGUILayout.TextField("App Display Name", displayName);
            bundleId = EditorGUILayout.TextField("Bundle Identifier", bundleId);
            marketingVersion = EditorGUILayout.TextField("App Version", marketingVersion);
            buildNumber = EditorGUILayout.TextField("Build Number", buildNumber);
            bool valid = !string.IsNullOrWhiteSpace(displayName) && AirportFlowSetup.IsValidBundleId(bundleId) &&
                AirportFlowSetup.IsValidAppVersion(marketingVersion) && AirportFlowSetup.IsValidBuildNumber(buildNumber);
            using (new EditorGUI.DisabledScope(!valid))
                if (GUILayout.Button("Save iOS Settings"))
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, bundleId);
                    PlayerSettings.iOS.applicationDisplayName = displayName.Trim();
                    PlayerSettings.bundleVersion = marketingVersion;
                    PlayerSettings.iOS.buildNumber = buildNumber;
                    AssetDatabase.SaveAssets();
                    ShowNotification(new GUIContent("Saved"));
                }
        }
    }
}
