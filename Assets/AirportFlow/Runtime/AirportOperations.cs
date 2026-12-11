using System;
using System.Collections.Generic;

namespace AirportFlow
{
    internal enum GateAssignmentBlock { None, Unavailable, WaitForHolding, InUse, TooSmall, WrongStandType, Disconnected }
    public sealed partial class AirportModel
    {
        private static readonly RewardOption[,] rewardRotation =
        {
            {RewardOption.Gates, RewardOption.Taxiways, RewardOption.Service},
            {RewardOption.Holding, RewardOption.Runway, RewardOption.Taxiways},
            {RewardOption.Gates, RewardOption.Runway, RewardOption.Service},
            {RewardOption.Holding, RewardOption.Taxiways, RewardOption.Service}
        };
        private static readonly string[] remedies =
        {
            "Clear traffic sooner and keep routes connected.",
            "Compatible gates ran out. Protect medium stands or shorten gate turnaround.",
            "Runway queues built up. Try a balanced policy or reduce runway separation.",
            "Aircraft spent too long on the ground. Shorten gate routes or build a one-way bypass.",
            "Approaches backed up. Add a holding slot or clear departures to free capacity."
        };
        private readonly float[] strain = new float[5];
        private readonly List<Flight> pendingArrivals = new List<Flight>(12);
        private readonly List<(Gate gate, float cost)> availableGates = new List<(Gate, float)>(12);
        private readonly RewardOption[] offers = new RewardOption[3];

        public bool AutomationUnlocked => Mission == null && (WorkshopTraffic != null || Data.campaignStage >= 2 || Data.flightsHandled >= AirportBalance.FirstAutomationFlight);
        public int HoldingCapacity => AirportBalance.InitialHoldingSlots + Data.holdingUpgrades;
        public float RunwaySeparation => AirportBalance.BaseRunwaySeparation - Data.runwayUpgrades * AirportBalance.RunwayUpgradeStep + WeatherSpacing;
        public int HoldingCount { get; private set; }
        public bool RunwayExitBlocked => GroundAircraftAt(Exit) || GroundAircraftAt(Node(X(Exit), Y(Exit) - 1));
        public Bottleneck CurrentBottleneck { get; private set; }
        public bool ArrivalWave => Data.waveRemaining > 0 || (Data.nextWaveAt > 0 && Data.nextWaveAt - Data.time <= 14f);
        public string EndReason
        {
            get
            {
                var cause = Bottleneck.None;
                float highest = 0;
                for (int i = 1; i < remedies.Length; i++)
                {
                    var candidate = (Bottleneck)i;
                    float loss = CauseLoss(candidate);
                    if (loss <= highest) continue;
                    highest = loss;
                    cause = candidate;
                }
                return remedies[(int)cause];
            }
        }

        public bool SetAutomation(bool enabled)
        {
            if (Ended || (enabled && !AutomationUnlocked)) return false;
            Data.automatic = enabled;
            nextInspection = 0;
            return true;
        }

        private void AdvanceDemand()
        {
            if (Data.nextWaveAt <= 0)
                Data.nextWaveAt = Math.Max(AirportBalance.FirstWave, Data.time + 20f);
            if (Data.stage != AirportStage.Local && Data.waveRemaining == 0 && Data.time >= Data.nextWaveAt)
            {
                Data.waveRemaining = Data.stage == AirportStage.Hub ? 3 : 2;
                Data.nextWaveAt += AirportBalance.WaveInterval;
                Data.nextSpawn = Math.Min(Data.nextSpawn, Data.time);
                Emit("Arrival wave entering the sector.");
            }
            if (Data.time < Data.nextSpawn) return;
            bool wave = Data.waveRemaining > 0;
            bool medium = Data.stage != AirportStage.Local && ((wave && Data.waveRemaining > 1) || Random() < LiveContent.mediumRates[(int)Data.stage]);
            bool large = false;
            if (Data.stage >= AirportStage.International && Data.rating >= 68 && !wave)
            {
                foreach (var gate in Data.gates)
                {
                    if (!gate.large || gate.owner != 0 || !GateConnected(gate)) continue;
                    // Building a capable stand opts into heavy traffic, but it cannot saturate the approach pattern.
                    bool heavyInAir = Data.flights.Exists(flight => flight.large && flight.InAir);
                    if (!heavyInAir) large = Random() < .27f;
                    break;
                }
            }
            Spawn(medium, large: large);
            if (wave) Data.waveRemaining--;
            Data.nextSpawn = Data.time + (Data.waveRemaining > 0 ? AirportBalance.WaveSpacing :
                (StageFlightInterval + (Random() - .5f) * 5f) * AirportBalance.Difficulty(Data.difficulty).ArrivalSpacing);
        }

        private void AdmitApproaches()
        {
            HoldingCount = 0;
            foreach (var flight in Data.flights)
                if (!flight.helicopter && (flight.state == FlightState.Holding || flight.state == FlightState.LandingQueued)) HoldingCount++;
            foreach (var flight in Data.flights)
            {
                if (!flight.OutsideHolding || (!flight.helicopter && HoldingCount >= HoldingCapacity)) continue;
                flight.holdingEnteredAt = Data.time;
                flight.approachAgeAtHolding = flight.age;
                Transition(flight, FlightState.Holding);
                if (!flight.helicopter) HoldingCount++;
            }
        }

        private static int CompareArrivals(Flight a, Flight b)
        {
            int urgent = (a.fuel - (a.priorityRequest ? 25f : 0f)).CompareTo(b.fuel - (b.priorityRequest ? 25f : 0f));
            return urgent == 0 ? a.id.CompareTo(b.id) : urgent;
        }

        private void DispatchAutomatically()
        {
            foreach (var flight in Data.flights)
                if (flight.state == FlightState.Ready) Depart(flight.id);

            pendingArrivals.Clear();
            int mediumWaiting = 0;
            foreach (var flight in Data.flights)
            {
                if (flight.state == FlightState.Holding && Data.time >= flight.autoReassignAt) pendingArrivals.Add(flight);
                if (flight.medium && (flight.state == FlightState.Holding || flight.state == FlightState.Approaching))
                    mediumWaiting++;
            }
            pendingArrivals.Sort(CompareArrivals);
            foreach (var flight in pendingArrivals)
            {
                var gate = PickGate(flight, mediumWaiting);
                if (gate != null && Assign(flight.id, gate.id) && flight.medium) mediumWaiting--;
            }
        }

        private static bool Compatible(Flight flight, Gate gate) =>
            flight.helicopter == gate.helipad && (!flight.medium || gate.medium) && (!flight.large || gate.large);

        public bool CanAssign(Flight flight, Gate gate) => AssignmentBlock(flight, gate) == GateAssignmentBlock.None;

        internal GateAssignmentBlock AssignmentBlock(Flight flight, Gate gate)
        {
            if (flight == null || gate == null) return GateAssignmentBlock.Unavailable;
            if (flight.state != FlightState.Holding) return GateAssignmentBlock.WaitForHolding;
            if (flight.helicopter != gate.helipad) return GateAssignmentBlock.WrongStandType;
            if (gate.owner != 0) return GateAssignmentBlock.InUse;
            if (!Compatible(flight, gate)) return GateAssignmentBlock.TooSmall;
            return GateConnected(gate) ? GateAssignmentBlock.None : GateAssignmentBlock.Disconnected;
        }

        private Gate PickGate(Flight flight, int mediumWaiting)
        {
            if (flight.helicopter)
                return Data.gates.Find(gate => gate.helipad && gate.owner == 0);

            bool protect = Data.gatePolicy == GatePolicy.ProtectMedium && !flight.medium;
            int freeMedium = 0;
            availableGates.Clear();
            foreach (var gate in Data.gates)
            {
                if (gate.owner != 0 || !Compatible(flight, gate) ||
                    !FindRoute(Exit, gate.node, flight.id, false, scratchRoute)) continue;
                float arrival = distance[gate.node];
                if (!FindDepartureRoute(gate.node, flight.id, scratchRoute, out _, out float departure)) continue;
                float cost = (arrival + departure) / flight.TaxiSpeed;
                availableGates.Add((gate, cost));
                if (gate.medium) freeMedium++;
            }
            float best = float.PositiveInfinity;
            Gate winner = null;
            foreach (var candidate in availableGates)
            {
                var gate = candidate.gate;
                if (protect && gate.medium && freeMedium <= Math.Max(1, mediumWaiting) &&
                    (mediumWaiting > 0 || flight.fuel > 22f)) continue;
                // Penalize using a medium stand for a small plane, even when several such stands are open.
                float cost = candidate.cost + (protect && gate.medium ? 16f : 0f) + (gate.large && !flight.large ? 22f : 0f);
                if (cost >= best) continue;
                best = cost;
                winner = gate;
            }
            return winner;
        }

        private bool HasFreeCompatibleGate(Flight flight)
        {
            foreach (var gate in Data.gates)
                if (gate.owner == 0 && Compatible(flight, gate) && GateConnected(gate)) return true;
            return false;
        }

        private bool GroundAircraftAt(int node)
        {
            int owner = nodeOwners[node];
            return owner != 0 && active.TryGetValue(owner, out var flight) && !flight.OnRunway;
        }

        private Bottleneck DiversionCause(Flight flight)
        {
            if (flight.helicopter) return Bottleneck.Gates;
            if (flight.state == FlightState.LandingQueued)
                return ExitBlockedFor(flight) ? Bottleneck.Taxiways : Bottleneck.Runway;
            if (flight.OutsideHolding) return Bottleneck.Holding;
            return HasFreeCompatibleGate(flight) ? Bottleneck.Holding : Bottleneck.Gates;
        }

        private bool ExitBlockedFor(Flight flight) => RunwayExitBlocked ||
            (flight.medium && flight.route.Count > 1 && GroundAircraftAt(flight.route[1]));

        private void SampleBottlenecks()
        {
            Array.Clear(strain, 0, strain.Length);
            bool freeGate = false, freeMediumGate = false, freeLargeGate = false, freePad = false;
            foreach (var gate in Data.gates)
            {
                if (gate.owner != 0 || !GateConnected(gate)) continue;
                if (gate.helipad)
                {
                    freePad = true;
                    continue;
                }
                freeGate = true;
                if (gate.medium) freeMediumGate = true;
                if (gate.large) freeLargeGate = true;
            }
            foreach (var flight in Data.flights)
            {
                if (!flight.helicopter && (flight.state == FlightState.LandingQueued || flight.state == FlightState.TakeoffQueued))
                {
                    if (flight.age >= 10f)
                    {
                        var cause = flight.state == FlightState.LandingQueued && ExitBlockedFor(flight) ? Bottleneck.Taxiways : Bottleneck.Runway;
                        strain[(int)cause] += .65f;
                    }
                }
                if (flight.state == FlightState.Waiting)
                {
                    if (flight.waiting >= 3f) strain[(int)Bottleneck.Taxiways] += .75f;
                }
                else if ((flight.state == FlightState.TaxiIn || flight.state == FlightState.TaxiOut) && flight.taxiSeconds > 23f)
                    strain[(int)Bottleneck.Taxiways] += .45f;

                if (flight.state == FlightState.Holding && flight.age >= 8f && !(flight.helicopter ? freePad : flight.large ? freeLargeGate : flight.medium ? freeMediumGate : freeGate))
                    strain[(int)Bottleneck.Gates] += .65f;
                else if (flight.state == FlightState.Ready && flight.age >= 35f)
                    strain[(int)Bottleneck.Gates] += .6f;
                else if (flight.OutsideHolding)
                    strain[(int)Bottleneck.Holding] += 1f;
            }
            if (Deadlock.Count > 0) strain[(int)Bottleneck.Taxiways] += 1.5f;
            if (HasDisconnectedTraffic) strain[(int)Bottleneck.Taxiways] += 1f;

            CurrentBottleneck = Bottleneck.None;
            for (int i = 1; i < strain.Length; i++)
                if (strain[i] > strain[(int)CurrentBottleneck]) CurrentBottleneck = (Bottleneck)i;
        }

        private void ApplyOperatingStress(float dt)
        {
            // Several sustained problems can coexist, but a brief queue never costs rating.
            ApplyStress(Bottleneck.Gates, ref Data.gateStress, dt, AirportBalance.GateStressLoss);
            ApplyStress(Bottleneck.Runway, ref Data.runwayStress, dt, AirportBalance.RunwayStressLoss);
            ApplyStress(Bottleneck.Taxiways, ref Data.taxiStress, dt, AirportBalance.TaxiStressLoss);
            ApplyStress(Bottleneck.Holding, ref Data.holdingStress, dt, AirportBalance.HoldingStressLoss);
        }

        private void ApplyStress(Bottleneck cause, ref float duration, float dt, float severity)
        {
            float load = strain[(int)cause];
            duration = load > 0 ? Math.Min(60f, duration + dt) : Math.Max(0, duration - dt * 2f);
            if (load > 0 && duration >= AirportBalance.StressGrace)
                Penalize(cause, Math.Min(2.5f, load) * severity * dt);
        }

        private float CauseLoss(Bottleneck cause) => cause switch
        {
            Bottleneck.Gates => Data.gatePressure,
            Bottleneck.Runway => Data.runwayPressure,
            Bottleneck.Taxiways => Data.trafficPressure,
            Bottleneck.Holding => Data.demandPressure,
            _ => 0
        };

        private void Penalize(Bottleneck cause, float loss)
        {
            Data.rating -= loss;
            switch (cause)
            {
                case Bottleneck.Gates: Data.gatePressure += loss; break;
                case Bottleneck.Runway: Data.runwayPressure += loss; break;
                case Bottleneck.Taxiways: Data.trafficPressure += loss; break;
                case Bottleneck.Holding: Data.demandPressure += loss; break;
            }
        }

        private bool CanOffer(RewardOption option) => option switch
        {
            RewardOption.Holding => Data.holdingUpgrades < AirportBalance.MaxHoldingUpgrades,
            RewardOption.Runway => Data.runwayUpgrades < AirportBalance.MaxRunwayUpgrades,
            RewardOption.Service => Data.serviceUpgrades < AirportBalance.MaxServiceUpgrades && Data.serviceFactor > .52f,
            _ => true
        };

        public IReadOnlyList<RewardOption> RewardChoices()
        {
            int round = Math.Max(0, Data.flightsHandled / AirportBalance.RewardInterval - 1);
            int row = round % rewardRotation.GetLength(0);
            int count = 0;
            for (int i = 0; i < offers.Length; i++)
            {
                var option = rewardRotation[row, i];
                if (CanOffer(option)) offers[count++] = option;
            }
            for (int i = 0; count < offers.Length && i <= (int)RewardOption.Runway; i++)
            {
                var option = (RewardOption)i;
                if (CanOffer(option) && Array.IndexOf(offers, option, 0, count) < 0) offers[count++] = option;
            }
            return new ArraySegment<RewardOption>(offers, 0, count);
        }

        public bool ClaimReward(RewardOption option)
        {
            if (Ended || !Data.reward) return false;
            var choices = RewardChoices();
            bool offered = false;
            for (int i = 0; i < choices.Count; i++) if (choices[i] == option) offered = true;
            if (!offered) return false;
            switch (option)
            {
                case RewardOption.Gates: Data.gateCredits += AirportBalance.AirportGateCredits; break;
                case RewardOption.Taxiways: Data.budget += AirportBalance.TaxiwayGrant; break;
                case RewardOption.Service: Data.serviceFactor *= AirportBalance.ServiceUpgradeFactor; Data.serviceUpgrades++; break;
                case RewardOption.Holding: Data.holdingUpgrades++; break;
                case RewardOption.Runway: Data.runwayUpgrades++; break;
            }
            Data.reward = false;
            Cue?.Invoke(AirportCue.Reward);
            return true;
        }
    }
}
