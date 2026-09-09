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
        public Generator(Random r, List<MissionTemplate> missions, List<GameEvent> events, List<CardTemplate> cards)
        {
            seed = r;
            MissionTemplates = missions;
            Events = events;
            CardTemplates = cards;

            foreach(CardTemplate template in CardTemplates)
            {
                CardTemplate.AllCardTemplates.Add(template.Name, template);
                foreach(CardChoice choice in template.CardChoices)
                {
                    CardChoice.AllCardChoices.Add(choice.Text, choice);
                }
            }
            foreach(MissionTemplate template in MissionTemplates)
            {
                MissionTemplate.AllMissionTemplates.Add(template.Name, template);
            }
            foreach(GameEvent gameEvent in Events)
            {
                GameEvent.AllGameEvents.Add(gameEvent.Title, gameEvent);
            }

            ShipType _franken_1 = new ShipType("FKN-A-5", "FrankenShip A-5", ShipClass.EXPLORER, 15, 25, 1, 0, 1, 3, 150);
            ShipType _franken_2 = new ShipType("FKN-A-9", "FrankenShip A-9", ShipClass.EXPLORER, 10, 25, 1, 3, 0, 3, 150);
            ShipType _franken_3 = new ShipType("FKN-A-0", "FrankenShip A-0", ShipClass.EXPLORER, 10, 25, 1, 1, 1, 3, 100);
            ShipType albatross = new ShipType("ABT-A1", "Albatross Mk. I", ShipClass.EXPLORER, 10, 25, 1, 2, 3, 0, 200);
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
            for(int i=0;i<RollNDice(2, 3); ++i)
            {
                MissionTemplate chosenType = null;
                int selection = seed.Next() %  MissionTemplates.Count;

                chosenType = MissionTemplates[selection];

                Mission m = chosenType.GenerateMission(company, this);
                company.Missions.Add(m);
            }
        }
        public GameEvent TriggerNewEvent(CompanyRecord c)
        {
            return null;
            // new GameEvent("False Alarm", "The alert klaxon sounds, but by the time you get to the bridge, it has ceased.", CardChoice.CARD_OPTION_OK, []);
        }
        public Pilot StartingPilot(CompanyRecord company)
        {
            string callsign = "Spiff";
            string firstname = "Tracer";
            string lastname = "Bullet";
            int startingXp = 0;
            int numQuirks = 0;

            startingXp = RollNDice(10-company.Difficulty, 100);
            numQuirks = RollNDice(5-company.Difficulty, 2);
            callsign = callsign + numQuirks.ToString();
            
            return new Pilot(callsign, firstname, lastname, startingXp, numQuirks);
        }
        public Ship StartingShip(CompanyRecord company)
        {

            ShipType chosenType = null;
            List<ShipType> allShipsByWeight = new List<ShipType>();
            foreach(String key in ShipType.ShipTypes.Keys)
            {
                ShipType option = ShipType.ShipTypes[key];
                for(int i=0;i<option.rarity;++i) 
                {
                    allShipsByWeight.Add(ShipType.ShipTypes[key]);
                }
            }
            int selection = seed.Next() % allShipsByWeight.Count;
            
            chosenType = allShipsByWeight[selection];
            
            return new Ship(chosenType.identifier, chosenType.name, chosenType.armor, chosenType.structure, chosenType.shipclass, chosenType.modCpu + chosenType.shipclass.baseCpu,  chosenType.modEng + chosenType.shipclass.baseEng,  chosenType.modWep + chosenType.shipclass.baseWep, chosenType.Upkeep);        }
    }
    public class ShipType
    {
        public int rarity=1;
        public string name = "";
        public string identifier = "";
        public int armor = 0;
        public int structure = 0;
        public int modCpu = 0;
        public int modWep = 0;
        public int modEng = 0;
        public int Upkeep = 0;
        public ShipClass shipclass = null;

        public static Dictionary<String, ShipType> ShipTypes = new Dictionary<String, ShipType>();

        public ShipType(String i, String n, ShipClass sc, int a, int s, int r, int mc, int me, int mw, int upk)
        {
            rarity = r;
            armor = a;
            structure = s;
            identifier = i;
            name = n;
            shipclass = sc;
            modCpu = mc;
            modWep = mw;
            modEng = me;
            Upkeep = upk;
            if (ShipTypes.GetValueOrDefault(this.identifier, null) == null)
            {
                ShipTypes.Add(this.identifier, this);
            }
        }
    }
    public class CardTemplate
    {
        public string Name;
        public string Title;
        public string Description;
        public List<CardChoice> CardChoices;

        public static Dictionary<string, CardTemplate> AllCardTemplates = new Dictionary<string, CardTemplate>();
        public CardTemplate()
        {
            Name="";
            Title="";
            Description="";
            CardChoices=new List<CardChoice>();
        }
        public CardTemplate(string name, string title, string description, string cardoption)
        {
            Name=name;
            Title=title;
            Description=description;
            foreach(string key in cardoption.Split(cardoption))
            {
                if(CardChoice.AllCardChoices.GetValueOrDefault(key, null) == null)
                {
                    CardChoices.Add(new CardChoice(key, key));
                }
                else
                {
                    CardChoices.Add(CardChoice.AllCardChoices[key]);
                }
            }
            if(CardChoices.Count == 0)
            {
                CardChoices.Add(CardChoice.CARD_OPTION_OK);   
            }
        }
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
                    CardTemplates.Add(ct);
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
            return new MissionCard(template.Title, template.Description, template.CardChoices);
        } 
    }
}