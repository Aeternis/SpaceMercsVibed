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
            string eventsPath = Path.Combine(baseDir, "GameData", "events");
            string cardsPath = Path.Combine(baseDir, "GameData", "cards");
            string missionsPath = Path.Combine(baseDir, "GameData", "missions");

            List<MissionCard> cards     = YamlGameLoader.LoadMissionCards(cardsPath);
            List<MissionTemplate> missions = YamlGameLoader.LoadMissionTemplates(missionsPath);
            List<GameEvent> events    = YamlGameLoader.LoadGameEvents(eventsPath);
            
            company.Generator = new Generator(seed, missions, events, cards);

            return company;
        }
    }
}