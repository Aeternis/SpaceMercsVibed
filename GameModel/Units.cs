using System;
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
            Name = name ?? "";
            MothershipType = m_type ?? "";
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
        public const int AdvancedExperience = 1200;
        public List<int> Behaviors { get; } = new List<int> { NpcPilot.AI_ROOKIE };
        public int DefaultBehavior = NpcPilot.AI_ROOKIE;
        // Hero YAML fields. Generated pilots leave these at their defaults.
        public int StartingXp = 0;
        public string BaseBehavior = "";
        public List<string> Traits = new();
        public List<string> StartingBehaviors = new();
        public List<string> PilotingEffects = new();

        // One new advanced behavior for each 1200 experience, until the pilot has all of them.
        // Calling this again after the set is full does not roll another.
        public bool TryUnlockAdvanced(Random random)
        {
            if (random == null)
                return false;

            int[] pool =
            {
                NpcPilot.AI_CAUTIOUS,
                NpcPilot.AI_DEEPSTRIKE,
                NpcPilot.AI_CHASER,
                NpcPilot.AI_SUPPORT
            };
            int earned = Experience / AdvancedExperience;
            if (earned > pool.Length)
                earned = pool.Length;
            if (earned <= 0)
                return false;

            List<int> open = new List<int>();
            for (int i = 0; i < pool.Length; i++)
            {
                if (!Behaviors.Contains(pool[i]))
                    open.Add(pool[i]);
            }

            int have = pool.Length - open.Count;
            bool added = false;
            while (have < earned && open.Count > 0)
            {
                int pick = random.Next() % open.Count;
                Behaviors.Add(open[pick]);
                open.RemoveAt(pick);
                have++;
                added = true;
            }
            if (!added)
                return false;

            Behaviors.Sort();
            // A hero's BaseBehavior stays the default. Generated pilots take the highest.
            if (string.IsNullOrEmpty(BaseBehavior))
                DefaultBehavior = HighestBehavior();
            return true;
        }

        public int HighestBehavior()
        {
            int best = NpcPilot.AI_ROOKIE;
            for (int i = 0; i < Behaviors.Count; i++)
            {
                if (Behaviors[i] > best)
                    best = Behaviors[i];
            }
            return best;
        }

        public int NextBehavior(int current)
        {
            Behaviors.Sort();
            if (Behaviors.Count == 0)
                return NpcPilot.AI_ROOKIE;
            int index = Behaviors.IndexOf(current);
            if (index < 0 || index + 1 >= Behaviors.Count)
                return Behaviors[0];
            return Behaviors[index + 1];
        }

        public int PreviousBehavior(int current)
        {
            Behaviors.Sort();
            if (Behaviors.Count == 0)
                return NpcPilot.AI_ROOKIE;
            int index = Behaviors.IndexOf(current);
            if (index <= 0)
                return Behaviors[Behaviors.Count - 1];
            return Behaviors[index - 1];
        }

        public Pilot()
        {
            FirstName = "Tracer";
            LastName = "Bullet";
            PilotCallsign="Spiff";
            Experience=0;
            Salary=100;
        }

        public string PersonalName()
        {
            string first = FirstName == null ? "" : FirstName.Trim();
            string last = LastName == null ? "" : LastName.Trim();
            if (first.Length > 0 && last.Length > 0)
                return first + " " + last;
            return first.Length > 0 ? first : last;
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

        // A captured enemy joins as a company pilot. Advanced personalities keep that
        // behavior and start at the first unlock. Everyone's base behavior is Coward.
        public static Pilot FromCapturedEnemy(string callsign, string firstName, string lastName, int behavior)
        {
            bool advanced = behavior != NpcPilot.AI_ROOKIE && behavior != NpcPilot.AI_COWARD;
            string call = string.IsNullOrEmpty(callsign) ? "Unknown" : callsign;
            Pilot pilot = new Pilot(call, firstName ?? "", lastName ?? "", advanced ? AdvancedExperience : 0, 0);
            pilot.Behaviors.Clear();
            pilot.Behaviors.Add(NpcPilot.AI_COWARD);
            if (advanced)
                pilot.Behaviors.Add(behavior);
            pilot.Behaviors.Sort();
            pilot.DefaultBehavior = NpcPilot.AI_COWARD;
            return pilot;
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