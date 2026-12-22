
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public static class EffectRegistry
    {
        public static readonly Dictionary<string, Action<CompanyRecord>> CompanyLevelEffects = new();
        private static Random Seed;
        
        // Example registration (call this at startup)
        public static void PopulateSideEffects(Random seed)
        {
            Seed = seed;
            CompanyLevelEffects.Clear();
            CompanyLevelEffects.Add("None", null);
            CompanyLevelEffects.Add("Low Reward", LowCreditReward);
            CompanyLevelEffects.Add("High Reward", HighCreditReward);
            CompanyLevelEffects.Add("Reduce Morale", ReduceMorale);
            CompanyLevelEffects.Add("Increase Morale", IncreaseMorale);
        }

        private static void LowCreditReward(CompanyRecord c)
        {
            c.Credits += 1000 + (Seed.Next() % 11) * 100;
        }
        private static void HighCreditReward(CompanyRecord c)
        {
            c.Credits += 2500 + (Seed.Next() % 11) * 150;
        } 
        private static void ReduceMorale(CompanyRecord c)
        {
            c.ChangeCrewMorale(-1);
        }
        private static void IncreaseMorale(CompanyRecord c)
        {
            c.ChangeCrewMorale(1);
        }
    }
    public static class WeaponEffectDictionary
    {
        public static readonly Dictionary<string, Action<CombatUnit>> WeaponEffects = new();
        private static Random Seed;

        public static void PopulateWeaponEffects(Random seed)
        {
            WeaponEffects.Clear();
            WeaponEffects.Add("Weak Ion", WeakIonPulse);
            WeaponEffects.Add("Standard Ion", StandardIonPulse);
            WeaponEffects.Add("Mark Target", MarkTarget);
            WeaponEffects.Add("Variable Damage", VariableDamage);
        }
        private static void WeakIonPulse(CombatUnit s)
        {
            
        }
        private static void StandardIonPulse(CombatUnit s)
        {
            
        }
        
        private static void MarkTarget(CombatUnit s)
        {
            
        }
        private static void VariableDamage(CombatUnit s)
        {
            
        }
    }
}