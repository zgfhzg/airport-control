using System;

namespace AirportFlow
{
    public sealed partial class AirportModel
    {
        internal bool AdvancedStandTypes => IsAdvancedCampaign(Data);

        private static bool IsAdvancedCampaign(AirportData data) =>
            data.campaignStage >= AirportCampaign.FirstStage(AirportDifficulty.Expert);

        private static void AddStartingHelipad(AirportData data)
        {
            for (int y = 3; y <= 5; y++)
            {
                for (int x = 9; x <= 18; x++)
                {
                    int node = Node(x, y);
                    if (!FacilityTerrain(data, node) || data.gates.Exists(gate => GridDistance(gate.node, node) < 2) ||
                        data.taxiways.Exists(edge => GridDistance(edge.a, node) < 2 || GridDistance(edge.b, node) < 2)) continue;
                    data.gates.Add(new Gate { id = data.gates.Count + 1, node = node, helipad = true });
                    return;
                }
            }
            throw new InvalidOperationException("Hard stage has no room for its helipad: " + data.site);
        }

        private void AdvanceHelicopterDemand()
        {
            if (!AdvancedStandTypes || Data.time < Data.nextHelicopterAt ||
                !Data.gates.Exists(gate => gate.helipad)) return;
            if (!Data.flights.Exists(flight => flight.helicopter && flight.InAir))
                Spawn(false, helicopter: true);
            Data.nextHelicopterAt = Data.time + (68f - (Data.campaignStage - 8) * 8f);
        }

        private void StartPadLanding(Flight flight)
        {
            var pad = FindGate(flight.gate);
            if (pad == null || pad.owner != flight.id || !pad.helipad || !AvailableNode(pad.node, flight.id)) return;
            flight.node = pad.node;
            nodeOwners[pad.node] = flight.id;
            Transition(flight, FlightState.PadLanding);
            Cue?.Invoke(AirportCue.Clearance);
        }

        private static bool ValidHelicopterState(Flight flight) =>
            !flight.medium && !flight.large && !flight.auxiliaryDeparture && flight.next < 0 &&
            flight.route.Count == 0 && flight.tailNodePlusOne == 0 && flight.bufferNodePlusOne == 0 &&
            (flight.InAir || flight.state == FlightState.PadLanding || flight.state == FlightState.AtGate ||
                flight.state == FlightState.Servicing || flight.state == FlightState.Ready || flight.state == FlightState.PadTakeoff);
    }
}
