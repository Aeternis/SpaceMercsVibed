using System;
using System.Collections.Generic;
using System.IO;

namespace SpaceMercsVibed
{
    public class DataLoader
    {
        /// <summary>
        /// Static catalogs outlive a company. A new run replaces them, so wipe
        /// every game-data table before this setup fills it again.
        /// </summary>
        public static void ResetLoadedCatalogs()
        {
            EffectRegistry.CompanyLevelEffects.Clear();
            EffectRegistry.CombatantLevelEffects.Clear();
            WeaponEffectDictionary.WeaponEffects.Clear();
            HullType.AllHullTypes.Clear();
            CardTemplate.AllCardTemplates.Clear();
            MissionTemplate.AllMissionTemplates.Clear();
            GameEvent.AllGameEvents.Clear();
            ShipWeapon.AllWeapons.Clear();
            ShipModule.AllShipModules.Clear();
            ShipType.AllShipTypes.Clear();
        }

        public CompanyRecord NewRun() 
        {
            // At startup
            Random seed = new Random();
            CompanyRecord company = new CompanyRecord();
            ResetLoadedCatalogs();
            EffectRegistry.PopulateSideEffects(seed);

            // Load everything
            
            string baseDir = AppContext.BaseDirectory;          // or AppDomain.CurrentDomain.BaseDirectory
            string cardsPath = Path.Combine(baseDir, "GameData", "cards");
            string missionsPath = Path.Combine(baseDir, "GameData", "missions");
            string eventsPath = Path.Combine(baseDir, "GameData", "events");
            string weaponTypesPath = Path.Combine(baseDir, "GameData", "weapon_types");
            string weaponsPath = Path.Combine(baseDir, "GameData", "weapons");
            string modulesPath = Path.Combine(baseDir, "GameData", "modules");
            string shipsPath = Path.Combine(baseDir, "GameData", "ships");

            List<CardTemplate> cards     = YamlGameLoader.LoadMissionCards(cardsPath);
            List<MissionTemplate> missions = YamlGameLoader.LoadMissionTemplates(missionsPath);
            List<GameEvent> events    = YamlGameLoader.LoadGameEvents(eventsPath);
            List<ShipWeaponType> weapon_types    = YamlGameLoader.LoadShipWeaponTypes(weaponTypesPath);
            List<ShipWeapon> weapons    = YamlGameLoader.LoadShipWeapons(weaponsPath);
            List<ShipModule> modules    = YamlGameLoader.LoadShipModules(modulesPath);
            List<ShipType> ships    = YamlGameLoader.LoadShipTypes(shipsPath);
            
            company.Generator = new Generator(seed, missions, events, cards, ships, weapon_types, weapons, modules);

            return company;
        }
    }
}