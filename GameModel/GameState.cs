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

        public int Morale = 50;
        public int HangarEfficiency = 10;
        public Boolean BillsDue = false;
        public Boolean BankruptcyProjected => Credits < GetTotalMonthlyCost();
        public int MothershipUpkeep = 0;
        
        public GameEvent ActiveEvent {get; set;} = null;

        public CombatEncounter ActiveEncounter {get; set; } = null;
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

        public Generator Generator;

        public List<Pilot> Pilots = new List<Pilot>();
        public List<Pilot> DeployedPilots = new List<Pilot>();
        public List<Ship> Ships = new List<Ship>();
        public List<Ship> DeployedShips = new List<Ship>();
        // Last launched lineup, one entry per slot. A ship or pilot that is gone stays an empty slot.
        public Ship[] LastSquadronShips = new Ship[6];
        public Pilot[] LastSquadronPilots = new Pilot[6];

        public List<ShipWeapon> WeaponInventory = new List<ShipWeapon>();
        public List<ShipModule> ModuleInventory = new List<ShipModule>();
        public RepairOrder ActiveRepair;
        public List<Mission> Missions = new List<Mission>();

        public List<GameEvent> pastEvents = new List<GameEvent>();

        // Posted through the day before DayExpires. A 14-day contract posted on
        // day 1 is on the board for days 1–14 and leaves when the day becomes 15.
        public bool IsPosted(Mission mission)
        {
            if (mission == null || ReferenceEquals(mission, ActiveMission))
                return false;
            return mission.DayExpires > CurrentDay;
        }

        public int PostedMissionCount()
        {
            int count = 0;
            foreach (Mission mission in Missions)
            {
                if (IsPosted(mission))
                    count++;
            }
            return count;
        }

        public void RemoveExpiredPostings()
        {
            Missions.RemoveAll(mission => mission == null || mission.DayExpires <= CurrentDay);
        }

        public void ChangeCrewMorale(int diff)
        {
            Morale += diff;
            if(Morale < 0) Morale = 0;
            if(Morale > 100) Morale = 100;
        }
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
            AdvanceRepair();
            RemoveExpiredPostings();

            if (this.CurrentDay % 10 == 0)
                Generator.GenerateNewMissions(this);

            if(this.CurrentDay % 30 == 0)
            {
                // Trigger finances
                BillsDue = true;
                _game.ChangeScreen(new OfficeScreen(_game, _fonts));
                pastEvents = new List<GameEvent>();
                return true;
            } 
            else 
            {
                
                if(this.CheckEvents())
                {
                    _game.ChangeScreen(new BridgeScreen(_game, _fonts));
                }
            }
            return false;
        }

        public void AdvanceRepair()
        {
            RepairOrder order = ActiveRepair;
            if (order == null)
                return;
            if (order.Advance(this))
                ActiveRepair = null;
        }

        public bool CheckEvents()
        {
            if(ActiveEvent==null && Generator.RollDie(40-Difficulty) == 1)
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
        public int DifficultyVariance()
        {
            int variance = Generator.RollNDice(Difficulty+1, 3) - 2*(Difficulty+1);
            return variance;
        }

    }


}