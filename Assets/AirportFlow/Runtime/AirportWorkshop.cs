using System;

namespace AirportFlow
{
    internal enum WorkshopPage { None, Airports, Create, Schedules }

    [Serializable]
    internal sealed class AirportBlueprint
    {
        internal const int SlotCount = 3, NameLimit = 24;
        public int version = 1;
        public string name;
        public AirportData layout;
        public WorkshopResult[] previousRuns = new WorkshopResult[WorkshopSchedule.All.Length];

        internal static string NameOrDefault(string name, int slot)
        {
            string cleaned = name?.Trim() ?? "";
            return cleaned.Length == 0 ? "My Airport " + (slot + 1) :
                cleaned.Length <= NameLimit ? cleaned : cleaned.Substring(0, NameLimit);
        }

        internal bool IsValid()
        {
            if (version != 1 || string.IsNullOrWhiteSpace(name) || name.Length > NameLimit ||
                !AirportModel.IsValidSave(layout) || (layout.site != AirportSite.Flat && layout.site != AirportSite.Kansai) ||
                layout.campaignStage != 0 || layout.auxiliaryRunway || layout.flights.Count != 0 ||
                layout.gates.Exists(gate => gate.owner != 0) ||
                previousRuns == null || previousRuns.Length != WorkshopSchedule.All.Length) return false;
            foreach (var run in previousRuns)
                if (run == null || !run.IsValid()) return false;
            return true;
        }

        internal AirportBlueprint WithLayout(AirportData updated) =>
            new AirportBlueprint { name = name, layout = updated, previousRuns = previousRuns };

        internal AirportBlueprint WithResult(int index, WorkshopResult result)
        {
            var runs = (WorkshopResult[])previousRuns.Clone();
            runs[index] = result;
            return new AirportBlueprint { name = name, layout = layout, previousRuns = runs };
        }

        internal void InitializeResults()
        {
            for (int i = 0; i < previousRuns.Length; i++) previousRuns[i] = new WorkshopResult();
        }
    }

    [Serializable]
    internal sealed class WorkshopResult
    {
        public bool recorded;
        public int departures, diversions;
        public float taxiWait;

        internal bool IsValid() => departures >= 0 && diversions >= 0 && taxiWait >= 0 && !float.IsInfinity(taxiWait);
    }

    internal sealed class WorkshopSchedule
    {
        internal const float Duration = 300;
        internal static readonly WorkshopSchedule[] All =
        {
            new WorkshopSchedule("SMALL AIRCRAFT", (0, false), (31, false), (64, false), (98, false),
                (132, false), (169, false), (205, false), (228, false)),
            new WorkshopSchedule("MIXED FLEET", (0, false), (30, true), (64, false), (96, true),
                (130, false), (155, true), (187, false), (214, true)),
            new WorkshopSchedule("ARRIVAL PEAK", (0, false), (13, true), (25, false), (48, false),
                (99, true), (107, false), (121, true), (173, false), (197, true), (213, false))
        };

        internal readonly string Title;
        internal readonly (float Time, bool Medium)[] Arrivals;

        private WorkshopSchedule(string title, params (float Time, bool Medium)[] arrivals)
        {
            Title = title;
            Arrivals = arrivals;
        }
    }

    public sealed partial class AirportModel
    {
        internal bool WorkshopDesign { get; private set; }
        internal WorkshopSchedule WorkshopTraffic { get; private set; }
        internal bool IsWorkshop => WorkshopDesign || WorkshopTraffic != null;
        internal bool WorkshopTrialFinished => WorkshopTraffic != null && (Ended || Data.time >= WorkshopSchedule.Duration);
        internal bool WorkshopReady => WorkshopDesign && ConnectedStageGates() == Data.gates.Count &&
            Data.gates.Exists(gate => gate.medium);

        private int nextWorkshopArrival;

        internal static AirportData NewWorkshopLayout(AirportSite site)
        {
            if (site != AirportSite.Flat && site != AirportSite.Kansai) throw new ArgumentOutOfRangeException(nameof(site));
            var data = NewAirport(42, site, AirportDifficulty.Standard);
            data.budget = 0;
            return data;
        }

        internal static AirportModel OpenWorkshopLayout(AirportData layout, int credits = 0)
        {
            var copy = CopyWorkshopLayout(layout);
            copy.budget = credits;
            return new AirportModel(copy) { WorkshopDesign = true };
        }

        internal void RestoreWorkshopLayout(AirportData layout, int credits)
        {
            var copy = CopyWorkshopLayout(layout);
            Data.taxiways = copy.taxiways;
            Data.gates = copy.gates;
            Data.extraTerminals = copy.extraTerminals;
            Data.budget = credits;
            IndexLayout();
        }

        internal static AirportModel StartWorkshopTrial(AirportModel design, WorkshopSchedule schedule)
        {
            if (!design.WorkshopReady) return null;
            var trial = new AirportModel(design.SnapshotWorkshopLayout()) { WorkshopTraffic = schedule };
            trial.Data.automatic = true;
            trial.AdvanceWorkshopDemand();
            return trial;
        }

        internal AirportData SnapshotWorkshopLayout() => CopyWorkshopLayout(Data);

        private static AirportData CopyWorkshopLayout(AirportData layout)
        {
            var copy = new AirportData
            {
                site = layout.site, random = 42, budget = 0, extraTerminals = layout.extraTerminals,
                stage = AirportStage.International, policy = layout.policy, gatePolicy = layout.gatePolicy
            };
            foreach (var edge in layout.taxiways)
                copy.taxiways.Add(new Taxiway { a = edge.a, b = edge.b, direction = edge.direction });
            foreach (var gate in layout.gates)
                copy.gates.Add(new Gate { id = gate.id, node = gate.node, medium = gate.medium, large = gate.large });
            return copy;
        }

        private void AdvanceWorkshopDemand()
        {
            while (nextWorkshopArrival < WorkshopTraffic.Arrivals.Length)
            {
                var flight = WorkshopTraffic.Arrivals[nextWorkshopArrival];
                if (Data.time + .001f < flight.Time) break;
                Spawn(flight.Medium, holding: flight.Time == 0);
                nextWorkshopArrival++;
            }
        }

        internal WorkshopResult ReadWorkshopResult() => new WorkshopResult
        {
            recorded = WorkshopTrialFinished && !Ended,
            departures = Data.flightsHandled,
            diversions = Data.diversions,
            taxiWait = BlockedAircraftSeconds
        };

        internal bool RemoveWorkshopGate(int id)
        {
            var gate = FindGate(id);
            if (!WorkshopDesign || gate == null || Data.gates.Count <= 2) return false;
            Data.gates.Remove(gate);
            for (int i = 0; i < Data.gates.Count; i++) Data.gates[i].id = i + 1;
            IndexLayout();
            Emit("Stand removed.");
            return true;
        }
    }
}
