using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace AirportFlow
{
    [DisallowMultipleComponent]
    public sealed class AirportSession : MonoBehaviour
    {
        public Camera airportCamera;
        public Canvas canvas;
        public Transform fieldRoot;
        public GameObject editorPreview;
        public SpriteRenderer smallAircraft, mediumAircraft, runway, taxiway, gate;
        internal AirportModel Model { get; private set; }
        internal Tool Mode { get; private set; }
        internal enum Tool { Inspect, Build, Gate, Remove }
        internal int Selected { get; private set; }
        internal int SelectedGate { get; private set; }
        internal int SelectedEdge { get; private set; } = -1;
        internal bool Paused { get; private set; } = true;
        internal bool Haptics { get; private set; }
        internal int Speed { get; private set; } = 1;
        internal int Best { get; private set; }
        internal bool Menu { get; private set; }
        internal bool Home => activity.AtHome;
        internal bool DifficultyPicker { get; private set; }
        internal bool StagePicker { get; private set; }
        internal int NextStage { get; private set; }
        internal bool MissionPicker { get; private set; }
        internal AirportMission PendingMission { get; private set; }
        internal AirportDifficulty NextDifficulty { get; private set; } = AirportDifficulty.Relaxed;
        internal bool CanContinue => activity.HasRun && !Model.Ended && !Model.CampaignCleared;
        internal bool PauseMenu { get; private set; }
        internal bool ControlMenu { get; private set; }
        internal bool FacilityMenu { get; private set; }
        internal AirportFacility? PendingFacility { get; private set; }
        internal bool UpdatesMenu { get; private set; }
        internal AirportContentUpdates ContentUpdates { get; private set; }
        internal bool TrafficMenu { get; private set; }
        internal bool AudioMenu { get; private set; }
        internal bool Prefer30 { get; private set; }
        internal int FrameTarget { get; private set; } = 60;
        internal AirportSoundscape Sound { get; private set; }
        internal TrafficComparison TrafficStudy { get; private set; } = new TrafficComparison();
        internal bool ConfirmRestart { get; private set; }
        internal bool SitePicker { get; private set; }
        internal bool MediumGate { get; private set; }
        internal bool LargeGate { get; private set; }
        internal AirportSite NextSite { get; private set; }
        internal string SiteHint => AirportContent.SiteHint(NextSite);
        internal bool CanAutoStart { get; private set; }
        internal bool Modal => Home || PauseMenu || Menu || Model.Ended || Model.MissionFinished || Model.CampaignCleared || Model.WorkshopTrialFinished || Model.Data.reward;
        internal float Zoom => fittedSize / airportCamera.orthographicSize;
        internal bool HasDraft => draftTool.HasValue;
        internal string DraftLabel => draftTool == Tool.Remove
            ? (draftGateRemoval ? "Remove gate" : "Remove taxiway") + (Model.WorkshopDesign ? " · No refund" : "?")
            : (draftTool == Tool.Gate ? "Install gate · " : "Connect taxiway · ") + draftCost +
                (Model.WorkshopDesign ? " credits" : "");

        private static AirportSession activeSession;
        private const string SaveKey = "airport-flow.session.v1";
        private readonly List<RaycastResult> hits = new List<RaycastResult>(24);
        private readonly List<int> plan = new List<int>(40);
        private readonly TouchOwnership contacts = new TouchOwnership();
        private readonly AppActivity activity = new AppActivity();
        private readonly HashSet<int> urgentAlerts = new HashSet<int>();
        private static readonly ProfilerMarker simulationMarker = new ProfilerMarker("AirportFlow.Simulation");
        private static readonly ProfilerMarker hudMarker = new ProfilerMarker("AirportFlow.Hud");
        private static readonly ProfilerMarker mapMarker = new ProfilerMarker("AirportFlow.Map");
        private readonly FixedSimulationClock clock = new FixedSimulationClock();
        private readonly ThermalFrameBudget frameBudget = new ThermalFrameBudget();
        private float nextThermal;
        private bool bestPrefsDirty;
        private Tool? draftTool;
        private int draftStart, draftEnd, draftCost, recordThreshold;
        private bool draftMedium, draftLarge, recordAlerted;
        private float targetSize;
#if UNITY_IOS && !UNITY_EDITOR
        private float nextHaptic;
#endif
        private Vector3 targetPosition;
        private AirportHud hud;
        private AirportMap map;
        private AirportModel operationBeforeMission;
        private bool missionFromAirport, draftGateRemoval, workshopFromMap;
        private AirportModel operationBeforeWorkshop;
        private WorkshopEconomy workshopEconomy = new WorkshopEconomy();
        private SessionJournal workshopJournal;
        internal int BuildCredits => workshopEconomy.credits;
        internal int StageCreditAward { get; private set; }
        private int workshopSlot;
        internal WorkshopPage WorkshopScreen { get; private set; }
        internal string WorkshopName => WorkshopAt(workshopSlot)?.name ?? "";
        internal string WorkshopMessage { get; private set; }
        internal WorkshopResult PreviousWorkshopRun { get; private set; }
        internal AirportBlueprint WorkshopAt(int slot) => workshopEconomy.AirportAt(slot);
        private EventSystem eventSystem;
        private PointerEventData pointerData;
        private float nextHud, nextPreferenceFlush, fittedSize;
        private int previousWidth, previousHeight;
        private Rect previousSafe;
        private bool tracking, moved, pinch, touchOwned, canPan;
        private int touchId = -1, pinchFirst, pinchSecond, startNode = -1, startFlight;
        private Vector2 start, last, pinchCenter;
        private float pinchDistance;

        private void Awake()
        {
            if (activeSession && activeSession != this)
            {
                enabled = false;
                return;
            }
            activeSession = this;
            activity.ShowHome();
            QualitySettings.vSyncCount = 0;
            Prefer30 = PlayerPrefs.GetInt(SaveKey + ".30fps", 0) != 0;
            ApplyFrameBudget();
            if (editorPreview) editorPreview.SetActive(false);
            EnsureScene();
            Haptics = PlayerPrefs.GetInt(SaveKey + ".haptics", 0) == 1;
            Best = PlayerPrefs.GetInt(SaveKey + ".best", 0);
            string dataDirectory = System.IO.Path.Combine(Application.persistentDataPath, "AirportFlow");
            ContentUpdates = new AirportContentUpdates(dataDirectory);
            LoadWorkshopAirports(dataDirectory);
            Model = NewModel(difficulty: AirportDifficulty.Relaxed);
            Model.LiveContent = ContentUpdates.Current;
            NextSite = Model.Data.site;
            recordThreshold = Best;
            hud = new AirportHud(canvas, this);
            map = new AirportMap(this, fieldRoot, hud.Markers);
            map.WarmAircraftPool(4);
            if (!FindFirstObjectByType<AudioListener>()) airportCamera.gameObject.AddComponent<AudioListener>();
            Sound = gameObject.AddComponent<AirportSoundscape>();
            Sound.MoodChanged += OnMoodChanged;
            Model.Cue += OnCue;
            Resize();
            ResetCamera();
            hud.Refresh();
            map.Refresh();
        }

#if UNITY_EDITOR
        public void AuthorPreview()
        {
            editorPreview = new GameObject("Editor Preview - Coastal");
            editorPreview.tag = "EditorOnly";
            var previewField = new GameObject("Initial Airport Layout").transform;
            previewField.SetParent(editorPreview.transform, false);
            var previewCanvas = new GameObject("Initial Operations HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            previewCanvas.transform.SetParent(editorPreview.transform, false);
            SetupCanvas(previewCanvas);
            var operations = new AirportHud(previewCanvas, this);
            Model = new AirportModel(42, AirportSite.Incheon, geographicMap: true);
            var backdrop = fieldRoot.Find("Field");
            if (backdrop && backdrop.TryGetComponent<SpriteRenderer>(out var sprite))
                sprite.sprite = AirportMap.Asset(Model.Geography.Field);
            var strip = fieldRoot.Find("Runway 09-27");
            if (strip) strip.gameObject.SetActive(false);
            operations.Refresh();
            new AirportMap(this, previewField, operations.Markers, false).Refresh();
            Model = null;
        }
#endif

        private static AirportModel NewModel(AirportSite site = AirportSite.Incheon, AirportDifficulty difficulty = AirportDifficulty.Standard) =>
            new AirportModel(unchecked((int)DateTime.UtcNow.Ticks), site, difficulty,
                geographicMap: WorldAirports.Profile(site).Code != null);

        private void Start()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (ContentUpdates != null) StartCoroutine(ContentUpdates.Check());
#endif
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            touchOwned = true;
        }

        private void OnDisable()
        {
            if (touchOwned) { EnhancedTouchSupport.Disable(); touchOwned = false; }
        }

        private void EnsureScene()
        {
            if (!airportCamera)
            {
                var rig = new GameObject("Airport Camera", typeof(Camera));
                rig.tag = "MainCamera";
                airportCamera = rig.GetComponent<Camera>();
                airportCamera.orthographic = true;
                airportCamera.clearFlags = CameraClearFlags.SolidColor;
            }
            airportCamera.backgroundColor = AirportHud.ColorOf("#f1eee7");
            if (!canvas)
            {
                var ui = new GameObject("Operations Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = ui.GetComponent<Canvas>();
            }
            SetupCanvas(canvas);
            eventSystem = FindFirstObjectByType<EventSystem>();
            if (!eventSystem) eventSystem = new GameObject("Input System", typeof(EventSystem)).GetComponent<EventSystem>();
            var legacy = eventSystem.GetComponent<StandaloneInputModule>();
            if (legacy) legacy.enabled = false;
            var module = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (!module) module = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            if (!module.actionsAsset) module.AssignDefaultActions();
            pointerData = new PointerEventData(eventSystem);
            if (!fieldRoot) fieldRoot = new GameObject("Airfield").transform;
        }

        public static void SetupCanvas(Canvas canvas)
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (!scaler) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1;
            if (!canvas.GetComponent<GraphicRaycaster>()) canvas.gameObject.AddComponent<GraphicRaycaster>();
        }

        private void Update()
        {
            if (Screen.width != previousWidth || Screen.height != previousHeight || Screen.safeArea != previousSafe) Resize();
            if (!activity.Active) return;
            // Audio can be interrupted while the app stays interactive. App lifecycle callbacks own game suspension.
            if (Time.unscaledTime >= nextThermal)
            {
                nextThermal = Time.unscaledTime + 2f;
                ApplyFrameBudget();
            }
            ReadInput();
            AnimateCamera();
            if (!Paused && !Modal)
            {
                clock.BeginFrame(Time.unscaledDeltaTime, Speed);
                while (clock.TryConsumeTick())
                {
                    int completed = Model.Data.flightsHandled;
                    int score = Model.Data.score;
                    int stage = Model.StageIndex;
                    using (simulationMarker.Auto()) Model.Tick();
                    bool completedFlight = Model.Data.flightsHandled != completed;
                    int currentStage = Model.StageIndex;
                    bool clearedStage = currentStage > stage;
                    if (completedFlight) hud.ShowCompletion(Model.Data.score - score);
                    if (TrafficStudy.Measuring) TrafficStudy.Observe(Model.ReadTraffic());
                    if (Model.Mission == null && !Model.IsWorkshop && !recordAlerted && recordThreshold > 0 && Model.Data.score > recordThreshold)
                    {
                        recordAlerted = true;
                        Haptic(3);
                        Sound.Queue(AirportCue.Record);
                        hud.Highlight("NEW BEST  ·  " + Model.Data.score);
                    }
                    if (clearedStage)
                    {
                        hud.ShowStageClear(stage + 1, currentStage);
                    }
                    if (Model.CampaignCleared) SaveStageClear();
                    if (Model.MissionCleared && !MissionClearedBefore(Model.Mission))
                    {
                        PlayerPrefs.SetInt(Model.Mission.ProgressKey, 1);
                        PlayerPrefs.Save();
                    }
                    if (completedFlight && Model.Mission == null && !Model.IsWorkshop) TrackBest();
                    if (Model.WorkshopTrialFinished) RecordWorkshopTrial();
                    if (Model.Ended || Model.MissionFinished || Model.CampaignCleared || Model.WorkshopTrialFinished || Model.Data.reward)
                    {
                        clock.Reset();
                        CancelGesture();
                        FlushBestPreferences();
                        hud.Refresh();
                        break;
                    }
                }
            }
            else clock.Reset();
            if (Time.unscaledTime >= nextHud)
            {
                nextHud = Time.unscaledTime + .15f;
                int moving = 0, queued = 0;
                bool urgent = false, simulationLive = !Paused && !Modal;
                foreach (var flight in Model.Data.flights)
                {
                    if (flight.OnRunway || flight.next >= 0) moving++;
                    if (flight.state == FlightState.Waiting || flight.state == FlightState.TakeoffQueued ||
                        flight.state == FlightState.LandingQueued || flight.OutsideHolding) queued++;
                    if (flight.InAir && flight.fuel < 10f)
                    {
                        urgent = true;
                        if (simulationLive && urgentAlerts.Add(flight.id)) Haptic(2);
                    }
                }
                float load = queued * .17f + Model.Congestion.Count * .12f +
                    (Model.Deadlock.Count > 0 ? .56f : 0) + (urgent ? .35f : 0);
                Sound.SetOperationalState(true, simulationLive, Modal, load, Mathf.Clamp01(moving * .24f));
                using (hudMarker.Auto()) hud.Refresh();
            }
            if (bestPrefsDirty && Time.unscaledTime >= nextPreferenceFlush) FlushBestPreferences();
        }

        private void LateUpdate()
        {
            if (!activity.Active) return;
            using (mapMarker.Auto()) map.Refresh();
            hud.Animate();
        }

        private void Resize()
        {
            float oldZoom = fittedSize <= 0 ? 1 : Zoom;
            previousWidth = Screen.width;
            previousHeight = Screen.height;
            previousSafe = Screen.safeArea;
            if (previousWidth <= 0 || previousHeight <= 0) return;
            var safe = previousSafe.width > 0 && previousSafe.height > 0 ? previousSafe :
                new Rect(0, 0, previousWidth, previousHeight);
            bool hadCamera = fittedSize > 0;
            fittedSize = Mathf.Max(7.5f * previousHeight / safe.height, 12.5f * previousHeight / safe.width);
            targetPosition = hadCamera ? airportCamera.transform.position : new Vector3(12, 7, -10);
            targetSize = fittedSize / Mathf.Clamp(oldZoom, 1, 3);
            hud.Safe.anchorMin = new Vector2(safe.xMin / previousWidth, safe.yMin / previousHeight);
            hud.Safe.anchorMax = new Vector2(safe.xMax / previousWidth, safe.yMax / previousHeight);
            CancelGesture();
            CancelDraft();
            if (hadCamera) contacts.Suppress();
            ClampCamera();
            airportCamera.orthographicSize = targetSize;
            airportCamera.transform.position = targetPosition;
        }

        private void ResetCamera()
        {
            ResetMap();
            airportCamera.transform.position = targetPosition;
            airportCamera.orthographicSize = targetSize;
        }

        internal void ResetMap()
        {
            targetSize = fittedSize;
            targetPosition = new Vector3(12, 7, -10) - SafeCenterOffset(targetSize);
        }

        internal void FocusSelected()
        {
            var flight = Model.FindFlight(Selected);
            if (flight == null) return;
            FocusMapPoint(map.FlightPosition(flight, Model.Data.time, out _));
        }

        internal Vector3 AircraftActionAnchor(Flight flight) => flight.state == FlightState.LandingQueued ?
            map.Position(Model.FindGate(flight.gate).node) : map.FlightPosition(flight, Model.Data.time, out _);

        private void FocusMapPoint(Vector3 point)
        {
            targetSize = Mathf.Min(targetSize, fittedSize / 1.7f);
            targetPosition = new Vector3(point.x, point.y, -10) - SafeCenterOffset(targetSize);
            ClampCamera();
        }

        private Rect CameraSafeArea => previousSafe.width > 0 && previousSafe.height > 0
            ? previousSafe : new Rect(0, 0, previousWidth, previousHeight);

        private Vector3 SafeCenterOffset(float size)
        {
            var relative = CameraSafeArea.center - new Vector2(previousWidth * .5f, previousHeight * .5f);
            return (Vector3)(relative * (2f * size / Mathf.Max(1, previousHeight)));
        }

        private void ClampCamera()
        {
            Rect safe = CameraSafeArea;
            float unitsPerPixel = targetSize / Mathf.Max(1, previousHeight);
            float marginX = Mathf.Max(0, 12.5f - unitsPerPixel * safe.width);
            float marginY = Mathf.Max(0, 7.5f - unitsPerPixel * safe.height);
            Vector3 center = new Vector3(12, 7, -10) - SafeCenterOffset(targetSize);
            targetPosition = new Vector3(Mathf.Clamp(targetPosition.x, center.x - marginX, center.x + marginX),
                Mathf.Clamp(targetPosition.y, center.y - marginY, center.y + marginY), -10);
        }

        private void AnimateCamera()
        {
            float blend = 1 - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            airportCamera.orthographicSize = Mathf.Lerp(airportCamera.orthographicSize, targetSize, blend);
            airportCamera.transform.position = Vector3.Lerp(airportCamera.transform.position, targetPosition, blend);
        }

        internal Vector3 WorldOnScreen(Vector2 point)
        {
            Vector3 projected = airportCamera.ScreenToWorldPoint(new Vector3(point.x, point.y, 10));
            projected.z = 0;
            return projected;
        }

        private void ZoomAt(Vector2 point, float factor)
        {
            float newSize = Mathf.Clamp(targetSize / factor, fittedSize / 3f, fittedSize);
            var relative = point - new Vector2(Screen.width * .5f, Screen.height * .5f);
            targetPosition += (Vector3)(relative * (2f * (targetSize - newSize) / Mathf.Max(1, Screen.height)));
            targetSize = newSize;
            ClampCamera();
        }

        private void Pan(Vector2 from, Vector2 to)
        {
            targetPosition += (Vector3)((from - to) * (2f * targetSize / Mathf.Max(1, Screen.height)));
            ClampCamera();
        }

        private bool OverUI(Vector2 screen)
        {
            if (previousSafe.width > 0 && previousSafe.height > 0 && !previousSafe.Contains(screen)) return true;
            pointerData.Reset();
            pointerData.position = screen;
            hits.Clear();
            eventSystem.RaycastAll(pointerData, hits);
            return hits.Count > 0;
        }

        private void ReadInput()
        {
            var touches = FingerTouch.activeTouches;
            FingerTouch first = default, second = default, released = default;
            int live = 0;
            bool hasRelease = false;
            foreach (var touch in touches)
            {
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
                    contacts.Begin(touch.touchId, OverUI(touch.screenPosition));
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                    touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    if (touch.touchId == touchId) { released = touch; hasRelease = true; }
                    contacts.End(touch.touchId);
                    continue;
                }
                if (live == 0) first = touch;
                if (live == 1) second = touch;
                live++;
            }
            if (live == 0) contacts.Reset();
            if (Modal || contacts.Suppressed)
            {
                CancelGesture();
                pinch = live > 0;
                pinchDistance = 0;
                return;
            }
            if (live >= 2)
            {
                Vector2 a = first.screenPosition, b = second.screenPosition;
                Vector2 center = (a + b) * .5f;
                float span = Vector2.Distance(a, b);
                int low = Mathf.Min(first.touchId, second.touchId), high = Mathf.Max(first.touchId, second.touchId);
                if (!pinch)
                    pinchDistance = !contacts.CanPinch(first.touchId, second.touchId) || OverUI(a) || OverUI(b)
                        ? 0f : Mathf.Max(2f, span);
                else if (pinchDistance > 0f)
                {
                    if (!contacts.CanPinch(first.touchId, second.touchId)) pinchDistance = 0f;
                    else if (low == pinchFirst && high == pinchSecond && span >= 2f)
                    {
                        Pan(pinchCenter, center);
                        ZoomAt(center, span / pinchDistance);
                    }
                    if (pinchDistance > 0f) pinchDistance = Mathf.Max(2f, span);
                }
                pinch = true;
                CancelDraft();
                pinchFirst = low;
                pinchSecond = high;
                pinchCenter = center;
                CancelGesture();
                return;
            }
            if (pinch)
            {
                if (live == 0) pinch = false;
                return;
            }
            if (hasRelease)
            {
                if (released.phase == UnityEngine.InputSystem.TouchPhase.Ended) EndGesture(released.screenPosition);
                else CancelGesture();
            }
            if (live == 1)
            {
                if (first.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    BeginGesture(first.screenPosition);
                    if (tracking) touchId = first.touchId;
                }
                else if (first.touchId == touchId) MoveGesture(first.screenPosition);
                return;
            }
            if (touchId != -1) CancelGesture();
            if (touches.Count > 0) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 point = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame) BeginGesture(point);
            if (mouse.leftButton.isPressed) MoveGesture(point);
            if (mouse.leftButton.wasReleasedThisFrame) EndGesture(point);
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > .01f && !Modal && !OverUI(point)) ZoomAt(point, scroll > 0 ? 1.13f : .885f);
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && !Modal) TogglePause();
        }

        internal Vector3 MapPoint(int node) => map.Position(node);

        private int Snap(Vector3 world)
        {
            if (Model.Geography != null) return Model.Geography.Snap(world.x, world.y);
            int x = Mathf.RoundToInt(world.x), y = Mathf.RoundToInt(world.y);
            return x < 0 || x >= AirportModel.Columns || y < 0 || y >= AirportModel.Rows ? -1 : AirportModel.Node(x, y);
        }

        private void BeginGesture(Vector2 point)
        {
            if (Modal || OverUI(point)) { CancelGesture(); return; }
            CancelDraft();
            if (Mode != Tool.Inspect)
            {
                targetPosition = airportCamera.transform.position;
                targetSize = airportCamera.orthographicSize;
            }
            tracking = true;
            moved = false;
            start = last = point;
            Vector3 world = WorldOnScreen(point);
            startNode = Snap(world);
            var flight = map.FlightNear(world, point);
            startFlight = flight != null && flight.state == FlightState.Holding ? flight.id : 0;
            canPan = flight == null && map.GateNear(world, point) == null && map.EdgeNear(world) < 0;
        }

        private void MoveGesture(Vector2 point)
        {
            if (!tracking) return;
            if (!moved && Vector2.Distance(start, point) < Mathf.Max(8, Screen.height * .012f)) return;
            bool dragStarted = !moved;
            moved = true;
            if (Mode == Tool.Build)
            {
                int cost = Model.Plan(startNode, Snap(WorldOnScreen(point)), plan);
                map.Preview(plan, cost > 0 && cost <= Model.Data.budget);
                hud.BuildPreview(point, cost < 0 ? "Invalid connection" : cost == 0 ? "Already connected" :
                    cost > Model.Data.budget ? "Cost " + cost + " · available " + Model.Data.budget :
                    "Taxiway · " + cost);

            }
            else if (Mode == Tool.Inspect)
            {
                if (dragStarted && startFlight != 0) SelectFlight(startFlight);
                else if (canPan) Pan(last, point);
            }
            last = point;
        }

        private void EndGesture(Vector2 point)
        {
            if (!tracking) return;
            if (Modal || OverUI(point)) { CancelGesture(); return; }
            MoveGesture(point);
            Vector3 world = WorldOnScreen(point);
            if (Mode == Tool.Build && moved)
            {
                int end = Snap(world);
                int cost = Model.Plan(startNode, end, plan);
                if (cost > 0 && cost <= Model.Data.budget) StageDraft(Tool.Build, startNode, end, cost);
                else Feedback(false, "", "Choose a clear, affordable taxiway.");
            }
            if (Mode == Tool.Gate && !moved)
            {
                int node = Snap(world);
                if (Model.CanBuildGate(node, MediumGate, LargeGate)) StageDraft(Tool.Gate, node, -1, Model.GateCost(MediumGate, LargeGate));
                else Feedback(false, "", Model.WorkshopDesign && Model.Data.budget < Model.GateCost(MediumGate, LargeGate) ?
                    "Not enough build credits. Clear a new stage to earn more." : "Choose a connected, affordable gate endpoint.");
            }
            if (Mode == Tool.Remove && !moved)
            {
                int edge = map.EdgeNear(world);
                if (edge >= 0) StageDraft(Tool.Remove, edge, -1, 0);
            }
            if (Mode == Tool.Inspect)
            {
                var gateAt = map.GateNear(world, point);
                var flightAt = map.FlightNear(world, point);
                if (moved && gateAt != null && Model.FindFlight(startFlight)?.state == FlightState.Holding)
                {
                    if (Selected != startFlight) SelectFlight(startFlight);
                    SelectGate(gateAt.id);
                }
                else if (!moved)
                {
                    if (flightAt != null && (gateAt == null || flightAt.InAir || gateAt.owner == flightAt.id))
                        SelectFlight(flightAt.id);
                    else if (gateAt != null) SelectGate(gateAt.id);
                    else if (flightAt != null) SelectFlight(flightAt.id);
                    else { Selected = 0; SelectedGate = 0; SelectedEdge = map.EdgeNear(world); }
                }
            }
            CancelGesture();
            hud.Refresh();
        }

        private void CancelGesture()
        {
            if (tracking && !HasDraft) map?.Preview(plan, false, true);
            hud?.HideBuildPreview();
            tracking = false;
            touchId = -1;
        }

        private void StageDraft(Tool tool, int from, int to, int cost)
        {
            draftTool = tool;
            draftGateRemoval = false;
            draftStart = from;
            draftEnd = to;
            draftCost = cost;
            draftMedium = MediumGate;
            draftLarge = LargeGate;
            if (tool == Tool.Remove) map.HighlightDraft(Model.FindTaxiway(from), -1);
            else if (tool == Tool.Gate) map.HighlightDraft(null, from);
        }

        internal void CancelDraft()
        {
            if (!HasDraft) return;
            draftTool = null;
            map?.Preview(plan, false, true);
            map?.HighlightDraft(null, -1);
        }

        internal void ConfirmDraft()
        {
            if (!HasDraft || Modal || !activity.Active) return;
            bool accepted;
            switch (draftTool.Value)
            {
                case Tool.Build:
                    int cost = Model.Plan(draftStart, draftEnd, plan);
                    accepted = cost == draftCost && Model.BuildTaxiway(plan, cost);
                    break;
                case Tool.Gate:
                    accepted = draftCost == Model.GateCost(draftMedium, draftLarge) && Model.BuildGate(draftStart, draftMedium, draftLarge);
                    break;
                default:
                    accepted = draftGateRemoval ? Model.RemoveWorkshopGate(draftStart) : Model.EditTaxiway(draftStart, -1);
                    if (accepted && draftGateRemoval) SelectedGate = 0;
                    break;
            }
            CancelDraft();
            if (accepted && Model.WorkshopDesign) accepted = SaveWorkshopLayout();
            Feedback(accepted, "Airfield updated.", WorkshopFailure("The route, occupancy, or cost changed. Try again."), 1);
            hud.Refresh();
        }

        internal void SelectFlight(int id)
        {
            if (Modal || Model.FindFlight(id) == null) return;
            CancelDraft();
            Selected = id;
            SelectedGate = 0;
            SelectedEdge = -1;
            Mode = Tool.Inspect;
            hud.Refresh();
        }

        internal void SelectFlightFromList(int id)
        {
            var flight = Model.FindFlight(id);
            if (Modal || flight == null) return;
            SelectFlight(id);
            Vector3 world = AircraftActionAnchor(flight);
            Vector3 screen = airportCamera.WorldToScreenPoint(world);
            Rect safe = CameraSafeArea;
            if (screen.x < safe.xMin + safe.width * .17f || screen.x > safe.xMax - safe.width * .17f ||
                screen.y < safe.yMin + safe.height * .14f || screen.y > safe.yMax - safe.height * .14f)
                FocusMapPoint(world);
        }

        internal void SelectGate(int id)
        {
            if (Modal) return;
            var selected = Model.FindFlight(Selected);
            var gate = Model.FindGate(id);
            if (gate == null) return;
            if (selected != null && selected.InAir && selected.gate == 0)
            {
                var reason = Model.AssignmentBlock(selected, gate);
                bool assigned = reason == GateAssignmentBlock.None && Model.Assign(selected.id, id);
                string failure = reason switch
                {
                    GateAssignmentBlock.WaitForHolding => "Wait until the aircraft is holding.",
                    GateAssignmentBlock.InUse => "This gate is in use.",
                    GateAssignmentBlock.TooSmall => "This aircraft needs a " + selected.TypeCode + " gate or larger.",
                    GateAssignmentBlock.WrongStandType => selected.helicopter ? "Helicopters use the H1 helipad." : "H1 is reserved for helicopters.",
                    GateAssignmentBlock.Disconnected => "Connect this gate to the runway first.",
                    _ => "This gate is unavailable."
                };
                if (Feedback(assigned, selected.Code + " assigned to " + Model.GateLabel(gate), failure, gateNode: gate.node) &&
                    CanAutoStart)
                {
                    Paused = false;
                    CanAutoStart = false;
                }
            }
            else
            {
                var occupant = Model.FindFlight(gate.owner);
                if (occupant != null && (occupant.node == gate.node || occupant.state == FlightState.LandingQueued))
                {
                    SelectFlight(occupant.id);
                    return;
                }
                Selected = 0;
                SelectedGate = id;
                SelectedEdge = -1;
            }
            hud.Refresh();
        }

        internal void CancelLanding(int id)
        {
            var flight = Model.FindFlight(id);
            if (Modal || Selected != id || flight?.state != FlightState.LandingQueued) return;
            int node = Model.FindGate(flight.gate).node;
            Feedback(Model.CancelLanding(id), "Assignment canceled", "Landing has already started.", gateNode: node);
            hud.Refresh();
        }

        internal void ClearDeparture(int id, bool auxiliary = false)
        {
            if (Modal || Selected != id || Model.FindFlight(id)?.state != FlightState.Ready) return;
            Feedback(Model.Depart(id, auxiliary), "Departure clearance issued.",
                auxiliary ? "Connect this gate to runway " + Model.SecondaryRunwayLabel + " first." : "Connect this gate to a runway entry first.");
            hud.Refresh();
        }

        internal void SetTool(Tool tool)
        {
            if (tool == Tool.Gate && !Model.GateToolsAvailable ||
                (tool == Tool.Build || tool == Tool.Remove) && !Model.TaxiwayToolsAvailable) return;
            CancelDraft();
            Mode = tool;
            Selected = 0;
            SelectedGate = 0;
            SelectedEdge = -1;
            CancelGesture();
            hud.Refresh();
        }

        internal void CycleGateKind()
        {
            CancelDraft();
            if (LargeGate) LargeGate = MediumGate = false;
            else if (!MediumGate) MediumGate = true;
            else if (Model.Growth >= AirportStage.International) LargeGate = true;
            else MediumGate = false;
            hud.Refresh();
        }

        internal void EditDirection(int direction)
        {
            if (direction == -1 && Model.FindTaxiway(SelectedEdge) != null)
            {
                StageDraft(Tool.Remove, SelectedEdge, -1, 0);
                hud.Refresh();
                return;
            }
            bool updated = Model.EditTaxiway(SelectedEdge, direction);
            if (updated && Model.WorkshopDesign) updated = SaveWorkshopLayout();
            Feedback(updated, "Taxiway updated.", WorkshopFailure("This taxiway is in use or required for a departure."));
            hud.Refresh();
        }

        internal void TogglePause()
        {
            if (Model.WorkshopDesign)
            {
                ChooseWorkshopSchedules();
                return;
            }
            Sound?.RequestAudio();
            Paused = !Paused;
            PauseMenu = Paused;
            CanAutoStart = false;
            CancelGesture();
            if (Paused) FlushBestPreferences();
            hud.Refresh();
        }

        internal void ResumeFromPause()
        {
            Sound?.RequestAudio();
            Paused = PauseMenu = false;
            hud.Refresh();
        }

        internal void PlanWhilePaused()
        {
            PauseMenu = false;
            hud.Refresh();
        }

        internal void ResumeFromHome()
        {
            if (!CanContinue) return;
            activity.OpenOperation();
            CanAutoStart = Model.Data.time == 0 && !Model.Data.reward;
            Paused = CanAutoStart;
            Sound?.RequestAudio();
            clock.Reset();
            ShowMenu(false);
        }

        internal void ReturnHome()
        {
            if (Model.IsWorkshop)
            {
                SwitchOperation(operationBeforeWorkshop, startPaused: true);
                operationBeforeWorkshop = null;
            }
            else if (Model.Mission != null)
            {
                SwitchOperation(operationBeforeMission, startPaused: true);
                operationBeforeMission = null;
            }
            FlushBestPreferences();
            Paused = true;
            activity.ShowHome();
            PauseMenu = false;
            clock.Reset();
            CancelDraft();
            ShowMenu(false);
        }

        private void LoadWorkshopAirports(string directory)
        {
            workshopJournal = new SessionJournal(System.IO.Path.Combine(directory, "workshop-economy"));
            bool migrated = false;
            bool hasProfile = workshopJournal.Load(json =>
            {
                var profile = ReadWorkshopJson<WorkshopEconomy>(json);
                if (profile == null) return false;
                bool addedAirports = profile.AddNewAirports();
                if (!profile.IsValid()) return false;
                migrated = addedAirports;
                workshopEconomy = profile;
                return true;
            }) != null;

            foreach (var site in WorldAirports.Selectable)
            {
                int cleared = AirportCampaign.ClearCount(PlayerPrefs.GetInt(AirportCampaign.ProgressKey(site), 0),
                    PlayerPrefs.GetInt(AirportCampaign.LegacyProgressKey(site), 0));
                migrated |= workshopEconomy.ImportProgress(site, cleared);
            }
            if (!hasProfile)
            {
                for (int i = 0; i < AirportBlueprint.SlotCount; i++)
                {
                    var legacy = new SessionJournal(System.IO.Path.Combine(directory, "workshop-" + i));
                    AirportBlueprint recovered = null;
                    legacy.Load(json =>
                    {
                        var blueprint = ReadWorkshopJson<AirportBlueprint>(json);
                        if (blueprint == null || !blueprint.IsValid()) return false;
                        blueprint.layout.budget = 0;
                        recovered = blueprint;
                        return true;
                    });
                    if (recovered == null) continue;
                    workshopEconomy.slots[i] = new WorkshopSlot { occupied = true, airport = recovered };
                    migrated = true;
                }
            }
            if (migrated) PersistWorkshop();
        }

        private static T ReadWorkshopJson<T>(string json) where T : class
        {
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        private bool PersistWorkshop() =>
            workshopEconomy.IsValid() && workshopJournal.Store(JsonUtility.ToJson(workshopEconomy));

        internal void OpenWorkshop(bool fromMap)
        {
            ShowMenu(true);
            workshopFromMap = fromMap;
            WorkshopMessage = null;
            WorkshopScreen = WorkshopPage.Airports;
            hud.Refresh();
        }

        internal void BackFromWorkshopPicker()
        {
            if (WorkshopScreen == WorkshopPage.Create) WorkshopScreen = WorkshopPage.Airports;
            else if (workshopFromMap)
            {
                WorkshopScreen = WorkshopPage.None;
                ReopenAirportPicker();
            }
            else ShowMenu(false);
            WorkshopMessage = null;
            hud.Refresh();
        }

        internal void SelectWorkshopSlot(int slot)
        {
            if (WorkshopScreen != WorkshopPage.Airports || slot < 0 || slot >= AirportBlueprint.SlotCount) return;
            workshopSlot = slot;
            if (WorkshopAt(slot) == null)
            {
                WorkshopScreen = WorkshopPage.Create;
                hud.ResetWorkshopName();
                hud.Refresh();
                return;
            }
            OpenWorkshopDesign();
        }

        internal void CreateWorkshopAirport(string name, AirportSite site)
        {
            if (WorkshopScreen != WorkshopPage.Create || WorkshopAt(workshopSlot) != null) return;
            var blueprint = new AirportBlueprint
            {
                name = AirportBlueprint.NameOrDefault(name, workshopSlot),
                layout = AirportModel.NewWorkshopLayout(site)
            };
            blueprint.InitializeResults();
            if (StoreWorkshop(blueprint, BuildCredits)) OpenWorkshopDesign();
            else hud.Refresh();
        }

        private void OpenWorkshopDesign()
        {
            if (!Model.IsWorkshop) operationBeforeWorkshop = Model;
            SwitchOperation(AirportModel.OpenWorkshopLayout(WorkshopAt(workshopSlot).layout, BuildCredits), startPaused: true);
            CanAutoStart = false;
            hud.Refresh();
        }

        internal void RemoveWorkshopStand()
        {
            var gate = Model.FindGate(SelectedGate);
            if (!Model.WorkshopDesign || gate == null || Model.Data.gates.Count <= 2 || Modal) return;
            StageDraft(Tool.Remove, gate.id, -1, 0);
            draftGateRemoval = true;
            map.HighlightDraft(null, gate.node);
            hud.Refresh();
        }

        private bool SaveWorkshopLayout()
        {
            var previous = WorkshopAt(workshopSlot);
            if (StoreWorkshop(previous.WithLayout(Model.SnapshotWorkshopLayout()), Model.Data.budget)) return true;

            Model.RestoreWorkshopLayout(previous.layout, BuildCredits);
            SelectedGate = 0;
            SelectedEdge = -1;
            return false;
        }

        private bool StoreWorkshop(AirportBlueprint blueprint, int remainingCredits)
        {
            bool ok = workshopEconomy.StoreAirport(workshopSlot, blueprint, remainingCredits, PersistWorkshop);
            WorkshopMessage = ok ? null : "Local save failed. Try again.";
            return ok;
        }

        private string WorkshopFailure(string fallback) => Model.WorkshopDesign ? WorkshopMessage ?? fallback : fallback;

        internal void ChooseWorkshopSchedules()
        {
            if (!Model.IsWorkshop || (!Model.WorkshopDesign && !Model.WorkshopTrialFinished)) return;
            ShowMenu(true);
            WorkshopScreen = WorkshopPage.Schedules;
            hud.Refresh();
        }

        internal void BackFromWorkshopSchedules() => ShowMenu(false);

        internal void StartWorkshopTrial(int index)
        {
            if (WorkshopScreen != WorkshopPage.Schedules || index < 0 || index >= WorkshopSchedule.All.Length) return;
            var layout = WorkshopAt(workshopSlot).layout;
            var design = Model.WorkshopDesign ? Model : AirportModel.OpenWorkshopLayout(layout);
            var trial = AirportModel.StartWorkshopTrial(design, WorkshopSchedule.All[index]);
            if (trial == null) return;
            PreviousWorkshopRun = WorkshopAt(workshopSlot).previousRuns[index];
            SwitchOperation(trial, startPaused: false);
            Sound?.RequestAudio();
            hud.Refresh();
        }

        private void RecordWorkshopTrial()
        {
            var result = Model.ReadWorkshopResult();
            if (!result.recorded) return;
            int index = Array.IndexOf(WorkshopSchedule.All, Model.WorkshopTraffic);
            StoreWorkshop(WorkshopAt(workshopSlot).WithResult(index, result), BuildCredits);
        }

        internal void EditWorkshopLayout()
        {
            if (Model.WorkshopTraffic != null) OpenWorkshopDesign();
        }

        internal void ReturnToWorkshopAirports()
        {
            if (!Model.IsWorkshop) return;
            bool fromMap = workshopFromMap;
            ReturnHome();
            if (Home) OpenWorkshop(fromMap);
        }

        internal bool MissionClearedBefore(AirportMission mission) => PlayerPrefs.GetInt(mission.ProgressKey, 0) == 1;

        internal void OpenMissions()
        {
            ShowMenu(true);
            MissionPicker = true;
            hud.Refresh();
        }

        internal void OpenAirportMission()
        {
            if (!DifficultyPicker) return;
            var mission = AirportMission.At(NextSite);
            if (mission == null) return;
            missionFromAirport = true;
            DifficultyPicker = false;
            PendingMission = mission;
            hud.Refresh();
        }

        internal void SelectMission(AirportMission mission)
        {
            if (!MissionPicker) return;
            missionFromAirport = false;
            MissionPicker = false;
            PendingMission = mission;
            hud.Refresh();
        }

        internal void BackFromMissionBriefing()
        {
            PendingMission = null;
            if (missionFromAirport) DifficultyPicker = true;
            else MissionPicker = true;
            hud.Refresh();
        }

        internal void LaunchMission()
        {
            AirportMission mission = Model.Mission;
            if (mission == null)
            {
                mission = PendingMission;
                if (mission == null) return;
                operationBeforeMission = Model;
            }
            else if (!Model.MissionFinished) return;
            SwitchOperation(AirportModel.StartMission(mission), startPaused: mission.AllowsTaxiwayWork);
            if (mission.AllowsTaxiwayWork) SetTool(Tool.Build);
            Sound?.RequestAudio();
            hud.Refresh();
        }

        internal int ClearedStages(AirportSite site) => workshopEconomy.Cleared(site);

        private void SaveStageClear() => StageCreditAward = workshopEconomy.RecordClear(Model, PersistWorkshop);

        internal void RetryStageReward()
        {
            if (!Model.CampaignCleared || StageCreditAward >= 0) return;
            SaveStageClear();
            hud.Refresh();
        }

        internal void SelectDifficulty(AirportDifficulty difficulty)
        {
            if (!DifficultyPicker || !AirportCampaign.IsUnlocked(ClearedStages(NextSite), AirportCampaign.FirstStage(difficulty))) return;
            NextDifficulty = difficulty;
            DifficultyPicker = false;
            StagePicker = true;
            hud.Refresh();
        }

        internal void SelectStage(int stage)
        {
            if (!StagePicker || !AirportCampaign.IsUnlocked(ClearedStages(NextSite), stage) ||
                AirportCampaign.Difficulty(stage) != NextDifficulty) return;
            NextStage = stage;
            StagePicker = false;
            ConfirmRestart = true;
            hud.Refresh();
        }

        internal void SelectEndless()
        {
            if (!StagePicker || !AirportCampaign.IsUnlocked(ClearedStages(NextSite), AirportCampaign.FirstStage(NextDifficulty))) return;
            NextStage = 0;
            StagePicker = false;
            ConfirmRestart = true;
            hud.Refresh();
        }

        internal void ChooseNextStage()
        {
            int stage = Model.Data.campaignStage + 1;
            if (!Model.CampaignCleared || !AirportCampaign.IsUnlocked(ClearedStages(Model.Data.site), stage)) return;
            NextSite = Model.Data.site;
            NextDifficulty = AirportCampaign.Difficulty(stage);
            NextStage = stage;
            ConfirmRestart = true;
            Menu = true;
            hud.Refresh();
        }

        internal void CycleSpeed()
        {
            Speed = Speed == 3 ? 1 : Speed + 1;
            hud.Refresh();
        }

        internal void CyclePolicy()
        {
            Model.Data.policy = (RunwayPolicy)(((int)Model.Data.policy + 1) % ((int)RunwayPolicy.Emergency + 1));
            hud.Refresh();
        }

        internal void ShowControls(bool visible)
        {
            ControlMenu = visible;
            hud.Refresh();
        }

        internal void ShowTraffic(bool visible)
        {
            TrafficMenu = visible;
            hud.Refresh();
        }

        internal void StartTrafficSample()
        {
            TrafficStudy.Begin(Model.ReadTraffic());
            ShowMenu(false);
            hud.Notice("Traffic sample started. It counts 60 seconds of running simulation.");
        }

        internal void ToggleAutomation()
        {
            if (!Model.SetAutomation(!Model.Data.automatic)) return;
            hud.Refresh();
        }

        internal void CycleGatePolicy()
        {
            Model.Data.gatePolicy = Model.Data.gatePolicy == GatePolicy.ProtectMedium
                ? GatePolicy.QuickTurnaround : GatePolicy.ProtectMedium;
            hud.Refresh();
        }

        internal void Claim(RewardOption option)
        {
            if (!Model.ClaimReward(option)) return;
            Haptic(3);
            hud.Notice("Upgrade installed");
            hud.Refresh();
        }

        internal void ShowMenu(bool visible)
        {
            if (visible) CancelDraft();
            Menu = visible;
            AudioMenu = TrafficMenu = ControlMenu = UpdatesMenu = FacilityMenu = ConfirmRestart = SitePicker = DifficultyPicker = StagePicker = MissionPicker = false;
            PendingMission = null;
            PendingFacility = null;
            WorkshopScreen = WorkshopPage.None;
            CancelGesture();
            hud.Refresh();
        }

        internal void ShowFacilities()
        {
            ShowMenu(true);
            FacilityMenu = true;
            hud.Refresh();
        }

        internal void StageFacility(AirportFacility facility)
        {
            if (!FacilityMenu || !Model.CanBuildFacility(facility)) return;
            PendingFacility = facility;
            hud.Refresh();
        }

        internal void CancelFacility()
        {
            PendingFacility = null;
            hud.Refresh();
        }

        internal void ConfirmFacility()
        {
            if (!FacilityMenu || !PendingFacility.HasValue) return;
            var facility = PendingFacility.Value;
            PendingFacility = null;
            bool built = Model.BuildFacility(facility);
            if (built && Model.WorkshopDesign) built = SaveWorkshopLayout();
            Feedback(built, "Facility opened.", WorkshopFailure("This facility cannot be built yet."), 1);
            hud.Refresh();
        }

        internal void ShowUpdates(bool visible)
        {
            UpdatesMenu = visible;
            hud.Refresh();
        }

        internal void CheckForContentUpdate()
        {
            if (!ContentUpdates.Checking) StartCoroutine(ContentUpdates.Check());
            hud.Refresh();
        }

        internal void OpenTestFlight() => Application.OpenURL("https://apps.apple.com/app/testflight/id899247664");

        internal void ToggleFrameRate()
        {
            Prefer30 = !Prefer30;
            PlayerPrefs.SetInt(SaveKey + ".30fps", Prefer30 ? 1 : 0);
            PlayerPrefs.Save();
            ApplyFrameBudget();
            hud.Refresh();
        }

        private void ApplyFrameBudget()
        {
            int thermal = 0;
#if UNITY_IOS && !UNITY_EDITOR
            thermal = AirportFlowThermalState();
#endif
            FrameTarget = frameBudget.Observe(Prefer30, thermal, Time.unscaledTime);
            if (Application.targetFrameRate != FrameTarget) Application.targetFrameRate = FrameTarget;
        }

        internal void ShowAudio(bool visible)
        {
            AudioMenu = visible;
            hud.Refresh();
        }

        private void OnCue(AirportCue cue)
        {
            Sound?.Queue(cue);
            if (cue == AirportCue.Expansion) hud.Highlight("AIRFIELD EXPANDED");
            else if (cue == AirportCue.Reward) hud.Highlight("UPGRADE INSTALLED");
        }

        private void OnMoodChanged(TrafficMoodChange change)
        {
            if (change == TrafficMoodChange.Clear) hud.Highlight("TRAFFIC FLOW RESTORED");
        }

        internal void AskRestart()
        {
            ShowMenu(true);
            NextSite = WorldAirports.Profile(Model.Data.site).Code == null ? AirportSite.Incheon : Model.Data.site;
            SitePicker = true;
            hud.Refresh();
        }

        internal void SelectAirport(AirportSite site)
        {
            if (!SitePicker || WorldAirports.Profile(site).Code == null) return;
            NextSite = site;
            SitePicker = false;
            DifficultyPicker = true;
            hud.Refresh();
        }

        internal void ExitAirportSelection() => ShowMenu(!Home);

        internal void ReopenAirportPicker()
        {
            ConfirmRestart = DifficultyPicker = StagePicker = false;
            SitePicker = true;
            hud.Refresh();
        }

        internal void ReopenDifficultyPicker()
        {
            ConfirmRestart = StagePicker = false;
            DifficultyPicker = true;
            hud.Refresh();
        }

        internal void ReopenStagePicker()
        {
            ConfirmRestart = false;
            StagePicker = true;
            hud.Refresh();
        }

        internal void Restart()
        {
            var site = ConfirmRestart ? NextSite : Model.Data.site;
            int stage = ConfirmRestart ? NextStage : Model.Data.campaignStage;
            if (stage > 0 && !AirportCampaign.IsUnlocked(ClearedStages(site), stage)) return;
            var difficulty = ConfirmRestart ? NextDifficulty : Model.Data.difficulty;
            if (ConfirmRestart && stage == 0 && !AirportCampaign.IsUnlocked(ClearedStages(site), AirportCampaign.FirstStage(difficulty))) return;
            var airport = stage > 0 ? AirportModel.StartCampaignStage(unchecked((int)DateTime.UtcNow.Ticks), site, stage) :
                NewModel(site, difficulty);
            activity.MarkRunStarted();
            SwitchOperation(airport, startPaused: true);
            hud.Refresh();
        }

        private void SwitchOperation(AirportModel next, bool startPaused)
        {
            CancelDraft();
            urgentAlerts.Clear();
            recordAlerted = false;
            recordThreshold = Best;
            Model.Cue -= OnCue;
            Model = next;
            StageCreditAward = 0;
            Model.LiveContent = ContentUpdates.Current;
            Model.Cue += OnCue;
            Sound.ResetMood();
            Selected = SelectedGate = 0;
            SelectedEdge = -1;
            CanAutoStart = Paused = startPaused;
            activity.OpenOperation();
            PauseMenu = AudioMenu = TrafficMenu = ControlMenu = UpdatesMenu = FacilityMenu =
                ConfirmRestart = SitePicker = DifficultyPicker = StagePicker = MissionPicker = Menu = false;
            PendingMission = null;
            PendingFacility = null;
            WorkshopScreen = WorkshopPage.None;
            TrafficStudy = new TrafficComparison();
            LargeGate = MediumGate = false;
            CancelGesture();
            Speed = 1;
            Mode = Tool.Inspect;
            clock.Reset();
            ResetCamera();
        }

        internal void SetHaptics()
        {
            Haptics = !Haptics;
            PlayerPrefs.SetInt(SaveKey + ".haptics", Haptics ? 1 : 0);
            Haptic();
            PlayerPrefs.Save();
            hud.Refresh();
        }

        private bool Feedback(bool accepted, string success, string failure, int successHaptic = 0, int gateNode = -1)
        {
            string message = accepted ? success : failure;
            if (gateNode >= 0) hud.GateFeedback(gateNode, message, accepted);
            else hud.Notice(message);
            Haptic(accepted ? successHaptic : 2);
            return accepted;
        }

        private void Haptic(int kind = 0)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (!Haptics || !activity.Active || Time.unscaledTime < nextHaptic) return;
            nextHaptic = Time.unscaledTime + .38f;
            AirportFlowHaptic(kind);
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AirportFlowHaptic(int kind);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int AirportFlowThermalState();
#endif

        private void TrackBest()
        {
            if (Model.Data.score <= Best) return;
            Best = Model.Data.score;
            PlayerPrefs.SetInt(SaveKey + ".best", Best);
            if (!bestPrefsDirty) nextPreferenceFlush = Time.unscaledTime + 5f;
            bestPrefsDirty = true;
        }

        private void FlushBestPreferences()
        {
            if (!bestPrefsDirty) return;
            PlayerPrefs.Save();
            bestPrefsDirty = false;
        }

        private void OnApplicationPause(bool paused)
        {
            if (activity.SetPaused(paused)) Suspend();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (activity.SetFocused(focused)) Suspend();
        }

        private void Suspend()
        {
            if (Model == null) return;
            Sound?.Suspend();
            Paused = true;
            clock.Reset();
            CancelGesture();
            CancelDraft();
            contacts.Suppress();
            pinch = false;
            FlushBestPreferences();
            hud.Refresh();
        }

        private void OnApplicationQuit() => FlushBestPreferences();

        private void OnDestroy()
        {
            if (Model != null) Model.Cue -= OnCue;
            if (Sound) Sound.MoodChanged -= OnMoodChanged;
            if (activeSession == this)
            {
                FlushBestPreferences();
                activeSession = null;
            }
        }
    }
}
