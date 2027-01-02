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

    // Shown once on the Mothership screen after a repair finishes during Advance Day. Not saved.
    public sealed class RepairNotice
    {
        public MothershipInstallation Item;
        public List<string> Effects = new();
        public bool ThenOffice;
        public bool ThenBridge;
    }

    // One component the fabricator is building. There is no credit cost.
    public sealed class FabricationJob
    {
        public string Name = "";
        public bool Weapon;
        public int DaysRemaining;
    }

    public class CompanyRecord
    {
        public int CurrentDay { get; set; } = 1;
        public int RunScore {get; set;} = 0;
        public Mission ActiveMission { get; set; } = null;

        public int Credits = 0;

        public int Morale = 50;
        public int HangarEfficiency = 10;
        // Maintenance points the crew can spend on one mothership job in a day.
        public int MaintenanceEfficiency = 10;
        // Scales fabrication time. A new company starts at 10, which builds a Gatling in 2 days.
        public int FabricatorEfficiency = 10;
        public const int LifeSupportDefault = 2;
        public const int AbandonmentStart = 5;
        // Working life support systems. The abandonment clock runs only at 0.
        public int LifeSupportSystems = LifeSupportDefault;
        public int AbandonmentDays = -1;
        public bool RunAbandoned;
        public const int BreakageIdleDays = 30;
        public const string SystemOutageEvent = "System Outage";
        // Tenths of a percentage point. 35 is a 3.5% chance. Normal is idle through day 30.
        public int BreakageChanceTenths;
        // Days taken since the last breakage tick. Normal skips one day per 2 broken systems.
        public int BreakageDaysSinceTick;
        public RepairNotice FinishedRepair;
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

        // Each Remove effect adds one block. The capability stays off until every one of those blocks is restored.
        public int LocalTravelBlocks;
        public int FtlTravelBlocks;
        public int ViewMissionsBlocks;
        public int DeploySquadronBlocks;
        public int RefitShipBlocks;
        public int RepairShipBlocks;
        public int OpenCommsBlocks;
        public int FabricationBlocks;
        // These start locked. A broken installation that removes the same capability adds another block.
        public int StandardWeaponsFabBlocks = 1;
        public int AdvancedWeaponsFabBlocks = 1;
        public int[] ModuleTierBlocks = { 0, 1, 1, 1, 1, 1, 1 };
        public FabricationJob ActiveFabrication;
        public bool CanLocalTravel => LocalTravelBlocks <= 0;
        public bool CanFtlTravel => FtlTravelBlocks <= 0;
        public bool CanViewMissions => ViewMissionsBlocks <= 0;
        public bool CanDeploySquadron => DeploySquadronBlocks <= 0;
        public bool CanRefitShip => RefitShipBlocks <= 0;
        public bool CanRepairShip => RepairShipBlocks <= 0;
        public bool CanOpenComms => OpenCommsBlocks <= 0;
        public bool CanFabricate => FabricationBlocks <= 0;
        public bool CanFabricateStandardWeapons => StandardWeaponsFabBlocks <= 0;
        // The advanced bay needs the standard equipment as well as its own unlock.
        public bool CanFabricateAdvancedWeapons => AdvancedWeaponsFabBlocks <= 0 && StandardWeaponsFabBlocks <= 0;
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
        public List<MothershipInstallation> Installations = new List<MothershipInstallation>();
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

        public bool IncreaseHangarEfficiency()
        {
            if (HangarEfficiency >= int.MaxValue)
                return false;
            HangarEfficiency++;
            return true;
        }

        public bool DecreaseHangarEfficiency()
        {
            if (HangarEfficiency <= 0)
                return false;
            HangarEfficiency--;
            return true;
        }

        public bool IncreaseMaintenanceEfficiency()
        {
            if (MaintenanceEfficiency >= int.MaxValue)
                return false;
            MaintenanceEfficiency++;
            return true;
        }

        public bool DecreaseMaintenanceEfficiency()
        {
            if (MaintenanceEfficiency <= 0)
                return false;
            MaintenanceEfficiency--;
            return true;
        }

        public bool IncreaseFabricatorEfficiency()
        {
            if (FabricatorEfficiency >= int.MaxValue)
                return false;
            FabricatorEfficiency++;
            return true;
        }

        public bool DecreaseFabricatorEfficiency()
        {
            if (FabricatorEfficiency <= 0)
                return false;
            FabricatorEfficiency--;
            return true;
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
            int abandonmentAtStart = AbandonmentDays;
            MothershipInstallation repaired = AdvanceInstallations();
            if (ResolveAbandonment(abandonmentAtStart))
            {
                RunAbandoned = true;
                FinishedRepair = null;
                _game.ChangeScreen(new GameOverScreen(_game, _fonts, true));
                return true;
            }
            AdvanceFabrication();
            RemoveExpiredPostings();

            if (this.CurrentDay % 10 == 0)
                Generator.GenerateNewMissions(this);

            bool systemOutage = TickBreakage();
            bool billDay = DateOfDay(CurrentDay).Day == 1;
            if (billDay)
            {
                BillsDue = true;
                pastEvents = new List<GameEvent>();
            }
            bool newEvent = !billDay && (systemOutage || this.CheckEvents());
            if (repaired != null)
            {
                FinishedRepair = new RepairNotice
                {
                    Item = repaired,
                    Effects = repaired.CopyFixedEffects(),
                    ThenOffice = billDay,
                    ThenBridge = newEvent
                };
                _game.ChangeScreen(new MothershipScreen(_game, _fonts));
                return billDay;
            }
            if (billDay)
            {
                _game.ChangeScreen(new OfficeScreen(_game, _fonts));
                return true;
            }
            if (newEvent)
                _game.ChangeScreen(new BridgeScreen(_game, _fonts));
            return false;
        }

        // A tick adds 4.0 - (maintenance efficiency / 20) percentage points, then rolls 1d100.
        // Efficiency 10 adds 3.5 points, matching the old efficiency 5. Two points of efficiency move the clock as far as one point used to.
        // Easy is idle through day 40 and skips one day per broken system.
        // Hard is idle through day 20 and skips one day per 4 broken systems.
        // Normal is idle through day 30 and skips one day per 2. A skipped day does not add or roll.
        // A roll below that chance starts System Outage and clears the clock. This does not use the random event roll.
        bool TickBreakage()
        {
            int idle = BreakageIdleLimit();
            if (CurrentDay <= idle)
                return false;
            int skip = BreakageSkipDays(MothershipInstallation.CountBroken(Installations));
            bool firstActiveDay = CurrentDay == idle + 1;
            if (!firstActiveDay && BreakageDaysSinceTick < skip)
            {
                if (BreakageDaysSinceTick < int.MaxValue)
                    BreakageDaysSinceTick++;
                return false;
            }
            BreakageDaysSinceTick = 0;
            long add = 40L - MaintenanceEfficiency / 2;
            long next = (long)BreakageChanceTenths + add;
            if (next < 0)
                next = 0;
            if (next > int.MaxValue)
                next = int.MaxValue;
            BreakageChanceTenths = (int)next;

            if (Generator == null || Generator.seed == null)
                return false;
            int roll = Generator.RollDie(100);
            if ((long)roll * 10 >= BreakageChanceTenths)
                return false;
            if (!MothershipInstallation.HasWorkingLeaf(Installations))
                return false;
            if (ActiveEvent != null)
                return false;
            if (GameEvent.AllGameEvents == null
                || !GameEvent.AllGameEvents.TryGetValue(SystemOutageEvent, out GameEvent outage)
                || outage == null)
                return false;
            ActiveEvent = outage;
            ActiveEventChoice = -1;
            BreakageChanceTenths = 0;
            return true;
        }

        // Easy 0 waits 10 days longer. Hard 2 starts 10 days sooner. Any other difficulty uses Normal.
        int BreakageIdleLimit()
        {
            if (Difficulty == 0)
                return BreakageIdleDays + 10;
            if (Difficulty == 2)
                return BreakageIdleDays - 10;
            return BreakageIdleDays;
        }

        // Easy skips one day per broken system. Hard skips one day per 4. Normal skips one day per 2.
        int BreakageSkipDays(int broken)
        {
            if (broken < 0)
                broken = 0;
            if (Difficulty == 0)
                return broken;
            if (Difficulty == 2)
                return broken / 4;
            return broken / 2;
        }

        public void AdvanceRepair()
        {
            RepairOrder order = ActiveRepair;
            if (order == null)
                return;
            if (order.Advance(this))
                ActiveRepair = null;
        }

        // The installation when a repair, not an install, reaches working order this day.
        public MothershipInstallation AdvanceInstallations()
        {
            MothershipInstallation work = MothershipInstallation.FindWork(Installations);
            if (work == null)
                return null;
            bool repair = !work.Installing;
            int rate = MaintenanceEfficiency;
            if (rate < 0)
                rate = 0;
            work.Spend(this, rate);
            if (repair && work.Condition == MothershipCondition.WorkingOrder)
                return work;
            return null;
        }

        public MothershipInstallation FindInstallation(string name)
        {
            return MothershipInstallation.Find(Installations, name);
        }

        public void RemoveLocalTravel()
        {
            if (LocalTravelBlocks < int.MaxValue)
                LocalTravelBlocks++;
        }

        public void RestoreLocalTravel()
        {
            if (LocalTravelBlocks > 0)
                LocalTravelBlocks--;
        }

        public void RemoveFtlTravel()
        {
            if (FtlTravelBlocks < int.MaxValue)
                FtlTravelBlocks++;
        }

        public void RestoreFtlTravel()
        {
            if (FtlTravelBlocks > 0)
                FtlTravelBlocks--;
        }

        public void RemoveViewMissions()
        {
            if (ViewMissionsBlocks < int.MaxValue)
                ViewMissionsBlocks++;
        }

        public void RestoreViewMissions()
        {
            if (ViewMissionsBlocks > 0)
                ViewMissionsBlocks--;
        }

        public void RemoveDeploySquadron()
        {
            if (DeploySquadronBlocks < int.MaxValue)
                DeploySquadronBlocks++;
        }

        public void RestoreDeploySquadron()
        {
            if (DeploySquadronBlocks > 0)
                DeploySquadronBlocks--;
        }

        public void RemoveRefitShip()
        {
            if (RefitShipBlocks < int.MaxValue)
                RefitShipBlocks++;
        }

        public void RestoreRefitShip()
        {
            if (RefitShipBlocks > 0)
                RefitShipBlocks--;
        }

        public void RemoveRepairShip()
        {
            if (RepairShipBlocks < int.MaxValue)
                RepairShipBlocks++;
        }

        public void RestoreRepairShip()
        {
            if (RepairShipBlocks > 0)
                RepairShipBlocks--;
        }

        public void RemoveOpenComms()
        {
            if (OpenCommsBlocks < int.MaxValue)
                OpenCommsBlocks++;
        }

        public void RestoreOpenComms()
        {
            if (OpenCommsBlocks > 0)
                OpenCommsBlocks--;
        }

        public bool RemoveLifeSupport()
        {
            if (LifeSupportSystems <= 0)
            {
                LifeSupportSystems = 0;
                return false;
            }
            LifeSupportSystems--;
            if (LifeSupportSystems == 0 && AbandonmentDays < 0)
                AbandonmentDays = AbandonmentStart;
            return true;
        }

        public bool RestoreLifeSupport()
        {
            if (LifeSupportSystems >= int.MaxValue)
                return false;
            LifeSupportSystems++;
            if (LifeSupportSystems > 0)
                AbandonmentDays = -1;
            return true;
        }

        public string AbandonmentLabel()
        {
            if (LifeSupportSystems > 0 || AbandonmentDays < 0)
                return null;
            if (AbandonmentDays == 1)
                return "1 day to Ship Abandonment";
            return AbandonmentDays + " days to Ship Abandonment";
        }

        // A clock that starts during this day waits until the next day. Reaching 0 ends the run.
        bool ResolveAbandonment(int daysAtStart)
        {
            if (LifeSupportSystems > 0)
            {
                AbandonmentDays = -1;
                return false;
            }
            LifeSupportSystems = 0;
            if (daysAtStart < 0)
                return false;
            if (AbandonmentDays > 0)
                AbandonmentDays--;
            return AbandonmentDays <= 0;
        }

        public void SyncLifeSupportFromInstallations()
        {
            int removed = CountEffectBlocks(RemoveLifeSupportEffect);
            int systems = LifeSupportDefault - removed;
            if (systems < 0)
                systems = 0;
            LifeSupportSystems = systems;
            AbandonmentDays = systems > 0 ? -1 : AbandonmentStart;
        }

        // Blocks already imposed by broken or in-progress installations. Other broken effects are left alone.
        public void SyncTravelBlocksFromInstallations()
        {
            LocalTravelBlocks = CountTravelBlocks(Installations, RemoveLocalTravelEffect);
            FtlTravelBlocks = CountTravelBlocks(Installations, RemoveFtlTravelEffect);
            ViewMissionsBlocks = CountTravelBlocks(Installations, RemoveViewMissionsEffect);
            DeploySquadronBlocks = CountTravelBlocks(Installations, RemoveDeploySquadronEffect);
            RefitShipBlocks = CountTravelBlocks(Installations, RemoveRefitShipEffect);
            RepairShipBlocks = CountTravelBlocks(Installations, RemoveRepairShipEffect);
            OpenCommsBlocks = CountTravelBlocks(Installations, RemoveOpenCommsEffect);
        }

        // The fabricator block comes only from installations. Weapon and module bays start with one lock each.
        // A working installation does not spend that lock, so Tier 1 stays closed on a new company.
        public void SyncFabricatorFromInstallations()
        {
            FabricationBlocks = CountEffectBlocks(RemoveFabricationEffect);
            StandardWeaponsFabBlocks = StartingFabBlocks(RemoveStandardWeaponsFabEffect, null);
            AdvancedWeaponsFabBlocks = StartingFabBlocks(RemoveAdvancedWeaponsFabEffect, null);
            EnsureTierBlocks();
            for (int tier = 1; tier <= 6; tier++)
                ModuleTierBlocks[tier] = StartingFabBlocks(RemoveTierFabEffect(tier), RemoveTechFabEffect(tier));
        }

        public int StartingFabBlocks(string effect, string alias)
        {
            int blocks = 1 + CountEffectBlocks(effect);
            if (!string.IsNullOrEmpty(alias))
                blocks += CountEffectBlocks(alias);
            return blocks;
        }

        public int CountEffectBlocks(string effect)
        {
            return CountTravelBlocks(Installations, effect);
        }

        public List<string> BlockingInstallationNames(string removeEffect)
        {
            var names = new List<string>();
            CollectBlockingNames(Installations, removeEffect, names);
            return names;
        }

        public const string RemoveLocalTravelEffect = "Remove Local Travel";
        public const string RestoreLocalTravelEffect = "Restore Local Travel";
        public const string RemoveFtlTravelEffect = "Remove FTL Travel";
        public const string RestoreFtlTravelEffect = "Restore FTL Travel";
        public const string RemoveViewMissionsEffect = "Remove View Missions";
        public const string RestoreViewMissionsEffect = "Restore View Missions";
        public const string RemoveDeploySquadronEffect = "Remove Deploy Squadron";
        public const string RestoreDeploySquadronEffect = "Restore Deploy Squadron";
        public const string RemoveRefitShipEffect = "Remove Refit Ship";
        public const string RestoreRefitShipEffect = "Restore Refit Ship";
        public const string RemoveRepairShipEffect = "Remove Repair Ship";
        public const string RestoreRepairShipEffect = "Restore Repair Ship";
        public const string RemoveOpenCommsEffect = "Remove Open Comms";
        public const string RestoreOpenCommsEffect = "Restore Open Comms";
        public const string RemoveLifeSupportEffect = "Remove Life Support";
        public const string RestoreLifeSupportEffect = "Restore Life Support";
        public const string BreakRandomComponentEffect = "Break Random Component";
        public const string RemoveFabricationEffect = "Remove Fabrication";
        public const string RestoreFabricationEffect = "Restore Fabrication";
        public const string RemoveStandardWeaponsFabEffect = "Remove Standard Weapons Fab";
        public const string RestoreStandardWeaponsFabEffect = "Restore Standard Weapons Fab";
        public const string RemoveAdvancedWeaponsFabEffect = "Remove Advanced Weapons Fab";
        public const string RestoreAdvancedWeaponsFabEffect = "Restore Advanced Weapons Fab";

        public static string RemoveTierFabEffect(int tier)
        {
            return "Remove Tier " + tier + " Fab";
        }

        public static string RestoreTierFabEffect(int tier)
        {
            return "Restore Tier " + tier + " Fab";
        }

        // The astroframe jigs already use these names for the first two module tiers.
        public static string RemoveTechFabEffect(int tier)
        {
            if (tier == 1)
                return "Remove Tech 1 Fab";
            if (tier == 2)
                return "Remove Tech 2 Fab";
            return null;
        }

        public static string RestoreTechFabEffect(int tier)
        {
            if (tier == 1)
                return "Restore Tech 1 Fab";
            if (tier == 2)
                return "Restore Tech 2 Fab";
            return null;
        }

        static int CountTravelBlocks(List<MothershipInstallation> nodes, string effect)
        {
            if (nodes == null || string.IsNullOrEmpty(effect))
                return 0;
            int count = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                MothershipInstallation item = nodes[i];
                if (item == null)
                    continue;
                if (item.ActsBroken && item.BrokenEffects != null)
                {
                    for (int e = 0; e < item.BrokenEffects.Count; e++)
                    {
                        if (item.BrokenEffects[e] == effect)
                            count++;
                    }
                }
                count += CountTravelBlocks(item.Children, effect);
            }
            return count;
        }

        static void CollectBlockingNames(List<MothershipInstallation> nodes, string effect, List<string> names)
        {
            if (nodes == null || string.IsNullOrEmpty(effect) || names == null)
                return;
            for (int i = 0; i < nodes.Count; i++)
            {
                MothershipInstallation item = nodes[i];
                if (item == null)
                    continue;
                if (item.ActsBroken && item.BrokenEffects != null && item.BrokenEffects.Contains(effect))
                {
                    string name = item.Name ?? "";
                    if (name.Length > 0 && !names.Contains(name))
                        names.Add(name);
                }
                CollectBlockingNames(item.Children, effect, names);
            }
        }

        public bool CanFabricateModuleTier(int tier)
        {
            if (tier < 1 || tier > 6 || ModuleTierBlocks == null || ModuleTierBlocks.Length <= tier)
                return false;
            for (int level = 1; level <= tier; level++)
            {
                if (ModuleTierBlocks[level] > 0)
                    return false;
            }
            return true;
        }

        public string WeaponsFabLevel
        {
            get
            {
                if (CanFabricateAdvancedWeapons)
                    return "Advanced";
                if (CanFabricateStandardWeapons)
                    return "Standard";
                return "Basic";
            }
        }

        // Highest module tier whose own bay and every lower bay are open.
        public int ModuleTechLevel
        {
            get
            {
                int level = 0;
                for (int tier = 1; tier <= 6; tier++)
                {
                    if (!CanFabricateModuleTier(tier))
                        break;
                    level = tier;
                }
                return level;
            }
        }

        public void RemoveFabrication()
        {
            if (FabricationBlocks < int.MaxValue)
                FabricationBlocks++;
        }

        public void RestoreFabrication()
        {
            if (FabricationBlocks > 0)
                FabricationBlocks--;
        }

        public void RemoveStandardWeaponsFab()
        {
            if (StandardWeaponsFabBlocks < int.MaxValue)
                StandardWeaponsFabBlocks++;
        }

        public void RestoreStandardWeaponsFab()
        {
            if (StandardWeaponsFabBlocks > 0)
                StandardWeaponsFabBlocks--;
        }

        public void RemoveAdvancedWeaponsFab()
        {
            if (AdvancedWeaponsFabBlocks < int.MaxValue)
                AdvancedWeaponsFabBlocks++;
        }

        public void RestoreAdvancedWeaponsFab()
        {
            if (AdvancedWeaponsFabBlocks > 0)
                AdvancedWeaponsFabBlocks--;
        }

        public void RemoveModuleTierFab(int tier)
        {
            if (tier < 1 || tier > 6)
                return;
            EnsureTierBlocks();
            if (ModuleTierBlocks[tier] < int.MaxValue)
                ModuleTierBlocks[tier]++;
        }

        public void RestoreModuleTierFab(int tier)
        {
            if (tier < 1 || tier > 6)
                return;
            EnsureTierBlocks();
            if (ModuleTierBlocks[tier] > 0)
                ModuleTierBlocks[tier]--;
        }

        public void EnsureTierBlocks()
        {
            if (ModuleTierBlocks != null && ModuleTierBlocks.Length >= 7)
                return;
            var next = new int[] { 0, 1, 1, 1, 1, 1, 1 };
            if (ModuleTierBlocks != null)
            {
                int count = ModuleTierBlocks.Length < next.Length ? ModuleTierBlocks.Length : next.Length;
                for (int i = 0; i < count; i++)
                    next[i] = ModuleTierBlocks[i];
            }
            ModuleTierBlocks = next;
        }

        public bool IsFabricating(string name, bool weapon)
        {
            FabricationJob job = ActiveFabrication;
            return job != null && job.Weapon == weapon && string.Equals(job.Name, name, StringComparison.Ordinal);
        }

        public bool StartFabrication(string name, bool weapon)
        {
            if (!CanFabricate || ActiveFabrication != null || string.IsNullOrEmpty(name))
                return false;
            int days;
            if (weapon)
            {
                if (ShipWeapon.AllWeapons == null || !ShipWeapon.AllWeapons.TryGetValue(name, out ShipWeapon weaponTemplate) || weaponTemplate == null)
                    return false;
                days = FabricationDays(weaponTemplate);
            }
            else
            {
                if (ShipModule.AllShipModules == null || !ShipModule.AllShipModules.TryGetValue(name, out ShipModule moduleTemplate) || moduleTemplate == null)
                    return false;
                days = FabricationDays(moduleTemplate);
            }
            ActiveFabrication = new FabricationJob
            {
                Name = name,
                Weapon = weapon,
                DaysRemaining = days
            };
            return true;
        }

        // Basic and standard weapons count as tier 1. Advanced weapons count as tier 3.
        public int FabricationDays(ShipWeapon weapon)
        {
            if (weapon == null)
                return 0;
            int tier = weapon.Advanced ? 3 : 1;
            return FabricationDays(ShipComponent.CritSlotsOf(weapon), tier);
        }

        public int FabricationDays(ShipModule module)
        {
            if (module == null)
                return 0;
            return FabricationDays(ShipComponent.CritSlotsOf(module), module.Tier);
        }

        // ((critical slots) * (tier + 1)) * (30 + max(0, 90 - efficiency * 2)) / 100, rounded up.
        public int FabricationDays(int critSlots, int tier)
        {
            if (critSlots < 0)
                critSlots = 0;
            long level = (long)tier + 1;
            if (level < 0)
                level = 0;
            long pace = 90L - (long)FabricatorEfficiency * 2L;
            if (pace < 0)
                pace = 0;
            long product = (long)critSlots * level * (30L + pace);
            if (product <= 0)
                return 0;
            if (product >= (long)int.MaxValue * 100L)
                return int.MaxValue;
            return (int)((product + 99L) / 100L);
        }

        // The job waits while the fabricator is offline. A finished part goes into stores. There is no charge.
        public void AdvanceFabrication()
        {
            FabricationJob job = ActiveFabrication;
            if (job == null || !CanFabricate)
                return;
            if (job.DaysRemaining > 0)
                job.DaysRemaining--;
            if (job.DaysRemaining > 0)
                return;
            if (job.Weapon)
            {
                if (ShipWeapon.AllWeapons != null
                    && !string.IsNullOrEmpty(job.Name)
                    && ShipWeapon.AllWeapons.TryGetValue(job.Name, out ShipWeapon weaponTemplate)
                    && weaponTemplate != null)
                {
                    if (WeaponInventory == null)
                        WeaponInventory = new List<ShipWeapon>();
                    WeaponInventory.Add(weaponTemplate.Clone());
                }
            }
            else if (ShipModule.AllShipModules != null
                && !string.IsNullOrEmpty(job.Name)
                && ShipModule.AllShipModules.TryGetValue(job.Name, out ShipModule moduleTemplate)
                && moduleTemplate != null)
            {
                if (ModuleInventory == null)
                    ModuleInventory = new List<ShipModule>();
                ModuleInventory.Add(moduleTemplate.Clone());
            }
            ActiveFabrication = null;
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