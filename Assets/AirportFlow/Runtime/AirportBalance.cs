using System;

namespace AirportFlow
{
    public enum AirportDifficulty { Standard = 0, Relaxed = 1, Expert = 2 }
    public enum GatePolicy { ProtectMedium, QuickTurnaround }
    public enum RewardOption { Gates, Taxiways, Service, Holding, Runway }
    public enum Bottleneck { None, Gates, Runway, Taxiways, Holding }

    internal static class AirportBalance
    {
        internal static (float ArrivalSpacing, float HoldingTime, float DiversionLoss) Difficulty(AirportDifficulty mode) => mode switch
        {
            AirportDifficulty.Relaxed => (1.22f, 1.20f, 8f),
            AirportDifficulty.Expert => (.88f, .86f, 14f),
            _ => (1f, 1f, DiversionPenalty)
        };

        internal const int InitialBudget = 24, SmallGateCost = 8, MediumGateCost = 12, LargeGateCost = 18, TaxiwayCost = 1;
        internal const int AirportGateCredits = 2, TaxiwayGrant = 15, FirstAutomationFlight = 1, RewardInterval = 5;
        internal const int SmallReward = 60, MediumReward = 150, LargeReward = 280;
        internal const float SmallService = 15f, MediumService = 30f, LargeService = 44f;
        internal const float ServiceUpgradeFactor = .8f;
        internal const int InitialHoldingSlots = 3, MaxHoldingUpgrades = 3, MaxRunwayUpgrades = 3, MaxServiceUpgrades = 3;
        internal const float OpeningFuel = 95f, ApproachSeconds = 3f, OpeningEnds = 100f;
        internal const float CompletionRatingRecovery = 2f, GateStressLoss = .17f, RunwayStressLoss = .19f;
        internal const float TaxiStressLoss = .22f, HoldingStressLoss = .16f;
        internal const float ReviewInterval = .75f, StressGrace = 12f, DiversionPenalty = 11f;
        internal const float FirstWave = 230f, WaveInterval = 105f, WaveSpacing = 7f;
        internal const float BaseRunwaySeparation = 1.6f, RunwayUpgradeStep = .32f;

    }
}
