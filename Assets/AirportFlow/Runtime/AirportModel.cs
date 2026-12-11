using System;
using System.Collections.Generic;

namespace AirportFlow
{
    public enum FlightState
    {
        Approaching, Holding, LandingQueued, Landing, TaxiIn, Waiting,
        Servicing, Ready, TaxiOut, TakeoffQueued, TakingOff, AtGate, RunwayExit, Departed, Diverted, PadLanding, PadTakeoff
    }
    public enum RunwayPolicy { Balanced, Arrivals, Departures, Emergency }

    [Serializable]
    public sealed class Flight
    {
        public int id, gate, node = -1, next = -1;
        public bool medium, large, helicopter, outbound, priorityRequest, auxiliaryDeparture;
        public float serviceDuration, autoReassignAt;
        public int bufferNodePlusOne, tailNodePlusOne;
        public float tailUntil, holdingEnteredAt, approachAgeAtHolding;
        internal int routeRevision = -1;
        internal float replanAt;
        public FlightState state;
        public float age, fuel = AirportModel.HoldingSeconds, progress, waiting, readyAt, holdingLimit, taxiSeconds;
        public List<int> route = new List<int>();
        public string Code => "AF" + (100 + 3 * id);
        public bool InAir => state == FlightState.Approaching || state == FlightState.Holding || state == FlightState.LandingQueued;
        public bool OutsideHolding => state == FlightState.Approaching && age >= AirportBalance.ApproachSeconds;
        public float FuelCapacity => holdingLimit > 0 ? holdingLimit : AirportModel.HoldingSeconds;
        public bool OnRunway => state == FlightState.Landing || state == FlightState.RunwayExit || state == FlightState.TakingOff;
        public float Service => helicopter ? 12f : large ? AirportBalance.LargeService : medium ? AirportBalance.MediumService : AirportBalance.SmallService;
        public float PadTime => state == FlightState.PadLanding ? 5f : 4f;
        public string TypeCode => helicopter ? "HELI" : large ? "L" : medium ? "M" : "S";
        public float RunwayTime => state == FlightState.Landing ? (large ? 9f : medium ? 7f : 5f) : (large ? 8f : medium ? 6f : 4f);
        public float ClearanceDistance => large ? .45f : medium ? .33f : .14f;
        public float TaxiSpeed => large ? .73f : medium ? .86f : 1.08f;
    }

    [Serializable]
    public sealed class Gate
    {
        public int id, node, owner;
        public bool medium, large, helipad;
        public string TypeCode => helipad ? "H" : large ? "L" : medium ? "M" : "S";
        public string Code => "A" + id;
    }

    [Serializable]
    public sealed class Taxiway
    {
        public int a, b, direction;
        public int Key => AirportModel.EdgeKey(a, b);
    }

    [Serializable]
    public sealed class AirportData
    {
        public int version = 1, random, nextId = 1, budget = AirportBalance.InitialBudget, score, flightsHandled, passengers, diversions, gateCredits;
        public float time, nextSpawn = 24f, rating = 100f, runwayAvailableAt, serviceFactor = 1f;
        public int holdingUpgrades, runwayUpgrades, serviceUpgrades, waveRemaining, extraTerminals;
        public bool auxiliaryRunway, geographicMap;
        public float auxiliaryRunwayAvailableAt;
        public float gatePressure, trafficPressure, demandPressure, runwayPressure, nextWaveAt;
        public float gateStress, runwayStress, taxiStress, holdingStress;
        public bool reward, automatic;
        public RunwayPolicy policy;
        public GatePolicy gatePolicy;
        public AirportSite site;
        public AirportDifficulty difficulty;
        public AirportStage stage;
        public int campaignStage;
        public float nextHelicopterAt;
        public AirportEvent airportEvent;
        public bool eventApplied;
        public int eventIndex;
        public float eventAt, nextEventAt;
        public List<Taxiway> taxiways = new List<Taxiway>();
        public List<Gate> gates = new List<Gate>();
        public List<Flight> flights = new List<Flight>();
    }

    public sealed partial class AirportModel
    {
        public const int Columns = 25, Rows = 15;
        public const float Step = .05f, HoldingSeconds = 75f;
        public const int Entry = 10 * Columns + 5, Exit = 10 * Columns + 20, AuxEntry = Columns + 17;
        public readonly AirportData Data;
        internal AirportGeography Geography { get; }
        internal string MainRunwayLabel => Geography?.MainLabel ?? "09/27";
        internal string SecondaryRunwayLabel => Geography?.AuxLabel ?? "27L";
        public readonly HashSet<int> Congestion = new HashSet<int>();
        public readonly HashSet<int> Deadlock = new HashSet<int>();
        public readonly List<string> Log = new List<string>(8);
        public int LayoutRevision { get; private set; }
        public bool HasDisconnectedTraffic { get; private set; }
        public bool Ended => Data.rating <= 0;
        private const int Nodes = Columns * Rows;
        private readonly int[] nodeOwners = new int[Nodes];
        private readonly Dictionary<int, int> edgeOwners = new Dictionary<int, int>();
        private readonly Dictionary<int, Taxiway> edges = new Dictionary<int, Taxiway>();
        private readonly List<Taxiway>[] adjacent = new List<Taxiway>[Nodes];
        private readonly float[] distance = new float[Nodes];
        private readonly int[] previous = new int[Nodes];
        private readonly bool[] visited = new bool[Nodes];
        private readonly RouteFrontier frontier = new RouteFrontier(Nodes);
        private readonly List<int> scratchRoute = new List<int>(Nodes);
        private readonly Dictionary<int, Flight> blockedBy = new Dictionary<int, Flight>();
        private readonly Dictionary<int, Flight> active = new Dictionary<int, Flight>();
        private readonly Dictionary<int, Flight> chain = new Dictionary<int, Flight>();
        private float nextInspection;

        public AirportModel(int seed, AirportSite site = AirportSite.Flat, AirportDifficulty difficulty = AirportDifficulty.Standard, bool geographicMap = false)
            : this(NewAirport(seed, site, difficulty, geographicMap))
        {
            Spawn(false, true);
        }

        public AirportModel(AirportData data)
        {
            Data = data;
            Geography = data.geographicMap ? AirportGeography.For(data.site) : null;
            IndexLayout();
            RebuildReservations();
            Emit(data.time > 0 ? "Operations resumed." : "Airfield open for arrivals.");
        }

        public static int Node(int x, int y) => x + y * Columns;
        public static int X(int node) => node % Columns;
        public static int Y(int node) => node / Columns;
        public static int EdgeKey(int a, int b) => Math.Min(a, b) * Nodes + Math.Max(a, b);
        private static bool ValidNode(int node) => node >= 0 && node < Nodes;
        private static int GridDistance(int a, int b) => Math.Abs(X(a) - X(b)) + Math.Abs(Y(a) - Y(b));
        private static bool InBuildZone(int node) => ValidNode(node) && X(node) >= 3 && X(node) <= 22 && Y(node) >= 2 && Y(node) <= 9;
        internal static bool RunwayNode(int node) => node == Entry || node == Exit || node == AuxEntry;
        private static bool CanConnect(int node) => InBuildZone(node) || RunwayNode(node);

        internal static AirportModel StartCampaignStage(int seed, AirportSite site, int stage)
        {
            var data = NewStageAirport(seed, site, stage);
            data.geographicMap = true;
            if (stage >= AirportCampaign.FirstStage(AirportDifficulty.Expert))
            {
                AddStartingHelipad(data);
                data.nextHelicopterAt = 38f;
            }
            var airport = new AirportModel(data);
            airport.Spawn(false, true);
            return airport;
        }

        private static AirportData NewStageAirport(int seed, AirportSite site, int stage)
        {
            var profile = WorldAirports.Profile(site);
            if (profile.Code == null || !AirportCampaign.IsStage(stage))
                throw new ArgumentOutOfRangeException(profile.Code == null ? nameof(site) : nameof(stage));
            var data = NewAirport(seed, site, AirportCampaign.Difficulty(stage));
            data.campaignStage = stage;
            data.stage = AirportContent.Stages[stage - 1].Tier;
            data.extraTerminals = stage >= FacilityStage(AirportFacility.TerminalC) ? 2 :
                stage >= FacilityStage(AirportFacility.TerminalB) ? 1 : 0;

            int standCount = data.stage == AirportStage.Hub ? 4 : data.stage == AirportStage.International ? 3 : 2;
            int standY = Math.Min(6, profile.Spine - 1);
            for (int x = 6; x < 20 && data.gates.Count < standCount; x++)
            {
                int node = Node(x, standY);
                if (data.gates.Exists(g => Math.Abs(X(g.node) - x) < 2) ||
                    data.taxiways.Exists(e => e.a == node || e.b == node)) continue;
                bool buildable = true;
                for (int y = standY; y < profile.Spine; y++)
                    buildable &= AirportContent.SiteAllows(site, x, y);
                if (!buildable) continue;
                ExtendCampaignSpur(data, x, standY, profile.Spine);
                data.gates.Add(new Gate { id = data.gates.Count + 1, node = node, medium = true, large = data.gates.Count == 2 });
            }
            if (stage >= FacilityStage(AirportFacility.DepartureRunway))
            {
                data.auxiliaryRunway = true;
                ExtendCampaignSpur(data, X(AuxEntry), Y(AuxEntry), Math.Max(profile.Spine, 7));
                int bypass = profile.Spine + 1;
                for (int x = 5; x < 20; x++)
                    AddCampaignLink(data, Node(x, bypass), Node(x + 1, bypass));
                for (int x = 5; x <= 20; x += 3)
                    AddCampaignLink(data, Node(x, profile.Spine), Node(x, bypass));
            }
            return data;
        }

        private static void ExtendCampaignSpur(AirportData data, int x, int fromY, int toY)
        {
            for (int y = fromY; y < toY; y++)
                AddCampaignLink(data, Node(x, y), Node(x, y + 1));
        }

        private static void AddCampaignLink(AirportData data, int a, int b)
        {
            if (!data.taxiways.Exists(edge => edge.a == a && edge.b == b))
                data.taxiways.Add(new Taxiway { a = a, b = b });
        }

        private static AirportData NewAirport(int seed, AirportSite site, AirportDifficulty difficulty, bool geographicMap = false)
        {
            var data = new AirportData { random = seed, site = site, difficulty = difficulty, geographicMap = geographicMap };
            data.nextSpawn *= AirportBalance.Difficulty(difficulty).ArrivalSpacing;
            var profile = WorldAirports.Profile(site);
            bool namedAirport = profile.Code != null;
            int spine = namedAirport ? profile.Spine : 7;
            int standRow = site == AirportSite.Desert ? 4 : 5;
            int westX = namedAirport ? profile.WestX : 9, westY = namedAirport ? profile.WestY : standRow;
            int eastX = namedAirport ? profile.EastX : 15, eastY = namedAirport ? profile.EastY : standRow;
            AddTaxiSpine(data, spine, 5, 20);
            AddSpur(data, 5, spine, 10);
            AddSpur(data, 20, spine, 10);
            if (spine > 7) AddSpur(data, X(AuxEntry), 7, spine);
            AddSpur(data, westX, westY, spine);
            AddSpur(data, eastX, eastY, spine);
            if (profile.BypassRow != 0)
            {
                AddTaxiSpine(data, profile.BypassRow, profile.BypassStart, profile.BypassEnd);
                AddSpur(data, profile.BypassStart, spine, profile.BypassRow);
                AddSpur(data, profile.BypassEnd, spine, profile.BypassRow);
            }
            data.gates.Add(new Gate { id = 1, node = Node(westX, westY) });
            data.gates.Add(new Gate { id = 2, node = Node(eastX, eastY), medium = true });
            return data;
        }

        private static void AddTaxiSpine(AirportData data, int y, int from, int to)
        {
            for (int x = from; x < to; x++) data.taxiways.Add(new Taxiway { a = Node(x, y), b = Node(x + 1, y) });
        }

        private static void AddSpur(AirportData data, int x, int from, int to)
        {
            for (int y = Math.Min(from, to); y < Math.Max(from, to); y++)
                data.taxiways.Add(new Taxiway { a = Node(x, y), b = Node(x, y + 1) });
        }

        private void IndexLayout()
        {
            edges.Clear();
            foreach (var list in adjacent) list?.Clear();
            foreach (var edge in Data.taxiways)
            {
                edges.Add(edge.Key, edge);
                (adjacent[edge.a] ?? (adjacent[edge.a] = new List<Taxiway>(4))).Add(edge);
                (adjacent[edge.b] ?? (adjacent[edge.b] = new List<Taxiway>(4))).Add(edge);
            }
            IndexGates();
            LayoutRevision++;
        }

        private void RebuildReservations()
        {
            Array.Clear(nodeOwners, 0, nodeOwners.Length);
            edgeOwners.Clear();
            active.Clear();
            runwayOwner = auxiliaryRunwayOwner = 0;
            Array.Clear(nodeClearUntil, 0, nodeClearUntil.Length);
            foreach (var flight in Data.flights)
            {
                active.Add(flight.id, flight);
                flight.routeRevision = LayoutRevision;
                if (flight.OnRunway)
                {
                    if (flight.auxiliaryDeparture) auxiliaryRunwayOwner = flight.id;
                    else runwayOwner = flight.id;
                }
                if (flight.tailNodePlusOne > 0)
                {
                    int tail = flight.tailNodePlusOne - 1;
                    nodeClearUntil[tail] = Math.Max(nodeClearUntil[tail], flight.tailUntil);
                }
                if (flight.node >= 0) nodeOwners[flight.node] = flight.id;
                if (flight.next < 0) continue;
                nodeOwners[flight.next] = flight.id;
                edgeOwners.Add(EdgeKey(flight.node, flight.next), flight.id);
                if (flight.bufferNodePlusOne > 0)
                {
                    int buffer = flight.bufferNodePlusOne - 1;
                    nodeOwners[buffer] = flight.id;
                    edgeOwners.Add(EdgeKey(flight.next, buffer), flight.id);
                }
            }
        }

        public Taxiway FindTaxiway(int key) => edges.TryGetValue(key, out var edge) ? edge : null;

        public Flight FindFlight(int id) => active.TryGetValue(id, out var flight) ? flight : null;
        public Gate FindGate(int id)
        {
            foreach (var gate in Data.gates) if (gate.id == id) return gate;
            return null;
        }

        private Gate GateAt(int node) => gatesByNode[node];

        private float Random()
        {
            Data.random = unchecked(Data.random * 1664525 + 1013904223);
            return (uint)Data.random / 4294967296f;
        }

        public Flight Spawn(bool medium, bool holding = false, bool large = false, bool helicopter = false)
        {
            if (helicopter && !AdvancedStandTypes) throw new InvalidOperationException("Helicopters require a Hard stage.");
            float fuel = (Data.time < AirportBalance.OpeningEnds ? AirportBalance.OpeningFuel : HoldingSeconds) *
                AirportBalance.Difficulty(Data.difficulty).HoldingTime;
            var flight = new Flight
            {
                id = Data.nextId++, medium = !helicopter && (medium || large), large = !helicopter && large, helicopter = helicopter,
                state = holding ? FlightState.Holding : FlightState.Approaching,
                fuel = fuel, holdingLimit = fuel
            };
            Data.flights.Add(flight);
            active.Add(flight.id, flight);
            Emit(flight.Code + " entered the sector.");
            Cue?.Invoke(AirportCue.Approach);
            return flight;
        }

        public event Action<AirportCue> Cue;

        public void Emit(string message)
        {
            Log.Insert(0, message);
            if (Log.Count > 6) Log.RemoveAt(6);
        }

        private static void Transition(Flight flight, FlightState state)
        {
            if (!CanTransition(flight.state, state))
                throw new InvalidOperationException("Invalid flight transition: " + flight.state + " → " + state);
            flight.state = state;
            flight.age = 0;
        }

        private bool FindRoute(int start, int end, int owner, bool avoidOccupied, List<int> result,
            int editedEdge = -1, int editedDirection = 0, int excludedNode = -1, int secondExcludedNode = -1)
        {
            result.Clear();
            if (!ValidNode(start) || !ValidNode(end)) return false;
            RouteSearches++;
            var aircraft = FindFlight(owner);
            float speed = aircraft == null ? 1f : aircraft.TaxiSpeed;
            Array.Clear(visited, 0, visited.Length);
            for (int i = 0; i < Nodes; i++) distance[i] = float.PositiveInfinity;
            frontier.Reset();
            distance[start] = 0;
            float minimumLeg = Geography == null ? 1f : .65f;
            frontier.Offer(start, minimumLeg * GridDistance(start, end));
            while (frontier.Pop(out int node))
            {
                if (node == end)
                {
                    while (node != start)
                    {
                        result.Add(node);
                        node = previous[node];
                    }
                    result.Reverse();
                    return true;
                }
                visited[node] = true;
                if (adjacent[node] == null) continue;
                foreach (var edge in adjacent[node])
                {
                    int direction = edge.Key == editedEdge ? editedDirection : edge.direction;
                    bool forward = edge.a == node;
                    if (direction < 0 || (forward && direction == 2) || (!forward && direction == 1)) continue;
                    int next = forward ? edge.b : edge.a;
                    if (next == excludedNode || next == secondExcludedNode || visited[next] || (next != end && (RunwayNode(next) || GateAt(next) != null))) continue;
                    int nodeOwner = nodeOwners[next];
                    edgeOwners.TryGetValue(edge.Key, out var edgeOwner);
                    float clearance = nodeOwner == owner && owner != 0 ? 0f : Math.Max(0f, nodeClearUntil[next] - Data.time);
                    int clearanceOwner = owner == 0 ? 0 : ClearanceBlocker(node, next, owner);
                    bool busy = (nodeOwner != 0 && nodeOwner != owner) || (edgeOwner != 0 && edgeOwner != owner) ||
                        clearanceOwner != 0 || clearance > 0;
                    if (busy && avoidOccupied) continue;
                    float wait = Math.Max(clearance, Math.Max(PredictedWait(nodeOwner, owner), PredictedWait(edgeOwner, owner)));
                    wait = Math.Max(wait, PredictedWait(clearanceOwner, owner));
                    float junction = adjacent[next]?.Count > 2 ? .15f : 0f;
                    float cost = distance[node] + TaxiLength(node, next) + wait * speed + junction + (Congestion.Contains(edge.Key) ? 2f : 0f);
                    if (cost >= distance[next]) continue;
                    distance[next] = cost;
                    previous[next] = node;
                    frontier.Offer(next, cost + minimumLeg * GridDistance(next, end));
                }
            }
            return false;
        }

        public bool GateConnected(Gate gate)
        {
            if (gate.helipad) return true;
            RefreshRunwayConnectivity();
            return reachableFromExit[gate.node] && (reachableToEntry[gate.node] ||
                (Data.auxiliaryRunway && reachableToAux[gate.node]));
        }

        public bool Assign(int flightId, int gateId)
        {
            var flight = FindFlight(flightId);
            var gate = FindGate(gateId);
            if (Ended || MissionFinished || WorkshopTrialFinished || !CanAssign(flight, gate)) return false;
            if (!flight.helicopter && !FindRoute(Exit, gate.node, flight.id, false, flight.route)) return false;
            gate.owner = flight.id;
            flight.gate = gate.id;
            flight.routeRevision = LayoutRevision;
            Transition(flight, FlightState.LandingQueued);
            Emit(flight.Code + " assigned to " + GateLabel(gate) + ".");
            Cue?.Invoke(AirportCue.Gate);
            return true;
        }

        public bool CancelLanding(int id)
        {
            var flight = FindFlight(id);
            if (Ended || MissionFinished || WorkshopTrialFinished || flight == null || flight.state != FlightState.LandingQueued) return false;
            var gate = FindGate(flight.gate);
            if (gate == null || gate.owner != flight.id) return false;

            gate.owner = 0;
            flight.gate = 0;
            flight.route.Clear();
            flight.routeRevision = -1;
            flight.replanAt = 0;
            flight.autoReassignAt = Data.time + 8f;
            Transition(flight, FlightState.Holding);
            Emit(flight.Code + " returned to holding.");
            return true;
        }

        public bool Depart(int id, bool useAuxiliary = false)
        {
            var flight = FindFlight(id);
            if (Ended || MissionFinished || WorkshopTrialFinished || flight == null || flight.state != FlightState.Ready) return false;
            if (flight.helicopter)
            {
                if (useAuxiliary) return false;
                flight.outbound = true;
                Transition(flight, FlightState.PadTakeoff);
                Emit(flight.Code + " cleared for departure from " + GateLabel(FindGate(flight.gate)) + ".");
                return true;
            }
            bool auxiliary = useAuxiliary;
            if (useAuxiliary)
            {
                if (!HasAuxiliaryRunway || !FindRoute(flight.node, AuxEntry, id, false, flight.route)) return false;
            }
            else if (!FindDepartureRoute(flight.node, id, flight.route, out auxiliary, out _)) return false;
            flight.auxiliaryDeparture = auxiliary;
            flight.routeRevision = LayoutRevision;
            flight.outbound = true;
            if (Mission != null)
                missionProgress.SlowestClearance = Math.Max(missionProgress.SlowestClearance, Data.time - flight.readyAt);
            flight.taxiSeconds = 0;
            Transition(flight, FlightState.TaxiOut);
            Emit(flight.Code + (auxiliary ? " cleared for takeoff on " + SecondaryRunwayLabel + "." : " cleared for takeoff."));
            return true;
        }

        public int Plan(int start, int end, List<int> plan)
        {
            plan.Clear();
            if (!SiteConnection(start) || !SiteConnection(end) || start == end) return -1;
            if (RunwayNode(end)) { int swap = start; start = end; end = swap; }
            int x = X(start), y = Y(start), tx = X(end), ty = Y(end);
            plan.Add(start);
            bool verticalFirst = RunwayNode(start);
            int midX = verticalFirst ? x : tx, midY = verticalFirst ? ty : y;
            Walk(plan, ref x, ref y, midX, midY);
            Walk(plan, ref x, ref y, tx, ty);
            int cost = 0;
            for (int i = 1; i < plan.Count; i++)
            {
                if (i < plan.Count - 1 && !BuildableTerrain(plan[i])) return -1;
                int key = EdgeKey(plan[i - 1], plan[i]);
                if (MissionBlocksTaxiway(key)) return -1;
                if (edges.ContainsKey(key)) continue;
                if (GateAt(plan[i - 1]) != null || GateAt(plan[i]) != null) return -1;
                cost += AirportBalance.TaxiwayCost;
            }
            return cost;
        }

        private static void Walk(List<int> plan, ref int x, ref int y, int endX, int endY)
        {
            while (x != endX || y != endY)
            {
                x += Math.Sign(endX - x);
                y += Math.Sign(endY - y);
                plan.Add(Node(x, y));
            }
        }

        public bool BuildTaxiway(IReadOnlyList<int> plan, int cost)
        {
            if (Ended || MissionFinished || !TaxiwayToolsAvailable || plan.Count < 2 || cost < 1 || cost > (plan.Count - 1) * AirportBalance.TaxiwayCost || cost > Data.budget) return false;
            var newEdges = new List<Taxiway>(plan.Count - 1);
            var checkedLinks = new HashSet<int>();
            for (int i = 1; i < plan.Count; i++)
            {
                int a = plan[i - 1], b = plan[i];
                int key = EdgeKey(a, b);
                if (!SiteConnection(a) || !SiteConnection(b) || GridDistance(a, b) != 1 || MissionBlocksTaxiway(key) || !checkedLinks.Add(key)) return false;
                if (edges.ContainsKey(key)) continue;
                if (GateAt(a) != null || GateAt(b) != null) return false;
                newEdges.Add(new Taxiway { a = a, b = b });
            }
            if (newEdges.Count * AirportBalance.TaxiwayCost != cost) return false;
            Data.taxiways.AddRange(newEdges);
            Data.budget -= cost;
            IndexLayout();
            nextInspection = 0;
            Emit("Taxiway connected.");
            Cue?.Invoke(AirportCue.Construction);
            return true;
        }

        public int GateCost(bool medium, bool large = false) => large ? AirportBalance.LargeGateCost :
            Data.gateCredits > 0 ? 0 : medium ? AirportBalance.MediumGateCost : AirportBalance.SmallGateCost;

        public bool CanBuildGate(int node, bool medium, bool large = false)
        {
            int cost = GateCost(medium, large);
            if (Ended || !GateToolsAvailable || (large && Growth < AirportStage.International) || !BuildableTerrain(node) || Y(node) > 6 || GateAt(node) != null ||
                adjacent[node]?.Count != 1 || Data.budget < cost) return false;
            foreach (var flight in Data.flights)
                if (flight.node == node || flight.next == node || flight.route.Contains(node)) return false;
            return GateConnected(new Gate { node = node });
        }

        public bool BuildGate(int node, bool medium, bool large = false)
        {
            if (!CanBuildGate(node, medium, large)) return false;
            int cost = GateCost(medium, large);
            var gate = new Gate { id = Data.gates.Count + 1, node = node, medium = medium || large, large = large };
            Data.gates.Add(gate);
            gatesByNode[node] = gate;
            Data.budget -= cost;
            if (!large && Data.gateCredits > 0) Data.gateCredits--;
            LayoutRevision++;
            Emit(GateLabel(gate) + " added to the apron.");
            Cue?.Invoke(AirportCue.Expansion);
            return true;
        }

        public bool EditTaxiway(int key, int direction)
        {
            if (Ended || MissionFinished || !TaxiwayToolsAvailable || direction < -1 || direction > 2 || !edges.TryGetValue(key, out var edge)) return false;
            if (edge.direction == direction) return true;
            if (edgeOwners.ContainsKey(key)) return false;
            var updates = new List<(Flight flight, List<int> route)>();
            foreach (var flight in Data.flights)
            {
                if (flight.state != FlightState.LandingQueued && flight.state != FlightState.Landing &&
                    flight.state != FlightState.RunwayExit && flight.state != FlightState.TaxiIn &&
                    flight.state != FlightState.TaxiOut && flight.state != FlightState.Waiting) continue;
                int source = flight.InAir ? Exit : flight.node;
                int prefix = flight.next >= 0 ? 1 : 0;
                if (flight.bufferNodePlusOne != 0) prefix++;
                bool usesLink = false;
                foreach (int to in flight.route)
                {
                    if (EdgeKey(source, to) == key) usesLink = true;
                    source = to;
                }
                int origin = prefix == 0 ? (flight.InAir ? Exit : flight.node) : flight.route[prefix - 1];
                int goal = flight.outbound ? DepartureNode(flight) : FindGate(flight.gate).node;
                bool hadRoute = usesLink || (flight.route.Count == 0 && FindRoute(origin, goal, flight.id, false, scratchRoute));
                if (!hadRoute) continue;
                // A new route begins after the committed leg(s), so it cannot loop through that prefix.
                if (!FindRoute(origin, goal, flight.id, false, scratchRoute, editedEdge: key, editedDirection: direction,
                    excludedNode: prefix > 0 ? flight.node : -1, secondExcludedNode: prefix > 1 ? flight.next : -1))
                    return false;
                if (!usesLink) continue;
                var replacement = new List<int>(prefix + scratchRoute.Count);
                for (int i = 0; i < prefix; i++) replacement.Add(flight.route[i]);
                replacement.AddRange(scratchRoute);
                updates.Add((flight, replacement));
            }
            // The arrival route does not contain the gate's future departure path.
            foreach (var gate in Data.gates)
            {
                if (gate.owner == 0 || !FindDepartureRoute(gate.node, gate.owner, scratchRoute, out _, out _)) continue;
                if (!FindDepartureRoute(gate.node, gate.owner, scratchRoute, out _, out _, key, direction))
                    return false;
            }
            if (direction < 0)
            {
                Data.taxiways.Remove(edge);
            }
            else edge.direction = direction;
            IndexLayout();
            foreach (var update in updates)
            {
                update.flight.route = update.route;
                update.flight.routeRevision = LayoutRevision;
            }
            nextInspection = 0;
            Emit(direction < 0 ? "Taxiway removed." : "Taxiway direction updated.");
            return true;
        }

        internal float TaxiLength(int from, int to) => Geography?.TaxiLength(from, to) ?? 1f;

        private void MoveOnGround(Flight flight, float dt)
        {
            flight.taxiSeconds += dt;
            var gate = FindGate(flight.gate);
            int goal = flight.outbound ? DepartureNode(flight) : gate.node;
            if (flight.next >= 0)
            {
                flight.progress += dt * flight.TaxiSpeed / TaxiLength(flight.node, flight.next);
                if (flight.progress < 1) return;
                if (flight.outbound && gate.node == flight.node && gate.owner == flight.id) gate.owner = 0;
                edgeOwners.Remove(EdgeKey(flight.node, flight.next));
                LeaveNode(flight);
                flight.node = flight.next;
                flight.next = -1;
                flight.progress = 0;
                flight.route.RemoveAt(0);
                GroundLegs++;
                if (flight.state == FlightState.RunwayExit)
                {
                    ReleaseRunway(flight);
                    Transition(flight, FlightState.TaxiIn);
                    if (flight.bufferNodePlusOne > 0 && !AvailableLeg(flight.node, flight.bufferNodePlusOne - 1, flight.id))
                        ReleaseUnusedExitBuffer(flight, flight.node);
                }
            }
            if (flight.node == goal)
            {
                Transition(flight, flight.outbound ? FlightState.TakeoffQueued : FlightState.AtGate);
                return;
            }
            bool blocked = flight.route.Count == 0 || !AvailableLeg(flight.node, flight.route[0], flight.id);
            if (blocked && (flight.routeRevision != LayoutRevision || Data.time >= flight.replanAt) &&
                (flight.route.Count == 0 || flight.waiting >= .65f))
                ReplanGround(flight, goal);

            if (flight.route.Count == 0 || !AvailableLeg(flight.node, flight.route[0], flight.id))
            {
                if (flight.state != FlightState.Waiting) Transition(flight, FlightState.Waiting);
                flight.waiting += dt;
                BlockedAircraftSeconds += dt;
                return;
            }
            SetLegReservation(flight, flight.route[0]);
            flight.waiting = 0;
            if (flight.state == FlightState.Waiting) Transition(flight, flight.outbound ? FlightState.TaxiOut : FlightState.TaxiIn);
        }

        private float RunwayPriority(Flight flight)
        {
            float directional = (flight.InAir && Data.policy == RunwayPolicy.Arrivals ||
                !flight.InAir && Data.policy == RunwayPolicy.Departures) ? 24f : 0f;
            float urgency = flight.InAir ? Math.Max(0, 18f - flight.fuel) * 5f : 0f;
            if (Data.policy == RunwayPolicy.Emergency && flight.InAir)
                urgency += Math.Max(0, 36f - flight.fuel) * 1.5f;
            return flight.age + directional + urgency + (flight.InAir && flight.priorityRequest ? 36f : 0f) + Math.Max(0, flight.age - 24f) * 2f;
        }

        private void ScheduleRunways()
        {
            if (Data.auxiliaryRunway && Geography?.RunwaysCross == true)
            {
                if (RunwayOccupied || InspectionActive || Data.time < Math.Max(Data.runwayAvailableAt, Data.auxiliaryRunwayAvailableAt)) return;
                var arrivalSide = PickRunwayFlight(false);
                var departureSide = PickRunwayFlight(true);
                bool useSecondary = departureSide != null && (arrivalSide == null || RunwayPriority(departureSide) > RunwayPriority(arrivalSide));
                ClearRunwayFlight(useSecondary ? departureSide : arrivalSide, useSecondary);
                return;
            }

            ClearRunwayFlight(PickRunwayFlight(false), false);
            if (Data.auxiliaryRunway) ClearRunwayFlight(PickRunwayFlight(true), true);
        }

        private Flight PickRunwayFlight(bool auxiliary)
        {
            if (auxiliary ? auxiliaryRunwayOwner != 0 || Data.time < Data.auxiliaryRunwayAvailableAt :
                InspectionActive || runwayOwner != 0 || Data.time < Data.runwayAvailableAt) return null;
            Flight winner = null;
            float priority = float.NegativeInfinity;
            foreach (var flight in Data.flights)
            {
                if (flight.helicopter || flight.auxiliaryDeparture != auxiliary ||
                    (flight.state != FlightState.LandingQueued && flight.state != FlightState.TakeoffQueued)) continue;
                float rank = RunwayPriority(flight);
                if (rank <= priority) continue;
                if (flight.state == FlightState.LandingQueued)
                {
                    if (flight.route.Count == 0 && (flight.routeRevision != LayoutRevision || Data.time >= flight.replanAt))
                    {
                        flight.routeRevision = LayoutRevision;
                        flight.replanAt = Data.time + RerouteInterval;
                        FindRoute(Exit, FindGate(flight.gate).node, flight.id, false, flight.route);
                    }
                    if (!CanLand(flight)) continue;
                }
                winner = flight;
                priority = rank;
            }
            return winner;
        }

        private void ClearRunwayFlight(Flight winner, bool auxiliary)
        {
            if (winner == null) return;
            if (auxiliary) auxiliaryRunwayOwner = winner.id;
            else runwayOwner = winner.id;
            if (winner.InAir)
            {
                ReserveLanding(winner);
                Transition(winner, FlightState.Landing);
                Cue?.Invoke(AirportCue.Clearance);
            }
            else
            {
                LeaveNode(winner);
                winner.node = -1;
                Transition(winner, FlightState.TakingOff);
            }
        }

        private void InspectTraffic()
        {
            bool hadDeadlock = Deadlock.Count > 0;
            DeadlockDetail = "";
            Congestion.Clear();
            Deadlock.Clear();
            blockedBy.Clear();
            HasDisconnectedTraffic = false;
            foreach (var flight in Data.flights)
            {
                if (flight.state != FlightState.Waiting || flight.waiting < 2) continue;
                if (flight.route.Count == 0)
                {
                    HasDisconnectedTraffic = true;
                    continue;
                }
                int next = flight.route[0];
                int other = nodeOwners[next];
                int key = EdgeKey(flight.node, next);
                if (other == 0) edgeOwners.TryGetValue(key, out other);
                if (other == 0) other = ClearanceBlocker(flight.node, next, flight.id);
                if (other == 0 && nodeClearUntil[next] <= Data.time) continue;
                Congestion.Add(key);
                if (flight.waiting >= 5 && active.TryGetValue(other, out var blocking)) blockedBy[flight.id] = blocking;
            }
            foreach (var first in blockedBy.Keys)
            {
                chain.Clear();
                var flight = active[first];
                while (blockedBy.TryGetValue(flight.id, out var next))
                {
                    if (chain.ContainsKey(flight.id))
                    {
                        int member = flight.id;
                        do
                        {
                            var stuck = chain[member];
                            Deadlock.Add(EdgeKey(stuck.node, stuck.route[0]));
                            if (DeadlockDetail.Length == 0)
                                DeadlockDetail = stuck.Code + " is blocked by " + blockedBy[member].Code;
                            stuck.replanAt = Math.Min(stuck.replanAt, Data.time + .25f);
                            member = blockedBy[member].id;
                        } while (member != flight.id);
                        break;
                    }
                    chain.Add(flight.id, flight);
                    flight = next;
                }
            }
            if (!hadDeadlock && Deadlock.Count > 0) Emit("Deadlock detected. Build a bypass around the marked taxiway.");
        }

        private void Finish(Flight flight)
        {
            Data.flightsHandled++;
            Data.passengers += flight.helicopter ? 8 : flight.large ? 240 : flight.medium ? 120 : 40;
            int baseReward = flight.helicopter ? 45 : flight.large ? AirportBalance.LargeReward :
                flight.medium ? AirportBalance.MediumReward : AirportBalance.SmallReward;
            int reward = baseReward + (Data.time - flight.readyAt < 32 ? 25 : 0);
            Data.score += reward;
            Data.rating = Math.Min(100, Data.rating + AirportBalance.CompletionRatingRecovery);
            if (Mission == null && !IsWorkshop) Data.budget += flight.large ? 3 : flight.medium ? 2 : 1;
            else if (Mission != null) RecordMissionDeparture(flight);
            if (Mission == null && !IsWorkshop && Data.flightsHandled % AirportBalance.RewardInterval == 0) Data.reward = true;
            Emit(flight.Code + " departed  +" + reward);
            Cue?.Invoke(AirportCue.Departure);
            if (Mission == null && !IsWorkshop && Data.flightsHandled == AirportBalance.FirstAutomationFlight) Emit("Auto dispatch unlocked. Open Control in the menu.");
        }

        public void Tick()
        {
            if (Ended || Data.reward || MissionFinished || CampaignCleared || WorkshopDesign || WorkshopTrialFinished) return;
            const float dt = Step;
            Data.time = WorkshopTraffic == null ? Data.time + dt : Math.Min(WorkshopSchedule.Duration, Data.time + dt);
            if (RunwayOccupied) RunwayBusySeconds += dt;
            if (WorkshopTraffic != null) AdvanceWorkshopDemand();
            else if (Mission == null)
            {
                UpdateGrowth();
                AdvanceEvents();
                AdvanceDemand();
                AdvanceHelicopterDemand();
            }
            else AdvanceMissionDemand();
            AdmitApproaches();
            bool retry = Data.time >= nextInspection;
            if (retry) nextInspection = Data.time + AirportBalance.ReviewInterval;
            for (int i = Data.flights.Count - 1; i >= 0; i--)
            {
                var flight = Data.flights[i];
                flight.age += dt;
                if (flight.InAir)
                {
                    flight.fuel -= dt;
                    if (flight.fuel <= 0)
                    {
                        var cause = DiversionCause(flight);
                        flight.fuel = 0;
                        Transition(flight, FlightState.Diverted);
                        RemoveFlight(i, flight);
                        Data.diversions++;
                        Penalize(cause, AirportBalance.Difficulty(Data.difficulty).DiversionLoss);
                        Data.score = Math.Max(0, Data.score - 30);
                        Emit(flight.Code + " diverted.");
                        continue;
                    }
                }
                switch (flight.state)
                {
                    case FlightState.LandingQueued when flight.helicopter:
                        StartPadLanding(flight);
                        break;
                    case FlightState.PadLanding when flight.age >= flight.PadTime:
                        Transition(flight, FlightState.AtGate);
                        Emit(flight.Code + " landed at " + GateLabel(FindGate(flight.gate)) + ".");
                        Cue?.Invoke(AirportCue.Touchdown);
                        break;
                    case FlightState.PadTakeoff when flight.age >= flight.PadTime:
                        Transition(flight, FlightState.Departed);
                        Finish(flight);
                        RemoveFlight(i, flight);
                        if (CampaignCleared) return;
                        continue;
                    case FlightState.Landing when flight.age >= flight.RunwayTime:
                        Data.runwayAvailableAt = Data.time + RunwaySeparation;
                        Transition(flight, FlightState.RunwayExit);
                        Emit(flight.Code + " landed.");
                        Cue?.Invoke(AirportCue.Touchdown);
                        break;
                    case FlightState.RunwayExit:
                    case FlightState.TaxiIn:
                    case FlightState.TaxiOut:
                    case FlightState.Waiting:
                        MoveOnGround(flight, dt);
                        break;
                    case FlightState.AtGate when flight.age >= .25f:
                        flight.serviceDuration = NewServiceDuration(flight);
                        Transition(flight, FlightState.Servicing);
                        Emit(flight.Code + " started ground service.");
                        break;
                    case FlightState.Servicing when flight.age >= ServiceDuration(flight):
                        flight.readyAt = Data.time;
                        Transition(flight, FlightState.Ready);
                        Emit(flight.Code + " ready for departure.");
                        Cue?.Invoke(AirportCue.Service);
                        break;
                    case FlightState.TakingOff when flight.age >= flight.RunwayTime:
                        ReleaseRunway(flight);
                        Transition(flight, FlightState.Departed);
                        Finish(flight);
                        RemoveFlight(i, flight);
                        if (CampaignCleared) return;
                        continue;
                }
            }
            if (retry)
            {
                InspectTraffic();
                if (!Ended && !Data.reward && Data.automatic && AutomationUnlocked) DispatchAutomatically();
                SampleBottlenecks();
            }
            ApplyOperatingStress(dt);
            Data.rating = Math.Max(0, Data.rating);
            if (!Ended && !Data.reward && !MissionFinished && !WorkshopTrialFinished) ScheduleRunways();
            if (Mission != null) RecordMissionWait(dt);
        }

        private void RemoveFlight(int index, Flight flight)
        {
            var gate = FindGate(flight.gate);
            if (gate != null && gate.owner == flight.id) gate.owner = 0;
            if (flight.node >= 0 && nodeOwners[flight.node] == flight.id) nodeOwners[flight.node] = 0;
            if (flight.next >= 0)
            {
                ReleaseUnusedExitBuffer(flight, flight.next);
                if (nodeOwners[flight.next] == flight.id) nodeOwners[flight.next] = 0;
                edgeOwners.Remove(EdgeKey(flight.node, flight.next));
            }
            active.Remove(flight.id);
            Data.flights.RemoveAt(index);
        }

        public static bool IsValidSave(AirportData data)
        {
            if (data == null || data.version != 1 || data.taxiways == null || data.gates == null || data.flights == null ||
                data.gates.Count < 2 || data.gates.Count > Nodes || data.taxiways.Count > Nodes * 2 ||
                data.flights.Count > 128 || data.nextId < 1 || data.budget < 0 || data.gateCredits < 0 ||
                !Finite(data.time) || !Finite(data.nextSpawn) || !Finite(data.nextHelicopterAt) || !Finite(data.rating) || data.rating > 100 ||
                !Finite(data.serviceFactor) || data.serviceFactor <= 0 || !Finite(data.runwayAvailableAt) || !Finite(data.auxiliaryRunwayAvailableAt) ||
                (!data.auxiliaryRunway && data.auxiliaryRunwayAvailableAt != 0) || data.extraTerminals < 0 || data.extraTerminals > 2 ||
                !Finite(data.gatePressure) || !Finite(data.trafficPressure) || !Finite(data.demandPressure) || !Finite(data.runwayPressure) ||
                !Finite(data.gateStress) || !Finite(data.runwayStress) || !Finite(data.taxiStress) || !Finite(data.holdingStress) ||
                !Finite(data.nextWaveAt) || data.waveRemaining < 0 || data.waveRemaining > 3 ||
                data.holdingUpgrades < 0 || data.holdingUpgrades > AirportBalance.MaxHoldingUpgrades ||
                data.runwayUpgrades < 0 || data.runwayUpgrades > AirportBalance.MaxRunwayUpgrades ||
                data.serviceUpgrades < 0 || data.serviceUpgrades > AirportBalance.MaxServiceUpgrades ||
                !Enum.IsDefined(typeof(GatePolicy), data.gatePolicy) ||
                (data.geographicMap && WorldAirports.Profile(data.site).Code == null) ||
                !Enum.IsDefined(typeof(AirportSite), data.site) || !Enum.IsDefined(typeof(AirportStage), data.stage) ||
                !Enum.IsDefined(typeof(AirportDifficulty), data.difficulty) || !ValidCampaignSave(data) ||
                !Enum.IsDefined(typeof(AirportEvent), data.airportEvent) || data.eventIndex < 0 ||
                !Finite(data.eventAt) || !Finite(data.nextEventAt) ||
                (data.eventApplied && data.airportEvent == AirportEvent.None) ||
                data.score < 0 || data.flightsHandled < 0 || data.passengers < 0 || data.diversions < 0 ||
                !Enum.IsDefined(typeof(RunwayPolicy), data.policy)) return false;
            var links = new Dictionary<int, Taxiway>();
            foreach (var edge in data.taxiways)
            {
                if (edge == null || !CanConnect(edge.a) || !CanConnect(edge.b) || GridDistance(edge.a, edge.b) != 1 ||
                    (!data.auxiliaryRunway && (edge.a == AuxEntry || edge.b == AuxEntry)) ||
                    (!RunwayNode(edge.a) && !FacilityTerrain(data, edge.a)) ||
                    (!RunwayNode(edge.b) && !FacilityTerrain(data, edge.b)) ||
                    edge.direction < 0 || edge.direction > 2 || links.ContainsKey(edge.Key)) return false;
                links.Add(edge.Key, edge);
            }
            var gates = new Dictionary<int, Gate>();
            var gateNodes = new HashSet<int>();
            int padNode = -1;
            foreach (var gate in data.gates)
            {
                if (gate == null || (gate.helipad && (!IsAdvancedCampaign(data) || gate.medium || gate.large)) || (gate.large && !gate.medium) || !InBuildZone(gate.node) || !FacilityTerrain(data, gate.node) || !gateNodes.Add(gate.node) ||
                    gate.id < 1 || gate.id > data.gates.Count || gates.ContainsKey(gate.id)) return false;
                gates.Add(gate.id, gate);
                if (gate.helipad)
                {
                    if (padNode != -1) return false;
                    padNode = gate.node;
                }
            }
            if (padNode >= 0)
                foreach (var edge in links.Values)
                    if (edge.a == padNode || edge.b == padNode) return false;
            var flights = new Dictionary<int, Flight>();
            var reserved = new HashSet<int>();
            int runwayUsers = 0, auxiliaryUsers = 0;
            foreach (var flight in data.flights)
            {
                if (flight == null || (flight.large && !flight.medium) || flight.id < 1 || flight.id >= data.nextId || flights.ContainsKey(flight.id) ||
                    !Enum.IsDefined(typeof(FlightState), flight.state) || !Finite(flight.autoReassignAt) || !Finite(flight.serviceDuration) || flight.route == null ||
                    flight.route.Count > Nodes || !Finite(flight.age) || !Finite(flight.fuel) ||
                    !Finite(flight.progress) || flight.progress > 1 || !Finite(flight.waiting) || !Finite(flight.readyAt) ||
                    !Finite(flight.holdingLimit) || !Finite(flight.taxiSeconds) || flight.fuel > flight.FuelCapacity ||
                    !Finite(flight.holdingEnteredAt) || flight.holdingEnteredAt > data.time ||
                    !Finite(flight.approachAgeAtHolding) ||
                    !Finite(flight.tailUntil) || flight.tailUntil > data.time + 1f ||
                    flight.tailNodePlusOne < 0 || flight.tailNodePlusOne > Nodes ||
                    (flight.tailNodePlusOne == 0 ? flight.tailUntil != 0 : !CanConnect(flight.tailNodePlusOne - 1)) ||
                    flight.bufferNodePlusOne < 0 || flight.bufferNodePlusOne > Nodes ||
                    flight.state == FlightState.Departed || flight.state == FlightState.Diverted ||
                    flight.node < -1 || flight.next < -1 ||
                    (flight.gate != 0 && !gates.ContainsKey(flight.gate)) ||
                    (!flight.InAir && flight.gate == 0) ||
                    (!flight.outbound && flight.gate != 0 && gates[flight.gate].owner != flight.id) ||
                    (!flight.InAir && flight.state != FlightState.TakingOff && flight.node == -1) ||
                    (flight.auxiliaryDeparture && (!data.auxiliaryRunway || !flight.outbound)) ||
                    (flight.OnRunway && (flight.auxiliaryDeparture ? ++auxiliaryUsers : ++runwayUsers) > 1)) return false;
                var state = flight.state;
                if ((flight.helicopter && (padNode < 0 || !ValidHelicopterState(flight))) ||
                    (!flight.helicopter && (state == FlightState.PadLanding || state == FlightState.PadTakeoff))) return false;
                bool needsGate = state != FlightState.Holding && state != FlightState.Approaching;
                bool outbound = state == FlightState.TaxiOut || state == FlightState.TakeoffQueued ||
                    state == FlightState.TakingOff || state == FlightState.PadTakeoff || (state == FlightState.Waiting && flight.outbound);
                if (needsGate != (flight.gate != 0) || flight.outbound != outbound ||
                    (flight.InAir && (flight.node != -1 || flight.next != -1)) ||
                    (!needsGate && flight.route.Count != 0) ||
                    ((state == FlightState.Landing || state == FlightState.RunwayExit) &&
                        (flight.node != Exit || flight.next < 0)) ||
                    (state == FlightState.TakeoffQueued && flight.node != DepartureNode(flight)) ||
                    (state == FlightState.TakingOff && flight.node != -1) ||
                    ((state == FlightState.AtGate || state == FlightState.Servicing || state == FlightState.Ready ||
                        state == FlightState.TakeoffQueued || state == FlightState.TakingOff) && flight.route.Count != 0) ||
                    (flight.next == -1 && flight.progress != 0)) return false;
                if (flight.next != -1 && state != FlightState.Landing && state != FlightState.RunwayExit && state != FlightState.TaxiIn && state != FlightState.TaxiOut)
                    return false;
                if (needsGate)
                {
                    var assigned = gates[flight.gate];
                    if (!Compatible(flight, assigned) ||
                        (((!flight.InAir && flight.helicopter) || state == FlightState.Ready || state == FlightState.Servicing ||
                            state == FlightState.AtGate) && flight.node != assigned.node) ||
                        (outbound && (assigned.owner == flight.id) != (flight.node == assigned.node))) return false;
                }
                if (!data.auxiliaryRunway && (flight.node == AuxEntry || flight.next == AuxEntry ||
                    flight.tailNodePlusOne == AuxEntry + 1 || flight.bufferNodePlusOne == AuxEntry + 1)) return false;
                if (flight.node != -1 && (!ValidNode(flight.node) || !reserved.Add(flight.node))) return false;
                if (flight.next != -1 && (!ValidNode(flight.next) || !reserved.Add(flight.next) ||
                    flight.route.Count == 0 || flight.route[0] != flight.next)) return false;
                if (flight.bufferNodePlusOne != 0 && (!flight.medium ||
                    (state != FlightState.Landing && state != FlightState.RunwayExit) ||
                    flight.route.Count < 2 || flight.route[1] + 1 != flight.bufferNodePlusOne ||
                    !reserved.Add(flight.bufferNodePlusOne - 1))) return false;
                int current = flight.InAir ? Exit : flight.node;
                var routeNodes = new HashSet<int> {current};
                foreach (int next in flight.route)
                {
                    if (!ValidNode(current) || !ValidNode(next) || (RunwayNode(next) && (!outbound || next != DepartureNode(flight))) ||
                        !routeNodes.Add(next) ||
                        !links.TryGetValue(EdgeKey(current, next), out var edge) ||
                        (edge.a == current ? edge.direction == 2 : edge.direction == 1)) return false;
                    current = next;
                }
                if (flight.route.Count > 0 && (!needsGate || current != (flight.outbound ? DepartureNode(flight) : gates[flight.gate].node)))
                    return false;
                flights.Add(flight.id, flight);
            }
            if (runwayUsers > 0 && auxiliaryUsers > 0 && data.geographicMap && AirportGeography.For(data.site)?.RunwaysCross == true)
                return false;
            foreach (var gate in data.gates)
                if (gate.owner != 0 && (!flights.TryGetValue(gate.owner, out var flight) || flight.gate != gate.id)) return false;
            return true;
        }

        private static bool Finite(float value) => value >= 0 && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
