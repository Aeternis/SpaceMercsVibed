using System;
using System.Collections.Generic;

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
            List<GameEvent> events    = YamlGameLoader.LoadGameEvents(@"Data/Events");
            List<MissionCard> cards     = YamlGameLoader.LoadMissionCards(@"Data/Cards");
            List<MissionTemplate> missions = YamlGameLoader.LoadMissionTemplates(@"Data/Missions");
            
            company.Generator = new Generator(seed, missions, events, cards);

            return company;
        }
    }
}