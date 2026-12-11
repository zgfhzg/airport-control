using System;

namespace AirportFlow
{
    internal static class AirportCampaign
    {
        internal static readonly AirportDifficulty[] Difficulties =
            { AirportDifficulty.Relaxed, AirportDifficulty.Standard, AirportDifficulty.Expert };

        internal static string ProgressKey(AirportSite site) => "airport-flow.campaign.v1." + WorldAirports.Profile(site).Code;

        internal static int ClearCount(int stored) => Math.Max(0, Math.Min(Difficulties.Length, stored));

        internal static bool IsUnlocked(int clears, AirportDifficulty difficulty)
        {
            int index = Array.IndexOf(Difficulties, difficulty);
            return index >= 0 && index <= ClearCount(clears);
        }

        internal static int ClearStage(AirportDifficulty difficulty) => difficulty switch
        {
            AirportDifficulty.Relaxed => 4,
            AirportDifficulty.Standard => 7,
            AirportDifficulty.Expert => AirportModel.StageCount,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };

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
            if (clears == Difficulties.Length || airport.Mission != null || airport.Ended ||
                WorldAirports.Profile(airport.Data.site).Code == null || Difficulties[clears] != airport.Data.difficulty)
                return clears;
            return airport.StageIndex >= ClearStage(airport.Data.difficulty) ? clears + 1 : clears;
        }
    }
}
