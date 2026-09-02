using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using System.ComponentModel;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace SpaceMercsVibed
{
    public class CompanyRecord
    {
        public int CurrentDay { get; set; } = 1;
        public int RunScore {get; set;} = 0;
        public Mission ActiveMission { get; set; } = null;

        public int Credits = 0;
        public Boolean BillsDue = false;
        public Boolean BankruptcyProjected => Credits < GetTotalMonthlyCost();
        public int MothershipUpkeep = 0;
        
        public GameEvent ActiveEvent {get; set;} = null;
        public bool HasActiveEvent => ActiveEvent != null;
        public bool IsOnMission => ActiveMission != null;
        public int ActiveMissionCard = -1;
        public bool HasActiveCard =>
            ActiveMission != null &&
            ActiveMission.CardDeck != null &&
            ActiveMissionCard < ActiveMission.CardDeck.Count &&
            ActiveMissionCard >= 0;

        public Boolean CanNavigate = false;
        public Boolean CanTrade = false;
        public Boolean CanTransmit = true;

        // We will expand this later (resources, ships, crew, etc.)
        public string CommanderName { get; set; } = "Commander";
        public string MothershipName { get; set; } = "Starseeker";
        public Mothership Mothership = null;
        public string Faction { get; set; } = "Freelancer";
        public int Difficulty { get; set; } = 1;

        public Random seed {get; set;} = null;

        public List<Pilot> Pilots = new List<Pilot>();
        public List<Pilot> DeployedPilots = new List<Pilot>();
        public List<Ship> Ships = new List<Ship>();
        public List<Ship> DeployedShips = new List<Ship>();
        public List<Mission> Missions = new List<Mission>();

        public int GetTotalPilotSalary()
        {
            int total = 0;
            foreach (var pilot in Pilots)
            total += pilot.Salary;
            return total;
        }

        public int GetTotalShipUpkeep()
        {
            int total = 0;
            foreach (var ship in Ships)
                total += ship.Upkeep;
            return total;
        }

        public int GetTotalMonthlyCost()
        {
            return GetTotalPilotSalary() + GetTotalShipUpkeep() + MothershipUpkeep;
        }

        public bool AdvanceDay(SpaceMercsGame _game, SpriteFont[] _fonts)
        {
            this.CurrentDay ++;

            if(this.CurrentDay % 30 == 0)
            {
                // Trigger finances
                BillsDue = true;
                Generator.GenerateNewMissions(this);
                _game.ChangeScreen(new OfficeScreen(_game, _fonts));
                return true;
            } 
            else 
            {
                
                if(this.CheckEvents())
                {
                    _game.ChangeScreen(new BridgeScreen(_game, _fonts));
                }
                if(this.CurrentDay % 15 == 0 && this.Missions.Count < 3)
                {
                    Generator.GenerateNewMissions(this);
                }
            }
            return false;
        }

        public bool CheckEvents()
        {
            if(ActiveEvent==null && RollDie(40-Difficulty) == 1)
            {
                ActiveEvent = Generator.TriggerNewEvent(this);
                return true;
            }
            return false;
        }
        public bool PayBill(int cost)
        {
            if (cost <= Credits)
            {
                Credits -= cost;
                RunScore += (cost / 100);
                return true;   
            } else
            {
                return false;
            }
        }
        public void GenerateStartingLoadout()
        {
            this.Pilots.Clear();
            int numPilots = 7 - this.Difficulty;
            for(int i = 0; i < numPilots; ++i)
            {
                Pilot pilot = Generator.StartingPilot(this);
                this.Pilots.Add(pilot);
            }
            int numShips = 6 - this.Difficulty;
            for(int i = 0; i < numShips; ++i)
            {
                Ship ship = Generator.StartingShip(this);
                this.Ships.Add(ship);
            }
        }
        public CompanyRecord()
        {
            seed = new Random();
        }
        public int RollDie(int sides)
        {
            return (seed.Next() % sides) + 1;
        }
        public int RollNDice(int count, int sides)
        {
            int total = 0;
            for(int i=0; i<count; ++i)
            {
                total += RollDie(sides);
            }
            return total;
        }
        public int DifficultyVariance()
        {
            int variance = RollNDice(Difficulty+1, 3) - 2*(Difficulty+1);
            return variance;
        }

    }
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

}