using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AirportFlow
{
    internal sealed class AirportMap
    {
        private static readonly Dictionary<string, Sprite> library = new Dictionary<string, Sprite>();
        private static readonly Sprite[] progressSteps = new Sprite[17];
        private readonly AirportSession session;
        private readonly Transform world;
        private readonly RectTransform markers;
        private readonly List<SpriteRenderer> tiles = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> runwayHolds = new List<SpriteRenderer>(2);
        private readonly List<SpriteRenderer> arrows = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> assignableGates = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> pads = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> preview = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> grid = new List<SpriteRenderer>();
        private readonly List<Text> gateLabels = new List<Text>();
        private readonly Dictionary<int, AircraftView> aircraft = new Dictionary<int, AircraftView>();
        private readonly Stack<AircraftView> available = new Stack<AircraftView>();
        private readonly List<int> removed = new List<int>();
        private readonly Dictionary<int, float> constructionStarts = new Dictionary<int, float>();
        private readonly HashSet<int> seenFacilities = new HashSet<int>();
        private bool hasLayout;
        private readonly HashSet<int> selectedRouteEdges = new HashSet<int>();
        private static readonly Color DeadlockTint = AirportHud.ColorOf("#d87d70");
        private static readonly Color QueueTint = AirportHud.ColorOf("#e2b15d");
        private static readonly Color SelectedTint = AirportHud.ColorOf("#91c4e8");
        private static readonly Color RouteTint = AirportHud.ColorOf("#b5daf3");
        private AirportModel previous;
        private int revision = -1, gridRevision = -1;
        private SpriteRenderer mainStrip, auxiliaryStrip, terminalB, terminalC, workZone;
        private readonly SpriteRenderer sceneryRenderer;
        private Text terminalBLabel, terminalCLabel, mapMainRunwayLabel, mapAuxRunwayLabel;
        private static readonly Vector3 WestTerminal = new Vector3(1.69f, 5.35f);
        private static readonly Vector3 EastTerminal = new Vector3(18.3f, 2.65f);
        private float nextGroundPaint;
        private AirportSession.Tool previousTool;

        private sealed class AircraftView
        {
            public SpriteRenderer plane, ring, shadow;
            public Text tag;
            public string callsign, urgentTag, readyTag;
            public RectTransform tagRect;
            public Image tagPlate;
            public float angle, visibleSince;
            public bool initialized;
        }

        public AirportMap(AirportSession session, Transform root, RectTransform markerRoot, bool scenery = true)
        {
            this.session = session;
            world = root;
            markers = markerRoot;
            if (scenery)
            {
                var existing = world.Find("Field");
                sceneryRenderer = existing ? existing.GetComponent<SpriteRenderer>() :
                    AddSprite(world, "Field", Asset("Field"), new Vector3(12, 7), -10);
            }
            if (scenery)
            {
                var existing = world.Find("Runway 09-27");
                mainStrip = existing ? existing.GetComponent<SpriteRenderer>() :
                    session.runway ? Object.Instantiate(session.runway, world) : AddSprite(world, "Runway", Asset("Runway"), Vector3.zero, 1);
                mainStrip.name = "Runway 09-27";
                mainStrip.transform.localPosition = new Vector3(12.5f, 10.22f);
            }
        }

        public static Sprite Asset(string name)
        {
            if (library.TryGetValue(name, out var cached) && cached) return cached;
            var sprite = Resources.Load<Sprite>("AirportFlow/" + name);
            if (!sprite)
            {
                var texture = Resources.Load<Texture2D>("AirportFlow/" + name);
                if (texture) sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 60f);
            }
            if (sprite) library[name] = sprite;
            return sprite;
        }

        private static Sprite Shape(string key, bool ring)
        {
            var authored = Asset(ring ? "StatusRing" : "Direction");
            if (authored) return authored;
            if (library.TryGetValue(key, out var cached) && cached) return cached;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = key };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f));
                bool inside = ring ? distance < 31 && distance > 27 : x > 13 && x < 52 - Mathf.Abs(y - 32);
                pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 43);
            library[key] = sprite;
            return sprite;
        }

        public static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite, Vector3 position, int order)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            var material = Resources.Load<Material>("AirportFlow/SpriteUnlit");
            if (material) renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return renderer;
        }

        public Vector3 Position(int node)
        {
            if (session.Model.Geography != null) return WorldPoint(session.Model.Geography.At(node));
            float y = node == AirportModel.Entry ? 9.59f : AirportModel.Y(node);
            return new Vector3(AirportModel.X(node), y);
        }

        private void PlaceSegment(SpriteRenderer sprite, int a, int b, float width = 1)
        {
            Vector3 start = Position(a), end = Position(b), delta = end - start;
            sprite.transform.localPosition = (start + end) * .5f;
            sprite.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            float displayWidth = session.Model.Geography == null ? width : width * .68f;
            sprite.transform.localScale = new Vector3(delta.magnitude / sprite.sprite.bounds.size.x + .025f, displayWidth, 1);
        }

        private SpriteRenderer Acquire(List<SpriteRenderer> pool, int index, SpriteRenderer prefab, string name, Sprite sprite, int order)
        {
            if (index == pool.Count)
            {
                var created = prefab ? Object.Instantiate(prefab, world) : AddSprite(world, name, sprite, Vector3.zero, order);
                created.name = name;
                pool.Add(created);
            }
            var item = pool[index];
            item.gameObject.SetActive(true);
            return item;
        }

        private static void HideFrom<T>(List<T> list, int from) where T : Component
        {
            for (int i = from; i < list.Count; i++) list[i].gameObject.SetActive(false);
        }

        private void PaintGround(AirportModel model, bool layoutChanged)
        {
            int tileId = 0, arrowsUsed = 0, holdsUsed = 0, eligibleGates = 0;
            selectedRouteEdges.Clear();
            var selected = model.FindFlight(session.Selected);
            if (selected != null)
            {
                int from = selected.InAir ? AirportModel.Exit : selected.node;
                foreach (int to in selected.route)
                {
                    selectedRouteEdges.Add(AirportModel.EdgeKey(from, to));
                    from = to;
                }
            }
            float pulse = .74f + .26f * Mathf.Sin(Time.unscaledTime * 2.4f);
            var taxiSprite = layoutChanged ? Asset("Taxiway") : null;
            foreach (var edge in model.Data.taxiways)
            {
                int index = tileId++;
                var tile = layoutChanged ? Acquire(tiles, index, session.taxiway, "Taxiway", taxiSprite, 3) : tiles[index];
                if (layoutChanged) PlaceSegment(tile, edge.a, edge.b);
                var tint = model.Deadlock.Contains(edge.Key) ? Color.Lerp(Color.white, DeadlockTint, pulse) :
                    model.Congestion.Contains(edge.Key) ? Color.Lerp(Color.white, QueueTint, pulse) :
                    session.SelectedEdge == edge.Key ? SelectedTint :
                    selectedRouteEdges.Contains(edge.Key) ? RouteTint : Color.white;
                var display = Reveal(edge.Key, tint);
                if (tile.color != display) tile.color = display;
                if (!layoutChanged) continue;
                if (AirportModel.RunwayNode(edge.a) || AirportModel.RunwayNode(edge.b))
                {
                    bool runwayAtStart = AirportModel.RunwayNode(edge.a);
                    Vector3 start = Position(runwayAtStart ? edge.b : edge.a);
                    Vector3 end = Position(runwayAtStart ? edge.a : edge.b);
                    var hold = Acquire(runwayHolds, holdsUsed++, null, "Runway holding position", Asset("RunwayHold"), 4);
                    hold.transform.localPosition = Vector3.Lerp(start, end, .30f);
                    hold.transform.localRotation = Quaternion.Euler(0, 0,
                        Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg - 90f);
                }
                if (edge.direction == 0) continue;
                var arrow = Acquire(arrows, arrowsUsed++, null, "One way arrow", Shape("direction", false), 4);
                arrow.transform.localPosition = tile.transform.localPosition;
                arrow.transform.localRotation = tile.transform.localRotation * Quaternion.Euler(0, 0, edge.direction == 2 ? 180 : 0);
                arrow.transform.localScale = new Vector3(.24f, .24f, 1);
                arrow.color = AirportHud.ColorOf("#fff3ce");
            }
            if (layoutChanged)
            {
                HideFrom(tiles, tileId);
                HideFrom(arrows, arrowsUsed);
                HideFrom(runwayHolds, holdsUsed);
                if (model.Mission?.WorkZone is { } closure)
                {
                    if (!workZone) workZone = AddSprite(world, "Closed taxiway", Asset("Taxiway"), Vector3.zero, 4);
                    PlaceSegment(workZone, closure.A, closure.B);
                    workZone.color = DeadlockTint;
                }
                if (workZone) workZone.gameObject.SetActive(model.Mission?.WorkZone != null);
                PaintFacilities(model);
            }
            bool assigning = !session.Modal && session.Mode == AirportSession.Tool.Inspect && selected?.state == FlightState.Holding;
            for (int i = 0; i < model.Data.gates.Count; i++)
            {
                var gate = model.Data.gates[i];
                var pad = layoutChanged ? Acquire(pads, i, session.gate, "Gate " + model.GateLabel(gate), Asset("Gate"), 5) : pads[i];
                if (layoutChanged)
                {
                    pad.sprite = Asset(gate.helipad ? "Helipad" : "Gate");
                    pad.transform.localPosition = Position(gate.node);
                    var standSize = gate.large ? new Vector3(1.4f, 1.18f, 1) : gate.medium ? new Vector3(1.2f, 1.07f, 1) : Vector3.one;
                    pad.transform.localScale = model.Geography == null ? standSize : standSize * .76f;
                    if (i == gateLabels.Count) gateLabels.Add(Marker());
                    Text marker = gateLabels[i];
                    ((RectTransform)marker.transform.parent).sizeDelta = new Vector2(model.Geography == null ? 80 : 66, 29);
                    marker.gameObject.SetActive(true);
                    marker.text = model.StandLabel(gate);
                    marker.color = AirportHud.ColorOf("#fffcef");
                }
                var flight = model.FindFlight(gate.owner);
                var tone = Reveal(-gate.id, flight?.state == FlightState.Ready ? AirportHud.ColorOf("#dcf3c9") :
                    gate.owner != 0 ? AirportHud.ColorOf("#f5db98") : Color.white);
                if (pad.color != tone) pad.color = tone;
                if (assigning && model.CanAssign(selected, gate))
                {
                    var guide = Acquire(assignableGates, eligibleGates++, null, "Available gate", Shape("status ring", true), 6);
                    guide.transform.localPosition = Position(gate.node);
                    guide.transform.localScale = pad.transform.localScale * .94f;
                    guide.color = AirportHud.ColorOf("#a5f4ce");
                }
            }
            HideFrom(assignableGates, eligibleGates);
            if (layoutChanged)
            {
                HideFrom(pads, model.Data.gates.Count);
                for (int i = model.Data.gates.Count; i < gateLabels.Count; i++) gateLabels[i].transform.parent.gameObject.SetActive(false);
            }
            hasLayout = true;
        }

        private void PaintFacilities(AirportModel model)
        {
            bool geographic = model.Geography != null;
            if (mainStrip) mainStrip.gameObject.SetActive(!geographic);
            if (!geographic && model.HasAuxiliaryRunway && !auxiliaryStrip)
            {
                auxiliaryStrip = AddSprite(world, "Departure runway 27L", Asset("RunwayAux"),
                    new Vector3(9.5f, .65f), 1);
                auxiliaryStrip.transform.localScale = new Vector3(.70f, .84f, 1f);
            }
            if (auxiliaryStrip) auxiliaryStrip.gameObject.SetActive(!geographic && model.HasAuxiliaryRunway);
            PaintAnnex(!geographic && model.TerminalCount >= 2, WestTerminal, "TERM B", ref terminalB, ref terminalBLabel);
            PaintAnnex(!geographic && model.TerminalCount >= 3, EastTerminal, "TERM C", ref terminalC, ref terminalCLabel);
            UpdateRunwayMarker(ref mapMainRunwayLabel, geographic, model.MainRunwayLabel);
            UpdateRunwayMarker(ref mapAuxRunwayLabel, geographic && model.HasAuxiliaryRunway, model.SecondaryRunwayLabel);
        }

        private void UpdateRunwayMarker(ref Text marker, bool visible, string number)
        {
            if (visible && !marker)
            {
                marker = Marker();
                ((RectTransform)marker.transform.parent).sizeDelta = new Vector2(128, 29);
            }
            if (!marker) return;
            marker.transform.parent.gameObject.SetActive(visible);
            if (visible) marker.text = "RWY " + number;
        }

        private static Vector3 WorldPoint(AirfieldPoint point) => new Vector3(point.X, point.Y);

        private void PaintAnnex(bool built, Vector3 position, string label, ref SpriteRenderer sprite, ref Text marker)
        {
            if (built && !sprite)
            {
                sprite = AddSprite(world, label, Asset("TerminalAnnex"), position, 0);
                marker = Marker();
                marker.text = label;
            }
            if (sprite) sprite.gameObject.SetActive(built);
            if (marker && !built) marker.transform.parent.gameObject.SetActive(false);
        }

        private Color Reveal(int id, Color settled)
        {
            if (seenFacilities.Add(id) && hasLayout && Application.isPlaying) constructionStarts[id] = Time.unscaledTime;
            if (!constructionStarts.TryGetValue(id, out float born)) return settled;
            float progress = Mathf.Clamp01((Time.unscaledTime - born) / .48f);
            if (progress >= 1f) { constructionStarts.Remove(id); return settled; }
            var tone = Color.Lerp(AirportHud.ColorOf("#f4d890"), settled, progress);
            tone.a = Mathf.Lerp(.65f, 1, progress);
            return tone;
        }

        private Text Marker()
        {
            var rect = AirportHud.Rect(markers, "Map label");
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(80, 29);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = AirportHud.ColorOf("#354e66");
            background.raycastTarget = false;
            var text = AirportHud.Text(AirportHud.Rect(rect, "Text"), 17, TextAnchor.MiddleCenter, Color.white, true);
            return text;
        }

        private void PaintGrid()
        {
            if (session.Mode != AirportSession.Tool.Build && session.Mode != AirportSession.Tool.Gate)
            {
                HideFrom(grid, 0);
                return;
            }
            int index = 0;
            for (int x = 3; x <= 22; x++)
            for (int y = 2; y <= 9; y++)
            {
                var dot = Acquire(grid, index++, null, "Construction point", Asset("White"), 2);
                bool allowed = session.Model.BuildableTerrain(AirportModel.Node(x, y));
                dot.color = allowed ? new Color(.32f, .45f, .38f, .55f) : new Color(.67f, .35f, .27f, .63f);
                dot.transform.localPosition = Position(AirportModel.Node(x, y));
                dot.transform.localScale = Vector3.one * 1.45f;
            }
            if (session.Model.HasAuxiliaryRunway && session.Mode == AirportSession.Tool.Build)
            {
                var access = Acquire(grid, index++, null, "Runway 27L connection", Asset("White"), 2);
                access.color = AirportHud.ColorOf("#efce79");
                access.transform.localPosition = Position(AirportModel.AuxEntry);
                access.transform.localScale = Vector3.one * 3.2f;
            }
            HideFrom(grid, index);
        }

        private SpriteRenderer draftMarker;

        public void HighlightDraft(Taxiway edge, int node)
        {
            if (edge != null)
            {
                Preview(new[] {edge.a, edge.b}, false);
                if (draftMarker) draftMarker.gameObject.SetActive(false);
                return;
            }
            if (node < 0)
            {
                if (draftMarker) draftMarker.gameObject.SetActive(false);
                return;
            }
            if (!draftMarker) draftMarker = AddSprite(world, "Gate construction preview", Asset("Gate"), Vector3.zero, 6);
            draftMarker.transform.localPosition = Position(node);
            draftMarker.color = AirportHud.ColorOf("#f2d092");
            draftMarker.gameObject.SetActive(true);
        }

        public void Preview(IReadOnlyList<int> nodes, bool valid, bool clear = false)
        {
            int drawn = 0;
            if (!clear)
            {
                for (int i = 1; i < nodes.Count; i++)
                {
                    var segment = Acquire(preview, drawn++, null, "Route preview", Asset("Taxiway"), 6);
                    PlaceSegment(segment, nodes[i - 1], nodes[i], .62f);
                    segment.color = AirportHud.ColorOf(valid ? "#a1e8ab" : "#f69d8f");
                }
            }
            HideFrom(preview, drawn);
        }

        private static Vector3 ApproachPosition(Flight flight, float time, float age)
        {
            var approachEnd = flight.helicopter ? new Vector3(17.5f, 2.25f) : new Vector3(7.5f, 12);
            var entry = flight.helicopter ? new Vector3(24.2f, 2.15f) : new Vector3(.2f, 11.6f);
            if (age <= AirportBalance.ApproachSeconds)
                return Vector3.Lerp(entry, approachEnd, age / AirportBalance.ApproachSeconds);
            float phase = time * .32f + flight.id * 2.4f;
            var outside = new Vector3(6.5f + 1.25f * Mathf.Cos(phase), 11.85f + .36f * Mathf.Sin(phase));
            return Vector3.Lerp(approachEnd, outside, Mathf.Clamp01(age - AirportBalance.ApproachSeconds));
        }

        private static Vector3 HoldingPosition(Flight flight, float time, out float angle)
        {
            float phase = time * .19f + flight.id * 2.39996f;
            float radiusX = flight.helicopter ? 2f : 3.7f;
            float radiusY = flight.helicopter ? .38f : .73f;
            angle = Mathf.Atan2(radiusY * Mathf.Cos(phase), -radiusX * Mathf.Sin(phase)) * Mathf.Rad2Deg;
            var orbit = new Vector3((flight.helicopter ? 16 : 12) + radiusX * Mathf.Cos(phase),
                (flight.helicopter ? 2.2f : 12.26f) + radiusY * Mathf.Sin(phase));
            if (flight.approachAgeAtHolding <= 0) return orbit;
            float blend = Mathf.Clamp01(time - flight.holdingEnteredAt);
            return Vector3.Lerp(ApproachPosition(flight, flight.holdingEnteredAt, flight.approachAgeAtHolding), orbit, blend);
        }

        public Vector3 FlightPosition(Flight flight, float time, out float angle)
        {
            angle = 0;
            if (flight.state == FlightState.Approaching)
            {
                var position = ApproachPosition(flight, time, flight.age);
                var direction = position - ApproachPosition(flight, time - .05f, flight.age - .05f);
                if (direction.sqrMagnitude > .0001f) angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                return position;
            }
            if (flight.InAir) return HoldingPosition(flight, time, out angle);
            if (flight.state == FlightState.PadLanding || flight.state == FlightState.PadTakeoff)
            {
                Vector3 pad = Position(flight.node);
                float progress = Mathf.SmoothStep(0, 1, flight.age / flight.PadTime);
                if (flight.state == FlightState.PadLanding)
                {
                    Vector3 start = HoldingPosition(flight, time - flight.age, out _);
                    Vector3 direction = pad - start;
                    angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    return Vector3.Lerp(start, pad, Mathf.InverseLerp(0, .75f, progress));
                }
                angle = -90f;
                return Vector3.Lerp(pad, new Vector3(pad.x, -1.5f), Mathf.InverseLerp(.28f, 1, progress));
            }
            var geography = session.Model.Geography;
            if (geography != null && (flight.state == FlightState.Landing || flight.state == FlightState.TakingOff))
            {
                bool landing = flight.state == FlightState.Landing;
                Vector3 start = WorldPoint(flight.auxiliaryDeparture ? geography.AuxStart : geography.MainStart);
                Vector3 end = WorldPoint(flight.auxiliaryDeparture ? geography.AuxEnd : geography.MainEnd);
                float p = Mathf.Clamp01(flight.age / flight.RunwayTime);
                if (landing && p < .34f)
                {
                    Vector3 inbound = HoldingPosition(flight, time - flight.age, out _);
                    Vector3 turn = start - (end - start).normalized * .7f;
                    float t = p / .34f;
                    Vector3 a = Vector3.Lerp(inbound, turn, t);
                    Vector3 b = Vector3.Lerp(turn, start, t);
                    Vector3 vector = b - a;
                    angle = Mathf.Atan2(vector.y, vector.x) * Mathf.Rad2Deg;
                    return Vector3.Lerp(a, b, t);
                }
                Vector3 direction = end - start;
                angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                if (!landing) return Vector3.LerpUnclamped(start, end, 1.16f * p * p);
                float roll = (p - .34f) / .66f;
                return Vector3.Lerp(start, end, 1 - Mathf.Pow(1 - roll, 1.4f));
            }
            if (flight.state == FlightState.Landing)
            {
                const float align = .32f;
                float p = Mathf.Clamp01(flight.age / flight.RunwayTime);
                if (p < align)
                {
                    float t = p / align, u = 1 - t;
                    var start = HoldingPosition(flight, time - flight.age, out _);
                    var first = new Vector3(-.8f, start.y + .1f);
                    var second = new Vector3(-.6f, 10.1f);
                    var threshold = new Vector3(1.2f, 10.1f);
                    var tangent = u * u * (first - start) + 2 * u * t * (second - first) + t * t * (threshold - second);
                    angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
                    return u * u * u * start + 3 * u * u * t * first + 3 * u * t * t * second + t * t * t * threshold;
                }
                float roll = (p - align) / (1 - align);
                return new Vector3(Mathf.Lerp(1.2f, 20, 1 - Mathf.Pow(1 - roll, 1.4f)), Mathf.Lerp(10.1f, 10, roll));
            }
            if (flight.state == FlightState.TakingOff)
            {
                float p = Mathf.Clamp01(flight.age / flight.RunwayTime);
                if (flight.auxiliaryDeparture)
                {
                    angle = 180f;
                    return new Vector3(Mathf.Lerp(17f, .8f, p * p), Mathf.Lerp(1f, .65f, p * 6f));
                }
                return new Vector3(Mathf.Lerp(5, 25.5f, p * p), Mathf.Lerp(9.59f, 10.2f, p * 5f) + Mathf.Max(0, p - .7f) * 1.4f);
            }
            Vector3 from = Position(flight.node);
            if (flight.next < 0)
            {
                angle = flight.state == FlightState.TakeoffQueued ? 0 : -90;
                return from;
            }
            Vector3 to = Position(flight.next), delta = to - from;
            angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            return Vector3.Lerp(from, to, flight.progress);
        }

        public Flight FlightNear(Vector3 point, Vector2 screen)
        {
            Flight nearest = null;
            float distance = Mathf.Clamp(session.airportCamera.orthographicSize * .105f, .36f, .88f);
            foreach (var flight in session.Model.Data.flights)
            {
                float next = Vector3.Distance(point, FlightPosition(flight, session.Model.Data.time, out _));
                if (next >= distance) continue;
                nearest = flight;
                distance = next;
            }
            if (nearest != null) return nearest;
            foreach (var flight in session.Model.Data.flights)
                if (aircraft.TryGetValue(flight.id, out var view) && view.tagRect.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(view.tagRect, screen)) return flight;
            return null;
        }

        public Gate GateNear(Vector3 point, Vector2 screen)
        {
            Gate nearest = null;
            float distance = Mathf.Clamp(session.airportCamera.orthographicSize * .102f, .37f, .86f);
            foreach (var gate in session.Model.Data.gates)
            {
                float current = Vector3.Distance(point, Position(gate.node));
                if (current >= distance) continue;
                nearest = gate;
                distance = current;
            }
            if (nearest != null) return nearest;
            for (int i = 0; i < gateLabels.Count && i < session.Model.Data.gates.Count; i++)
            {
                var label = (RectTransform)gateLabels[i].transform.parent;
                if (label.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(label, screen))
                    return session.Model.Data.gates[i];
            }
            return null;
        }

        public int EdgeNear(Vector3 point)
        {
            int closest = -1;
            float best = .31f;
            foreach (var edge in session.Model.Data.taxiways)
            {
                Vector3 a = Position(edge.a), b = Position(edge.b), delta = b - a;
                var nearest = a + delta * Mathf.Clamp01(Vector3.Dot(point - a, delta) / delta.sqrMagnitude);
                float dist = Vector3.Distance(nearest, point);
                if (dist >= best) continue;
                best = dist;
                closest = edge.Key;
            }
            return closest;
        }

        private void PlaceMarker(Text marker, Vector3 point)
        {
            var screen = session.airportCamera.WorldToScreenPoint(point);
            var holder = (RectTransform)marker.transform.parent;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(markers, screen, null, out var local) &&
                (holder.anchoredPosition - local).sqrMagnitude >= .16f) holder.anchoredPosition = local;
            var safe = Screen.safeArea;
            float scale = Screen.height / 900f;
            bool visible = screen.x > safe.xMin + 50 * scale && screen.x < safe.xMax - 50 * scale &&
                screen.y > safe.yMin + 24 * scale && screen.y < safe.yMax - 24 * scale;
            if (holder.gameObject.activeSelf != visible) holder.gameObject.SetActive(visible);
        }

        private AircraftView CreateView()
        {
            var prefab = session.smallAircraft;
            var tag = Marker();
            return new AircraftView
            {
                plane = prefab ? Object.Instantiate(prefab, world) : AddSprite(world, "Aircraft", Asset("Aircraft"), Vector3.zero, 9),
                ring = AddSprite(world, "Aircraft status ring", Shape("status ring", true), Vector3.zero, 8),
                shadow = AddSprite(world, "Aircraft contact shadow", Asset("AircraftShadow"), Vector3.zero, 7),
                tag = tag,
                tagRect = (RectTransform)tag.transform.parent,
                tagPlate = tag.transform.parent.GetComponent<Image>()
            };
        }

        public void WarmAircraftPool(int count)
        {
            while (available.Count < count)
            {
                var view = CreateView();
                HideAircraft(view);
                available.Push(view);
            }
        }

        private AircraftView SpawnView(Flight flight)
        {
            var view = available.Count > 0 ? available.Pop() : CreateView();
            view.plane.sprite = Asset(flight.helicopter ? "Helicopter" : flight.large ? "AircraftLarge" : flight.medium ? "AircraftMedium" : "Aircraft");
            view.plane.gameObject.SetActive(true);
            view.shadow.gameObject.SetActive(true);
            view.initialized = false;
            view.visibleSince = Application.isPlaying ? Time.unscaledTime : -10;
            view.callsign = session.Model.AdvancedStandTypes ? flight.Code + " · " + flight.TypeCode : flight.Code;
            view.urgentTag = view.callsign + "  !";
            view.readyTag = view.callsign + "  +";
            view.tag.text = view.callsign;
            aircraft.Add(flight.id, view);
            return view;
        }

        private static void HideAircraft(AircraftView view)
        {
            view.plane.gameObject.SetActive(false);
            view.shadow.gameObject.SetActive(false);
            view.ring.gameObject.SetActive(false);
            view.tagRect.gameObject.SetActive(false);
        }

        private void Release(int id)
        {
            var view = aircraft[id];
            HideAircraft(view);
            available.Push(view);
            aircraft.Remove(id);
        }

        public void Refresh()
        {
            var model = session.Model;
            if (previous != model)
            {
                removed.Clear();
                foreach (int id in aircraft.Keys) removed.Add(id);
                foreach (int id in removed) Release(id);
                previous = model;
                if (sceneryRenderer)
                    sceneryRenderer.sprite = Asset(model.Geography?.Field ?? WorldAirports.Field(model.Data.site)) ?? Asset("Field");
                revision = -1;
                gridRevision = -1;
                hasLayout = false;
                seenFacilities.Clear();
                constructionStarts.Clear();
            }
            if (revision != model.LayoutRevision || Time.unscaledTime >= nextGroundPaint)
            {
                bool layoutChanged = revision != model.LayoutRevision;
                if (layoutChanged) seenFacilities.RemoveWhere(key => key >= 0 && model.FindTaxiway(key) == null);
                revision = model.LayoutRevision;
                nextGroundPaint = Time.unscaledTime + .16f;
                PaintGround(model, layoutChanged);
            }
            if (session.Mode != previousTool || gridRevision != revision)
            {
                previousTool = session.Mode;
                gridRevision = revision;
                PaintGrid();
            }
            if (model.Geography is { } geography)
            {
                if (mapMainRunwayLabel)
                    PlaceMarker(mapMainRunwayLabel, WorldPoint(AirfieldPoint.Lerp(geography.MainStart, geography.MainEnd, .43f)));
                if (model.HasAuxiliaryRunway && mapAuxRunwayLabel)
                    PlaceMarker(mapAuxRunwayLabel, WorldPoint(AirfieldPoint.Lerp(geography.AuxStart, geography.AuxEnd, .42f)));
            }
            else
            {
                if (model.TerminalCount >= 2 && terminalBLabel) PlaceMarker(terminalBLabel, WestTerminal);
                if (model.TerminalCount >= 3 && terminalCLabel) PlaceMarker(terminalCLabel, EastTerminal);
            }
            for (int i = 0; i < model.Data.gates.Count; i++)
                PlaceMarker(gateLabels[i], Position(model.Data.gates[i].node) + Vector3.down * (model.Geography == null ? .58f : .44f));
            removed.Clear();
            foreach (int id in aircraft.Keys) if (model.FindFlight(id) == null) removed.Add(id);
            foreach (int id in removed) Release(id);
            foreach (var flight in model.Data.flights)
            {
                if (!aircraft.TryGetValue(flight.id, out var view)) view = SpawnView(flight);
                Vector3 point = FlightPosition(flight, model.Data.time, out float heading);
                var stand = flight.outbound ? model.FindGate(flight.gate) : null;
                if (flight.state == FlightState.TaxiOut && stand != null && flight.node == stand.node)
                    heading += 180f;
                view.angle = view.initialized ? Mathf.LerpAngle(view.angle, heading, Mathf.Min(1, Time.unscaledDeltaTime * 11)) : heading;
                view.initialized = true;
                view.plane.transform.SetLocalPositionAndRotation(point, Quaternion.Euler(0, 0, view.angle));
                float altitude = flight.InAir ? 1 : flight.state == FlightState.PadLanding
                    ? 1 - Mathf.SmoothStep(0, 1, flight.age / flight.PadTime) : flight.state == FlightState.PadTakeoff
                    ? Mathf.SmoothStep(0, 1, flight.age / flight.PadTime) : flight.state == FlightState.Landing
                    ? 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(flight.age / (flight.RunwayTime * .44f)))
                    : flight.state == FlightState.TakingOff
                        ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1, flight.age / flight.RunwayTime)) : 0;
                float size = flight.large ? 1.06f : flight.medium ? .94f : .77f;
                view.plane.transform.localScale = Vector3.one * size * (1 + altitude * .12f);
                float entry = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.unscaledTime - view.visibleSince) / .56f));
                view.plane.color = new Color(1, 1, 1, entry);
                view.shadow.transform.SetLocalPositionAndRotation(point + new Vector3(.10f + altitude * .23f, -.12f - altitude * .36f),
                    Quaternion.Euler(0, 0, view.angle));
                view.shadow.transform.localScale = Vector3.one * size * (1.05f + altitude * .32f);
                view.shadow.color = new Color(1, 1, 1, (.53f - altitude * .25f) * entry);
                bool selected = session.Selected == flight.id;
                bool ready = flight.state == FlightState.Ready, service = flight.state == FlightState.Servicing;
                Color status = flight.InAir ? AirportHud.ColorOf(flight.fuel < 10 ? "#d87d70" : flight.fuel < 23 ? "#e2b15d" : "#739ec3") :
                    AirportHud.ColorOf(ready || service ? "#76a68a" : "#f9f5db");
                view.ring.gameObject.SetActive(flight.InAir || selected || ready || service);
                status.a = entry;
                view.ring.color = status;
                view.ring.transform.localPosition = point;
                float progress = flight.InAir ? flight.fuel / flight.FuelCapacity :
                    service ? Mathf.Clamp01(flight.age / (model.ServiceDuration(flight))) : 1f;
                if (flight.InAir || service)
                {
                    int step = Mathf.RoundToInt(Mathf.Clamp01(progress) * 16);
                    if (!progressSteps[step]) progressSteps[step] = Asset("Progress" + step.ToString("00"));
                    view.ring.sprite = progressSteps[step];
                }
                else view.ring.sprite = Shape("status ring", true);
                view.ring.transform.localScale = Vector3.one * (selected ? 1.18f : ready ? 1.04f : .95f);
                if (flight.InAir || selected || ready)
                {
                    string caption = ready ? view.readyTag : flight.InAir && flight.fuel < 10 ? view.urgentTag : view.callsign;
                    if (view.tag.text != caption) view.tag.text = caption;
                    PlaceMarker(view.tag, point + Vector3.up * .77f);
                    var plate = Color.Lerp(status, AirportHud.ColorOf("#293e53"), .64f);
                    plate.a = entry;
                    if (view.tagPlate.color != plate) view.tagPlate.color = plate;
                    view.tag.color = new Color(1, 1, 1, entry);
                }
                else if (view.tagRect.gameObject.activeSelf) view.tagRect.gameObject.SetActive(false);
            }
        }
    }
}
