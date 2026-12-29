
using System;
using System.Collections.Generic;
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
        public static Dictionary<string, Action<Combatant>> ShipLevelEffects = new();
        public static Dictionary<string, Action<Mission>> MissionLevelEffects = new();
        private static Random Seed;

        private static List<EffectRecord> EffectBuffer = new();
        
        // Example registration (call this at startup)
        public static void PopulateSideEffects(Random seed)
        {
            Seed = seed;
            CompanyLevelEffects.Clear();
            MissionLevelEffects.Clear();
            ShipLevelEffects.Clear();
            CompanyLevelEffects.Add("None", NullEffect);
            CompanyLevelEffects.Add("Low Reward", LowCreditReward);
            CompanyLevelEffects.Add("High Reward", HighCreditReward);
            CompanyLevelEffects.Add("Reduce Morale", ReduceMorale);
            CompanyLevelEffects.Add("Increase Morale", IncreaseMorale);
            CompanyLevelEffects.Add("Gain Module", GainModule);
            CompanyLevelEffects.Add("Gain Weapon", GainWeapon);
            CompanyLevelEffects.Add("Combat", Combat);
            ShipLevelEffects.Add("Weak Ion", WeakIonPulse);
            ShipLevelEffects.Add("Standard Ion", StandardIonPulse);
            ShipLevelEffects.Add("Mark Target", MarkTarget);
            ShipLevelEffects.Add("Variable Damage", VariableDamage);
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


        private static void Combat(CompanyRecord c)
        {
            List<Ship> hostiles = new();
            List<Ship> allies = new();
            List<PlayerUnit> playerUnits = new();
            hostiles.Add(new Ship(ShipType.AllShipTypes["ABT-A1"]));
            for(int i = 0; i < c.ActiveMission.Difficulty; ++i)
            {
                hostiles.Add(new Ship(ShipType.AllShipTypes["SX-EM1"]));
            }
            for(int i=0;i<c.DeployedShips.Count;++i)
            {
                playerUnits.Add(new PlayerUnit(c.DeployedShips[i], c.DeployedPilots[i]));
            }
            
            c.ActiveEncounter = new CombatEncounter(c.ActiveMission.Difficulty, playerUnits, hostiles, allies);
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
            foreach (KeyValuePair<string, Action<Combatant>> entry in EffectRegistry.ShipLevelEffects)
                WeaponEffects.Add(entry.Key, entry.Value);
        }
    }
}