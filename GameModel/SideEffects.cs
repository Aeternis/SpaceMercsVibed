
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;

namespace SpaceMercsVibed
{
    public static class EffectRegistry
    {
        public static int POSITIVE_RESULT = 1;
        public static int NEUTRAL_RESULT = 0;
        public static int NEGATIVE_RESULT = -1;
        public class EffectRecord
        {
            public int Polarity = 0;
            public string ResultText = "";
            public EffectRecord(string st, int pol=0)
            {
                this.Polarity = pol;
                this.ResultText = st;
            }
        }
        public static Dictionary<string, Action<CompanyRecord>> CompanyLevelEffects = new();
        public static Dictionary<string, Action<Combatant>> CombatantLevelEffects = new();
        public static Dictionary<string, Action<Ship>> ShipConfigurationEffects = new();
        public static Dictionary<string, Action<Mission>> MissionLevelEffects = new();
        public const string CheckExplodeName = "Check Explode";
        private static Random Seed;

        private static List<EffectRecord> EffectBuffer = new();
        
        // Example registration (call this at startup)
        public static void PopulateSideEffects(Random seed)
        {
            Seed = seed;
            CompanyLevelEffects.Clear();
            MissionLevelEffects.Clear();
            CombatantLevelEffects.Clear();
            ShipConfigurationEffects.Clear();
            CompanyLevelEffects.Add("None", NullEffect);
            CompanyLevelEffects.Add("Low Reward", LowCreditReward);
            CompanyLevelEffects.Add("High Reward", HighCreditReward);
            CompanyLevelEffects.Add("Reduce Morale", ReduceMorale);
            CompanyLevelEffects.Add("Increase Morale", IncreaseMorale);
            CompanyLevelEffects.Add("Gain Module", GainModule);
            CompanyLevelEffects.Add("Gain Weapon", GainWeapon);
            CompanyLevelEffects.Add("Combat", Combat);

            CombatantLevelEffects.Add("Weak Ion", WeakIonPulse);
            CombatantLevelEffects.Add("Standard Ion", StandardIonPulse);
            CombatantLevelEffects.Add("Mark Target", MarkTarget);
            CombatantLevelEffects.Add("Variable Damage", VariableDamage);

            ShipConfigurationEffects.Add("Increase Stealth", IncreaseStealth);
            ShipConfigurationEffects.Add("Decrease Stealth", DecreaseStealth);
            ShipConfigurationEffects.Add("Increase Sensors", IncreaseSensors);
            ShipConfigurationEffects.Add("Decrease Sensors", DecreaseSensors);
            ShipConfigurationEffects.Add("Increase Acceleration", IncreaseAcceleration);
            ShipConfigurationEffects.Add("Decrease Acceleration", DecreaseAcceleration);
            ShipConfigurationEffects.Add("Increase Top Speed", IncreaseTopSpeed);
            ShipConfigurationEffects.Add("Decrease Top Speed", DecreaseTopSpeed);
            ShipConfigurationEffects.Add("Increase Turn Speed", IncreaseTurnSpeed);
            ShipConfigurationEffects.Add("Decrease Turn Speed", DecreaseTurnSpeed);
            ShipConfigurationEffects.Add("Increase Shielding", IncreaseShielding);
            ShipConfigurationEffects.Add("Decrease Shielding", DecreaseShielding);
            ShipConfigurationEffects.Add("Increase Evasion", IncreaseEvasion);
            ShipConfigurationEffects.Add("Decrease Evasion", DecreaseEvasion);
            ShipConfigurationEffects.Add("Increase Firing Arc", IncreaseFiringArc);
            ShipConfigurationEffects.Add("Decrease Firing Arc", DecreaseFiringArc);
            ShipConfigurationEffects.Add("Increase Weapon Size", IncreaseWeaponSize);
            ShipConfigurationEffects.Add("Decrease Weapon Size", DecreaseWeaponSize);
        }

        public static bool HasShipConfiguration(string name)
        {
            return !string.IsNullOrEmpty(name) && ShipConfigurationEffects.ContainsKey(name);
        }

        // Ship stats always run. The same key also runs on the combatant when
        // this call is from a crit or destroy during a fight.
        public static bool ApplyShipConfiguration(string name, Ship ship, Combatant combatant)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            bool applied = false;
            if (ship != null && ShipConfigurationEffects.TryGetValue(name, out Action<Ship> shipEffect) && shipEffect != null)
            {
                shipEffect(ship);
                applied = true;
            }
            if (combatant != null && CombatantLevelEffects.TryGetValue(name, out Action<Combatant> combatEffect) && combatEffect != null)
            {
                combatEffect(combatant);
                applied = true;
            }
            if (applied && combatant != null)
                combatant.MatchVesselSpeed();
            return applied;
        }

        public static string InverseEffectName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            const string increase = "Increase ";
            const string decrease = "Decrease ";
            if (name.StartsWith(increase, StringComparison.Ordinal))
                return decrease + name.Substring(increase.Length);
            if (name.StartsWith(decrease, StringComparison.Ordinal))
                return increase + name.Substring(decrease.Length);
            return null;
        }

        // Half the time the component that holds this module is destroyed.
        // There is no inverse. A component that is already gone bails before
        // the roll, so OnDestroy during the same explosion cannot chain another.
        public static void CheckExplode(Ship ship, ShipModule module, Combatant combatant)
        {
            if (module == null || Seed == null)
                return;
            ShipComponent part = module.InstalledLocation;
            if (part == null || part.Destroyed)
                return;
            if (ship != null && part.PartOf != null && !ReferenceEquals(part.PartOf, ship))
                return;
            int roll = (Seed.Next() % 100) + 1;
            if (roll > 50)
                return;
            if (combatant != null)
            {
                combatant.EquipmentExplosion(module, Seed);
                return;
            }
            part.Structure = 0;
            part.Destroyed = true;
            if (part.Weapons != null)
            {
                for (int i = 0; i < part.Weapons.Count; i++)
                    part.Weapons[i]?.Destroy();
            }
            if (part.Modules != null)
            {
                for (int i = 0; i < part.Modules.Count; i++)
                    part.Modules[i]?.Destroy(null);
            }
        }

        public static void RegisterEffect(string effectText, int polarity)
        {
            EffectBuffer.Add(new EffectRecord(effectText, polarity));
        }
        public static void ClearRegistry()
        {
            EffectBuffer.Clear();
        }

        public static bool HasEffects()
        {
            return EffectBuffer.Count > 0;
        }
        public static List<string> GetRegistryEntries(int polarity)
        {
            List<string> results = new();
            foreach(EffectRecord rec in EffectRegistry.EffectBuffer)
            {
                if(rec.Polarity == polarity)
                {
                    results.Add(rec.ResultText);
                }
            }
            return results;
        }
        private static void IncreaseEvasion(Ship s)
        {
            s.PermanentEvasionBonus++;
        }
        private static void DecreaseEvasion(Ship s)
        {
            s.PermanentEvasionBonus--;
        }
        private static void IncreaseFiringArc(Ship s)
        {
            s.PermanentFiringArcBonus++;
        }
        private static void DecreaseFiringArc(Ship s)
        {
            s.PermanentFiringArcBonus--;
        }
        private static void IncreaseWeaponSize(Ship s)
        {
            s.WeaponSize++;
        }
        private static void DecreaseWeaponSize(Ship s)
        {
            s.WeaponSize--;
        }
        private static void IncreaseShielding(Ship s)
        {
            s.PermanentShieldingBonus++;
        }
        private static void DecreaseShielding(Ship s)
        {
            s.PermanentShieldingBonus--;
        }
        private static void IncreaseStealth(Ship s)
        {
            s.PermanentStealthBonus++;
        }
        
        private static void DecreaseStealth(Ship s)
        {
            s.PermanentStealthBonus--;
        }
        private static void IncreaseSensors(Ship s)
        {
            s.PermanentSensorBonus++;
        }
        private static void DecreaseSensors(Ship s)
        {
            s.PermanentSensorBonus--;
        }
        private static void IncreaseAcceleration(Ship s)
        {
            s.Acceleration+=8;
        }
        private static void DecreaseAcceleration(Ship s)
        {
            s.Acceleration+=8;
        }
        private static void IncreaseTopSpeed(Ship s)
        {
            s.MaxVelocity+=20;
        }
        private static void DecreaseTopSpeed(Ship s)
        {
            s.MaxVelocity-=20;
        }
        private static void IncreaseTurnSpeed(Ship s)
        {
            s.TurnSpeed+=15;
        }
        private static void DecreaseTurnSpeed(Ship s)
        {
            s.TurnSpeed-=15;
        }

        private static void Combat(CompanyRecord c)
        {
            List<Ship> hostiles = new();
            List<Ship> allies = new();
            List<PlayerUnit> playerUnits = new();
            // Seeing a hostile does not enter it in the Datasphere. Salvage does.
            bool record = DatasphereLibrary.Recording;
            DatasphereLibrary.Recording = false;
            try
            {
                hostiles.Add(new Ship(ShipType.AllShipTypes["ABT-A1"]));
                for(int i = 0; i < c.ActiveMission.Difficulty; ++i)
                {
                    hostiles.Add(new Ship(ShipType.AllShipTypes["SX-EM1"]));
                }
            }
            finally
            {
                DatasphereLibrary.Recording = record;
            }
            for(int i=0;i<c.DeployedShips.Count;++i)
            {
                playerUnits.Add(new PlayerUnit(c.DeployedShips[i], c.DeployedPilots[i]));
            }
            
            c.ActiveEncounter = new CombatEncounter(c.ActiveMission.Difficulty, playerUnits, hostiles, allies, Seed);
        }
        private static void NullEffect(CompanyRecord c)
        {
            RegisterEffect("No Consequences.", NEUTRAL_RESULT);
        }
        private static void LoseCredits(CompanyRecord c)
        {
            int credits =  2500 + (Seed.Next() % 11) * 100;
            RegisterEffect("Credits Lost: "+credits, NEGATIVE_RESULT);
            c.Credits -= credits;
        }
        private static void LowCreditReward(CompanyRecord c)
        {
            int credits =  1000 + (Seed.Next() % 11) * 100;
            RegisterEffect("Credits Gained: "+credits, POSITIVE_RESULT);
            c.Credits += credits;
        }
        private static void HighCreditReward(CompanyRecord c)
        {
            int credits = 2500 + (Seed.Next() % 11) * 150;
            RegisterEffect("Credits Gained: "+credits, POSITIVE_RESULT);
            c.Credits += credits;
        } 
        private static void ReduceMorale(CompanyRecord c)
        {
            int moraleValue = c.Difficulty + 2;
            c.ChangeCrewMorale(moraleValue);
            RegisterEffect("Company morale has reduced by "+moraleValue, POSITIVE_RESULT);
        }
        private static void IncreaseMorale(CompanyRecord c)
        {
            int moraleValue = 1;
            c.ChangeCrewMorale(moraleValue);
            RegisterEffect("Company morale has reduced by "+moraleValue, NEGATIVE_RESULT);
        }
        private static void GainModule(CompanyRecord c)
        {
            ShipModule sm = c.Generator.RandomModule();
            DatasphereLibrary.NoteModule(sm);
            RegisterEffect("Obtained module: "+sm.Name, POSITIVE_RESULT);
            if(c.HasActiveCard)
            {
                c.ActiveMission.Reward.Add(sm);
            }
            else
            {
                c.ModuleInventory.Add(sm);
            }
        }
        private static void GainWeapon(CompanyRecord c)
        {
            ShipWeapon sw = c.Generator.RandomWeapon();
            DatasphereLibrary.NoteWeapon(sw);
            RegisterEffect("Obtained module: "+sw.Name, POSITIVE_RESULT);
            if(c.HasActiveCard)
            {
                c.ActiveMission.Reward.Add(sw);
            }
            else
            {
                c.WeaponInventory.Add(sw);
            }
        }

        // Both names apply the same ion stacks. Standard Ion applies two.
        private static void WeakIonPulse(Combatant target)
        {
            target.ApplyIon();
        }
        private static void StandardIonPulse(Combatant target)
        {
            target.ApplyIon();
            target.ApplyIon();
        }
        private static void MarkTarget(Combatant target)
        {
            target.ApplyMark();
        }
        private static void VariableDamage(Combatant target)
        {
            if (Seed != null && (Seed.Next() % 100) + 1 <= 50)
                target.IncomingBonusDamage += 2;
        }
    }
    public static class WeaponEffectDictionary
    {
        public static readonly Dictionary<string, Action<Combatant>> WeaponEffects = new();

        public static void PopulateWeaponEffects(Random seed)
        {
            WeaponEffects.Clear();
            foreach (KeyValuePair<string, Action<Combatant>> entry in EffectRegistry.CombatantLevelEffects)
                WeaponEffects.Add(entry.Key, entry.Value);
        }
    }
}