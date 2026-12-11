using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.U2D;
using UnityEditor.U2D;

namespace AirportFlow.Editor
{
    public static class AirportFlowVerification
    {
        // Run with -executeMethod AirportFlow.Editor.AirportFlowVerification.Verify.
        public static void Verify()
        {
            AirportFlowSetup.SetupGame();
            EditorSceneManager.OpenScene(AirportFlowSetup.ScenePath);
            var session = UnityEngine.Object.FindFirstObjectByType<AirportSession>();
            Check(session && session.airportCamera && session.canvas && session.fieldRoot, "Scene and camera/canvas references");
            Check(session.airportCamera.orthographic && session.canvas.renderMode == RenderMode.ScreenSpaceOverlay &&
                session.canvas.GetComponent<GraphicRaycaster>(), "Top-down camera and interactive canvas");
            var input = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            Check(input && input.GetComponent<InputSystemUIInputModule>(), "Input System event module");
            foreach (var prefab in new[] {session.smallAircraft, session.mediumAircraft, session.runway, session.taxiway, session.gate})
                Check(prefab && prefab.sprite && PrefabUtility.IsPartOfPrefabAsset(prefab), "Generated prefab with sprite");
            foreach (string asset in new[] {"Field", "FieldICN", "FieldKIX", "FieldFUK", "FieldHND", "FieldAMS", "FieldLHR", "Runway", "Aircraft", "AircraftMedium", "AircraftLarge",
                "AircraftShadow", "RunwayHold", "RunwayAux", "TerminalAnnex", "IconPlay", "IconPause", "IconTaxiway", "IconInspect", "IconGate", "IconRemove",
                "IconMenu", "IconFlight", "Progress00", "Progress16"})
                Check(Resources.Load<Sprite>("AirportFlow/" + asset), "Imported coastal sprite: " + asset);
            foreach (string code in new[] { "ICN", "KIX", "FUK", "HND", "AMS", "LHR", "SFO", "HKG", "CDG" })
                Check(Resources.Load<Sprite>("AirportFlow/FieldGeo" + code), "Imported geographic airport: " + code);
            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(AirportFlowSetup.Root + "/Art/AppIcon.png");
            var launchMark = AssetDatabase.LoadAssetAtPath<Texture2D>(AirportFlowSetup.Root + "/Art/LaunchMark.png");
            Check(appIcon && appIcon.width == 1024 && appIcon.height == 1024, "1024px app icon source");
            Check(launchMark && launchMark.width == 512 && launchMark.height == 512, "512px launch artwork");
            Check(Resources.Load<Font>("AirportFlow/Typography/OpenSans-Regular") &&
                Resources.Load<Font>("AirportFlow/Typography/OpenSans-Bold"), "Bundled typography");
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AirportFlowSetup.AtlasPath);
            var atlasImporter = AssetImporter.GetAtPath(AirportFlowSetup.AtlasPath) as SpriteAtlasImporter;
            Check(atlas && atlasImporter && atlasImporter.includeInBuild &&
                atlasImporter.GetPlatformSettings("iPhone").format == TextureImporterFormat.ASTC_4x4,
                "World Sprite Atlas V2 and iPhone ASTC policy");
            var theme = Resources.Load<AudioClip>("AirportFlow/Audio/Music");
            var tension = Resources.Load<AudioClip>("AirportFlow/Audio/Tension");
            Check(theme && tension && theme.samples == tension.samples &&
                theme.frequency == tension.frequency, "Phase-aligned audio stems");
            foreach (AirportCue cue in Enum.GetValues(typeof(AirportCue)))
                Check(Resources.Load<AudioClip>("AirportFlow/Audio/" + cue), "Audio cue: " + cue);
            var pipeline = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            Check(pipeline != null && pipeline.rendererDataList.Length > 0 && pipeline.rendererDataList[0] is Renderer2DData, "Universal 2D renderer");
            Check(Array.Exists(EditorBuildSettings.scenes, scene => scene.enabled && scene.path == AirportFlowSetup.ScenePath), "Registered build scene");
            var model = new AirportModel(42);
            for (int tick = 0; tick < 3200; tick++)
            {
                foreach (var flight in model.Data.flights)
                {
                    if (flight.state == FlightState.Ready) model.Depart(flight.id);
                    if (flight.state == FlightState.Holding)
                        foreach (var target in model.Data.gates)
                            if (model.Assign(flight.id, target.id)) break;
                }
                if (model.Data.reward) model.ClaimReward(model.RewardChoices()[0]);
                model.Tick();
                Check(AirportModel.IsValidSave(model.Data), "Simulation resource invariants");
            }
            Check(model.Data.flightsHandled >= 3 && model.Data.diversions == 0, "Arrival, servicing and takeoff");
            var protectedPath = new AirportModel(8);
            Check(protectedPath.Assign(1, 1), "Reserved gate assignment");
            int outbound = AirportModel.EdgeKey(AirportModel.Node(5, 9), AirportModel.Entry);
            Check(!protectedPath.EditTaxiway(outbound, -1), "Occupied gate must retain a departure route");
            string json = JsonUtility.ToJson(model.Data);
            var restored = JsonUtility.FromJson<AirportData>(json);
            Check(AirportModel.IsValidSave(restored) && restored.score == model.Data.score, "Unity JsonUtility snapshot round trip");
            var rollout = new AirportModel(22);
            var medium = rollout.Spawn(true, true);
            Check(rollout.Assign(medium.id, 2), "Medium landing clearance");
            rollout.Tick();
            for (int i = 0; i < 180 && medium.state == FlightState.Landing; i++) rollout.Tick();
            Check(medium.state == FlightState.RunwayExit && rollout.RunwayOccupied && medium.bufferNodePlusOne > 0,
                "Runway remains exclusive through the first exit leg");
            var restoredRollout = JsonUtility.FromJson<AirportData>(JsonUtility.ToJson(rollout.Data));
            Check(AirportModel.IsValidSave(restoredRollout) && new AirportModel(restoredRollout).RunwayOccupied,
                "Unity serialization retains occupied runway and medium exit buffer");
            Debug.Log("Airport Flow setup, assets, simulation and Unity serialization checks passed.");
        }

        private static void Check(bool passed, string target)
        {
            if (!passed) throw new InvalidOperationException("Airport Flow verification failed: " + target);
        }
    }
}
