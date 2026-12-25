namespace VirtualCity
{
    // Who and what there is in the town being played. The buildings come from the City Book. The
    // position in Names is the ID that the characters, the portraits and the missions go by: append only.
    public static class TownLedger
    {
        public const int Count = 6;             // places in a town
        public static int Town;                 // the one being played
        static CityPlace Spot(int site, int town) => CityBook.Book.towns[town].places[site];
        public static string Place(int site) => Spot(site, Town).name;
        public static string Place(int site, int town) => Spot(site, town).name;
        public static int Host(int site) => Spot(site, Town).host;
        public static int Host(int site, int town) => Spot(site, town).host;
        public static int Trade(int site) => (int)Spot(site, Town).trade;
        public static string Called(int who) => Called(who, Town);
        public static string Called(int who, int town)
        {
            foreach (var p in CityBook.Book.towns[town].places) if (p.host == who && !string.IsNullOrEmpty(p.hostName)) return p.hostName;
            return Names[who];
        }
        // Nobody walks past his own shop window: while somebody is a host here, another one takes his part in the crowd.
        static readonly int[] standIns = { 36, 1, 15, 25, 8, 9 };
        static int HostAt(int who) { for (int i = 0; i < Count; i++) if (Host(i) == who) return i; return -1; }
        public static int Extra(int who)
        {
            int at = HostAt(who);
            if (at < 0) return who;
            for (int k = 0; k < standIns.Length; k++) { int other = standIns[(at + k) % standIns.Length]; if (HostAt(other) < 0) return other; }
            return who;
        }
        public static readonly string[] Names = {
            "Cookie", "Elena", "Rachel", "Vik", "Chen", "Sofia", "Viktor", "Ghost",
            "John", "Mick", "Dino", "Gregor", "Blaze", "Jenkins", "Marcus", "Mark",
            "Santos", "Rodriguez", "Mom", "Son", "Doctor", "Pawn Broker", "Mechanic", "Cop",
            "Lawyer", "Landlord", "Boss", "Neighbor", "Customer", "Guard", "Crew #1", "Crew #2",
            "Goon 2", "Gang Leader", "Inmate", "Street Thug", "Survivor", "Gang Member", "Security", "Jack",
        };
    }
}
