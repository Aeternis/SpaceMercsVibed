using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Reflection.Metadata;
using System.Threading;

namespace SpaceMercsVibed
{
    public class Generator
    {
        public Random seed;
        public List<MissionTemplate> MissionTemplates;
        public List<CardTemplate> CardTemplates;
        public List<GameEvent> Events;
        public List<GameEvent> EventsDeck;
        public Generator(Random r, List<MissionTemplate> missions, List<GameEvent> events, List<CardTemplate> cards, List<ShipType> ships, List<ShipWeaponType> weapon_types, List<ShipWeapon> weapons, List<ShipModule> modules)
        {
            seed = r;
            MissionTemplates = missions;
            Events = events;
            CardTemplates = cards;
            HullType.PopulateHullTypes();
            WeaponEffectDictionary.PopulateWeaponEffects(seed);
            CardTemplate.AllCardTemplates.Clear();
            MissionTemplate.AllMissionTemplates.Clear();
            GameEvent.AllGameEvents.Clear();
            ShipWeapon.AllWeapons.Clear();
            ShipModule.AllShipModules.Clear();
            ShipType.AllShipTypes.Clear();
            ShipWeaponType.AllWeaponTypes.Clear();
            foreach(CardTemplate template in CardTemplates)
            {
                CardTemplate.AllCardTemplates.Add(template.Name, template);
            }
            foreach(MissionTemplate template in MissionTemplates)
            {
                MissionTemplate.AllMissionTemplates.Add(template.Name, template);
            }
            foreach(GameEvent gameEvent in Events)
            {
                GameEvent.AllGameEvents.Add(gameEvent.Title, gameEvent);
            }
            foreach(ShipWeaponType weaponType in weapon_types)
            {
                ShipWeaponType.AllWeaponTypes.Add(weaponType.Name, weaponType);
            }
            foreach(ShipWeapon weapon in weapons)
            {
                weapon.WeaponType = ShipWeaponType.AllWeaponTypes[weapon.TypeStr];
                weapon.WeaponEffects.Clear();
                foreach(string effectName in weapon.EffectStrings)
                {
                    weapon.WeaponEffects.Add(WeaponEffectDictionary.WeaponEffects[effectName]);
                }
                ShipWeapon.AllWeapons.Add(weapon.Name, weapon);
            }
            foreach(ShipModule module in modules)
            {
                ShipModule.AllShipModules.Add(module.Name, module);
            }
            foreach(ShipType shiptype in ships)
            {
                shiptype.HullType = HullType.AllHullTypes[shiptype.HullTypeStr];
                shiptype.Weapons.Clear();
                foreach(string weaponRecord in shiptype.DefaultWeapons)
                {
                    string[] weaponRecordSplit = weaponRecord.Split("|");
                    shiptype.Weapons.Add(ShipWeapon.AllWeapons[weaponRecordSplit[0]]);
                }
                ShipType.AllShipTypes.Add(shiptype.Identifier, shiptype);
            }

            /*ShipType _franken_1 = new ShipType("FKN-A-5", "FrankenShip A-5", HullType.EXPLORER, 15, 25, 1, 0, 1, 3, 150);
            ShipType _franken_2 = new ShipType("FKN-A-9", "FrankenShip A-9", HullType.EXPLORER, 10, 25, 1, 3, 0, 3, 150);
            ShipType _franken_3 = new ShipType("FKN-A-0", "FrankenShip A-0", HullType.EXPLORER, 10, 25, 1, 1, 1, 3, 100);
            ShipType albatross = new ShipType("ABT-A1", "Albatross Mk. I", HullType.EXPLORER, 10, 25, 1, 2, 3, 0, 200);*/
        }
        /*public static void PopulateGenerator(Random seed)
        {
            MissionTemplate _mission_1 = new MissionTemplate("Patrol", 3, 15000, 0, 6, 14, 1, "Support local customs enforcement by sweeping an area of space for suspicious activity.");
        }*/

        public int RollDie(int sides)
        {
            return (seed.Next() % sides) + 1;
        }
        public int RollNDice(int count, int sides)
        {
            int total = 0;
            for(int i=0; i<count; ++i)
            {
                total += RollDie(sides);
            }
            return total;
        }
        public void GenerateNewMissions(CompanyRecord company)
        {
            // One check for the whole batch. A roll of 2–6 can still carry the board past eight.
            if (company.PostedMissionCount() >= 8)
                return;

            for(int i=0;i<RollNDice(2, 3); ++i)
            {
                // Rarity is a weight, matching ship, module, and weapon picks.
                List<MissionTemplate> weighted = new List<MissionTemplate>();
                foreach(MissionTemplate option in MissionTemplates)
                {
                    for(int ticket = 0; ticket < option.Rarity; ++ticket)
                        weighted.Add(option);
                }
                if(weighted.Count == 0)
                    continue;

                MissionTemplate chosenType = weighted[seed.Next() % weighted.Count];
                company.Missions.Add(chosenType.GenerateMission(company, this));
            }
        }
        public GameEvent TriggerNewEvent(CompanyRecord c)
        {
            if (GameEvent.AllGameEvents == null || GameEvent.AllGameEvents.Count == 0)
                return null;
            var open = new List<GameEvent>();
            foreach (GameEvent ev in GameEvent.AllGameEvents.Values)
            {
                if (ev != null && !HeroPilots.OffersHiredHero(ev, c))
                    open.Add(ev);
            }
            if (open.Count == 0)
                return null;
            return open[seed.Next() % open.Count];
        }
        public Pilot StartingPilot(CompanyRecord company)
        {
            int startingXp = RollNDice(10-company.Difficulty, 100);
            int numQuirks = RollNDice(5-company.Difficulty, 2);
            HashSet<string> used = PilotNames.RosterCallsigns(company);
            List<Pilot> pending = company?.ActiveMission?.Reward?.pilots;
            if (pending != null)
            {
                for (int i = 0; i < pending.Count; i++)
                {
                    Pilot held = pending[i];
                    if (held != null && !string.IsNullOrWhiteSpace(held.PilotCallsign))
                        used.Add(held.PilotCallsign);
                }
            }
            PilotNames.Drawn drawn = PilotNames.Draw(seed, used, "Spiff", "Tracer", "Bullet");
            return new Pilot(drawn.Callsign, drawn.FirstName, drawn.LastName, startingXp, numQuirks);
        }
        // Rarity is a weight. Each point is one ticket, the same draw used for a new company's ships.
        public ShipType WeightedShipType()
        {
            List<ShipType> allShipsByWeight = new List<ShipType>();
            foreach (string key in ShipType.AllShipTypes.Keys)
            {
                ShipType option = ShipType.AllShipTypes[key];
                for (int i = 0; i < option.Rarity; ++i)
                    allShipsByWeight.Add(option);
            }
            int selection = seed.Next() % allShipsByWeight.Count;
            return allShipsByWeight[selection];
        }

        public Ship StartingShip(CompanyRecord company)
        {
            ShipType chosenType = WeightedShipType();
            return new Ship(chosenType.Identifier, chosenType.Name, chosenType.TotalArmor, chosenType.TotalStructure, chosenType, chosenType.CpuMod + chosenType.HullType.baseCpu,  chosenType.EngMod + chosenType.HullType.baseEng,  chosenType.WepMod + chosenType.HullType.baseWep, chosenType.Upkeep);
        }
        public ShipModule RandomModule()
        {
            ShipModule chosenModule = null;

            
            List<ShipModule> allModulesByWeight = new List<ShipModule>();
            foreach(String key in ShipModule.AllShipModules.Keys)
            {
                ShipModule option = ShipModule.AllShipModules[key];
                for(int i=0;i<option.Rarity;++i) 
                {
                    allModulesByWeight.Add(ShipModule.AllShipModules[key]);
                }
            }
            int selection = seed.Next() % allModulesByWeight.Count;
            
            chosenModule = allModulesByWeight[selection];

            return chosenModule.Clone();
        }
        
        public ShipWeapon RandomWeapon()
        {
            ShipWeapon chosenWeapon = null;

            List<ShipWeapon> allWeaponsByWeight = new List<ShipWeapon>();
            foreach(String key in ShipWeapon.AllWeapons.Keys)
            {
                ShipWeapon option = ShipWeapon.AllWeapons[key];
                for(int i=0;i<option.Rarity;++i) 
                {
                    allWeaponsByWeight.Add(ShipWeapon.AllWeapons[key]);
                }
            }
            int selection = seed.Next() % allWeaponsByWeight.Count;
            
            chosenWeapon = allWeaponsByWeight[selection];

            return chosenWeapon;
        }
    }

    public class CardTemplate
    {
        public string Name; // unique name
        public string Title; // Display Title
        public string Text;
        public List<CardChoice> CardChoices;

        public static Dictionary<string, CardTemplate> AllCardTemplates = new Dictionary<string, CardTemplate>();
        public CardTemplate()
        {
            Name="";
            Title="";
            Text="";
            CardChoices=new List<CardChoice>();
        }
        /*public CardTemplate(string name, string title, string description, string cardoption)
        {
            Name=name;
            Title=title;
            Description=description;
            foreach(string key in cardoption.Split(cardoption))
            {
                if(CardChoice.AllCardChoices.GetValueOrDefault(key, null) == null)
                {
                    CardChoices.Add(new CardChoice(key));
                }
                else
                {
                    CardChoices.Add(CardChoice.AllCardChoices[key]);
                }
            }
            if(CardChoices.Count == 0)
            {
                throw new ArgumentException("Cannot instantiate a GameEvent with zero choices: "+title);
            }
        }*/
    }
    public class CardPool
    {
        public List<CardTemplate> CardTemplates;
        private List<CardTemplate> CardsRemaining;

        public int ShuffleAt = 0;

        public CardPool()
        {
            CardTemplates = new List<CardTemplate>();
            CardsRemaining = new List<CardTemplate>();
        }
        /*public CardPool(int poolId)
        {
            CardTemplates = new List<CardTemplate>();
            CardsRemaining = new List<CardTemplate>();
            if(poolId == 1)
            {
                CardTemplates.Add(new CardTemplate("Nothing1", "Close Call", "Your pilots detect an inbound ship. When hailed, it changes course to avoid the squadron.", ""));
                CardTemplates.Add(new CardTemplate("Nothing2", "Nothing Happens", "Your pilots chatter idly about their romantic conquests at the last port on what's supposed to be a recorded operations channel.", ""));
                CardTemplates.Add(new CardTemplate("Nothing3", "Status Report", "Your employer sends a message demanding your status. You divert your attention from the tactical plot to draft a diplomatic response.", ""));
            }
            foreach(CardTemplate item in CardTemplates)
            {
                CardsRemaining.Add(item);
            }
        }*/
        public CardPool(List<string> cardnames)
        {
            CardTemplates = new List<CardTemplate>();
            CardsRemaining = new List<CardTemplate>();
            foreach(string name in cardnames)
            {
                CardTemplate ct = CardTemplate.AllCardTemplates.GetValueOrDefault(name, null);
                if(ct != null)
                {
                    CardTemplates.Add(ct);
                    if(ct.CardChoices.Count == 0)
                    {
                    throw new ArgumentException("Card template with 0 choices: "+name);
                    }
                }
                else
                {
                    throw new ArgumentException("Invalid card name: "+name);
                }
            }
            foreach(CardTemplate item in CardTemplates)
            {
                CardsRemaining.Add(item);
            }
        }
        public void CheckShuffleCards()
        {
            if(CardsRemaining.Count <= ShuffleAt) 
            {
                CardsRemaining.Clear();
                foreach(CardTemplate card in CardTemplates)
                {
                    CardsRemaining.Add(card);
                }
            }
        }
        public MissionCard Draw(Generator g, Boolean replacement=false)
        {
            // this is easier than fixing dataload to prime the cards remaining
            CheckShuffleCards();
            int choice = g.seed.Next() % CardsRemaining.Count;

            CardTemplate template = CardsRemaining[choice];
            if(!replacement)
            {
                CardsRemaining.Remove(template);
                CheckShuffleCards();
            }
            return new MissionCard(template.Name, template.Title, template.Text, template.CardChoices);
        } 
    }
}