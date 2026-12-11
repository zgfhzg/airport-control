using System;
using System.Collections.Generic;

namespace AirportFlow
{
    public sealed partial class AirportModel
    {
        private const float RerouteInterval = 1.5f;
        private readonly float[] nodeClearUntil = new float[Nodes];
        private readonly Gate[] gatesByNode = new Gate[Nodes];
        private readonly bool[] reachableFromExit = new bool[Nodes], reachableToEntry = new bool[Nodes];
        private readonly Queue<int> connectivityFrontier = new Queue<int>(Nodes);
        private readonly List<int> alternateRoute = new List<int>(Nodes);
        private int connectivityRevision = -1, runwayOwner, auxiliaryRunwayOwner;
        public int RouteSearches { get; private set; }
        public int GroundLegs { get; private set; }
        public float BlockedAircraftSeconds { get; private set; }
        public float RunwayBusySeconds { get; private set; }
        public bool RunwayOccupied => runwayOwner != 0 || auxiliaryRunwayOwner != 0;
        internal Flight RunwayFlight(bool auxiliary) => FindFlight(auxiliary ? auxiliaryRunwayOwner : runwayOwner);

        public static bool CanTransition(FlightState from, FlightState to) => from switch
        {
            FlightState.Approaching => to == FlightState.Holding || to == FlightState.Diverted,
            FlightState.Holding => to == FlightState.LandingQueued || to == FlightState.Diverted,
            FlightState.LandingQueued => to == FlightState.Landing || to == FlightState.PadLanding || to == FlightState.Holding || to == FlightState.Diverted,
            FlightState.Landing => to == FlightState.RunwayExit,
            FlightState.RunwayExit => to == FlightState.TaxiIn,
            FlightState.TaxiIn => to == FlightState.AtGate || to == FlightState.Waiting,
            FlightState.AtGate => to == FlightState.Servicing,
            FlightState.Servicing => to == FlightState.Ready,
            FlightState.Ready => to == FlightState.TaxiOut || to == FlightState.PadTakeoff,
            FlightState.PadLanding => to == FlightState.AtGate,
            FlightState.PadTakeoff => to == FlightState.Departed,
            FlightState.TaxiOut => to == FlightState.TakeoffQueued || to == FlightState.Waiting,
            FlightState.TakeoffQueued => to == FlightState.TakingOff,
            FlightState.TakingOff => to == FlightState.Departed,
            FlightState.Waiting => to == FlightState.TaxiIn || to == FlightState.TaxiOut ||
                to == FlightState.AtGate || to == FlightState.TakeoffQueued,
            _ => false
        };

        private void IndexGates()
        {
            Array.Clear(gatesByNode, 0, gatesByNode.Length);
            foreach (var gate in Data.gates) gatesByNode[gate.node] = gate;
        }

        private void Flood(int origin, bool reverse, bool[] reached)
        {
            Array.Clear(reached, 0, reached.Length);
            connectivityFrontier.Clear();
            reached[origin] = true;
            connectivityFrontier.Enqueue(origin);
            while (connectivityFrontier.Count > 0)
            {
                int node = connectivityFrontier.Dequeue();
                if (adjacent[node] == null || (node != origin && (RunwayNode(node) || GateAt(node) != null))) continue;
                foreach (var edge in adjacent[node])
                {
                    bool forward = (edge.a == node) != reverse;
                    if (forward ? edge.direction == 2 : edge.direction == 1) continue;
                    int next = edge.a == node ? edge.b : edge.a;
                    if (reached[next]) continue;
                    reached[next] = true;
                    connectivityFrontier.Enqueue(next);
                }
            }
        }

        private bool AvailableNode(int node, int owner) =>
            (owner != 0 && nodeOwners[node] == owner) || (nodeOwners[node] == 0 && nodeClearUntil[node] <= Data.time);

        private bool AvailableLeg(int from, int to, int owner)
        {
            int key = EdgeKey(from, to);
            return edges.ContainsKey(key) && AvailableNode(to, owner) &&
                (!edgeOwners.TryGetValue(key, out var current) || current == owner) &&
                ClearanceBlocker(from, to, owner) == 0;
        }

        private int ClearanceBlocker(int from, int to, int requester)
        {
            int ahead = to + (to - from);
            if (!ValidNode(ahead) || GridDistance(to, ahead) != 1) return 0;
            int owner = nodeOwners[ahead];
            if (owner == 0 || owner == requester || !active.TryGetValue(owner, out var leader) || leader.OnRunway)
                return 0;
            var follower = FindFlight(requester);
            if (!leader.medium && (follower == null || !follower.medium)) return 0;
            // A large aircraft needs extra clearance behind a stopped aircraft in the same lane.
            if (leader.node != ahead || leader.next < 0) return owner;
            bool movingStraightAway = leader.next - ahead == to - from;
            float clearProgress = movingStraightAway ? .33f : .8f;
            return leader.progress >= clearProgress ? 0 : owner;
        }

        private float PredictedWait(int owner, int requester)
        {
            if (owner == 0 || owner == requester || !active.TryGetValue(owner, out var flight)) return 0;
            if (flight.state == FlightState.Landing)
                return Math.Max(0, flight.RunwayTime - flight.age) + TaxiLength(flight.node, flight.next) / flight.TaxiSpeed;
            if (flight.next >= 0) return (1f - flight.progress) * TaxiLength(flight.node, flight.next) / flight.TaxiSpeed + flight.ClearanceDistance / flight.TaxiSpeed;
            if (flight.state == FlightState.Servicing)
                return Math.Min(7f, Math.Max(0, ServiceDuration(flight) - flight.age));
            return flight.state == FlightState.Waiting ? Math.Min(8f, 2f + flight.waiting * .6f) : 3f;
        }

        private void LeaveNode(Flight flight)
        {
            if (flight.node < 0 || nodeOwners[flight.node] != flight.id) return;
            nodeOwners[flight.node] = 0;
            flight.tailNodePlusOne = flight.node + 1;
            flight.tailUntil = Data.time + flight.ClearanceDistance / flight.TaxiSpeed;
            nodeClearUntil[flight.node] = flight.tailUntil;
        }

        private bool CanLand(Flight flight)
        {
            if (flight.route.Count < (flight.medium ? 2 : 1) || !AvailableNode(Exit, flight.id) ||
                !AvailableLeg(Exit, flight.route[0], flight.id)) return false;
            return !flight.medium || AvailableLeg(flight.route[0], flight.route[1], flight.id);
        }

        private void ReserveLanding(Flight flight)
        {
            flight.node = Exit;
            nodeOwners[Exit] = flight.id;
            SetLegReservation(flight, flight.route[0]);
            if (!flight.medium) return;
            int buffer = flight.route[1];
            flight.bufferNodePlusOne = buffer + 1;
            nodeOwners[buffer] = flight.id;
            edgeOwners.Add(EdgeKey(flight.next, buffer), flight.id);
        }

        private void SetLegReservation(Flight flight, int next)
        {
            flight.next = next;
            flight.progress = 0;
            nodeOwners[next] = flight.id;
            edgeOwners[EdgeKey(flight.node, next)] = flight.id;
            if (flight.bufferNodePlusOne == next + 1) flight.bufferNodePlusOne = 0;
        }

        private void ReleaseUnusedExitBuffer(Flight flight, int from)
        {
            if (flight.bufferNodePlusOne == 0) return;
            int buffer = flight.bufferNodePlusOne - 1;
            if (nodeOwners[buffer] == flight.id) nodeOwners[buffer] = 0;
            int edge = EdgeKey(from, buffer);
            if (edgeOwners.TryGetValue(edge, out var owner) && owner == flight.id) edgeOwners.Remove(edge);
            flight.bufferNodePlusOne = 0;
            flight.routeRevision = -1;
        }

        private void ReleaseRunway(Flight flight)
        {
            if (flight.auxiliaryDeparture)
            {
                if (auxiliaryRunwayOwner != flight.id) throw new InvalidOperationException("Runway 27L release without ownership.");
                auxiliaryRunwayOwner = 0;
                Data.auxiliaryRunwayAvailableAt = Data.time + RunwaySeparation;
                return;
            }
            if (runwayOwner != flight.id) throw new InvalidOperationException("Runway release without ownership.");
            runwayOwner = 0;
            if (flight.state != FlightState.RunwayExit) Data.runwayAvailableAt = Data.time + RunwaySeparation;
        }

        private void ReplanGround(Flight flight, int goal)
        {
            flight.routeRevision = LayoutRevision;
            flight.replanAt = Data.time + RerouteInterval;
            if (FindRoute(flight.node, goal, flight.id, true, alternateRoute) ||
                (flight.route.Count == 0 && FindRoute(flight.node, goal, flight.id, false, alternateRoute)))
            {
                flight.route.Clear();
                flight.route.AddRange(alternateRoute);
            }
        }

        public string DeadlockDetail { get; private set; } = "";

        // Metrics are deliberately per runtime session; loading a game starts a new measurement.
        public TrafficReading ReadTraffic() =>
            new TrafficReading(Data.time, Data.flightsHandled, GroundLegs, RouteSearches, BlockedAircraftSeconds, RunwayBusySeconds);
    }

    public readonly struct TrafficReading
    {
        public readonly float Time, BlockedSeconds, RunwaySeconds;
        public readonly int Flights, Legs, Searches;

        public TrafficReading(float time, int flights, int legs, int searches, float blockedSeconds, float runwaySeconds)
        {
            Time = time;
            Flights = flights;
            Legs = legs;
            Searches = searches;
            BlockedSeconds = blockedSeconds;
            RunwaySeconds = runwaySeconds;
        }

        public TrafficReading Since(TrafficReading start) => new TrafficReading(Time - start.Time, Flights - start.Flights,
            Legs - start.Legs, Searches - start.Searches, BlockedSeconds - start.BlockedSeconds, RunwaySeconds - start.RunwaySeconds);
    }

    public sealed class TrafficComparison
    {
        public const float Window = 60f;
        private TrafficReading start;
        public TrafficReading? Baseline { get; private set; }
        public TrafficReading? Comparison { get; private set; }
        public bool Measuring { get; private set; }

        public void Begin(TrafficReading now)
        {
            if (Measuring) return;
            if (Comparison.HasValue) { Baseline = null; Comparison = null; }
            start = now;
            Measuring = true;
        }

        public float Remaining(TrafficReading now) => Measuring ? Math.Max(0f, Window - (now.Time - start.Time)) : 0f;

        public void Observe(TrafficReading now)
        {
            if (!Measuring || Remaining(now) > 0f) return;
            if (Baseline.HasValue) Comparison = now.Since(start);
            else Baseline = now.Since(start);
            Measuring = false;
        }
    }
}
