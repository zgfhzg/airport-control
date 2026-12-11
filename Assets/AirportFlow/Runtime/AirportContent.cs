using System;

namespace AirportFlow
{
    public enum AirportSite
    {
        Flat = 0, Island = 1, Mountain = 2, City = 3, Snow = 4, Desert = 5,
        Incheon = 6, Kansai = 7, Fukuoka = 8, Haneda = 9, Schiphol = 10, Heathrow = 11,
        SanFrancisco = 12, HongKong = 13, CharlesDeGaulle = 14
    }
    public enum AirportStage { Local, Regional, International, Hub }
    public enum AirportEvent { None, Rain, Fog, Inspection, PriorityArrival, DemandSurge, ServiceDelay }

    internal static class AirportContent
    {
        internal const float WarningSeconds = 28f;
        // Standalone hub stages start with a fixed apron instead of a layout expanded over seven stages.
        internal const float CampaignHubArrivalBuffer = 7f;
        internal const float RainSeparation = .6f, FogSeparation = 1f, ServiceDelayFactor = 1.25f, InspectionSeconds = 5f;
        // Each entry describes when that stage opens. The last entry continues as endless operations.
        internal static readonly (AirportStage Tier, int Flights, float Rating, int Gates, float Demand)[] Stages =
        {
            (AirportStage.Local,          0,  0, 0, 0f),
            (AirportStage.Regional,       3, 72, 2, 0f),
            (AirportStage.Regional,       7,  0, 0, .5f),
            (AirportStage.International, 13, 76, 3, 0f),
            (AirportStage.International, 18,  0, 0, .11f),
            (AirportStage.International, 23,  0, 0, .22f),
            (AirportStage.Hub,           27, 79, 4, .30f),
            (AirportStage.Hub,           34,  0, 0, .48f),
            (AirportStage.Hub,           42,  0, 0, .65f),
            (AirportStage.Hub,           51,  0, 0, .82f),
            (AirportStage.Hub,           61,  0, 0, 1f)
        };

        internal static string SiteHint(AirportSite site) => site switch
        {
            AirportSite.Island => "Narrow shoreline. Keep the central apron connected.",
            AirportSite.Mountain => "Rock blocks the southern center. Leave room around the ridge.",
            AirportSite.City => "A shallow apron puts extra pressure on junctions.",
            AirportSite.Snow => "Longer weather windows. Protect runway throughput.",
            AirportSite.Desert => "South stands add taxi distance. Plan early clearances.",
            _ => WorldAirports.Profile(site).Hint ?? "Open ground for parallel taxiways and spare stands."
        };

        internal static bool SiteAllows(AirportSite site, int x, int y)
        {
            switch (site)
            {
                case AirportSite.Island: return y >= 7 || (x >= 8 && x <= 17 && y >= 4);
                case AirportSite.Mountain: return !(x >= 12 && x <= 14 && y <= 5);
                case AirportSite.City: return x >= 5 && x <= 20 && y >= 5 && (y < 9 || x == 5 || x == 20);
                case AirportSite.Snow: return y >= 4 || (x >= 8 && x <= 17);
                case AirportSite.Desert: return x >= 4 && x <= 21;
                default: return WorldAirports.Allows(site, x, y);
            }
        }
    }

    public sealed partial class AirportModel
    {
        internal AirportLiveContent LiveContent { get; set; } = AirportLiveContent.BuiltIn;

        public AirportStage Growth => Data.stage;
        public string SiteDescription => AirportContent.SiteHint(Data.site);

        public bool BuildableTerrain(int node) => InBuildZone(node) && FacilityTerrain(Data, node);

        private static bool FacilityTerrain(AirportData data, int node) =>
            AirportContent.SiteAllows(data.site, X(node), Y(node)) ||
            (data.auxiliaryRunway && X(node) == X(AuxEntry) && Y(node) >= 2 && Y(node) <= 6);

        private bool SiteConnection(int node) => BuildableTerrain(node) || node == Entry || node == Exit ||
            (node == AuxEntry && Data.auxiliaryRunway);

        internal static int StageCount => AirportContent.Stages.Length - 1;
        internal int CampaignGoal => AirportCampaign.FlightGoal(Data.campaignStage);
        internal bool CampaignCleared => Data.campaignStage > 0 && !Ended && Mission == null && Data.flightsHandled >= CampaignGoal;

        private static bool ValidCampaignSave(AirportData data) =>
            data.campaignStage == 0 || (AirportCampaign.IsStage(data.campaignStage) &&
                WorldAirports.Profile(data.site).Code != null && data.difficulty == AirportCampaign.Difficulty(data.campaignStage) &&
                data.stage == AirportContent.Stages[data.campaignStage - 1].Tier);

        internal int StageIndex
        {
            get
            {
                if (Data.campaignStage > 0) return Data.campaignStage - 1;
                for (int i = StageCount; i > 0; i--)
                {
                    var stage = AirportContent.Stages[i];
                    if (stage.Tier == Growth &&
                        (AirportContent.Stages[i - 1].Tier != Growth || Data.flightsHandled >= stage.Flights))
                        return i;
                }
                return 0;
            }
        }

        internal (int Number, AirportStage Tier, int Completed, int Required, float Rating, int Gates)? NextStageGoal
        {
            get
            {
                int current = StageIndex;
                if (current == StageCount) return null;
                int start = AirportContent.Stages[current].Flights;
                var next = AirportContent.Stages[current + 1];
                return (current + 2, next.Tier, Math.Max(0, Data.flightsHandled - start),
                    next.Flights - start, next.Rating, next.Gates);
            }
        }

        internal float StageFlightInterval
        {
            get
            {
                int tier = (int)Growth;
                float interval = LiveContent.flightIntervals[tier];
                float demand = AirportContent.Stages[StageIndex].Demand;
                if (Growth == AirportStage.Hub)
                {
                    float international = LiveContent.flightIntervals[(int)AirportStage.International];
                    float hub = international + (interval - international) * demand;
                    return Data.campaignStage > 0 ? hub + AirportContent.CampaignHubArrivalBuffer : hub;
                }
                return interval + (LiveContent.flightIntervals[tier + 1] - interval) * demand;
            }
        }

        internal int ConnectedStageGates()
        {
            int connected = 0;
            foreach (var gate in Data.gates) if (!gate.helipad && GateConnected(gate)) connected++;
            return connected;
        }

        private void UpdateGrowth()
        {
            if (Data.campaignStage > 0) return;
            var next = NextStageGoal;
            if (!next.HasValue) return;
            var goal = next.Value;
            if (goal.Tier == Growth || goal.Completed < goal.Required || Data.rating < goal.Rating || Data.gates.Count < goal.Gates ||
                ConnectedStageGates() < goal.Gates) return;

            Data.stage = goal.Tier;
            Emit("Airport graduated to " + Data.stage + ".");
            Cue?.Invoke(AirportCue.Expansion);
        }

        public bool EventActive => Data.airportEvent != AirportEvent.None && Data.eventApplied;
        public string EventAdvisory
        {
            get
            {
                if (Data.airportEvent == AirportEvent.None) return "";
                string title = Data.airportEvent switch
                {
                    AirportEvent.ServiceDelay => "SERVICE DELAY",
                    AirportEvent.PriorityArrival => "PRIORITY ARRIVAL",
                    AirportEvent.DemandSurge => "DEMAND SURGE",
                    AirportEvent.Inspection => "RUNWAY INSPECTION",
                    _ => Data.airportEvent.ToString().ToUpperInvariant()
                };
                return title + (EventActive ? " · ACTIVE" :
                    " · " + Math.Max(0, (int)Math.Ceiling(Data.eventAt - Data.time)) + "s");
            }
        }

        private float EventTimeInEffect(AirportEvent incident)
        {
            if (incident == AirportEvent.Inspection) return AirportContent.InspectionSeconds;
            if (incident == AirportEvent.PriorityArrival || incident == AirportEvent.DemandSurge) return 2f;
            return Data.site == AirportSite.Snow && (incident == AirportEvent.Rain || incident == AirportEvent.Fog) ? 36f : 22f;
        }

        private bool EventIsSafe(AirportEvent incident)
        {
            if (Data.rating < 60) return false;
            int unserved = 0;
            foreach (var flight in Data.flights)
            {
                if (flight.InAir) unserved++;
                if (flight.InAir && flight.fuel < 24f) return false;
            }
            if (incident == AirportEvent.Inspection) return !RunwayOccupied && unserved <= 1;
            if (incident == AirportEvent.DemandSurge || incident == AirportEvent.PriorityArrival)
            {
                if (unserved >= HoldingCapacity - 1) return false;
                foreach (var gate in Data.gates) if (gate.owner == 0 && GateConnected(gate)) return true;
                return false;
            }
            return unserved < HoldingCapacity;
        }

        private void AdvanceEvents()
        {
            if (Data.airportEvent != AirportEvent.None && Data.eventApplied)
            {
                if (Data.time < Data.eventAt + EventTimeInEffect(Data.airportEvent)) return;
                Data.airportEvent = AirportEvent.None;
                Data.eventApplied = false;
                Data.nextEventAt = Data.time + LiveContent.eventInterval;
            }
            if (Data.airportEvent == AirportEvent.None)
            {
                if (Data.stage == AirportStage.Local || Data.time < LiveContent.firstEventAt ||
                    Data.time < Data.nextEventAt || Data.rating < 70) return;
                Data.airportEvent = (AirportEvent)(1 + Data.eventIndex % 6);
                Data.eventIndex++;
                Data.eventAt = Data.time + AirportContent.WarningSeconds;
                Emit(EventAdvisory);
                return;
            }
            if (Data.time < Data.eventAt) return;
            if (!EventIsSafe(Data.airportEvent))
            {
                Emit("Advisory cancelled: traffic needs the capacity.");
                Data.airportEvent = AirportEvent.None;
                Data.nextEventAt = Data.time + LiveContent.eventInterval;
                return;
            }
            Data.eventApplied = true;
            if (Data.airportEvent == AirportEvent.DemandSurge)
            {
                Data.waveRemaining = Math.Max(Data.waveRemaining, 2);
                Data.nextSpawn = Math.Min(Data.nextSpawn, Data.time);
            }
            if (Data.airportEvent == AirportEvent.PriorityArrival)
                Spawn(false).priorityRequest = true;
            Emit(EventAdvisory);
        }

        private bool InspectionActive => EventActive && Data.airportEvent == AirportEvent.Inspection;
        private float WeatherSpacing => !EventActive ? 0f :
            Data.airportEvent == AirportEvent.Rain ? AirportContent.RainSeparation :
            Data.airportEvent == AirportEvent.Fog ? AirportContent.FogSeparation : 0f;
        private float NewServiceDuration(Flight flight) => flight.Service * Data.serviceFactor * GateServiceFactor(flight) *
            (EventActive && Data.airportEvent == AirportEvent.ServiceDelay ? AirportContent.ServiceDelayFactor : 1f);

        public float ServiceDuration(Flight flight) => flight.serviceDuration > 0 ? flight.serviceDuration : flight.Service * Data.serviceFactor;
    }
}
