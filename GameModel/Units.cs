using System.Collections.Generic;

namespace SpaceMercsVibed
{
        public class Mothership
    {
        public static string MT_HULK="Junkyard Hulk";
        public static string MT_CONSTRUCTOR="Heavy Constructor";
        public static string MT_TECHNICAL= "Freighter Technical";
        public static string[] MOTHERSHIP_TYPES = [MT_HULK,MT_CONSTRUCTOR,MT_TECHNICAL];
        public static string[] MOTHERSHIP_DESCRIPTIONS = 
                ["Battered but reliable hull recovered from a scrapyard. Cheap and sturdy.",
                 "Specialized in construction and logistics. Excellent for base building.",
                 "A freighter refitted with military-grade hardware into a semblance of a warship.",
                 ""
                ];



        public string Name = "";
        public int upkeep = 0;
        public string MothershipType = "";

        public Mothership(string name, string m_type)
        {
            
        }
    }
    public class PilotQuirk
    {
        
    }
    public class Pilot
    {
        public string PilotCallsign {get; set;} = "Spiff";

        public string FirstName {get; set;} = "Tracer";
        public string LastName {get; set;} = "Bullet";

        public int Salary = 0;

        public int Experience {get;set;} = 0;

        public List<PilotQuirk> Quirks {get;} = new List<PilotQuirk>();

        public Pilot(string callsign, string firstname, string lastname, int experience = 0, int numQuirks = 0)
        {
            PilotCallsign = callsign;
            FirstName = firstname;
            LastName = lastname;
            Experience = experience;
            Salary = 200 + 10 * numQuirks;
            for(int i=0;i<numQuirks;++i)
            {
                this.Quirks.Add(new PilotQuirk());
            }

        }
    }
    public class ShipType
    {
        public int rarity=1;
        public string name = "";
        public string identifier = "";
        public int armor = 0;
        public int structure = 0;
        public int modCpu = 0;
        public int modWep = 0;
        public int modEng = 0;
        public int Upkeep = 0;
        public ShipClass shipclass = null;

        public static Dictionary<string, ShipType> ShipTypes = new Dictionary<string, ShipType>();

        public ShipType(string i, string n, ShipClass sc, int a, int s, int r, int mc, int me, int mw, int upk)
        {
            rarity = r;
            armor = a;
            structure = s;
            identifier = i;
            name = n;
            shipclass = sc;
            modCpu = mc;
            modWep = mw;
            modEng = me;
            Upkeep = upk;
            if (ShipTypes.GetValueOrDefault(this.identifier, null) == null)
            {
                ShipTypes.Add(this.identifier, this);
            }
        }
    }
}