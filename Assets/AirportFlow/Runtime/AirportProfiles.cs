namespace AirportFlow
{
    internal readonly struct AirportProfile
    {
        internal readonly string Code, Name, Hint;
        internal readonly int Spine, WestX, WestY, EastX, EastY, BypassRow, BypassStart, BypassEnd;

        internal AirportProfile(string code, string name, string hint, int spine, int westX, int westY,
            int eastX, int eastY, int bypassRow = 0, int bypassStart = 0, int bypassEnd = 0)
        {
            Code = code;
            Name = name;
            Hint = hint;
            Spine = spine;
            WestX = westX;
            WestY = westY;
            EastX = eastX;
            EastY = eastY;
            BypassRow = bypassRow;
            BypassStart = bypassStart;
            BypassEnd = bypassEnd;
        }
    }

    internal static class WorldAirports
    {
        internal const int OriginalAirportCount = 6;
        // Keep this order when appending airports: the workshop journal stores progress by index.
        internal static readonly AirportSite[] Selectable =
        {
            AirportSite.Incheon, AirportSite.Kansai, AirportSite.Fukuoka,
            AirportSite.Haneda, AirportSite.Schiphol, AirportSite.Heathrow,
            AirportSite.SanFrancisco, AirportSite.HongKong, AirportSite.CharlesDeGaulle
        };

        internal static AirportProfile Profile(AirportSite site) => site switch
        {
            AirportSite.Incheon => new AirportProfile("ICN", "Incheon",
                "Wide reclaimed apron. Put the parallel link to work.", 7, 10, 5, 14, 5, 8, 8, 16),
            AirportSite.Kansai => new AirportProfile("KIX", "Osaka Kansai",
                "Narrow offshore platform. Share the main taxi spine.", 7, 11, 5, 16, 5),
            AirportSite.Fukuoka => new AirportProfile("FUK", "Fukuoka",
                "Compact city apron. Clear stands quickly and use short taxi legs.", 7, 12, 6, 15, 6),
            AirportSite.Haneda => new AirportProfile("HND", "Tokyo Haneda",
                "Bay-side stands sit far apart. Use the west bypass to split traffic.", 8, 9, 6, 18, 6, 7, 6, 10),
            AirportSite.Schiphol => new AirportProfile("AMS", "Amsterdam Schiphol",
                "Polder canal divides the apron. Plan around the drainage strip.", 6, 8, 4, 16, 5, 7, 10, 15),
            AirportSite.Heathrow => new AirportProfile("LHR", "London Heathrow",
                "Separated gate zones feed an eastern bypass. Balance both ends.", 7, 7, 5, 18, 5, 8, 12, 18),
            AirportSite.SanFrancisco => new AirportProfile("SFO", "San Francisco",
                "Crossing runways share one safe movement window. Keep their queues balanced.", 7, 8, 5, 13, 6, 8, 6, 14),
            AirportSite.HongKong => new AirportProfile("HKG", "Hong Kong",
                "Three parallel runways frame a reclaimed island. Protect the narrow apron and north connector.", 7, 11, 6, 18, 5, 8, 11, 19),
            AirportSite.CharlesDeGaulle => new AirportProfile("CDG", "Paris Charles de Gaulle",
                "Two runway pairs bookend a long terminal field. Spread traffic between the apron approaches.", 6, 6, 4, 19, 4, 8, 7, 18),
            _ => default
        };

        internal static string Name(AirportSite site) => Profile(site).Name ?? site.ToString();

        internal static string Field(AirportSite site)
        {
            string code = Profile(site).Code;
            return code == null ? "Field" : "Field" + code;
        }

        internal static bool Allows(AirportSite site, int x, int y) => site switch
        {
            AirportSite.Incheon => y >= 4 || (x >= 5 && x <= 20),
            AirportSite.Kansai => y >= 7 || (x >= 7 && x <= 19 && y >= 4),
            AirportSite.Fukuoka => x >= 5 && x <= 20 && y >= 5 && (y < 9 || x == 5 || x == 20),
            AirportSite.Haneda => y >= 6 || (y >= 4 && x <= 18),
            AirportSite.Schiphol => !(x >= 12 && x <= 14 && y <= 4),
            AirportSite.Heathrow => !(x >= 10 && x <= 13 && y <= 5),
            AirportSite.SanFrancisco => y >= 7 || (x >= 6 && x <= 20 && y >= 3),
            AirportSite.HongKong => y >= 7 || (x >= 8 && x <= 20 && y >= 4),
            AirportSite.CharlesDeGaulle => y >= 6 || (x >= 5 && x <= 20 && (y >= 4 || x <= 11 || x >= 16)),
            _ => true
        };
    }
}
