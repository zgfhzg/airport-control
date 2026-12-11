using System;

namespace AirportFlow
{
    internal static class AirportCampaign
    {
        internal static readonly AirportDifficulty[] Difficulties =
            { AirportDifficulty.Relaxed, AirportDifficulty.Standard, AirportDifficulty.Expert };

        internal static string ProgressKey(AirportSite site) => "airport-flow.campaign.v2." + WorldAirports.Profile(site).Code;
        internal static string LegacyProgressKey(AirportSite site) => "airport-flow.campaign.v1." + WorldAirports.Profile(site).Code;

        internal static int ClearCount(int stored, int previousDifficulties = 0)
        {
            int previous = Math.Max(0, Math.Min(Difficulties.Length, previousDifficulties));
            int legacyStages = previous == 0 ? 0 : LastStage(Difficulties[previous - 1]);
            return Math.Max(legacyStages, Math.Min(AirportModel.StageCount, stored));
        }

        internal static bool IsUnlocked(int clears, int stage) =>
            IsStage(stage) && stage <= ClearCount(clears) + 1;

        internal static bool IsStage(int stage) => stage >= 1 && stage <= AirportModel.StageCount;

        internal static int LastStage(AirportDifficulty difficulty) => difficulty switch
        {
            AirportDifficulty.Relaxed => 4,
            AirportDifficulty.Standard => 7,
            AirportDifficulty.Expert => AirportModel.StageCount,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };

        internal static int FirstStage(AirportDifficulty difficulty) => difficulty switch
        {
            AirportDifficulty.Relaxed => 1,
            AirportDifficulty.Standard => LastStage(AirportDifficulty.Relaxed) + 1,
            AirportDifficulty.Expert => LastStage(AirportDifficulty.Standard) + 1,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };

        internal static AirportDifficulty Difficulty(int stage) =>
            stage <= LastStage(AirportDifficulty.Relaxed) ? AirportDifficulty.Relaxed :
            stage <= LastStage(AirportDifficulty.Standard) ? AirportDifficulty.Standard : AirportDifficulty.Expert;

        internal static int FlightGoal(int stage) =>
            AirportContent.Stages[stage].Flights - AirportContent.Stages[stage - 1].Flights;

        internal static string Label(AirportDifficulty difficulty) => difficulty switch
        {
            AirportDifficulty.Relaxed => "Easy",
            AirportDifficulty.Standard => "Normal",
            AirportDifficulty.Expert => "Hard",
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };

        internal static int RecordClear(int clears, AirportModel airport)
        {
            clears = ClearCount(clears);
            if (airport.CampaignCleared && airport.Data.campaignStage == clears + 1) return clears + 1;
            return clears;
        }
    }
}
