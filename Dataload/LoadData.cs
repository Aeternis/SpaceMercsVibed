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
            PilotNames.Clear();
            HeroPilots.Clear();
            MothershipInstallation.ClearCatalog();
        }

        // The codex screen needs names and completion totals. A live run already has them.
        // NewRun replaces the seed and the company generator, so it runs only while the tables are empty.
        public static void EnsureCatalogs()
        {
            bool ships = ShipType.AllShipTypes != null && ShipType.AllShipTypes.Count > 0;
            bool weapons = ShipWeapon.AllWeapons != null && ShipWeapon.AllWeapons.Count > 0;
            bool modules = ShipModule.AllShipModules != null && ShipModule.AllShipModules.Count > 0;
            if (ships && weapons && modules)
                return;
            try
            {
                new DataLoader().NewRun();
            }
            catch (Exception)
            {
            }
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
            string pilotsPath = Path.Combine(baseDir, "GameData", "pilots", "generated_pilots.yaml");
            string heroesPath = Path.Combine(baseDir, "GameData", "pilots", "hero_pilots.yaml");
            string mothershipPath = Path.Combine(baseDir, "GameData", "mothership");

            // PopulateSideEffects already cleared the effect map. Register hero gains
            // before events and cards, so "Gain Hero {callsign}" resolves.
            HeroPilots.Load(heroesPath);
            HeroPilots.RegisterEffects();

            List<CardTemplate> cards     = YamlGameLoader.LoadMissionCards(cardsPath);
            List<MissionTemplate> missions = YamlGameLoader.LoadMissionTemplates(missionsPath);
            List<GameEvent> events    = YamlGameLoader.LoadGameEvents(eventsPath);
            RequireChoiceEffects(cards, events);
            List<ShipWeaponType> weapon_types    = YamlGameLoader.LoadShipWeaponTypes(weaponTypesPath);
            List<ShipWeapon> weapons    = YamlGameLoader.LoadShipWeapons(weaponsPath);
            List<ShipModule> modules    = YamlGameLoader.LoadShipModules(modulesPath);
            List<ShipType> ships    = YamlGameLoader.LoadShipTypes(shipsPath);
            PilotNames.Load(pilotsPath);
            MothershipInstallation.TakeCatalog(YamlGameLoader.LoadAllFromDirectory<MothershipInstallation>(mothershipPath));
            company.Installations = MothershipInstallation.CloneCatalog();
            company.SyncTravelBlocksFromInstallations();
            company.SyncFabricatorFromInstallations();
            company.SyncLifeSupportFromInstallations();

            company.Generator = new Generator(seed, missions, events, cards, ships, weapon_types, weapons, modules);

            return company;
        }

        static void RequireChoiceEffects(List<CardTemplate> cards, List<GameEvent> events)
        {
            if (cards != null)
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    List<CardChoice> choices = cards[i]?.CardChoices;
                    if (choices == null)
                        continue;
                    for (int c = 0; c < choices.Count; c++)
                        choices[c]?.RequireKnownEffects();
                }
            }

            var seen = new HashSet<GameEvent>();
            if (events == null)
                return;
            for (int i = 0; i < events.Count; i++)
                RequireEventEffects(events[i], seen);
        }

        static void RequireEventEffects(GameEvent ev, HashSet<GameEvent> seen)
        {
            if (ev == null || !seen.Add(ev))
                return;
            if (ev.Choices != null)
            {
                for (int i = 0; i < ev.Choices.Count; i++)
                    ev.Choices[i]?.RequireKnownEffects();
            }
            RequireEventEffects(ev.SequentialEvent, seen);
        }
    }
}