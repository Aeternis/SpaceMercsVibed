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
    public sealed class ScrapOffer
    {
        public int Credits;
        public string Blocked;
        public readonly List<ShipModule> Modules = new();
        public readonly List<ShipWeapon> Weapons = new();
    }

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
        // Choice whose resolution is on screen. -1 while the player is still choosing.
        public int ActiveEventChoice = -1;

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
        // Hero callsigns already gained this run. Kept after the pilot is killed.
        public List<string> HiredHeroes = new List<string>();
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

        // Company day 1 is this date. Later days follow the real calendar, including month lengths.
        public static readonly DateTime CalendarStart = new DateTime(2949, 3, 1);

        static readonly string[] MonthNames =
        {
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December"
        };

        public static DateTime DateOfDay(int day)
        {
            if (day < 1)
                day = 1;
            return CalendarStart.AddDays(day - 1);
        }

        public DateTime CalendarDate => DateOfDay(CurrentDay);

        public string CalendarLabel => FormatDate(CalendarDate);

        public static string FormatDay(int day)
        {
            return FormatDate(DateOfDay(day));
        }

        public static string FormatDate(DateTime date)
        {
            int month = date.Month;
            if (month < 1 || month > 12)
                month = 1;
            return MonthNames[month - 1] + " " + date.Day + ", " + date.Year;
        }

        // The next first of a month. Zero while a bill is already waiting.
        public int DaysUntilBills()
        {
            if (BillsDue)
                return 0;
            DateTime today = CalendarDate;
            DateTime next = new DateTime(today.Year, today.Month, 1).AddMonths(1);
            int days = next.Subtract(today).Days;
            if (days < 0)
                days = 0;
            return days;
        }

        public string BillsCountdownLabel()
        {
            int days = DaysUntilBills();
            if (days == 1)
                return "1 day to bills";
            return days + " days to bills";
        }

        public bool AdvanceDay(SpaceMercsGame _game, SpriteFont[] _fonts)
        {
            this.CurrentDay ++;
            AdvanceRepair();
            RemoveExpiredPostings();

            if (this.CurrentDay % 10 == 0)
                Generator.GenerateNewMissions(this);

            if (DateOfDay(CurrentDay).Day == 1)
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
                ActiveEventChoice = -1;
                return ActiveEvent != null;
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
            AddStartingWeapon("Gatling", 3);
            AddStartingWeapon("Combat Laser", 1);
        }

        void AddStartingWeapon(string name, int count)
        {
            if (count < 1 || WeaponInventory == null || string.IsNullOrEmpty(name))
                return;
            if (!ShipWeapon.AllWeapons.TryGetValue(name, out ShipWeapon template) || template == null)
                return;
            DatasphereLibrary.NoteWeapon(name);
            for (int i = 0; i < count; i++)
                WeaponInventory.Add(template.Clone());
        }

        public ScrapOffer InspectScrap(Ship ship)
        {
            ScrapOffer offer = new ScrapOffer();
            if (ship == null || Ships == null || !Ships.Contains(ship))
            {
                offer.Blocked = "That ship is not in the hangar.";
                return offer;
            }
            if (DeployedShips != null && DeployedShips.Contains(ship))
                offer.Blocked = "Deployed ships cannot be scrapped.";
            else if (ActiveRepair != null && ReferenceEquals(ActiveRepair.Ship, ship))
                offer.Blocked = "Cancel repairs before scrapping this ship.";
            offer.Credits = ship.ScrapValue();
            if (ship.components == null)
                return offer;
            for (int i = 0; i < ship.components.Count; i++)
            {
                ShipComponent part = ship.components[i];
                if (part == null)
                    continue;
                if (part.Modules != null)
                {
                    for (int m = 0; m < part.Modules.Count; m++)
                    {
                        ShipModule module = part.Modules[m];
                        if (module != null && !module.Broken)
                            offer.Modules.Add(module);
                    }
                }
                if (part.Weapons != null)
                {
                    for (int w = 0; w < part.Weapons.Count; w++)
                    {
                        ShipWeapon weapon = part.Weapons[w];
                        if (weapon != null && !weapon.Destroyed)
                            offer.Weapons.Add(weapon);
                    }
                }
            }
            return offer;
        }

        public bool CommitScrap(Ship ship)
        {
            ScrapOffer offer = InspectScrap(ship);
            if (offer.Blocked != null)
                return false;
            if (ModuleInventory == null)
                ModuleInventory = new List<ShipModule>();
            if (WeaponInventory == null)
                WeaponInventory = new List<ShipWeapon>();
            for (int i = 0; i < offer.Modules.Count; i++)
                DetachModule(offer.Modules[i]);
            for (int i = 0; i < offer.Weapons.Count; i++)
                DetachWeapon(offer.Weapons[i]);
            for (int i = 0; i < offer.Modules.Count; i++)
                ModuleInventory.Add(offer.Modules[i]);
            for (int i = 0; i < offer.Weapons.Count; i++)
                WeaponInventory.Add(offer.Weapons[i]);
            Credits += offer.Credits;
            if (LastSquadronShips != null)
            {
                for (int i = 0; i < LastSquadronShips.Length; i++)
                {
                    if (ReferenceEquals(LastSquadronShips[i], ship))
                        LastSquadronShips[i] = null;
                }
            }
            Ships.Remove(ship);
            return true;
        }

        static void DetachModule(ShipModule module)
        {
            ShipComponent part = module.InstalledLocation;
            module.Remove();
            if (module.OnRemove != null)
                module.OnRemove.Clear();
            if (part != null && part.Modules != null)
                part.Modules.Remove(module);
        }

        static void DetachWeapon(ShipWeapon weapon)
        {
            ShipComponent part = weapon.InstalledLocation;
            weapon.Remove();
            if (part != null && part.Weapons != null)
                part.Weapons.Remove(weapon);
        }
        public int DifficultyVariance()
        {
            int variance = Generator.RollNDice(Difficulty+1, 3) - 2*(Difficulty+1);
            return variance;
        }

    }


}