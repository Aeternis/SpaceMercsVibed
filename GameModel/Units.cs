using System.Collections.Generic;
using System.Diagnostics;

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
        public string PilotCallsign = "Spiff";
        public string FirstName = "Tracer";
        public string LastName = "Bullet";
        public int Salary = 0;
        public int Experience {get;set;} = 0;

        public List<PilotQuirk> Quirks {get;} = new List<PilotQuirk>();

        public Pilot()
        {
            FirstName = "Tracer";
            LastName = "Bullet";
            PilotCallsign="Spiff";
            Experience=0;
            Salary=100;
        }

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
    public class CombatUnit
    {
        public static readonly int STATUS_INVALID=-1;
        public static readonly int STATUS_DESTROYED=0;
        public static readonly int STATUS_DISABLED=1;
        public static readonly int STATUS_DEGRADED=2;
        public static readonly int STATUS_EFFECTIVE=3;
        public Ship Ship;
        public Pilot Pilot;
        public int OperationalStatus;
        public CombatUnit()
        {
            Ship=null;
            Pilot=null;
            OperationalStatus=STATUS_INVALID;
        }
        public int UpdateStatus()
        {
            if(Ship == null || Pilot == null)
            {
                OperationalStatus = STATUS_INVALID;
            } 
            else
            {
                OperationalStatus = STATUS_EFFECTIVE;
            }
            return OperationalStatus;
        }
    }
}