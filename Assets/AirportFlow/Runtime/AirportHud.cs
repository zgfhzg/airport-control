using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AirportFlow
{
    internal sealed class AirportHud
    {
        private static readonly Color Ink = ColorOf("#273543");
        private static readonly Color InkSoft = ColorOf("#536779");
        private static readonly Color Paper = ColorOf("#f1eee7");
        private static readonly Color White = ColorOf("#fffaf1");
        private static readonly Color Chrome = new Color32(33, 47, 64, 245);
        private static readonly Color Slate = ColorOf("#3b556e");
        private static readonly Color Glass = new Color32(245, 248, 250, 244);
        private static readonly Color Coral = ColorOf("#a96243");
        private static Font regularFont, boldFont;
        private readonly AirportSession session;
        public RectTransform Safe { get; }
        public RectTransform Markers { get; }
        private readonly RectTransform top, footer, modalRoot, modalCard, mapChoices, operationHud, homeRoot, homeCard, homeActions, difficultyChoices, stageChoices, missionChoices;
        private readonly Button continueGame, workshopTestButton;
        private readonly RectTransform airportMission;
        private readonly InputField workshopNameField;
        private readonly Text currentRun, homeCredits;
        private readonly Image newGameGraphic;
        private readonly Text[] missionStatuses = new Text[AirportMission.Selectable.Length];
        private readonly Text[] airportProgress = new Text[WorldAirports.Selectable.Length];
        private readonly Button[] difficultyCards = new Button[AirportCampaign.Difficulties.Length];
        private readonly Button[] stageCards = new Button[4];
        private readonly Text[] stageNames = new Text[4], stageTargets = new Text[4], stageStates = new Text[4], stageCredits = new Text[4];
        private readonly Text[] difficultyStatus = new Text[AirportCampaign.Difficulties.Length];
        private readonly Text rating, time, score, budget, pauseLabel, speedLabel, runway, selection, hint, status, best, trafficLoad, points;
        private readonly Image timeIcon;
        private readonly Text budgetCaption;
        private readonly Button focusButton, facilityButton;
        private readonly Text auxiliaryStatus;
        private readonly RectTransform draftPanel, buildBubble, actionCard, gateToast;
        private readonly Text actionTitle, actionButtonText, auxiliaryButtonText, gateToastText;
        private readonly Button actionButton, auxiliaryButton;
        private readonly Image gateToastBackground;
        private int actionFlight, toastGateNode;
        private FlightState actionState;
        private float gateToastUntil;
        private readonly Text draftText, bubbleText;
        private readonly CanvasGroup modalFade, pointsFade, highlightFade;
        private readonly Text highlight, stageTitle, stageProgress;
        private readonly RectTransform stageFill;
        private float highlightStart = -10f;
        private float pointsStart = -10;
        private bool modalWasOpen;
        private readonly Text modalHeading, modalBody;
        private readonly Text[] modalLabels = new Text[5];
        private readonly Button[] modalButtons = new Button[5];
        private readonly Button[] operations = new Button[4];
        private readonly Text[] toolCaptions = new Text[4];
        private readonly Image[] toolIcons = new Image[4];
        private readonly Button[] detail = new Button[4];
        private readonly Text[] detailLabels = new Text[4];
        private readonly Dictionary<int, FlightRow> arrivals = new Dictionary<int, FlightRow>();
        private readonly Dictionary<int, FlightRow> departures = new Dictionary<int, FlightRow>();
        private readonly List<int> retiredRows = new List<int>();
        private readonly RectTransform arrivalsContent, departuresContent;
        private readonly Text arrivalsCount, departuresCount, arrivalsEmpty, departuresEmpty;
        private readonly Text gateKind;
        private readonly FlightList arrivalList, departureList;
        private readonly RectTransform infoPanel, toolCapsule;
        private float hintUntil;
        private readonly bool[] detailVisible = new bool[4];
        private readonly bool[] modalVisible = new bool[5];
        private readonly Action[] modalActions = new Action[5];
        private readonly Action[] detailActions = new Action[4];

        private sealed class FlightRow
        {
            public int index;
            public bool visible;
            public Button button;
            public Text label, subtitle, indicator;
        }

        private sealed class FlightList
        {
            public RectTransform root, content, area;
            public Text count, empty, heading;
            public string title;
            public bool open;
        }

        public AirportHud(Canvas canvas, AirportSession session)
        {
            this.session = session;
            Markers = Rect(canvas.transform, "World labels");
            // World labels redraw as aircraft move. Keep the static controls on the root canvas.
            Markers.gameObject.AddComponent<Canvas>();
            Safe = Rect(canvas.transform, "Safe area");

            operationHud = Rect(Safe, "Operations HUD");
            top = Rect(operationHud, "Flight instruments", new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(18, -122), new Vector2(-18, -10));
            var instruments = Box(top,"Instruments",0,0,435,106,0,.5f);
            Panel(instruments, Chrome, true, 22);
            score = Metric(instruments, 12, "HANDLED", out _);
            rating = Metric(instruments, 118, "RATING", out _);
            budget = Metric(instruments, 224, "BUILD", out budgetCaption);
            time = Metric(instruments, 330, "TIME", out _);
            var stagePod = Box(top, "Stage objective", 449, 0, 296, 106, 0, .5f);
            Panel(stagePod, Glass, false, 22);
            stageTitle = Label(Box(stagePod, "Current stage", 16, 23, 264, 28, 0, .5f),
                "", 19, TextAnchor.MiddleLeft, Ink, true);
            stageProgress = Label(Box(stagePod, "Objective progress", 16, -5, 264, 24, 0, .5f),
                "", 16, TextAnchor.MiddleLeft, InkSoft, true);
            var stageTrack = Box(stagePod, "Stage progress track", 16, -29, 264, 6, 0, .5f);
            Panel(stageTrack, ColorOf("#d5dfe5"), false, 0);
            stageFill = Rect(stageTrack, "Stage progress fill");
            Panel(stageFill, ColorOf("#af7832"), false, 0);

            var clockPod = Right(top,0,0,354,112);
            Panel(clockPod, Chrome, true, 22);
            MakeButton(Right(clockPod,6,0,108,106), "", () => session.ShowMenu(true), true, out _);
            Icon(Right(clockPod,41,0,38,38), "Menu", White);
            var speed = MakeButton(Right(clockPod,122,0,108,106), "1×", () => session.CycleSpeed(), true, out speedLabel);
            ((Image)speed.targetGraphic).color = ColorOf("#4c637a");
            MakeButton(Right(clockPod,238,0,108,106), "", () => session.TogglePause(), false, out pauseLabel);
            timeIcon = Icon(Right(clockPod,272,0,40,40), "Play", Ink);
            pauseLabel.text = "";

            var left = Box(operationHud, "Approaches", 18, -134, 250, 112, 0, 1);
            left.pivot = new Vector2(0, 1);
            var right = Right(operationHud, 18, -134, 250, 112, 1);
            right.pivot = new Vector2(1, 1);
            arrivalList = FlightPanel(left, "ARRIVALS", "No arrivals", true);
            departureList = FlightPanel(right, "DEPARTURES", "No departures", false);
            arrivalsContent = arrivalList.content;
            arrivalsCount = arrivalList.count;
            arrivalsEmpty = arrivalList.empty;
            departuresContent = departureList.content;
            departuresCount = departureList.count;
            departuresEmpty = departureList.empty;

            infoPanel = Right(operationHud, 18, -429, 250, 290, 1);
            infoPanel.pivot = new Vector2(1, 1);
            Panel(infoPanel, Glass, true, 12);
            var strip = Rect(infoPanel, "Detail header", new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -66), new Vector2(-10, -10));
            selection = Label(strip, "", 21, TextAnchor.MiddleLeft, Ink, true);
            for (int i = 0; i < detail.Length; i++)
            {
                int index = i;
                var box = Box(infoPanel, "Detail command " + (i + 1), 9 + 116 * (i % 2), -65 - 110 * (i / 2), 110, 106, 0, 1);
                box.pivot = new Vector2(0, 1);
                detail[i] = MakeButton(box, "", () => detailActions[index]?.Invoke(), i == 0, out detailLabels[i]);
            }

            runway = Label(Box(operationHud, "Runway status", 283, -138, 246, 36, 0, 1), "", 16, TextAnchor.MiddleCenter, White, true);
            var runwayBack = runway.transform.parent as RectTransform;
            runwayBack.pivot = new Vector2(0, 1);
            Panel(runwayBack, new Color32(50, 69, 88, 235), false, 8);
            runway.transform.SetAsLastSibling();
            var trafficBox = Box(operationHud, "Airfield queues", 283, -182, 398, 36, 0, 1);
            trafficBox.pivot = new Vector2(0, 1);
            Panel(trafficBox, new Color32(241, 246, 249, 230), false, 8);
            trafficLoad = Label(trafficBox, "", 15, TextAnchor.MiddleCenter, Ink, true);
            var auxiliaryBox = Box(operationHud, "Departure runway status", 539, -138, 280, 36, 0, 1);
            auxiliaryBox.pivot = new Vector2(0, 1);
            Panel(auxiliaryBox, new Color32(50, 69, 88, 235), false, 8);
            auxiliaryStatus = Label(auxiliaryBox, "", 16, TextAnchor.MiddleCenter, White, true);
            var messagePod = Box(operationHud, "Airfield message", 0, 156, 640, 44, .5f, 0);
            Panel(messagePod, new Color32(241, 238, 231, 238), false, 18);
            status = Label(messagePod, "", 16, TextAnchor.MiddleCenter, Ink, true);
            var hintPod = Box(operationHud, "Action feedback", 0, 205, 650, 48, .5f, 0);
            Panel(hintPod, Chrome, false, 18);
            hint = Label(hintPod, "", 17, TextAnchor.MiddleCenter, White, true);
            hintPod.gameObject.SetActive(false);

            footer = Rect(operationHud, "Map toolbar", new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 12), new Vector2(-18, 130));
            toolCapsule = Box(footer, "Tool capsule", 0, 0, 473, 112, 0, .5f);
            Panel(toolCapsule, Chrome, true, 21);
            Panel(Right(footer,0,0,120,112),Chrome,true,21);
            string[] names = { "INSPECT", "TAXIWAY", "ADD GATE", "REMOVE" };
            for (int i = 0; i < operations.Length; i++)
            {
                var mode = (AirportSession.Tool)i;
                var tool = Box(footer, names[i], 7 + 116 * i, 0, 110, 106, 0, .5f);
                operations[i] = MakeButton(tool, "", () => session.SetTool(mode), i == 0, out _);
                toolCaptions[i] = Label(Box(tool, "Tool label", 0, -18, 102, 22, .5f, .5f), names[i], 13, TextAnchor.MiddleCenter, Ink, true);
                toolIcons[i] = Icon(Box(tool, "Tool icon", 0, 9, 34, 34, .5f, .5f),
                    new[] {"Inspect","Taxiway","Gate","Remove"}[i], Ink);
            }
            var gateToggle = MakeButton(Box(footer, "Gate type", 481, 0, 144, 106, 0, .5f),
                "SMALL GATE", session.CycleGateKind, false, out gateKind);
            gateToggle.gameObject.SetActive(false);
            facilityButton = MakeButton(Box(footer, "Airport facilities", 632, 0, 190, 106, 0, .5f),
                "FACILITIES", session.ShowFacilities, true, out _);
            facilityButton.gameObject.SetActive(false);
            MakeButton(Right(footer, 6, 0, 108, 106), "FIT", session.ResetMap, false, out _);
            focusButton = MakeButton(Box(footer, "Focus aircraft", 482, 0, 142, 106, 0, .5f),
                "LOCATE", session.FocusSelected, true, out _);
            workshopTestButton = MakeButton(Right(footer, 132, 0, 220, 106), "TEST FLIGHTS",
                session.ChooseWorkshopSchedules, false, out _);
            workshopTestButton.gameObject.SetActive(false);
            best = Label(Right(footer, 133, -4, 192, 38), "", 16, TextAnchor.MiddleRight, InkSoft, true);
            draftPanel = Box(operationHud, "Construction confirmation", 0, 219, 512, 164, .5f, 0);
            Panel(draftPanel, Paper, true, 19);
            draftText = Label(Box(draftPanel, "Current estimate", 0, 53, 450, 34, .5f, .5f),
                "", 21, TextAnchor.MiddleCenter, Ink, true);
            MakeButton(Box(draftPanel, "Cancel construction", -124, -19, 234, 106, .5f, .5f),
                "CANCEL", () => { session.CancelDraft(); Refresh(); }, false, out _);
            MakeButton(Box(draftPanel, "Confirm construction", 124, -19, 234, 106, .5f, .5f),
                "CONFIRM", session.ConfirmDraft, true, out _);
            draftPanel.gameObject.SetActive(false);
            buildBubble = Box(operationHud, "Finger-clear construction cost", 0, 0, 286, 51, .5f, .5f);
            Panel(buildBubble, Slate, false, 17);
            bubbleText = Label(buildBubble, "", 19, TextAnchor.MiddleCenter, White, true);
            buildBubble.gameObject.SetActive(false);

            points = Label(Box(operationHud, "Completion", 0, -116, 235, 58, .5f, 1), "", 24, TextAnchor.MiddleCenter, White, true);
            Panel((RectTransform)points.transform.parent, Slate, false, 22);
            points.transform.SetAsLastSibling();
            pointsFade = points.transform.parent.gameObject.AddComponent<CanvasGroup>();
            pointsFade.alpha = 0;
            var highlightPod = Box(operationHud, "Operational milestone", 0, -178, 342, 46, .5f, 1);
            Panel(highlightPod, ColorOf("#3c566e"), false, 20);
            highlight = Label(highlightPod, "", 17, TextAnchor.MiddleCenter, White, true);
            highlightFade = highlightPod.gameObject.AddComponent<CanvasGroup>();
            highlightFade.alpha = 0;
            highlightFade.blocksRaycasts = false;
            actionCard = Box(operationHud, "Aircraft action", 0, 0, 345, 169, .5f, .5f);
            Panel(actionCard, Chrome, false, 15);
            var actionHeader = Box(actionCard, "Aircraft action heading", 0, -10, 325, 39, .5f, 1);
            actionHeader.pivot = new Vector2(.5f, 1);
            actionTitle = Label(actionHeader, "", 17, TextAnchor.MiddleCenter, White, true);
            var primary = Rect(actionCard, "Primary aircraft action", Vector2.zero, new Vector2(1, 0),
                new Vector2(8, 8), new Vector2(-8, 118));
            actionButton = MakeButton(primary, "", RunAircraftAction, false, out actionButtonText);
            var other = Rect(actionCard, "Use secondary runway", new Vector2(.5f, 0), new Vector2(1, 0),
                new Vector2(4, 8), new Vector2(-8, 118));
            auxiliaryButton = MakeButton(other, "", () => session.ClearDeparture(actionFlight, true), true, out auxiliaryButtonText);
            actionCard.gameObject.SetActive(false);
            gateToast = Box(operationHud, "Gate feedback", 0, 0, 345, 56, .5f, .5f);
            gateToastBackground = Panel(gateToast, Slate, false, 12);
            gateToastText = Label(gateToast, "", 17, TextAnchor.MiddleCenter, White, true);
            gateToast.gameObject.SetActive(false);

            homeRoot = Rect(Safe, "Main menu");
            Panel(homeRoot, new Color32(22, 34, 49, 92), true, 0);
            homeCard = Box(homeRoot, "Main menu panel", 42, 0, 600, 750, 0, .5f);
            Panel(homeCard, new Color32(25, 38, 54, 245), true, 24);
            Label(HomeRow(homeCard, "Game title", 40, 74), "AIRPORT FLOW", 53, TextAnchor.MiddleLeft, White, true);
            Label(HomeRow(homeCard, "Subtitle", 124, 30), "Keep the airport moving.",
                21, TextAnchor.MiddleLeft, ColorOf("#bdcfde"));
            homeCredits = Label(HomeRow(homeCard, "Build credits", 158, 28), "",
                16, TextAnchor.MiddleLeft, ColorOf("#efd498"), true);
            continueGame = MakeButton(HomeRow(homeCard, "Resume current run", 198, 86), "RESUME CURRENT RUN",
                session.ResumeFromHome, false, out _);
            ((Image)continueGame.targetGraphic).color = ColorOf("#efd498");
            currentRun = Label(HomeRow(homeCard, "Current run", 291, 34), "",
                17, TextAnchor.MiddleLeft, ColorOf("#bdcfde"), true);
            homeActions = Box(homeCard, "Home actions", 0, 0, 600, 400, 0, 1);
            homeActions.pivot = new Vector2(0, 1);
            var newGame = MakeButton(HomeRow(homeActions, "New game", 0, 86), "NEW GAME", session.AskRestart, false, out _);
            newGameGraphic = (Image)newGame.targetGraphic;
            MakeButton(HomeRow(homeActions, "My airports", 100, 86), "MY AIRPORTS", () => session.OpenWorkshop(false), true, out _);
            MakeButton(HomeRow(homeActions, "Missions", 200, 86), "MISSIONS", session.OpenMissions, true, out _);
            MakeButton(HomeRow(homeActions, "Settings", 300, 86), "SETTINGS", () => session.ShowMenu(true), true, out _);

            modalRoot = Rect(Safe, "Session overlay");
            modalFade = modalRoot.gameObject.AddComponent<CanvasGroup>();
            Panel(modalRoot, new Color32(27, 39, 57, 164), true, 0);
            modalCard = Box(modalRoot, "Overlay card", 0, 0, 620, 554, .5f, .5f);
            Panel(modalCard, Paper, true, 22);
            modalHeading = Label(Box(modalCard, "Dialog title", 25, -24, 570, 47, 0, 1), "", 35, TextAnchor.MiddleLeft, Ink, true);
            modalHeading.transform.parent.GetComponent<RectTransform>().pivot = new Vector2(0, 1);
            modalBody = Label(Box(modalCard, "Dialog message", 25, -77, 570, 106, 0, 1), "", 21, TextAnchor.UpperLeft, InkSoft);
            modalBody.transform.parent.GetComponent<RectTransform>().pivot = new Vector2(0, 1);
            for (int i = 0; i < modalButtons.Length; i++)
            {
                int index = i;
                var box = Box(modalCard, "Dialog action", 24, -180 - 110 * i, 572, 106, 0, 1);
                box.pivot = new Vector2(0, 1);
                modalButtons[i] = MakeButton(box, "", () => modalActions[index]?.Invoke(), i == 0, out modalLabels[i]);
            }
            mapChoices = Rect(modalCard, "Airport selection");
            for (int i = 0; i < WorldAirports.Selectable.Length; i++)
            {
                var site = WorldAirports.Selectable[i];
                var profile = WorldAirports.Profile(site);
                int column = i % 3, row = i / 3;
                var box = Box(mapChoices, profile.Name, 24 + column * 356, -119 - row * 117, 344, 106, 0, 1);
                box.pivot = new Vector2(0, 1);
                MakeButton(box, "", () => session.SelectAirport(site), false, out _);
                Label(Box(box, "Airport code", 14, 17, 245, 22, 0, .5f), profile.Code, 15, TextAnchor.MiddleLeft, InkSoft, true);
                Label(Box(box, "Airport name", 14, -12, 316, 31, 0, .5f), profile.Name, 22, TextAnchor.MiddleLeft, Ink, true);
                airportProgress[i] = Label(Box(box, "Airport clears", -14, 17, 145, 22, 1, .5f),
                    "", 14, TextAnchor.MiddleRight, InkSoft, true);
            }
            var customMap = Box(mapChoices, "Choose a custom airport", 748, -474, 332, 91, 0, 1);
            customMap.pivot = new Vector2(0, 1);
            MakeButton(customMap, "MY AIRPORTS", () => session.OpenWorkshop(true), false, out _);
            var cancelMap = Box(mapChoices, "Back from airport selection", 24, -474, 332, 91, 0, 1);
            cancelMap.pivot = new Vector2(0, 1);
            MakeButton(cancelMap, "BACK", session.ExitAirportSelection, false, out _);
            mapChoices.gameObject.SetActive(false);
            difficultyChoices = Rect(modalCard, "Airport difficulty selection");
            for (int i = 0; i < AirportCampaign.Difficulties.Length; i++)
            {
                var difficulty = AirportCampaign.Difficulties[i];
                var box = Box(difficultyChoices, "Difficulty " + difficulty, 24 + 360 * i, -150, 340, 247, 0, 1);
                box.pivot = new Vector2(0, 1);
                difficultyCards[i] = MakeButton(box, "", () => session.SelectDifficulty(difficulty), false, out _);
                var difficultyStripe = Box(box, "Runway gold stripe", 22, -25, 56, 5, 0, 1);
                Panel(difficultyStripe, ColorOf("#af7832"), false, 0);
                Label(Box(box, "Difficulty title", 22, 63, 295, 44, 0, .5f), AirportCampaign.Label(difficulty),
                    33, TextAnchor.MiddleLeft, Ink, true);
                Label(Box(box, "Clear condition", 22, 14, 295, 34, 0, .5f),
                    "Stages " + AirportCampaign.FirstStage(difficulty) + "–" + AirportCampaign.LastStage(difficulty), 20, TextAnchor.MiddleLeft, InkSoft, true);
                string description = difficulty == AirportDifficulty.Relaxed ? "More time to plan" :
                    difficulty == AirportDifficulty.Standard ? "Steady arrivals" : "Less holding time";
                Label(Box(box, "Traffic profile", 22, -23, 295, 27, 0, .5f), description, 17, TextAnchor.MiddleLeft, InkSoft);
                difficultyStatus[i] = Label(Box(box, "Unlock state", 22, -80, 295, 32, 0, .5f),
                    "", 17, TextAnchor.MiddleLeft, Ink, true);
            }
            var difficultyBack = Box(difficultyChoices, "Back to airports", 24, -420, 319, 90, 0, 1);
            difficultyBack.pivot = new Vector2(0, 1);
            MakeButton(difficultyBack, "BACK", session.ReopenAirportPicker, false, out _);
            airportMission = Box(difficultyChoices, "Airport challenge", 777, -420, 319, 90, 0, 1);
            airportMission.pivot = new Vector2(0, 1);
            MakeButton(airportMission, "AIRPORT CHALLENGE", session.OpenAirportMission, false, out _);
            difficultyChoices.gameObject.SetActive(false);
            stageChoices = Rect(modalCard, "Airport stage selection");
            for (int i = 0; i < stageCards.Length; i++)
            {
                int offset = i;
                var box = Box(stageChoices, "Stage card " + (i + 1), 24 + 268 * i, -150, 254, 247, 0, 1);
                box.pivot = new Vector2(0, 1);
                stageCards[i] = MakeButton(box, "", () => session.SelectStage(AirportCampaign.FirstStage(session.NextDifficulty) + offset), false, out _);
                stageNames[i] = Label(Box(box, "Stage number", 20, 54, 214, 58, 0, .5f),
                    "", 40, TextAnchor.MiddleLeft, Ink, true);
                stageTargets[i] = Label(Box(box, "Stage objective", 20, -8, 214, 32, 0, .5f),
                    "", 20, TextAnchor.MiddleLeft, InkSoft, true);
                stageCredits[i] = Label(Box(box, "First clear build credits", 20, -40, 214, 28, 0, .5f),
                    "", 15, TextAnchor.MiddleLeft, InkSoft, true);
                stageStates[i] = Label(Box(box, "Stage status", 20, -74, 214, 38, 0, .5f),
                    "", 16, TextAnchor.MiddleLeft, Ink, true);
            }
            var stageBack = Box(stageChoices, "Back to difficulties", 24, -420, 319, 90, 0, 1);
            stageBack.pivot = new Vector2(0, 1);
            MakeButton(stageBack, "BACK", session.ReopenDifficultyPicker, false, out _);
            var endless = Box(stageChoices, "Endless operations", 777, -420, 319, 90, 0, 1);
            endless.pivot = new Vector2(0, 1);
            MakeButton(endless, "ENDLESS OPERATIONS", session.SelectEndless, false, out _);
            stageChoices.gameObject.SetActive(false);
            missionChoices = Rect(modalCard, "Airport challenge selection");
            for (int i = 0; i < AirportMission.Selectable.Length; i++)
            {
                var mission = AirportMission.Selectable[i];
                var profile = WorldAirports.Profile(mission.Site);
                var box = Box(missionChoices, mission.Title, 24 + 538 * (i % 2), -119 - 117 * (i / 2), 524, 106, 0, 1);
                box.pivot = new Vector2(0, 1);
                MakeButton(box, "", () => session.SelectMission(mission), false, out _);
                Label(Box(box, "Airport", 18, 17, 370, 24, 0, .5f), profile.Code + "  ·  " + profile.Name,
                    18, TextAnchor.MiddleLeft, InkSoft, true);
                Label(Box(box, "Challenge title", 18, -14, 478, 34, 0, .5f), mission.Title, 25, TextAnchor.MiddleLeft, Ink, true);
                missionStatuses[i] = Label(Box(box, "Challenge status", -18, 17, 131, 24, 1, .5f), "", 14, TextAnchor.MiddleRight, InkSoft, true);
            }
            var missionBack = Box(missionChoices, "Back from challenges", 24, -474, 319, 91, 0, 1);
            missionBack.pivot = new Vector2(0, 1);
            MakeButton(missionBack, "BACK", () => session.ShowMenu(false), false, out _);
            missionChoices.gameObject.SetActive(false);

            var workshopNameBox = Box(modalCard, "New airport name", 24, -108, 572, 60, 0, 1);
            workshopNameBox.pivot = new Vector2(0, 1);
            var inputPlate = Panel(workshopNameBox, ColorOf("#e6edf1"), true, 10);
            workshopNameField = workshopNameBox.gameObject.AddComponent<InputField>();
            workshopNameField.targetGraphic = inputPlate;
            workshopNameField.characterLimit = AirportBlueprint.NameLimit;
            var nameText = Label(Box(workshopNameBox, "Entered name", 16, 0, 540, 55, 0, .5f),
                "", 22, TextAnchor.MiddleLeft, Ink);
            nameText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            workshopNameField.textComponent = nameText;
            workshopNameField.placeholder = Label(Box(workshopNameBox, "Name placeholder", 16, 0, 540, 55, 0, .5f),
                "Airport name (optional)", 22, TextAnchor.MiddleLeft, InkSoft);
            workshopNameField.gameObject.SetActive(false);
            modalRoot.gameObject.SetActive(false);
        }

        public static Color ColorOf(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            return color;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            return Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max, Vector2 left, Vector2 right)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = left;
            rect.offsetMax = right;
            return rect;
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height, float ax, float ay)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = rect.anchorMax = new Vector2(ax, ay);
            rect.pivot = new Vector2(ax, .5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static RectTransform Right(Transform parent, float x, float y, float width, float height, float ay = .5f) =>
            Box(parent, "Right aligned", -x, y, width, height, 1, ay);

        private static RectTransform HomeRow(RectTransform card, string name, float top, float height)
        {
            var row = Box(card, name, 39, -top, 522, height, 0, 1);
            row.pivot = new Vector2(0, 1);
            return row;
        }

        private static Sprite rounded;
        private static Sprite Rounded()
        {
            if (rounded) return rounded;
            rounded = Resources.Load<Sprite>("AirportFlow/Rounded");
            if (rounded) return rounded;
            const int size = 32, radius = 10;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Rounded panel" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - Mathf.Clamp(x, radius, size - radius - 1);
                float dy = y - Mathf.Clamp(y, radius, size - radius - 1);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(radius + .2f - Mathf.Sqrt(dx * dx + dy * dy)) * 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            rounded = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect,
                new Vector4(11, 11, 11, 11));
            return rounded;
        }

        private static Image Panel(RectTransform rect, Color tint, bool hit, int rounding)
        {
            var image = rect.gameObject.AddComponent<Image>();
            if (rounding > 0)
            {
                image.sprite = Rounded();
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 10f / rounding;
            }
            image.color = tint;
            image.raycastTarget = hit;
            return image;
        }

        public static Text Text(RectTransform rect, int size, TextAnchor align, Color color, bool bold = false)
        {
            if (!regularFont) regularFont = Resources.Load<Font>("AirportFlow/Typography/OpenSans-Regular");
            if (!boldFont) boldFont = Resources.Load<Font>("AirportFlow/Typography/OpenSans-Bold");
            var text = rect.gameObject.AddComponent<Text>();
            var face = bold ? boldFont : regularFont;
            text.font = face ? face : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontStyle = !face && bold ? FontStyle.Bold : FontStyle.Normal;
            text.fontSize = size;
            text.alignment = align;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        private static Text Label(RectTransform rect, string label, int size, TextAnchor align, Color color, bool bold = false)
        {
            Text text = Text(Rect(rect, "Label"), size, align, color, bold);
            text.text = label;
            return text;
        }

        private static Button MakeButton(RectTransform rect, string label, Action action, bool active, out Text text)
        {
            var image = Panel(rect, active ? Slate : ColorOf("#e6edf1"), true, 9);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            text = Label(rect, label, 18, TextAnchor.MiddleCenter, active ? White : Ink, true);
            button.onClick.AddListener(() => action());
            return button;
        }

        private static Image Icon(RectTransform rect, string name, Color tint)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = AirportMap.Asset("Icon" + name);
            image.color = tint;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static Text Metric(RectTransform parent, float x, string label, out Text caption)
        {
            var box = Box(parent, label, x, 0, 96, 64, 0, .5f);
            caption = Label(Box(box, "Caption", 0, -17, 98, 22, .5f, .5f), label, 12, TextAnchor.MiddleCenter, ColorOf("#bacbd9"), true);
            return Label(Box(box, "Value", 0, 9, 98, 38, .5f, .5f), "0", 27, TextAnchor.MiddleCenter, White, true);
        }

        private FlightList FlightPanel(RectTransform root, string title, string empty, bool initiallyOpen)
        {
            Panel(root, Glass, true, 18);
            var list = new FlightList {root = root, title = title, open = initiallyOpen};
            var heading = Rect(root, "Flight list toggle", new Vector2(0, 1), new Vector2(1, 1), new Vector2(5, -111), new Vector2(-5, -5));
            MakeButton(heading, "", () => { list.open = !list.open; Refresh(); }, true, out var label);
            list.heading = label;
            var count = Label(Box(heading, "Count", 21, 0, 40, 36, 0, .5f), "0", 16, TextAnchor.MiddleCenter, ColorOf("#d0e0ec"), true);
            var area = Rect(root, "Scrollable flights", Vector2.zero, Vector2.one, new Vector2(6, 7), new Vector2(-6, -117));
            var mask = Rect(area, "Viewport");
            mask.gameObject.AddComponent<RectMask2D>();
            Panel(mask, new Color(1, 1, 1, 0), true, 0);
            var content = Rect(mask, "Rows");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = new Vector2(0, 0);
            content.anchoredPosition = Vector2.zero;
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = mask;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45;
            var placeholder = Label(mask, empty, 17, TextAnchor.UpperCenter, InkSoft);
            list.area = area;
            list.content = content;
            list.count = count;
            list.empty = placeholder;
            return list;
        }

        private FlightRow GetRow(Dictionary<int, FlightRow> rows, RectTransform root, int id, int index)
        {
            if (!rows.TryGetValue(id, out var row))
            {
                row = new FlightRow { index = -1 };
                var box = Rect(root, "Flight row");
                box.anchorMin = new Vector2(0, 1);
                box.anchorMax = Vector2.one;
                box.pivot = new Vector2(.5f, 1);
                box.sizeDelta = new Vector2(0, 106);
                row.button = MakeButton(box, "", () => session.SelectFlightFromList(id), false, out var unused);
                unused.enabled = false;
                row.label = Label(Box(box, "Callsign", 10, 13, 117, 29, 0, .5f), "", 24, TextAnchor.MiddleLeft, Ink, true);
                row.subtitle = Label(Box(box, "Aircraft state", 10, -16, 198, 23, 0, .5f), "", 15, TextAnchor.MiddleLeft, InkSoft);
                var indicator = Right(box, 8, 12, 63, 28);
                row.indicator = Label(indicator, "", 17, TextAnchor.MiddleRight, Slate, true);
                rows.Add(id, row);
            }
            if (row.index != index)
            {
                ((RectTransform)row.button.transform).anchoredPosition = new Vector2(0, -index * 112);
                row.index = index;
            }
            row.visible = true;
            return row;
        }

        private static string Clock(float seconds)
        {
            int value = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (value / 60).ToString("00") + ":" + (value % 60).ToString("00");
        }

        private static void Set(Text text, string value)
        {
            if (text.text != value) text.text = value;
        }

        private static string State(Flight f)
        {
            switch (f.state)
            {
                case FlightState.Approaching: return f.OutsideHolding ? "Holding area full" : "Approaching";
                case FlightState.Holding: return "In holding";
                case FlightState.LandingQueued: return "Landing queued";
                case FlightState.Landing: return "Landing";
                case FlightState.PadLanding: return "Landing at pad";
                case FlightState.PadTakeoff: return "Leaving pad";
                case FlightState.RunwayExit: return "Clearing runway";
                case FlightState.AtGate: return "At gate";
                case FlightState.TaxiIn: return "Taxi to gate";
                case FlightState.Waiting: return "Waiting for route";
                case FlightState.Servicing: return "Ground service";
                case FlightState.Ready: return "Ready to depart";
                case FlightState.TaxiOut: return "Taxi to runway";
                case FlightState.TakeoffQueued: return "Takeoff queued";
                case FlightState.TakingOff: return "Taking off";
                case FlightState.Departed: return "Departed";
                case FlightState.Diverted: return "Diverted";
                default: return "";
            }
        }

        private void PaintRow(Flight f, FlightRow row)
        {
            ((Image)row.button.targetGraphic).color = f.id == session.Selected ? ColorOf("#c9deed") : ColorOf("#eff3f5");
            Set(row.label, f.Code);
            Set(row.subtitle, (f.helicopter ? "HELI  /  " : f.priorityRequest ? "PRIORITY  /  " : f.large ? "HEAVY  /  " : f.medium ? "MED  /  " : "SMALL  /  ") + State(f));
            Set(row.indicator, f.InAir ? Clock(Mathf.Ceil(f.fuel)) : f.state == FlightState.Ready ? "READY" : f.auxiliaryDeparture ? session.Model.SecondaryRunwayLabel : session.Model.GateLabel(session.Model.FindGate(f.gate)));
            row.indicator.color = f.InAir && f.fuel < 21 ? Coral : Slate;
        }

        private void FinishRows(Dictionary<int, FlightRow> rows, int count, RectTransform content, Text counter, Text empty)
        {
            retiredRows.Clear();
            foreach (var pair in rows)
            {
                if (pair.Value.visible)
                {
                    pair.Value.visible = false;
                    continue;
                }
                var button = pair.Value.button.gameObject;
                button.SetActive(false);
                UnityEngine.Object.Destroy(button);
                retiredRows.Add(pair.Key);
            }
            foreach (int id in retiredRows) rows.Remove(id);
            var size = new Vector2(0, count * 112);
            if (content.sizeDelta != size) content.sizeDelta = size;
            Set(counter, count.ToString());
            empty.gameObject.SetActive(count == 0);
        }

        private void Detail(int i, string name, Action action)
        {
            detailActions[i] = action;
            Set(detailLabels[i], name);
            detailVisible[i] = true;
        }

        private void ModalAction(int i, string name, Action action)
        {
            modalActions[i] = action;
            modalButtons[i].interactable = action != null;
            Set(modalLabels[i], name);
            modalVisible[i] = true;
        }

        public void Notice(string text)
        {
            hintUntil = Time.unscaledTime + 3.2f;
            Set(hint, text);
            hint.transform.parent.gameObject.SetActive(true);
        }

        public void Refresh()
        {
            var model = session.Model;
            operationHud.gameObject.SetActive(!session.Home);
            Markers.gameObject.SetActive(!session.Home);
            homeRoot.gameObject.SetActive(session.Home);
            if (session.Home)
            {
                PaintHome(model);
                RefreshOverlay(model);
                return;
            }
            var data = model.Data;
            Set(score, data.flightsHandled.ToString());
            Set(rating, Mathf.CeilToInt(data.rating) + "%");
            Set(budgetCaption, model.WorkshopDesign ? "CREDITS" : model.TaxiwayToolsAvailable ? "BUILD" : "GATES");
            Set(budget, (model.TaxiwayToolsAvailable ? data.budget : data.gates.Count).ToString());
            Set(time, Clock(data.time));
            PaintStage(model);
            Set(best, "SCORE " + data.score + "   /   BEST " + Mathf.Max(session.Best, data.score));
            workshopTestButton.gameObject.SetActive(model.WorkshopDesign);
            best.gameObject.SetActive(model.Mission == null && !model.IsWorkshop && Safe.rect.width > 1000 && session.Mode != AirportSession.Tool.Gate);
            focusButton.gameObject.SetActive(session.Mode == AirportSession.Tool.Inspect && model.FindFlight(session.Selected) != null);
            draftPanel.gameObject.SetActive(session.HasDraft && !session.Modal);
            Set(draftText, session.DraftLabel);
            timeIcon.sprite = AirportMap.Asset(session.Paused ? "IconPlay" : "IconPause");
            Set(speedLabel, session.Speed + "×");
            int inbound = 0, outbound = 0, holding = 0, runwayQueue = 0, taxiQueue = 0;
            foreach (var f in data.flights)
            {
                if (!f.helicopter && (f.state == FlightState.Holding || f.state == FlightState.LandingQueued)) holding++;
                if (!f.helicopter && (f.state == FlightState.LandingQueued || f.state == FlightState.TakeoffQueued)) runwayQueue++;
                if (f.state == FlightState.Waiting) taxiQueue++;
                if (f.InAir)
                {
                    if (arrivalList.open) PaintRow(f, GetRow(arrivals, arrivalsContent, f.id, inbound));
                    inbound++;
                }
                else if (f.state == FlightState.Ready || f.outbound)
                {
                    if (departureList.open) PaintRow(f, GetRow(departures, departuresContent, f.id, outbound));
                    outbound++;
                }
            }
            string advisory = model.EventAdvisory;
            bool crossing = model.HasAuxiliaryRunway && model.Geography?.RunwaysCross == true;
            if (crossing && advisory.Length == 0) advisory = "CROSSING RUNWAYS  ·  ONE MOVEMENT";
            Set(trafficLoad, model.Mission != null ? MissionTrafficForecast(model) : advisory.Length > 0 ? advisory :
                "HOLD " + holding + "/" + model.HoldingCapacity +
                "   RWY " + runwayQueue + "   TAXI " + taxiQueue + (model.ArrivalWave ? "   •   WAVE" : ""));
            if (arrivalList.open) FinishRows(arrivals, inbound, arrivalsContent, arrivalsCount, arrivalsEmpty);
            else Set(arrivalsCount, inbound.ToString());
            if (departureList.open) FinishRows(departures, outbound, departuresContent, departuresCount, departuresEmpty);
            else Set(departuresCount, outbound.ToString());
            LayoutList(arrivalList, inbound);
            LayoutList(departureList, outbound);
            infoPanel.anchoredPosition = new Vector2(-18, -143 - departureList.root.sizeDelta.y);
            var usingRunway = model.RunwayFlight(false);
            runway.transform.parent.gameObject.SetActive(usingRunway != null || model.RunwayExitBlocked || model.HasAuxiliaryRunway);
            auxiliaryStatus.transform.parent.gameObject.SetActive(model.HasAuxiliaryRunway);
            if (model.HasAuxiliaryRunway)
            {
                var usingAuxiliary = model.RunwayFlight(true);
                Set(auxiliaryStatus, "RWY " + model.SecondaryRunwayLabel + "   •   " + (usingAuxiliary != null ? usingAuxiliary.Code :
                    !model.AuxiliaryRunwayLinked ? "LINK TAXIWAY" :
                    crossing && model.RunwayOccupied ? "CROSSING IN USE" :
                    data.time < data.auxiliaryRunwayAvailableAt ? "SEPARATION" : "DEPARTURES"));
            }
            trafficLoad.transform.parent.gameObject.SetActive(model.Mission != null || session.Zoom > 1.05f || advisory.Length > 0 || model.ArrivalWave || model.CurrentBottleneck != Bottleneck.None);
            Set(runway, "RWY " + model.MainRunwayLabel + "   •   " + (usingRunway != null ? usingRunway.Code :
                crossing && model.RunwayOccupied ? "CROSSING IN USE" :
                data.time < data.runwayAvailableAt ? "SEPARATION" : model.RunwayExitBlocked ? "EXIT OCCUPIED" : "CLEAR"));
            toolCapsule.sizeDelta = new Vector2(model.GateToolsAvailable ? 473 : model.TaxiwayToolsAvailable ? 357 : 124, 112);
            var removeTool = (RectTransform)operations[(int)AirportSession.Tool.Remove].transform;
            removeTool.anchoredPosition = new Vector2(model.GateToolsAvailable ? 355 : 239, 0);
            for (int i = 0; i < operations.Length; i++)
            {
                var tool = (AirportSession.Tool)i;
                operations[i].gameObject.SetActive(tool switch
                {
                    AirportSession.Tool.Inspect => true,
                    AirportSession.Tool.Gate => model.GateToolsAvailable,
                    _ => model.TaxiwayToolsAvailable
                });
                bool selected = i == (int)session.Mode;
                ((Image)operations[i].targetGraphic).color = selected ? ColorOf("#efd498") : ColorOf("#465b71");
                toolCaptions[i].color = toolIcons[i].color = selected ? Ink : White;
            }
            gateKind.transform.parent.gameObject.SetActive(session.Mode == AirportSession.Tool.Gate);
            facilityButton.gameObject.SetActive(session.Mode == AirportSession.Tool.Gate);
            Set(gateKind, (session.LargeGate ? "LARGE   " : session.MediumGate ? "MEDIUM   " : "SMALL   ") + model.GateCost(session.MediumGate, session.LargeGate));
            status.transform.parent.gameObject.SetActive(!session.HasDraft);
            if (Time.unscaledTime >= hintUntil || session.HasDraft) hint.transform.parent.gameObject.SetActive(false);
            string fallback = session.WorkshopMessage != null && model.IsWorkshop ? session.WorkshopMessage :
                model.WorkshopDesign && session.Mode == AirportSession.Tool.Inspect ? "Use Taxiway, Add Gate or Facilities to build. Test Flights when ready." :
                session.Mode == AirportSession.Tool.Build ?
                (model.Mission?.AllowsTaxiwayWork == true ?
                    (model.MissionObjectiveProgress == 0 ? "Build a short loop around the red closure" : "Detour open  •  Switch to Inspect to assign aircraft") :
                    "Drag on the grid to connect a taxiway") :
                session.Mode == AirportSession.Tool.Gate ? "Tap a connected endpoint below the taxi spine" :
                session.Mode == AirportSession.Tool.Remove ? "Tap an unreserved taxiway to remove it" :
                data.time == 0 ? "Select an arrival, then tap a free gate" :
                model.Mission == null && !data.automatic && data.flightsHandled == 1 ? "AUTO DISPATCH UNLOCKED  •  Menu → Control" :
                model.ArrivalWave ? "ARRIVAL WAVE  •  More flights are approaching" :
                model.Log.Count > 0 ? model.Log[0] : "";
            Set(status, model.Deadlock.Count > 0 ? model.DeadlockDetail + "  •  Add a bypass at the red segment" :
                model.HasDisconnectedTraffic ? "TAXI ROUTE LOST  •  Reconnect the stranded aircraft" :
                model.CurrentBottleneck == Bottleneck.Taxiways ? "TAXI DELAYS  •  Clear junctions or shorten taxi routes" :
                model.CurrentBottleneck == Bottleneck.Runway ? "RUNWAY QUEUE  •  Review arrival and departure priority" :
                model.CurrentBottleneck == Bottleneck.Gates ? "GATE SHORTAGE  •  Check size, service and turnaround" :
                model.CurrentBottleneck == Bottleneck.Holding ? "HOLDING FULL  •  Aircraft are waiting outside the pattern" : fallback);
            status.color = model.Deadlock.Count > 0 ? ColorOf("#8e4637") : Ink;
            Array.Clear(detailVisible, 0, detailVisible.Length);
            PaintAircraftAction(model);
            PaintDetail(model);
            CommitVisibility(detail, detailVisible);
            RefreshOverlay(model);
        }

        private void RefreshOverlay(AirportModel model)
        {
            Array.Clear(modalVisible, 0, modalVisible.Length);
            PaintModal(model);
            CommitVisibility(modalButtons, modalVisible);
        }

        private void PaintHome(AirportModel model)
        {
            Set(homeCredits, session.BuildCredits + " BUILD CREDITS");
            bool canResume = session.CanContinue;
            continueGame.gameObject.SetActive(canResume);
            currentRun.transform.parent.gameObject.SetActive(canResume);
            homeCard.sizeDelta = new Vector2(600, canResume ? 750 : 608);
            homeActions.anchoredPosition = new Vector2(0, canResume ? -340 : -198);
            newGameGraphic.color = ColorOf(canResume ? "#e6edf1" : "#efd498");
            if (canResume)
            {
                string progress = model.NextStageGoal.HasValue ? "STAGE " + (model.StageIndex + 1) + "/" + AirportModel.StageCount : "ENDLESS";
                Set(currentRun, WorldAirports.Name(model.Data.site) + "  ·  " + progress + "  ·  " +
                    AirportCampaign.Label(model.Data.difficulty).ToUpperInvariant());
            }
        }

        private static void LayoutList(FlightList list, int flights)
        {
            list.area.gameObject.SetActive(list.open);
            list.root.sizeDelta = new Vector2(250, list.open ? 124 + Mathf.Clamp(flights * 112, 35, 160) : 116);
            Set(list.heading, "     " + list.title + (list.open ? "  −" : "  +"));
        }

        public void BuildPreview(Vector2 screen, string content)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Safe, screen, null, out var local)) return;
            Rect bounds = Safe.rect;
            local.x = Mathf.Clamp(local.x, bounds.xMin + 150, bounds.xMax - 150);
            local.y = Mathf.Clamp(local.y + 116, bounds.yMin + 30, bounds.yMax - 32);
            buildBubble.anchoredPosition = local;
            Set(bubbleText, content);
            buildBubble.gameObject.SetActive(true);
        }

        public void HideBuildPreview() => buildBubble.gameObject.SetActive(false);

        public void Highlight(string copy)
        {
            highlightStart = Time.unscaledTime;
            Set(highlight, copy);
        }

        private void PaintStage(AirportModel model)
        {
            if (model.IsWorkshop)
            {
                Set(stageTitle, model.WorkshopDesign ? "MY AIRPORT  ·  DESIGN" : "TEST  ·  " + model.WorkshopTraffic.Title);
                Set(stageProgress, model.WorkshopDesign ? model.ConnectedStageGates() + "/" + model.Data.gates.Count + " CONNECTED GATES" :
                    Clock(WorkshopSchedule.Duration - model.Data.time) + " LEFT  ·  " + model.Data.flightsHandled + " DEPARTED");
                stageFill.anchorMax = new Vector2(model.WorkshopDesign ? (float)model.ConnectedStageGates() / model.Data.gates.Count :
                    Mathf.Clamp01(model.Data.time / WorkshopSchedule.Duration), 1);
                return;
            }
            if (model.Mission != null)
            {
                int target = model.Mission.Arrivals.Length;
                Set(stageTitle, WorldAirports.Profile(model.Mission.Site).Code + "   ·   " + model.Data.flightsHandled + " / " + target + " FLIGHTS");
                string remaining = Clock(Mathf.Ceil(model.Mission.Deadline - model.Data.time));
                Set(stageProgress, model.Mission.Target == 0 ? remaining + " LEFT" :
                    remaining + "  ·  " + model.MissionObjectiveProgress + "/" + model.Mission.Target + " " + model.Mission.ProgressLabel);
                stageFill.anchorMax = new Vector2((float)model.Data.flightsHandled / target, 1);
                return;
            }
            if (model.Data.campaignStage > 0)
            {
                int count = model.Data.flightsHandled, goal = model.CampaignGoal;
                Set(stageTitle, "STAGE " + model.Data.campaignStage + "   ·   " + WorldAirports.Profile(model.Data.site).Code);
                Set(stageProgress, count + " / " + goal + (model.AdvancedStandTypes ? " DEPARTURES · H1" : " DEPARTURES"));
                stageFill.anchorMax = new Vector2(Mathf.Clamp01((float)count / goal), 1);
                return;
            }
            var next = model.NextStageGoal;
            string location = WorldAirports.Profile(model.Data.site).Code ?? model.Growth.ToString().ToUpperInvariant();
            Set(stageTitle, next.HasValue ? "STAGE " + (model.StageIndex + 1) + "/" + AirportModel.StageCount +
                "   ·   " + location : "ENDLESS   ·   " + location);
            float progress = 1f;
            if (!next.HasValue)
                Set(stageProgress, "ENDLESS OPERATIONS");
            else
            {
                var goal = next.Value;
                progress = Mathf.Clamp01((float)goal.Completed / goal.Required);
                if (goal.Completed < goal.Required)
                    Set(stageProgress, goal.Completed + " / " + goal.Required + " FLIGHTS COMPLETE");
                else if (model.Data.rating < goal.Rating)
                    Set(stageProgress, "RAISE RATING TO " + goal.Rating + "%");
                else
                {
                    int missing = goal.Gates - model.ConnectedStageGates();
                    Set(stageProgress, missing > 0 ? "CONNECT " + missing + (missing == 1 ? " MORE GATE" : " MORE GATES") :
                        "READY FOR STAGE " + goal.Number);
                }
            }
            if (!Mathf.Approximately(stageFill.anchorMax.x, progress))
                stageFill.anchorMax = new Vector2(progress, 1);
        }

        public void ShowStageClear(int cleared, int current) =>
            Highlight("STAGE " + cleared + " CLEAR  ·  " +
                (current == AirportModel.StageCount ? "ENDLESS" : "STAGE " + (current + 1)));

        public void ShowCompletion(int earned)
        {
            pointsStart = Time.unscaledTime;
            Set(points, earned > 0 ? "+" + earned + "  ·  FLIGHT CLEAR" : "FLIGHT CLEAR");
        }

        public void Animate()
        {
            if (session.Sound) trafficLoad.color = Color.Lerp(Ink, Coral, session.Sound.Tension);
            float moment = Time.unscaledTime - highlightStart;
            highlightFade.alpha = Mathf.Clamp01(moment * 4.2f) * Mathf.Clamp01((3.4f - moment) * 1.7f);
            float age = Time.unscaledTime - pointsStart;
            pointsFade.alpha = Mathf.Clamp01(age * 8) * Mathf.Clamp01((1.9f - age) * 2.7f);
            ((RectTransform)points.transform.parent).anchoredPosition = new Vector2(0, -116 + Mathf.Clamp01(age) * 14);
            if (modalWasOpen) modalFade.alpha = Mathf.MoveTowards(modalFade.alpha, 1, Time.unscaledDeltaTime * 8);
            UpdateAircraftAnchors();
        }

        private static void CommitVisibility(Button[] buttons, bool[] visible)
        {
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i].gameObject.activeSelf != visible[i]) buttons[i].gameObject.SetActive(visible[i]);
        }

        private static bool HasMapAction(Flight flight) => flight != null &&
            (flight.state == FlightState.Ready || flight.state == FlightState.Servicing ||
            flight.state == FlightState.AtGate || flight.state == FlightState.LandingQueued);

        private void PaintAircraftAction(AirportModel model)
        {
            var flight = model.FindFlight(session.Selected);
            if (session.Modal || session.Mode != AirportSession.Tool.Inspect || !HasMapAction(flight))
            {
                actionCard.gameObject.SetActive(false);
                actionFlight = 0;
                return;
            }
            actionFlight = flight.id;
            actionState = flight.state;
            bool ready = actionState == FlightState.Ready;
            bool queued = actionState == FlightState.LandingQueued;
            bool offerSecondary = ready && !flight.helicopter && model.CanUseAuxiliaryRunway(flight.node);
            actionCard.sizeDelta = new Vector2(345, ready || queued ? 169 : 60);
            actionButton.gameObject.SetActive(ready || queued);
            auxiliaryButton.gameObject.SetActive(offerSecondary);
            if (offerSecondary) Set(auxiliaryButtonText, "TAKEOFF " + model.SecondaryRunwayLabel);
            var wide = (RectTransform)actionButton.transform;
            wide.anchorMax = new Vector2(offerSecondary ? .5f : 1, 0);
            wide.offsetMax = new Vector2(offerSecondary ? -4 : -8, 118);
            if (queued)
            {
                var gate = model.FindGate(flight.gate);
                Set(actionTitle, flight.Code + "  ·  " + model.GateLabel(gate) + " RESERVED");
                Set(actionButtonText, "CANCEL ASSIGNMENT");
            }
            else if (ready)
            {
                Set(actionTitle, flight.Code + "  ·  READY");
                Set(actionButtonText, flight.helicopter ? "CLEAR PAD TAKEOFF" : offerSecondary ? "AUTO RUNWAY" : "CLEAR TAKEOFF");
            }
            else Set(actionTitle, flight.Code + "  ·  " + (actionState == FlightState.Servicing ?
                ServiceStatus(flight, model) : "AT GATE"));
            actionCard.gameObject.SetActive(true);
            PositionAircraftAction(flight);
        }

        private void RunAircraftAction()
        {
            if (actionState == FlightState.LandingQueued) session.CancelLanding(actionFlight);
            else if (actionState == FlightState.Ready) session.ClearDeparture(actionFlight);
        }

        internal void GateFeedback(int node, string message, bool accepted)
        {
            toastGateNode = node;
            gateToastUntil = Time.unscaledTime + 2.5f;
            gateToastBackground.color = accepted ? Slate : ColorOf("#8e4637");
            Set(gateToastText, message);
            gateToast.gameObject.SetActive(true);
            PlaceAirfieldOverlay(gateToast, session.MapPoint(node), -77);
        }

        private void PositionAircraftAction(Flight flight) =>
            PlaceAirfieldOverlay(actionCard, session.AircraftActionAnchor(flight), actionCard.rect.height * .5f + 52);

        private void PlaceAirfieldOverlay(RectTransform overlay, Vector3 world, float lift)
        {
            var screen = session.airportCamera.WorldToScreenPoint(world);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Safe, screen, null, out var local)) return;
            Rect bounds = Safe.rect;
            float halfWidth = overlay.rect.width * .5f, halfHeight = overlay.rect.height * .5f;
            local.x = Mathf.Clamp(local.x, bounds.xMin + halfWidth + 14, bounds.xMax - halfWidth - 14);
            local.y = Mathf.Clamp(local.y + lift, bounds.yMin + halfHeight + 132, bounds.yMax - halfHeight - 124);
            if ((overlay.anchoredPosition - local).sqrMagnitude > .16f) overlay.anchoredPosition = local;
        }

        private void UpdateAircraftAnchors()
        {
            if (session.Modal)
            {
                actionCard.gameObject.SetActive(false);
                gateToast.gameObject.SetActive(false);
                return;
            }
            if (actionCard.gameObject.activeSelf)
            {
                var flight = session.Model.FindFlight(actionFlight);
                if (flight != null && flight.state == actionState) PositionAircraftAction(flight);
                else actionCard.gameObject.SetActive(false);
            }
            if (gateToast.gameObject.activeSelf)
            {
                if (Time.unscaledTime >= gateToastUntil) gateToast.gameObject.SetActive(false);
                else PlaceAirfieldOverlay(gateToast, session.MapPoint(toastGateNode), -77);
            }
        }

        private void PaintDetail(AirportModel model)
        {
            var flight = model.FindFlight(session.Selected);
            var gate = model.FindGate(session.SelectedGate);
            var taxiway = model.FindTaxiway(session.SelectedEdge);
            bool open = (flight != null || gate != null || taxiway != null) && !HasMapAction(flight);
            infoPanel.gameObject.SetActive(open);
            if (!open) return;
            bool canRemoveGate = gate != null && model.WorkshopDesign && model.Data.gates.Count > 2;
            infoPanel.sizeDelta = new Vector2(250, taxiway != null && model.TaxiwayToolsAvailable ? 290 : canRemoveGate ? 140 : 88);
            if (flight != null)
            {
                string status = State(flight);
                if (flight.state == FlightState.Holding)
                {
                    status = flight.helicopter ? "Helipad occupied" : "No compatible gate";
                    foreach (var target in model.Data.gates)
                    {
                        if (!model.CanAssign(flight, target)) continue;
                        status = flight.helicopter ? "Tap H1 helipad" : "Tap a lit gate";
                        break;
                    }
                }
                Set(selection, flight.Code + "  /  " + status);
            }
            else if (gate != null)
            {
                var occupant = model.FindFlight(gate.owner);
                Set(selection, model.StandLabel(gate) + "  /  " + (occupant != null ? State(occupant) :
                    model.GateConnected(gate) ? "Available" : "Disconnected"));
                if (canRemoveGate) Detail(0, "REMOVE GATE", session.RemoveWorkshopStand);
            }
            else
            {
                Set(selection, "Taxiway direction");
                if (!model.TaxiwayToolsAvailable) return;
                Detail(0, "TWO WAY", () => session.EditDirection(0));
                Detail(1, DirectionLabel(taxiway.a, taxiway.b), () => session.EditDirection(1));
                Detail(2, DirectionLabel(taxiway.b, taxiway.a), () => session.EditDirection(2));
                Detail(3, "REMOVE", () => session.EditDirection(-1));
            }
        }

        private string DirectionLabel(int from, int to)
        {
            Vector3 vector = session.MapPoint(to) - session.MapPoint(from);
            if (Mathf.Abs(vector.x) >= Mathf.Abs(vector.y)) return vector.x >= 0 ? "EAST →" : "← WEST";
            return vector.y >= 0 ? "NORTH ↑" : "SOUTH ↓";
        }

        private static string RewardLabel(RewardOption option) => option switch
        {
            RewardOption.Gates => "GATE EXPANSION   /   " + AirportBalance.AirportGateCredits + " CONSTRUCTION CREDITS",
            RewardOption.Taxiways => "TAXIWAY WORKS   /   +" + AirportBalance.TaxiwayGrant + " BUILD RESOURCES",
            RewardOption.Service => "GROUND SERVICE   /   " + Mathf.RoundToInt((1 - AirportBalance.ServiceUpgradeFactor) * 100f) + "% SHORTER SERVICE",
            RewardOption.Holding => "HOLDING CAPACITY   /   +1 AIRCRAFT SLOT",
            _ => "RUNWAY UPGRADE   /   " + AirportBalance.RunwayUpgradeStep.ToString("0.00") + "s SHORTER SEPARATION"
        };

        private static string ServiceStatus(Flight flight, AirportModel model)
        {
            float total = model.ServiceDuration(flight);
            int percent = Mathf.FloorToInt(Mathf.Clamp01(flight.age / total) * 100);
            return "SERVICE " + percent + "%\n" + Clock(Mathf.Ceil(total - flight.age)) + " remaining";
        }

        private static string TrafficLine(string label, TrafficReading sample)
        {
            float occupied = sample.Time > 0 ? sample.RunwaySeconds / sample.Time * 100f : 0;
            return $"{label}: {sample.Flights} flights · {sample.Legs} taxi legs · {sample.BlockedSeconds:0}s waiting · {occupied:0}% runway · {sample.Searches} searches";
        }

        private void PaintTraffic(AirportModel model)
        {
            var study = session.TrafficStudy;
            Set(modalHeading, "Traffic measurements");
            string body = study.Baseline.HasValue
                ? TrafficLine("Before", study.Baseline.Value)
                : "Capture a 60-second baseline, then edit the layout and repeat.";
            if (study.Comparison.HasValue) body += "\n" + TrafficLine("After", study.Comparison.Value);
            if (study.Measuring) body += "\n" + Mathf.CeilToInt(study.Remaining(model.ReadTraffic())) + " simulation seconds left. Resume to continue.";
            Set(modalBody, body);
            ModalAction(0, study.Measuring ? "SAMPLING" : study.Comparison.HasValue ? "START A NEW BASELINE" :
                study.Baseline.HasValue ? "MEASURE AFTER CHANGES" : "MEASURE BASELINE", study.Measuring ? null : (Action)session.StartTrafficSample);
            ModalAction(1, "BACK", () => session.ShowTraffic(false));
            ModalAction(2, "RETURN TO OPERATIONS", () => session.ShowMenu(false));
        }

        private string FacilityName(AirportFacility facility) => facility switch
        {
            AirportFacility.TerminalB => "TERMINAL B",
            AirportFacility.TerminalC => "TERMINAL C",
            _ => "DEPARTURE RUNWAY " + session.Model.SecondaryRunwayLabel
        };

        private void PaintFacility(AirportModel model, AirportFacility facility, int index)
        {
            string name = FacilityName(facility);
            int requiredStage = AirportModel.FacilityStage(facility);
            int cost = AirportModel.FacilityCost(facility);
            string unit = model.WorkshopDesign ? " CR" : " BUILD";
            string status = model.HasFacility(facility) ? "OPEN" :
                !model.WorkshopDesign && model.StageIndex + 1 < requiredStage ? "STAGE " + requiredStage :
                facility == AirportFacility.TerminalC && model.TerminalCount < 2 ? "OPEN TERMINAL B FIRST" :
                model.Data.budget < cost ? "NEED " + cost + unit : cost + unit;
            ModalAction(index, name + "   /   " + status,
                model.CanBuildFacility(facility) ? () => session.StageFacility(facility) : (Action)null);
        }

        private void PaintFacilities(AirportModel model)
        {
            if (session.PendingFacility.HasValue)
            {
                var facility = session.PendingFacility.Value;
                Set(modalHeading, "Confirm construction");
                Set(modalBody, FacilityName(facility) + "   /   " + AirportModel.FacilityCost(facility) +
                    (model.WorkshopDesign ? " CREDITS\n" : " BUILD\n") +
                    (facility == AirportFacility.DepartureRunway
                        ? "Connect the highlighted entry with a taxiway to use it."
                        : "Ground service at assigned gates takes 15% less time."));
                ModalAction(0, "BUILD FACILITY", model.CanBuildFacility(facility) ? (Action)session.ConfirmFacility : null);
                ModalAction(1, "CANCEL", session.CancelFacility);
                return;
            }
            Set(modalHeading, "Airport facilities");
            Set(modalBody, model.TerminalCount + " terminals · " + (model.HasAuxiliaryRunway ? 2 : 1) +
                " runways\nTerminal B serves the west apron. Terminal C serves the east apron.");
            PaintFacility(model, AirportFacility.TerminalB, 0);
            PaintFacility(model, AirportFacility.TerminalC, 1);
            if (!model.WorkshopDesign) PaintFacility(model, AirportFacility.DepartureRunway, 2);
            ModalAction(model.WorkshopDesign ? 2 : 3, "BACK", () => session.ShowMenu(false));
        }

        private void PaintDifficultyPicker()
        {
            var airport = WorldAirports.Profile(session.NextSite);
            airportMission.gameObject.SetActive(AirportMission.At(session.NextSite) != null);
            int cleared = session.ClearedStages(session.NextSite);
            modalCard.sizeDelta = new Vector2(1120, 538);
            Set(modalHeading, airport.Code + "  ·  " + airport.Name);
            Set(modalBody, "Choose a difficulty. Finish its stages to unlock the next.");
            for (int i = 0; i < difficultyCards.Length; i++)
            {
                var difficulty = AirportCampaign.Difficulties[i];
                int first = AirportCampaign.FirstStage(difficulty), last = AirportCampaign.LastStage(difficulty);
                bool unlocked = AirportCampaign.IsUnlocked(cleared, first);
                difficultyCards[i].interactable = unlocked;
                ((Image)difficultyCards[i].targetGraphic).color = ColorOf(last <= cleared ? "#dae8df" : unlocked ? "#efd498" : "#e0e6eb");
                string state = unlocked ? (Mathf.Clamp(cleared - first + 1, 0, last - first + 1) + "/" + (last - first + 1) + " STAGES CLEARED") :
                    "LOCKED  ·  CLEAR STAGE " + (first - 1);
                Set(difficultyStatus[i], state);
            }
        }

        private void PaintStagePicker()
        {
            var difficulty = session.NextDifficulty;
            var airport = WorldAirports.Profile(session.NextSite);
            int first = AirportCampaign.FirstStage(difficulty), last = AirportCampaign.LastStage(difficulty);
            int cleared = session.ClearedStages(session.NextSite);
            modalCard.sizeDelta = new Vector2(1120, 538);
            Set(modalHeading, airport.Code + "  ·  " + AirportCampaign.Label(difficulty));
            Set(modalBody, "Choose a stage. Completed stages can be replayed.");
            for (int i = 0; i < stageCards.Length; i++)
            {
                int stage = first + i;
                var card = stageCards[i];
                card.gameObject.SetActive(stage <= last);
                if (stage > last) continue;
                bool unlocked = AirportCampaign.IsUnlocked(cleared, stage);
                card.interactable = unlocked;
                ((Image)card.targetGraphic).color = ColorOf(stage <= cleared ? "#dae8df" : unlocked ? "#efd498" : "#e0e6eb");
                Set(stageNames[i], "Stage " + stage);
                Set(stageTargets[i], AirportCampaign.FlightGoal(stage) + " departures");
                Set(stageCredits[i], stage <= cleared ? "REWARD COLLECTED" : "+" + WorkshopEconomy.FirstClearReward(stage) + " CREDITS · FIRST CLEAR");
                Set(stageStates[i], stage <= cleared ? "CLEARED  ·  REPLAY" : unlocked ? "AVAILABLE  ·  PLAY" :
                    "LOCKED  ·  CLEAR " + (stage - 1));
            }
        }

        private static string MissionTrafficForecast(AirportModel model)
        {
            var forecast = model.MissionForecast();
            if (float.IsPositiveInfinity(forecast.NextIn)) return "ALL SCHEDULED ARRIVALS IN";
            string next = Clock(Mathf.Ceil(forecast.NextIn));
            return "NEXT 60s   ·   " + forecast.Small + " SMALL   " + forecast.Medium + " MED   ·   ETA " + next;
        }

        private void PaintMissionBriefing(AirportMission mission)
        {
            Set(modalHeading, mission.Title);
            Set(modalBody, "Complete " + mission.Arrivals.Length + " flights in " + Clock(mission.Deadline) + ".\n" + mission.Brief +
                (mission.AllowsTaxiwayWork ? " Build while paused, then press Play." : ""));
            ModalAction(0, "START CHALLENGE", session.LaunchMission);
            ModalAction(1, "BACK", session.BackFromMissionBriefing);
        }

        private void PaintMissionResult(AirportModel model)
        {
            Set(modalHeading, model.MissionCleared ? "Mission cleared" : "Mission incomplete");
            var report = model.MissionBottleneck();
            string area = report.Cause switch
            {
                Bottleneck.Gates => "gate availability",
                Bottleneck.Runway => "runway queue",
                Bottleneck.Taxiways => "taxiway wait",
                Bottleneck.Holding => "holding capacity",
                _ => ""
            };
            string wait = area.Length == 0 ? "No sustained queues." :
                "Most waiting: " + area + "  ·  " + Clock(Mathf.Ceil(report.Seconds));
            if (report.Hotspot != null)
                wait += "  [" + AirportModel.X(report.Hotspot.a) + "," + AirportModel.Y(report.Hotspot.a) + "–" +
                    AirportModel.X(report.Hotspot.b) + "," + AirportModel.Y(report.Hotspot.b) + "]";
            bool bonus = model.MissionCleared && model.MissionClearanceDelay <= model.Mission.ClearanceGoal;
            string objective = model.Mission.Target > 0
                ? model.Mission.ProgressLabel + " " + model.MissionObjectiveProgress + "/" + model.Mission.Target
                : "Fast departure bonus: " + (bonus ? "earned" : "missed");
            Set(modalBody, model.Data.flightsHandled + "/" + model.Mission.Arrivals.Length + " flights  ·  " +
                model.Data.diversions + " diverted  ·  " + Clock(model.Data.time) + "\n" + wait +
                "\n" + objective);
            ModalAction(0, "RETRY SAME SCHEDULE", session.LaunchMission);
            ModalAction(1, "MAIN MENU", session.ReturnHome);
        }

        public void ResetWorkshopName() => workshopNameField.SetTextWithoutNotify("");

        private void PaintWorkshopPicker(AirportModel model)
        {
            switch (session.WorkshopScreen)
            {
                case WorkshopPage.Airports:
                    modalCard.sizeDelta = new Vector2(620, 630);
                    Set(modalHeading, "My airports");
                    Set(modalBody, session.BuildCredits + " build credits shared across all three airports.\nEarn more by clearing new stages.");
                    for (int i = 0; i < AirportBlueprint.SlotCount; i++)
                    {
                        int slot = i;
                        var airport = session.WorkshopAt(slot);
                        string name = airport == null ? "+   NEW AIRPORT   " + (slot + 1) :
                            airport.name + "   ·   " + (airport.layout.site == AirportSite.Flat ? "FLATLAND" : "ISLAND");
                        ModalAction(i, name, () => session.SelectWorkshopSlot(slot));
                    }
                    ModalAction(3, "BACK", session.BackFromWorkshopPicker);
                    break;
                case WorkshopPage.Create:
                    modalCard.sizeDelta = new Vector2(620, 526);
                    Set(modalHeading, "Build an airport");
                    Set(modalBody, session.WorkshopMessage ?? "Name your airport and choose a free starter layout.");
                    ModalAction(0, "FLATLAND   ·   ROOM TO EXPAND", () => session.CreateWorkshopAirport(workshopNameField.text, AirportSite.Flat));
                    ModalAction(1, "ISLAND   ·   NARROW APRON", () => session.CreateWorkshopAirport(workshopNameField.text, AirportSite.Kansai));
                    ModalAction(2, "BACK", session.BackFromWorkshopPicker);
                    break;
                case WorkshopPage.Schedules:
                    modalCard.sizeDelta = new Vector2(620, 630);
                    bool ready = model.WorkshopTrialFinished || model.WorkshopReady;
                    Set(modalHeading, "Test flights");
                    Set(modalBody, session.WorkshopMessage ?? (ready ?
                        "Each schedule runs for 5 minutes with auto dispatch.\nRepeat a schedule to compare your results." :
                        "Connect every gate to arrivals and departures, and keep at least one medium stand."));
                    for (int i = 0; i < WorkshopSchedule.All.Length; i++)
                    {
                        int index = i;
                        ModalAction(i, WorkshopSchedule.All[i].Title + "   ·   " + WorkshopSchedule.All[i].Arrivals.Length + " ARRIVALS",
                            ready ? (Action)(() => session.StartWorkshopTrial(index)) : null);
                    }
                    ModalAction(3, "BACK", session.BackFromWorkshopSchedules);
                    break;
            }
        }

        private void PaintWorkshopResult(AirportModel model)
        {
            modalCard.sizeDelta = new Vector2(620, 630);
            var result = model.ReadWorkshopResult();
            var previous = session.PreviousWorkshopRun;
            Set(modalHeading, result.recorded ? "Test flight report" : "Test ended early");
            string numbers = result.departures + " departed  ·  " + result.diversions + " diverted  ·  " +
                Clock(result.taxiWait) + " taxiway wait";
            string comparison = previous != null && previous.recorded && result.recorded ?
                "Previous → now: " + previous.departures + " → " + result.departures + " departures  ·  " +
                Clock(previous.taxiWait) + " → " + Clock(result.taxiWait) + " wait" :
                result.recorded ? "Repeat this schedule to compare changes." : "Rating reached zero before the five-minute mark.";
            Set(modalBody, numbers + "\n" + comparison + (session.WorkshopMessage == null ? "" : "\n" + session.WorkshopMessage));
            ModalAction(0, "EDIT LAYOUT", session.EditWorkshopLayout);
            ModalAction(1, "CHOOSE TEST SCHEDULE", session.ChooseWorkshopSchedules);
            ModalAction(2, "MY AIRPORTS", session.ReturnToWorkshopAirports);
            ModalAction(3, "MAIN MENU", session.ReturnHome);
        }

        private void PaintModal(AirportModel model)
        {
            bool overlayOpen = session.Home ? session.Menu : session.Modal;
            modalRoot.gameObject.SetActive(overlayOpen);
            mapChoices.gameObject.SetActive(overlayOpen && session.SitePicker);
            difficultyChoices.gameObject.SetActive(overlayOpen && session.DifficultyPicker);
            stageChoices.gameObject.SetActive(overlayOpen && session.StagePicker);
            missionChoices.gameObject.SetActive(overlayOpen && session.MissionPicker);
            workshopNameField.gameObject.SetActive(overlayOpen && session.WorkshopScreen == WorkshopPage.Create);
            if (overlayOpen && !modalWasOpen && Application.isPlaying) modalFade.alpha = 0;
            modalWasOpen = overlayOpen;
            if (!overlayOpen) return;
            if (session.PauseMenu)
            {
                modalCard.sizeDelta = new Vector2(620, 526);
                modalHeading.fontSize = 35;
                Set(modalHeading, "Operations paused");
                Set(modalBody, "Review the airfield or resume when you’re ready.");
                ModalAction(0, "RESUME", session.ResumeFromPause);
                ModalAction(1, "PLAN WHILE PAUSED", session.PlanWhilePaused);
                ModalAction(2, "MAIN MENU", session.ReturnHome);
                return;
            }
            modalHeading.fontSize = 35;
            modalCard.sizeDelta = new Vector2(620, model.Ended || model.Data.reward || session.ConfirmRestart || session.TrafficMenu ? 630 : 741);
            if (session.WorkshopScreen != WorkshopPage.None)
            {
                PaintWorkshopPicker(model);
                return;
            }
            if (model.WorkshopTrialFinished)
            {
                PaintWorkshopResult(model);
                return;
            }
            if (session.SitePicker)
            {
                modalCard.sizeDelta = new Vector2(1104, 590);
                Set(modalHeading, "Choose an airport");
                Set(modalBody, "Tap an airport to choose a difficulty.");
                for (int i = 0; i < WorldAirports.Selectable.Length; i++)
                {
                    var site = WorldAirports.Selectable[i];
                    Set(airportProgress[i], session.ClearedStages(site) + "/" + AirportModel.StageCount + " CLEARED");
                }
                return;
            }
            if (session.DifficultyPicker)
            {
                PaintDifficultyPicker();
                return;
            }
            if (session.StagePicker)
            {
                PaintStagePicker();
                return;
            }
            if (session.ConfirmRestart)
            {
                var airport = WorldAirports.Profile(session.NextSite);
                bool endless = session.NextStage == 0;
                Set(modalHeading, airport.Code + (endless ? "  ·  Endless" : "  ·  Stage " + session.NextStage));
                string briefing = !endless && session.NextDifficulty == AirportDifficulty.Expert && session.NextSite != AirportSite.SanFrancisco
                    ? "Match S / M / L gates. Use H1 for helicopters." : session.SiteHint;
                Set(modalBody, briefing + "\n" + AirportCampaign.Label(session.NextDifficulty) +
                    (endless ? "  ·  Grow the airport continuously" : "  ·  Complete " + AirportCampaign.FlightGoal(session.NextStage) + " departures") +
                    (session.CanContinue ? ". Starting replaces the current game." : ".") +
                    (!endless && session.NextStage > session.ClearedStages(session.NextSite) ?
                        "\nFirst clear: +" + WorkshopEconomy.FirstClearReward(session.NextStage) + " build credits." : ""));
                ModalAction(0, endless ? "START ENDLESS" : "START STAGE " + session.NextStage, session.Restart);
                ModalAction(1, "BACK", session.ReopenStagePicker);
                ModalAction(2, "CANCEL", session.ExitAirportSelection);
                return;
            }
            if (session.MissionPicker)
            {
                modalCard.sizeDelta = new Vector2(1120, 590);
                Set(modalHeading, "Airport challenges");
                Set(modalBody, "Choose a scenario. Each replay uses the same schedule.");
                for (int i = 0; i < missionStatuses.Length; i++)
                    Set(missionStatuses[i], session.MissionClearedBefore(AirportMission.Selectable[i]) ? "CLEARED" : "");
                return;
            }
            if (session.PendingMission != null)
            {
                modalCard.sizeDelta = new Vector2(620, 423);
                PaintMissionBriefing(session.PendingMission);
                return;
            }
            if (model.MissionFinished)
            {
                modalCard.sizeDelta = new Vector2(620, 423);
                PaintMissionResult(model);
                return;
            }
            if (!session.Home && model.CampaignCleared)
            {
                modalCard.sizeDelta = new Vector2(620, 630);
                int stage = model.Data.campaignStage;
                bool hasNext = AirportCampaign.IsStage(stage + 1);
                Set(modalHeading, "Stage " + stage + " cleared");
                if (session.StageCreditAward < 0)
                {
                    Set(modalBody, "The clear and its build credits could not be saved. Try again.");
                    ModalAction(0, "SAVE CLEAR & REWARD", session.RetryStageReward);
                    ModalAction(1, "MAIN MENU", session.ReturnHome);
                    return;
                }
                string reward = session.StageCreditAward > 0 ? "+" + session.StageCreditAward + " build credits  ·  " :
                    "First-clear reward already collected  ·  ";
                Set(modalBody, model.Data.flightsHandled + " departures  ·  " + model.Data.score + " points\n" +
                    reward + session.BuildCredits + " total\n" +
                    (hasNext ? "Stage " + (stage + 1) + " is available." : "All stages cleared at this airport."));
                if (hasNext) ModalAction(0, "NEXT STAGE", session.ChooseNextStage);
                ModalAction(hasNext ? 1 : 0, "REPLAY STAGE", session.Restart);
                ModalAction(hasNext ? 2 : 1, "CHOOSE AIRPORT", session.AskRestart);
                ModalAction(hasNext ? 3 : 2, "MAIN MENU", session.ReturnHome);
                return;
            }
            if (!session.Home && model.Ended)
            {
                Set(modalHeading, "Operations closed");
                Set(modalBody, model.EndReason + "\n" + model.Data.flightsHandled + " handled  /  " + model.Data.passengers + " passengers  /  " + model.Data.score + " points");
                ModalAction(0, "PLAY AGAIN", session.Restart);
                ModalAction(1, "CHOOSE AIRPORT", session.AskRestart);
                ModalAction(2, "MAIN MENU", session.ReturnHome);
                return;
            }
            if (!session.Home && model.Data.reward)
            {
                Set(modalHeading, "Expand the airfield");
                Set(modalBody, model.Data.flightsHandled + " flights handled. Choose an operating reward.");
                var options = model.RewardChoices();
                for (int i = 0; i < options.Count; i++)
                {
                    var option = options[i];
                    ModalAction(i, RewardLabel(option), () => session.Claim(option));
                }
                return;
            }
            if (session.AudioMenu && session.Sound)
            {
                Set(modalHeading, "Sound & haptics");
                Set(modalBody, "Choose what you hear at the airfield.");
                ModalAction(0, "MUSIC   /   " + (session.Sound.Music ? "ON" : "OFF"),
                    () => { session.Sound.ToggleMusic(); Refresh(); });
                ModalAction(1, "AMBIENCE   /   " + (session.Sound.Ambience ? "ON" : "OFF"),
                    () => { session.Sound.ToggleAmbience(); Refresh(); });
                ModalAction(2, "SOUND EFFECTS   /   " + (session.Sound.Effects ? "ON" : "OFF"),
                    () => { session.Sound.ToggleEffects(); Refresh(); });
                ModalAction(3, "HAPTICS   /   " + (session.Haptics ? "ON" : "OFF"), session.SetHaptics);
                ModalAction(4, "BACK", () => session.ShowAudio(false));
                return;
            }
            if (session.TrafficMenu)
            {
                PaintTraffic(model);
                return;
            }
            if (session.FacilityMenu)
            {
                PaintFacilities(model);
                return;
            }
            if (session.UpdatesMenu)
            {
                Set(modalHeading, "Device & updates");
                Set(modalBody, session.ContentUpdates.Status + "\nApp builds are delivered through TestFlight once enrolled.");
                ModalAction(0, session.ContentUpdates.Checking ? "CHECKING…" : "CHECK CONTENT UPDATES",
                    session.ContentUpdates.Checking ? null : (Action)session.CheckForContentUpdate);
                ModalAction(1, "GET TESTFLIGHT", session.OpenTestFlight);
                ModalAction(2, "FRAME RATE   /   " + (session.Prefer30 ? "30 FPS" :
                    session.FrameTarget == 30 ? "60 FPS · COOLING AT 30" : "60 FPS"), session.ToggleFrameRate);
                ModalAction(3, "BACK", () => session.ShowUpdates(false));
                return;
            }
            if (session.Home)
            {
                Set(modalHeading, "Settings");
                Set(modalBody, "Adjust audio, haptics and frame rate.");
                ModalAction(0, "SOUND & HAPTICS", () => session.ShowAudio(true));
                ModalAction(1, "FRAME RATE   /   " + (session.Prefer30 ? "30 FPS" :
                    session.FrameTarget == 30 ? "60 FPS · COOLING AT 30" : "60 FPS"), session.ToggleFrameRate);
                ModalAction(2, "DEVICE & UPDATES", () => session.ShowUpdates(true));
                ModalAction(3, "BACK", () => session.ShowMenu(false));
                return;
            }
            if (session.ControlMenu)
            {
                Set(modalHeading, "Control policies");
                string strategy = model.Data.gatePolicy == GatePolicy.ProtectMedium
                    ? "Protect the last medium stand for larger aircraft."
                    : "Match stands by predicted taxi time, including congestion.";
                Set(modalBody, model.Mission != null ? "Choose which operation the runway should prioritize." :
                    "Auto dispatch assigns arrivals and clears serviced flights.\n" + strategy);
                ModalAction(0, model.AutomationUnlocked ? "AUTO DISPATCH   /   " + (model.Data.automatic ? "ON" : "OFF") :
                    model.Mission != null ? "MANUAL DISPATCH   /   MISSION" : "AUTO DISPATCH   /   HANDLE ONE FLIGHT TO UNLOCK",
                    model.AutomationUnlocked ? (Action)session.ToggleAutomation : null);
                ModalAction(1, "RUNWAY PRIORITY   /   " + model.Data.policy.ToString().ToUpperInvariant(), session.CyclePolicy);
                if (model.Mission == null)
                    ModalAction(2, "GATE POLICY   /   " + (model.Data.gatePolicy == GatePolicy.ProtectMedium ? "PROTECT MEDIUM" : "QUICK TURNAROUND"), session.CycleGatePolicy);
                ModalAction(3, "DEVICE & UPDATES", () => session.ShowUpdates(true));
                ModalAction(4, "BACK", () => session.ShowControls(false));
                return;
            }
            if (model.IsWorkshop)
            {
                modalCard.sizeDelta = new Vector2(620, 526);
                Set(modalHeading, session.WorkshopName);
                Set(modalBody, session.WorkshopMessage ?? (model.WorkshopDesign ?
                    "Layout changes save to this slot. Test a schedule when ready." :
                    "Return to the trial or go back to the saved layout."));
                ModalAction(0, model.WorkshopDesign ? "TEST FLIGHTS" : "RETURN TO TEST",
                    model.WorkshopDesign ? (Action)session.ChooseWorkshopSchedules : () => session.ShowMenu(false));
                ModalAction(1, model.WorkshopDesign ? "CONTINUE DESIGN" : "EDIT LAYOUT",
                    model.WorkshopDesign ? (Action)(() => session.ShowMenu(false)) : session.EditWorkshopLayout);
                ModalAction(2, model.WorkshopDesign ? "SAVE & MY AIRPORTS" : "MY AIRPORTS", session.ReturnToWorkshopAirports);
                return;
            }
            Set(modalHeading, "AIRPORT FLOW");
            var next = model.NextStageGoal;
            if (next.HasValue)
            {
                var goal = next.Value;
                string objective = "Complete " + goal.Required + " stage flights";
                if (goal.Gates > 0)
                    objective += " · rating " + goal.Rating + "% · " + goal.Gates + " connected gates";
                string unlock = goal.Number > AirportModel.StageCount ? "ENDLESS" : "STAGE " + goal.Number;
                Set(modalBody, WorldAirports.Name(model.Data.site) + "  /  NEXT: " + unlock + "\n" + objective);
            }
            else Set(modalBody, WorldAirports.Name(model.Data.site) + "  /  HUB\n" + model.SiteDescription);
            ModalAction(0, "RETURN TO OPERATIONS", () => session.ShowMenu(false));
            ModalAction(1, "CONTROL POLICIES", () => session.ShowControls(true));
            ModalAction(2, "SOUND & HAPTICS", () => session.ShowAudio(true));
            ModalAction(3, "TRAFFIC MEASUREMENTS", () => session.ShowTraffic(true));
            ModalAction(4, "MAIN MENU", session.ReturnHome);
        }
    }
}
