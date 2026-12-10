using System;
using System.Collections.Generic;

namespace AirportFlow
{
    internal sealed class AirportMission
    {
        internal static readonly AirportMission Fukuoka = new AirportMission(
            "Fukuoka Turnaround", AirportSite.Fukuoka, 285f, 12f,
            (0, false), (23, true), (52, false), (69, true), (132, false), (191, true));

        internal readonly string Title;
        internal readonly AirportSite Site;
        internal readonly float Deadline, ClearanceGoal;
        internal readonly (float Time, bool Medium)[] Arrivals;

        private AirportMission(string title, AirportSite site, float deadline, float clearanceGoal,
            params (float Time, bool Medium)[] arrivals)
        {
            Title = title;
            Site = site;
            Deadline = deadline;
            ClearanceGoal = clearanceGoal;
            Arrivals = arrivals;
        }
    }

    public sealed partial class AirportModel
    {
        private sealed class MissionProgress
        {
            internal int NextArrival;
            internal float SlowestClearance;
            internal readonly float[] Wait = new float[(int)Bottleneck.Holding + 1];
            internal readonly Dictionary<int, float> TaxiwayWait = new Dictionary<int, float>();
        }

        private MissionProgress missionProgress;
        internal AirportMission Mission { get; private set; }
        internal bool MissionFinished => Mission != null &&
            (Ended || Data.time >= Mission.Deadline || Data.flightsHandled + Data.diversions >= Mission.Arrivals.Length);
        internal bool MissionCleared => MissionFinished && Data.flightsHandled == Mission.Arrivals.Length;
        internal float MissionClearanceDelay => missionProgress.SlowestClearance;

        internal static AirportModel StartMission(AirportMission mission)
        {
            var airport = new AirportModel(NewAirport(42, mission.Site, AirportDifficulty.Standard))
            {
                Mission = mission,
                missionProgress = new MissionProgress()
            };
            airport.AdvanceMissionDemand();
            return airport;
        }

        private void AdvanceMissionDemand()
        {
            while (missionProgress.NextArrival < Mission.Arrivals.Length)
            {
                var arrival = Mission.Arrivals[missionProgress.NextArrival];
                if (Data.time + .001f < arrival.Time) break;
                Spawn(arrival.Medium, holding: arrival.Time == 0);
                missionProgress.NextArrival++;
            }
        }

        internal (int Small, int Medium, float NextIn) MissionForecast(float window = 60f)
        {
            int small = 0, medium = 0, index = missionProgress.NextArrival;
            var arrivals = Mission.Arrivals;
            float next = index < arrivals.Length ? Math.Max(0f, arrivals[index].Time - Data.time) : float.PositiveInfinity;
            for (int i = index; i < arrivals.Length && arrivals[i].Time - Data.time <= window; i++)
            {
                if (arrivals[i].Medium) medium++;
                else small++;
            }
            return (small, medium, next);
        }

        private void RecordMissionWait(float dt)
        {
            foreach (var flight in Data.flights)
            {
                Bottleneck cause = Bottleneck.None;
                if (flight.state == FlightState.Waiting)
                {
                    cause = Bottleneck.Taxiways;
                    if (flight.route.Count > 0)
                    {
                        int edge = EdgeKey(flight.node, flight.route[0]);
                        missionProgress.TaxiwayWait.TryGetValue(edge, out float waited);
                        missionProgress.TaxiwayWait[edge] = waited + dt;
                    }
                }
                else if (flight.state == FlightState.LandingQueued && ExitBlockedFor(flight)) cause = Bottleneck.Taxiways;
                else if (flight.state == FlightState.LandingQueued || flight.state == FlightState.TakeoffQueued) cause = Bottleneck.Runway;
                else if (flight.state == FlightState.Holding && !HasFreeCompatibleGate(flight)) cause = Bottleneck.Gates;
                else if (flight.OutsideHolding) cause = Bottleneck.Holding;
                if (cause != Bottleneck.None) missionProgress.Wait[(int)cause] += dt;
            }
        }

        internal (Bottleneck Cause, float Seconds, Taxiway Hotspot) MissionBottleneck()
        {
            Bottleneck cause = Bottleneck.None;
            float seconds = .5f;
            for (int i = 1; i < missionProgress.Wait.Length; i++)
            {
                float waited = missionProgress.Wait[i];
                if (waited <= seconds) continue;
                cause = (Bottleneck)i;
                seconds = waited;
            }
            Taxiway hotspot = null;
            if (cause == Bottleneck.Taxiways)
            {
                float longest = 0;
                foreach (var entry in missionProgress.TaxiwayWait)
                {
                    if (entry.Value <= longest) continue;
                    hotspot = FindTaxiway(entry.Key);
                    longest = entry.Value;
                }
            }
            return (cause, cause == Bottleneck.None ? 0f : seconds, hotspot);
        }
    }
}
