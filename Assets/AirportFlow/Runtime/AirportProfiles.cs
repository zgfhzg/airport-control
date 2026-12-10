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
        internal static readonly AirportSite[] Selectable =
        {
            AirportSite.Incheon, AirportSite.Kansai, AirportSite.Fukuoka,
            AirportSite.Haneda, AirportSite.Schiphol, AirportSite.Heathrow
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
            _ => true
        };
    }
}
