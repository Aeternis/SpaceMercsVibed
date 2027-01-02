
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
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
            public Ship Vessel;
            public EffectRecord(string st, int pol=0, Ship ship=null)
            {
                this.Polarity = pol;
                this.ResultText = st;
                this.Vessel = ship;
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
            CompanyLevelEffects.Add("Lose Credits Low", LoseCreditsLow);
            CompanyLevelEffects.Add("Lose Credits Medium", LoseCreditsMedium);
            CompanyLevelEffects.Add("Lose Credits High", LoseCreditsHigh);
            CompanyLevelEffects.Add("Reduce Morale", ReduceMorale);
            CompanyLevelEffects.Add("Increase Morale", IncreaseMorale);
            CompanyLevelEffects.Add("Increase Hangar Efficiency", IncreaseHangarEfficiency);
            CompanyLevelEffects.Add("Decrease Hangar Efficiency", DecreaseHangarEfficiency);
            CompanyLevelEffects.Add("Reduce Hangar Efficiency", DecreaseHangarEfficiency);
            CompanyLevelEffects.Add("Increase Maintenance Efficiency", IncreaseMaintenanceEfficiency);
            CompanyLevelEffects.Add("Decrease Maintenance Efficiency", DecreaseMaintenanceEfficiency);
            CompanyLevelEffects.Add("Reduce Maintenance Efficiency", DecreaseMaintenanceEfficiency);
            CompanyLevelEffects.Add("Increase Fabricator Efficiency", IncreaseFabricatorEfficiency);
            CompanyLevelEffects.Add("Decrease Fabricator Efficiency", DecreaseFabricatorEfficiency);
            CompanyLevelEffects.Add("Gain Module", GainModule);
            CompanyLevelEffects.Add("Gain Weapon", GainWeapon);
            CompanyLevelEffects.Add("Gain Pilot", GainPilot);
            CompanyLevelEffects.Add("Gain Ship", GainShip);
            CompanyLevelEffects.Add("Combat", Combat);
            CompanyLevelEffects.Add("Combat Defend", CombatDefend);
            CompanyLevelEffects.Add("Combat Intercept", CombatIntercept);
            CompanyLevelEffects.Add(CompanyRecord.RemoveLocalTravelEffect, RemoveLocalTravel);
            CompanyLevelEffects.Add(CompanyRecord.RestoreLocalTravelEffect, RestoreLocalTravel);
            CompanyLevelEffects.Add(CompanyRecord.RemoveFtlTravelEffect, RemoveFtlTravel);
            CompanyLevelEffects.Add(CompanyRecord.RestoreFtlTravelEffect, RestoreFtlTravel);
            CompanyLevelEffects.Add(CompanyRecord.RemoveViewMissionsEffect, RemoveViewMissions);
            CompanyLevelEffects.Add(CompanyRecord.RestoreViewMissionsEffect, RestoreViewMissions);
            CompanyLevelEffects.Add(CompanyRecord.RemoveDeploySquadronEffect, RemoveDeploySquadron);
            CompanyLevelEffects.Add(CompanyRecord.RestoreDeploySquadronEffect, RestoreDeploySquadron);
            CompanyLevelEffects.Add(CompanyRecord.RemoveRefitShipEffect, RemoveRefitShip);
            CompanyLevelEffects.Add(CompanyRecord.RestoreRefitShipEffect, RestoreRefitShip);
            CompanyLevelEffects.Add(CompanyRecord.RemoveRepairShipEffect, RemoveRepairShip);
            CompanyLevelEffects.Add(CompanyRecord.RestoreRepairShipEffect, RestoreRepairShip);
            CompanyLevelEffects.Add(CompanyRecord.RemoveOpenCommsEffect, RemoveOpenComms);
            CompanyLevelEffects.Add(CompanyRecord.RestoreOpenCommsEffect, RestoreOpenComms);
            CompanyLevelEffects.Add(CompanyRecord.RemoveLifeSupportEffect, RemoveLifeSupport);
            CompanyLevelEffects.Add(CompanyRecord.RestoreLifeSupportEffect, RestoreLifeSupport);
            CompanyLevelEffects.Add(CompanyRecord.BreakRandomComponentEffect, BreakRandomComponent);
            CompanyLevelEffects.Add("Remove Accept Mission", RemoveDeploySquadron);
            CompanyLevelEffects.Add("Restore Accept Mission", RestoreDeploySquadron);
            CompanyLevelEffects.Add(CompanyRecord.RemoveFabricationEffect, RemoveFabrication);
            CompanyLevelEffects.Add(CompanyRecord.RestoreFabricationEffect, RestoreFabrication);
            CompanyLevelEffects.Add(CompanyRecord.RemoveStandardWeaponsFabEffect, RemoveStandardWeaponsFab);
            CompanyLevelEffects.Add(CompanyRecord.RestoreStandardWeaponsFabEffect, RestoreStandardWeaponsFab);
            CompanyLevelEffects.Add(CompanyRecord.RemoveAdvancedWeaponsFabEffect, RemoveAdvancedWeaponsFab);
            CompanyLevelEffects.Add(CompanyRecord.RestoreAdvancedWeaponsFabEffect, RestoreAdvancedWeaponsFab);
            for (int tier = 1; tier <= 6; tier++)
            {
                int level = tier;
                CompanyLevelEffects.Add(CompanyRecord.RemoveTierFabEffect(level), company => company?.RemoveModuleTierFab(level));
                CompanyLevelEffects.Add(CompanyRecord.RestoreTierFabEffect(level), company => company?.RestoreModuleTierFab(level));
                string techRemove = CompanyRecord.RemoveTechFabEffect(level);
                string techRestore = CompanyRecord.RestoreTechFabEffect(level);
                if (!string.IsNullOrEmpty(techRemove))
                    CompanyLevelEffects.Add(techRemove, company => company?.RemoveModuleTierFab(level));
                if (!string.IsNullOrEmpty(techRestore))
                    CompanyLevelEffects.Add(techRestore, company => company?.RestoreModuleTierFab(level));
            }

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
            ShipConfigurationEffects.Add("Increase Armor", IncreaseArmor);
            ShipConfigurationEffects.Add("Decrease Armor", DecreaseArmor);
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

        public static string CompanyUndoName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            string inverse = InverseEffectName(name);
            if (!string.IsNullOrEmpty(inverse) && CompanyLevelEffects.ContainsKey(inverse))
                return inverse;
            const string remove = "Remove ";
            if (name.StartsWith(remove, StringComparison.Ordinal))
            {
                string restore = "Restore " + name.Substring(remove.Length);
                if (CompanyLevelEffects.ContainsKey(restore))
                    return restore;
            }
            return null;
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
            if (module == null)
                return;
            CheckExplode(ship, module.InstalledLocation, combatant, module, null);
        }

        // Same roll and component result as a module. The caller decides when a weapon is eligible.
        public static void CheckExplode(Ship ship, ShipWeapon weapon, Combatant combatant)
        {
            if (weapon == null)
                return;
            CheckExplode(ship, weapon.InstalledLocation, combatant, null, weapon);
        }

        static void CheckExplode(Ship ship, ShipComponent part, Combatant combatant, ShipModule module, ShipWeapon weapon)
        {
            if (Seed == null)
                return;
            if (part == null || part.Destroyed)
                return;
            if (ship != null && part.PartOf != null && !ReferenceEquals(part.PartOf, ship))
                return;
            int roll = (Seed.Next() % 100) + 1;
            if (roll > 50)
                return;
            if (combatant != null)
            {
                if (weapon != null)
                    combatant.EquipmentExplosion(weapon, Seed);
                else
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

        public static void RegisterEffect(string effectText, int polarity, Ship ship = null)
        {
            EffectBuffer.Add(new EffectRecord(effectText, polarity, ship));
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

        public static int ConsequenceHeight()
        {
            int height = 0;
            for (int i = 0; i < EffectBuffer.Count; i++)
                height += EffectBuffer[i].Vessel != null ? 36 : 25;
            return height;
        }

        // Same colors as a resolved mission card: gains in green, losses in orange.
        public static int DrawConsequences(SpriteBatch sb, SpriteFont font, float x, float y, ContentManager content)
        {
            if (!HasEffects() || sb == null || font == null)
                return (int)y;
            y = DrawConsequenceGroup(sb, font, content, x + 10f, y, POSITIVE_RESULT, Color.LimeGreen);
            y = DrawConsequenceGroup(sb, font, content, x + 10f, y, NEUTRAL_RESULT, Color.LightGray);
            y = DrawConsequenceGroup(sb, font, content, x + 10f, y, NEGATIVE_RESULT, Color.Orange);
            return (int)y;
        }

        // Bounds of the lines DrawConsequences paints, using the same offsets.
        public static Rectangle MeasureConsequences(SpriteFont font, float x, float y)
        {
            if (!HasEffects() || font == null)
                return Rectangle.Empty;
            Rectangle bounds = Rectangle.Empty;
            bool any = false;
            y = MeasureConsequenceGroup(font, x + 10f, y, POSITIVE_RESULT, ref bounds, ref any);
            y = MeasureConsequenceGroup(font, x + 10f, y, NEUTRAL_RESULT, ref bounds, ref any);
            y = MeasureConsequenceGroup(font, x + 10f, y, NEGATIVE_RESULT, ref bounds, ref any);
            return any ? bounds : Rectangle.Empty;
        }

        static float DrawConsequenceGroup(SpriteBatch sb, SpriteFont font, ContentManager content, float x, float y, int polarity, Color color)
        {
            for (int i = 0; i < EffectBuffer.Count; i++)
            {
                EffectRecord rec = EffectBuffer[i];
                if (rec.Polarity != polarity)
                    continue;
                bool icon = rec.Vessel != null;
                y += icon ? 36f : 25f;
                float textX = x;
                float textY = y;
                if (icon)
                {
                    ShipSprites.DrawIcon(sb, content, rec.Vessel.Sprite, new Vector2(x, y));
                    textX = x + ShipSprites.IconSize + 6f;
                    float textH = font.MeasureString("Ay").Y * 0.95f;
                    textY = y + (ShipSprites.IconSize - textH) * 0.5f;
                }
                sb.DrawString(font, rec.ResultText ?? "", new Vector2(textX, textY), color, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
            }
            return y;
        }

        static float MeasureConsequenceGroup(SpriteFont font, float x, float y, int polarity, ref Rectangle bounds, ref bool any)
        {
            for (int i = 0; i < EffectBuffer.Count; i++)
            {
                EffectRecord rec = EffectBuffer[i];
                if (rec.Polarity != polarity)
                    continue;
                bool icon = rec.Vessel != null;
                y += icon ? 36f : 25f;
                float textX = x;
                float textY = y;
                if (icon)
                {
                    var iconRect = new Rectangle((int)x, (int)y, ShipSprites.IconSize, ShipSprites.IconSize);
                    bounds = any ? Rectangle.Union(bounds, iconRect) : iconRect;
                    any = true;
                    textX = x + ShipSprites.IconSize + 6f;
                    float textH = font.MeasureString("Ay").Y * 0.95f;
                    textY = y + (ShipSprites.IconSize - textH) * 0.5f;
                }
                Vector2 size = font.MeasureString(string.IsNullOrEmpty(rec.ResultText) ? " " : rec.ResultText) * 0.95f;
                var textRect = new Rectangle(
                    (int)textX,
                    (int)textY,
                    Math.Max(1, (int)Math.Ceiling(size.X)),
                    Math.Max(1, (int)Math.Ceiling(size.Y)));
                bounds = any ? Rectangle.Union(bounds, textRect) : textRect;
                any = true;
            }
            return y;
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
        private static void IncreaseArmor(Ship s)
        {
            if (s == null || s.components == null)
                return;
            for (int i = 0; i < s.components.Count; i++)
            {
                ShipComponent part = s.components[i];
                if (part == null)
                    continue;
                part.Armor++;
                part.MaxArmor++;
            }
        }
        private static void DecreaseArmor(Ship s)
        {
            if (s == null || s.components == null)
                return;
            for (int i = 0; i < s.components.Count; i++)
            {
                ShipComponent part = s.components[i];
                if (part == null)
                    continue;
                part.MaxArmor--;
                if (part.Armor > part.MaxArmor)
                    part.Armor = part.MaxArmor;
            }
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
            BeginCombat(c, CombatEncounter.DEPLOY_MEETING);
        }
        private static void CombatDefend(CompanyRecord c)
        {
            BeginCombat(c, CombatEncounter.DEPLOY_DEFEND);
        }
        private static void CombatIntercept(CompanyRecord c)
        {
            BeginCombat(c, CombatEncounter.DEPLOY_INTERCEPT);
        }
        private static void BeginCombat(CompanyRecord c, int deployment)
        {
            List<Ship> hostiles = new();
            List<Ship> allies = new();
            List<PlayerUnit> playerUnits = new();
            // Seeing a hostile does not enter it in the Datasphere. Salvage does.
            bool record = DatasphereLibrary.Recording;
            DatasphereLibrary.Recording = false;
            try
            {
                // The lead ship is always an Albatross Mk. I. Difficulty 0 or higher
                // adds that many ships plus one more, drawn with the starting-ship weights.
                // A negative difficulty fields only the Albatross.
                int difficulty = c.ActiveMission.Difficulty;
                hostiles.Add(new Ship(ShipType.AllShipTypes["ABT-A1"]));
                if (difficulty >= 0)
                {
                    int extra = difficulty + 1;
                    for (int i = 0; i < extra; i++)
                        hostiles.Add(new Ship(c.Generator.WeightedShipType()));
                }
                for (int i = 0; i < hostiles.Count; i++)
                    ApplySpawnWear(hostiles[i], difficulty);
            }
            finally
            {
                DatasphereLibrary.Recording = record;
            }
            for(int i=0;i<c.DeployedShips.Count;++i)
            {
                playerUnits.Add(new PlayerUnit(c.DeployedShips[i], c.DeployedPilots[i]));
            }
            
            c.ActiveEncounter = new CombatEncounter(c.ActiveMission.Difficulty, playerUnits, hostiles, allies, Seed, c, deployment);
        }

        // Below difficulty 3, each hostile has a 40% - 10% per difficulty point chance
        // to arrive with 1 to 3 crits on optional modules and weapons. Filling a crit
        // bar can destroy that system, and Check Explode may take the component with it.
        private static void ApplySpawnWear(Ship ship, int difficulty)
        {
            if (ship == null || ship.components == null || difficulty >= 3 || Seed == null)
                return;
            int chance = 40 - (10 * difficulty);
            if (chance <= 0)
                return;
            if ((Seed.Next() % 100) + 1 > chance)
                return;

            int hits = 1 + (Seed.Next() % 3);
            for (int hit = 0; hit < hits; hit++)
            {
                int eligible = CountWearTargets(ship);
                if (eligible == 0)
                    return;
                CritWearTarget(ship, Seed.Next() % eligible);
            }
        }

        private static int CountWearTargets(Ship ship)
        {
            int count = 0;
            for (int i = 0; i < ship.components.Count; i++)
            {
                ShipComponent part = ship.components[i];
                if (part == null || part.Destroyed)
                    continue;
                if (part.Weapons != null)
                {
                    for (int w = 0; w < part.Weapons.Count; w++)
                    {
                        ShipWeapon weapon = part.Weapons[w];
                        if (weapon != null && !weapon.Destroyed)
                            count++;
                    }
                }
                if (part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule module = part.Modules[m];
                    if (module != null && module.Optional && !module.Broken)
                        count++;
                }
            }
            return count;
        }

        private static void CritWearTarget(Ship ship, int pick)
        {
            for (int i = 0; i < ship.components.Count; i++)
            {
                ShipComponent part = ship.components[i];
                if (part == null || part.Destroyed)
                    continue;
                if (part.Weapons != null)
                {
                    for (int w = 0; w < part.Weapons.Count; w++)
                    {
                        ShipWeapon weapon = part.Weapons[w];
                        if (weapon == null || weapon.Destroyed)
                            continue;
                        if (pick == 0)
                        {
                            weapon.Crit();
                            return;
                        }
                        pick--;
                    }
                }
                if (part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule module = part.Modules[m];
                    if (module == null || !module.Optional || module.Broken)
                        continue;
                    if (pick == 0)
                    {
                        module.Crit(null);
                        return;
                    }
                    pick--;
                }
            }
        }
        private static void RemoveFabrication(CompanyRecord company)
        {
            company?.RemoveFabrication();
        }

        private static void RestoreFabrication(CompanyRecord company)
        {
            company?.RestoreFabrication();
        }

        private static void RemoveStandardWeaponsFab(CompanyRecord company)
        {
            company?.RemoveStandardWeaponsFab();
        }

        private static void RestoreStandardWeaponsFab(CompanyRecord company)
        {
            company?.RestoreStandardWeaponsFab();
        }

        private static void RemoveAdvancedWeaponsFab(CompanyRecord company)
        {
            company?.RemoveAdvancedWeaponsFab();
        }

        private static void RestoreAdvancedWeaponsFab(CompanyRecord company)
        {
            company?.RestoreAdvancedWeaponsFab();
        }

        private static void RemoveLocalTravel(CompanyRecord company)
        {
            company?.RemoveLocalTravel();
        }

        private static void RestoreLocalTravel(CompanyRecord company)
        {
            company?.RestoreLocalTravel();
        }

        private static void RemoveFtlTravel(CompanyRecord company)
        {
            company?.RemoveFtlTravel();
        }

        private static void RestoreFtlTravel(CompanyRecord company)
        {
            company?.RestoreFtlTravel();
        }

        private static void RemoveViewMissions(CompanyRecord company)
        {
            company?.RemoveViewMissions();
        }

        private static void RestoreViewMissions(CompanyRecord company)
        {
            company?.RestoreViewMissions();
        }

        private static void RemoveDeploySquadron(CompanyRecord company)
        {
            company?.RemoveDeploySquadron();
        }

        private static void RestoreDeploySquadron(CompanyRecord company)
        {
            company?.RestoreDeploySquadron();
        }

        private static void RemoveRefitShip(CompanyRecord company)
        {
            company?.RemoveRefitShip();
        }

        private static void RestoreRefitShip(CompanyRecord company)
        {
            company?.RestoreRefitShip();
        }

        private static void RemoveRepairShip(CompanyRecord company)
        {
            company?.RemoveRepairShip();
        }

        private static void RestoreRepairShip(CompanyRecord company)
        {
            company?.RestoreRepairShip();
        }

        private static void RemoveOpenComms(CompanyRecord company)
        {
            company?.RemoveOpenComms();
        }

        private static void RestoreOpenComms(CompanyRecord company)
        {
            company?.RestoreOpenComms();
        }

        private static void RemoveLifeSupport(CompanyRecord company)
        {
            if (company == null || !company.RemoveLifeSupport())
                return;
            RegisterEffect("Life support reduced to " + company.LifeSupportSystems + ".", NEGATIVE_RESULT);
        }

        private static void RestoreLifeSupport(CompanyRecord company)
        {
            if (company == null || !company.RestoreLifeSupport())
                return;
            RegisterEffect("Life support restored to " + company.LifeSupportSystems + ".", POSITIVE_RESULT);
        }

        // One working-order installation that has a broken effect. Parents are included.
        // Already broken, in progress, not installed, and empty broken-effect lists are left alone.
        // SetState changes only the chosen installation, so its children stay as they are.
        private static void BreakRandomComponent(CompanyRecord company)
        {
            if (company == null)
                return;
            Random random = company.Generator != null ? company.Generator.seed : null;
            if (random == null)
                random = Seed;
            if (random == null)
                return;
            var choices = new List<MothershipInstallation>();
            MothershipInstallation.CollectBreakable(company.Installations, choices);
            if (choices.Count == 0)
                return;
            MothershipInstallation pick = choices[random.Next() % choices.Count];
            if (pick == null || pick.Condition != MothershipCondition.WorkingOrder || !pick.HasBreakageEffects())
                return;
            pick.SetState(company, MothershipCondition.Broken);
            if (pick.Condition != MothershipCondition.Broken)
                return;
            string name = pick.Name ?? "";
            if (name.Length == 0)
                return;
            RegisterEffect(name + " is broken.", NEGATIVE_RESULT);
        }

        private static void NullEffect(CompanyRecord c)
        {
            RegisterEffect("No Consequences.", NEUTRAL_RESULT);
        }
        private static void LoseCreditsLow(CompanyRecord c)
        {
            LoseCredits(c, 2000);
        }
        private static void LoseCreditsMedium(CompanyRecord c)
        {
            LoseCredits(c, 5000);
        }
        private static void LoseCreditsHigh(CompanyRecord c)
        {
            LoseCredits(c, 10000);
        }
        private static void LoseCredits(CompanyRecord c, int credits)
        {
            RegisterEffect("Credits Lost: " + credits, NEGATIVE_RESULT);
            if (c != null)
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
            c.ChangeCrewMorale(-moraleValue);
            RegisterEffect("Company morale has reduced by "+moraleValue, NEGATIVE_RESULT);
        }
        private static void IncreaseMorale(CompanyRecord c)
        {
            int moraleValue = 1;
            c.ChangeCrewMorale(moraleValue);
            RegisterEffect("Company morale has increased by "+moraleValue, POSITIVE_RESULT);
        }
        private static void IncreaseHangarEfficiency(CompanyRecord company)
        {
            if (company == null || !company.IncreaseHangarEfficiency())
                return;
            RegisterEffect("Hangar efficiency has increased by 1", POSITIVE_RESULT);
        }
        private static void DecreaseHangarEfficiency(CompanyRecord company)
        {
            if (company == null || !company.DecreaseHangarEfficiency())
                return;
            RegisterEffect("Hangar efficiency has decreased by 1", NEGATIVE_RESULT);
        }
        private static void IncreaseMaintenanceEfficiency(CompanyRecord company)
        {
            if (company == null || !company.IncreaseMaintenanceEfficiency())
                return;
            RegisterEffect("Maintenance efficiency has increased by 1", POSITIVE_RESULT);
        }
        private static void DecreaseMaintenanceEfficiency(CompanyRecord company)
        {
            if (company == null || !company.DecreaseMaintenanceEfficiency())
                return;
            RegisterEffect("Maintenance efficiency has decreased by 1", NEGATIVE_RESULT);
        }
        private static void IncreaseFabricatorEfficiency(CompanyRecord company)
        {
            if (company == null || !company.IncreaseFabricatorEfficiency())
                return;
            RegisterEffect("Fabricator efficiency has increased by 1", POSITIVE_RESULT);
        }
        private static void DecreaseFabricatorEfficiency(CompanyRecord company)
        {
            if (company == null || !company.DecreaseFabricatorEfficiency())
                return;
            RegisterEffect("Fabricator efficiency has decreased by 1", NEGATIVE_RESULT);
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
        private static void GainPilot(CompanyRecord c)
        {
            if (c?.Generator == null)
                return;
            Pilot pilot = c.Generator.StartingPilot(c);
            RegisterEffect("Obtained pilot: " + pilot.PilotCallsign, POSITIVE_RESULT);
            if (c.ActiveMission != null)
            {
                if (c.ActiveMission.Reward == null)
                    c.ActiveMission.Reward = new RewardCollection();
                c.ActiveMission.Reward.Add(pilot);
            }
            else
            {
                if (c.Pilots == null)
                    c.Pilots = new List<Pilot>();
                c.Pilots.Add(pilot);
            }
        }
        private static void GainShip(CompanyRecord c)
        {
            if (c?.Generator == null)
                return;
            Ship ship = c.Generator.StartingShip(c);
            if (ship == null)
                return;
            RegisterEffect("Obtained ship: " + ship.DisplayName(), POSITIVE_RESULT, ship);
            if (c.ActiveMission != null)
            {
                if (c.ActiveMission.Reward == null)
                    c.ActiveMission.Reward = new RewardCollection();
                c.ActiveMission.Reward.Add(ship);
            }
            else
            {
                if (c.Ships == null)
                    c.Ships = new List<Ship>();
                c.Ships.Add(ship);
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