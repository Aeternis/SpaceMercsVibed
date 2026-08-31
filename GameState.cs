using System;
using System.Collections.Generic;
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
        
        public GameEvent ActiveEvent {get; set;} = null;
        public bool IsOnMission => ActiveMission != null;
        public int ActiveMissionCard = -1;
        public bool HasActiveCard =>
            ActiveMission != null &&
            ActiveMission.CardDeck != null &&
            ActiveMissionCard < ActiveMission.CardDeck.Count &&
            ActiveMissionCard > 0;

        public Boolean CanNavigate = false;
        public Boolean CanTrade = false;
        public Boolean CanTransmit = true;

        // We will expand this later (resources, ships, crew, etc.)
        public string CommanderName { get; set; } = "Commander";
        public string MothershipName { get; set; } = "Starseeker";
        public string MothershipType { get; set; } = "Junkyard Hulk";
        public string Faction { get; set; } = "Freelancer";
        public int Difficulty { get; set; } = 1;

        public Random seed {get; set;} = null;

        public List<Pilot> Pilots = new List<Pilot>();
        public List<Pilot> DeployedPilots = new List<Pilot>();
        public List<Ship> Ships = new List<Ship>();
        public List<Ship> DeployedShips = new List<Ship>();
        public List<Mission> Missions = new List<Mission>();

        public bool AdvanceDay()
        {
            this.CurrentDay ++;

            if(this.CurrentDay % 30 == 0)
            {
                // Trigger finances
                return true;
            }
            return false;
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
    public class PilotQuirk
    {
        
    }
    public class Pilot
    {
        public string PilotCallsign {get; set;} = "Spiff";

        public string FirstName {get; set;} = "Tracer";
        public string LastName {get; set;} = "Bullet";

        public int Experience {get;set;} = 0;

        public List<PilotQuirk> Quirks {get;} = new List<PilotQuirk>();

        public Pilot(string callsign, string firstname, string lastname, int experience = 0, int numQuirks = 0)
        {
            PilotCallsign = callsign;
            FirstName = firstname;
            LastName = lastname;
            Experience = experience;
            for(int i=0;i<numQuirks;++i)
            {
                this.Quirks.Add(new PilotQuirk());
            }

        }
    }

}