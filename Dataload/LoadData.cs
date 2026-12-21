using System;
using System.Collections.Generic;
using System.IO;

namespace SpaceMercsVibed
{
    public class DataLoader
    {
        public CompanyRecord NewRun() 
        {
            // At startup
            Random seed = new Random();
            CompanyRecord company = new CompanyRecord();
            EffectRegistry.PopulateSideEffects(seed);

            // Load everything
            
            string baseDir = AppContext.BaseDirectory;          // or AppDomain.CurrentDomain.BaseDirectory
            string cardsPath = Path.Combine(baseDir, "GameData", "cards");
            string missionsPath = Path.Combine(baseDir, "GameData", "missions");
            string eventsPath = Path.Combine(baseDir, "GameData", "events");
            string weaponsPath = Path.Combine(baseDir, "GameData", "weapons");
            string shipsPath = Path.Combine(baseDir, "GameData", "ships");

            List<CardTemplate> cards     = YamlGameLoader.LoadMissionCards(cardsPath);
            List<MissionTemplate> missions = YamlGameLoader.LoadMissionTemplates(missionsPath);
            List<GameEvent> events    = YamlGameLoader.LoadGameEvents(eventsPath);
            List<ShipWeapon> weapons    = YamlGameLoader.LoadShipWeapons(weaponsPath);
            List<ShipType> ships    = YamlGameLoader.LoadShipTypes(shipsPath);
            
            company.Generator = new Generator(seed, missions, events, cards, ships, weapons);

            return company;
        }
    }
}