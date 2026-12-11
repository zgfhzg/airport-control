using System;
using System.Collections.Generic;

namespace AirportFlow
{
    internal enum MissionObjective { None, PromptMediumArrivals, TaxiwayDetour, WestTerminal, AuxiliaryDepartures, SeparateStands }

    internal sealed class AirportMission
    {
        internal const float MediumArrivalLimit = 20f;
        internal const int DetourBudget = 7;
        internal static readonly AirportMission Fukuoka = new AirportMission(
            "Fukuoka Turnaround", AirportSite.Fukuoka, 285f, MissionObjective.None, 0, 1, 12f,
            (0, false), (23, true), (52, false), (69, true), (132, false), (191, true));

        internal static readonly AirportMission[] Selectable =
        {
            new AirportMission("Incheon Gate Reserve", AirportSite.Incheon, 315f, MissionObjective.PromptMediumArrivals, 3, 1, 0,
                (0, false), (8, true), (44, false), (66, true), (129, true)),
            new AirportMission("Kansai Taxiway Detour", AirportSite.Kansai, 285f, MissionObjective.TaxiwayDetour, 1, 1, 0,
                (30, false), (60, true), (106, false), (155, true)),
            Fukuoka,
            new AirportMission("Haneda West Terminal", AirportSite.Haneda, 310f, MissionObjective.WestTerminal, 2, 4, 0,
                (0, false), (23, true), (66, false), (117, true), (171, false)),
            new AirportMission("Schiphol Runway Split", AirportSite.Schiphol, 345f, MissionObjective.AuxiliaryDepartures, 4, 8, 0,
                (0, false), (29, true), (58, false), (91, true), (141, false), (193, true)),
            new AirportMission("Heathrow Three Stands", AirportSite.Heathrow, 310f, MissionObjective.SeparateStands, 3, 4, 0,
                (0, false), (29, true), (62, false), (112, true), (165, false))
        };

        internal readonly string Title;
        internal readonly AirportSite Site;
        internal readonly float Deadline, ClearanceGoal;
        internal readonly MissionObjective Objective;
        internal readonly int Target, PresetStage;
        internal readonly (float Time, bool Medium)[] Arrivals;

        internal string ProgressKey => "airport-flow.mission.v1." + WorldAirports.Profile(Site).Code;
        internal bool AllowsTaxiwayWork => Objective == MissionObjective.TaxiwayDetour;
        internal (int A, int B)? WorkZone => AllowsTaxiwayWork ? (AirportModel.Node(13, 7), AirportModel.Node(14, 7)) : null;

        internal string Brief => Objective switch
        {
            MissionObjective.PromptMediumArrivals => "Start landing all 3 medium arrivals within " + MediumArrivalLimit + "s of entering the sector.",
            MissionObjective.TaxiwayDetour => "Use " + DetourBudget + " build points to route around the red closure. The blocked segment stays closed.",
            MissionObjective.WestTerminal => "Send at least 2 departures through west terminal B.",
            MissionObjective.AuxiliaryDepartures => "Send at least 4 departures through runway 36L.",
            MissionObjective.SeparateStands => "Use all 3 starting stands to complete departures.",
            _ => "Bonus: clear each takeoff within " + ClearanceGoal + "s of service."
        };

        internal string ProgressLabel => Objective switch
        {
            MissionObjective.PromptMediumArrivals => "PROMPT MEDIUM",
            MissionObjective.TaxiwayDetour => "DETOUR",
            MissionObjective.WestTerminal => "TERMINAL B",
            MissionObjective.AuxiliaryDepartures => "RWY 36L",
            MissionObjective.SeparateStands => "STANDS USED",
            _ => ""
        };

        internal static AirportMission At(AirportSite site) =>
            Array.Find(Selectable, mission => mission.Site == site);

        private AirportMission(string title, AirportSite site, float deadline, MissionObjective objective, int target, int presetStage,
            float clearanceGoal, params (float Time, bool Medium)[] arrivals)
        {
            Title = title;
            Site = site;
            Deadline = deadline;
            ClearanceGoal = clearanceGoal;
            Objective = objective;
            Target = target;
            PresetStage = presetStage;
            Arrivals = arrivals;
        }
    }

    public sealed partial class AirportModel
    {
        private sealed class MissionProgress
        {
            internal int NextArrival, CompletedObjective;
            internal readonly HashSet<int> ServedStands = new HashSet<int>();
            internal float SlowestClearance;
            internal readonly float[] Wait = new float[(int)Bottleneck.Holding + 1];
            internal readonly Dictionary<int, float> TaxiwayWait = new Dictionary<int, float>();
        }

        private MissionProgress missionProgress;
        internal AirportMission Mission { get; private set; }
        internal bool MissionFinished => Mission != null &&
            (Ended || Data.time >= Mission.Deadline || Data.flightsHandled + Data.diversions >= Mission.Arrivals.Length);
        internal bool MissionCleared => MissionFinished && !Ended && Data.flightsHandled == Mission.Arrivals.Length &&
            MissionObjectiveProgress >= Mission.Target;
        internal bool TaxiwayToolsAvailable => WorkshopTraffic == null && (Mission == null || Mission.AllowsTaxiwayWork);
        internal bool GateToolsAvailable => Mission == null && WorkshopTraffic == null;
        internal int MissionObjectiveProgress => Mission.Objective == MissionObjective.TaxiwayDetour
            ? (ConnectedStageGates() == Data.gates.Count ? 1 : 0) : missionProgress.CompletedObjective;
        internal float MissionClearanceDelay => missionProgress.SlowestClearance;

        internal static AirportModel StartMission(AirportMission mission)
        {
            var data = NewStageAirport(42, mission.Site, mission.PresetStage);
            data.campaignStage = 0;
            data.geographicMap = true;
            data.difficulty = AirportDifficulty.Standard;
            if (mission.WorkZone is { } work)
            {
                int closed = EdgeKey(work.A, work.B);
                data.taxiways.RemoveAll(edge => edge.Key == closed);
                data.budget = AirportMission.DetourBudget;
            }
            var airport = new AirportModel(data)
            {
                Mission = mission,
                missionProgress = new MissionProgress()
            };
            airport.AdvanceMissionDemand();
            return airport;
        }

        private bool MissionBlocksTaxiway(int key) =>
            Mission?.WorkZone is { } work && key == EdgeKey(work.A, work.B);

        private void RecordMissionDeparture(Flight flight)
        {
            bool counts = Mission.Objective switch
            {
                MissionObjective.PromptMediumArrivals => flight.medium && flight.FuelCapacity - flight.fuel <= AirportMission.MediumArrivalLimit,
                MissionObjective.WestTerminal => GateTerminal(FindGate(flight.gate)) == 'B',
                MissionObjective.AuxiliaryDepartures => flight.auxiliaryDeparture,
                MissionObjective.SeparateStands => missionProgress.ServedStands.Add(flight.gate),
                _ => false
            };
            if (counts) missionProgress.CompletedObjective++;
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
