using System;
using System.Collections.Generic;

namespace AirportFlow
{
    internal enum AirportFacility { TerminalB, TerminalC, DepartureRunway }

    public sealed partial class AirportModel
    {
        private readonly bool[] reachableToAux = new bool[Nodes];
        private readonly List<int> auxiliaryRoute = new List<int>(Nodes);

        internal bool HasAuxiliaryRunway => Data.auxiliaryRunway;
        internal int TerminalCount => 1 + Data.extraTerminals;
        internal bool AuxiliaryRunwayLinked
        {
            get
            {
                if (!HasAuxiliaryRunway) return false;
                RefreshRunwayConnectivity();
                foreach (var gate in Data.gates)
                    if (reachableFromExit[gate.node] && reachableToAux[gate.node]) return true;
                return false;
            }
        }

        internal bool CanUseAuxiliaryRunway(int gateNode)
        {
            if (!HasAuxiliaryRunway) return false;
            RefreshRunwayConnectivity();
            return reachableToAux[gateNode];
        }

        internal static int FacilityStage(AirportFacility facility) => facility switch
        {
            AirportFacility.TerminalB => 4,
            AirportFacility.TerminalC => 7,
            AirportFacility.DepartureRunway => 8,
            _ => throw new ArgumentOutOfRangeException(nameof(facility))
        };

        internal static int FacilityCost(AirportFacility facility) => facility switch
        {
            AirportFacility.TerminalB => 14,
            AirportFacility.TerminalC => 18,
            AirportFacility.DepartureRunway => 26,
            _ => throw new ArgumentOutOfRangeException(nameof(facility))
        };

        internal bool HasFacility(AirportFacility facility) => facility switch
        {
            AirportFacility.TerminalB => TerminalCount >= 2,
            AirportFacility.TerminalC => TerminalCount >= 3,
            AirportFacility.DepartureRunway => HasAuxiliaryRunway,
            _ => false
        };

        internal bool CanBuildFacility(AirportFacility facility) =>
            !Ended && GateToolsAvailable && !Data.reward && !HasFacility(facility) &&
            (WorkshopDesign ? facility != AirportFacility.DepartureRunway : StageIndex + 1 >= FacilityStage(facility)) &&
            Data.budget >= FacilityCost(facility) && (facility != AirportFacility.TerminalC || TerminalCount >= 2);

        internal bool BuildFacility(AirportFacility facility)
        {
            if (!CanBuildFacility(facility)) return false;
            Data.budget -= FacilityCost(facility);
            if (facility == AirportFacility.DepartureRunway)
            {
                Data.auxiliaryRunway = true;
                Emit("Runway " + SecondaryRunwayLabel + " opened. Connect its taxiway access.");
            }
            else
            {
                Data.extraTerminals++;
                Emit(facility == AirportFacility.TerminalB ? "West terminal B opened." : "East terminal C opened.");
            }
            LayoutRevision++;
            Cue?.Invoke(AirportCue.Expansion);
            return true;
        }

        internal char GateTerminal(Gate gate) =>
            TerminalCount >= 2 && X(gate.node) < 10 ? 'B' :
            TerminalCount >= 3 && X(gate.node) >= 15 ? 'C' : 'A';

        internal string GateLabel(Gate gate) => gate.helipad ? "H1" : GateTerminal(gate).ToString() + gate.id;

        internal string StandLabel(Gate gate) => AdvancedStandTypes && !gate.helipad ? GateLabel(gate) + " · " + gate.TypeCode : GateLabel(gate);

        private float GateServiceFactor(Flight flight)
        {
            var gate = FindGate(flight.gate);
            return !flight.helicopter && gate != null && GateTerminal(gate) != 'A' ? .85f : 1f;
        }

        internal static int DepartureNode(Flight flight) => flight.auxiliaryDeparture ? AuxEntry : Entry;

        private void RefreshRunwayConnectivity()
        {
            if (connectivityRevision == LayoutRevision) return;
            Flood(Exit, false, reachableFromExit);
            Flood(Entry, true, reachableToEntry);
            if (HasAuxiliaryRunway) Flood(AuxEntry, true, reachableToAux);
            connectivityRevision = LayoutRevision;
        }

        private bool FindDepartureRoute(int start, int owner, List<int> result, out bool auxiliary, out float cost,
            int editedEdge = -1, int editedDirection = 0)
        {
            bool primary = FindRoute(start, Entry, owner, false, result, editedEdge, editedDirection);
            cost = primary ? distance[Entry] : float.PositiveInfinity;
            auxiliary = false;
            if (!HasAuxiliaryRunway ||
                !FindRoute(start, AuxEntry, owner, false, auxiliaryRoute, editedEdge, editedDirection))
                return primary;

            float auxDistance = distance[AuxEntry];
            var aircraft = FindFlight(owner);
            float speed = aircraft != null ? aircraft.TaxiSpeed : 1f;
            float primaryWait = runwayOwner == 0 ? Math.Max(0, Data.runwayAvailableAt - Data.time) : 6f;
            float auxWait = auxiliaryRunwayOwner == 0 ? Math.Max(0, Data.auxiliaryRunwayAvailableAt - Data.time) : 6f;
            if (InspectionActive) primaryWait += AirportContent.InspectionSeconds;
            foreach (var flight in Data.flights)
            {
                if (flight.state != FlightState.TakeoffQueued) continue;
                if (flight.auxiliaryDeparture) auxWait += 6f;
                else primaryWait += 6f;
            }
            if (Geography?.RunwaysCross == true) primaryWait = auxWait = primaryWait + auxWait;
            if (primary && cost + primaryWait * speed <= auxDistance + auxWait * speed) return true;

            result.Clear();
            result.AddRange(auxiliaryRoute);
            auxiliary = true;
            cost = auxDistance;
            return true;
        }
    }
}
