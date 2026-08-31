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
        public static Random seed;
        public static void PopulateGenerator(Random seed)
        {
            Generator.seed = seed;
            ShipType _franken_1 = new ShipType("FKN-A-5", "FrankenShip A-5", ShipClass.EXPLORER, 15, 25, 1, 0, 1, 3);
            ShipType _franken_2 = new ShipType("FKN-A-9", "FrankenShip A-9", ShipClass.EXPLORER, 10, 25, 1, 3, 0, 1);
            ShipType _franken_3 = new ShipType("FKN-A-0", "FrankenShip A-0", ShipClass.EXPLORER, 10, 25, 1, 1, 1, 1);
            MissionTemplate _mission_1 = new MissionTemplate("Patrol", 3, 15000, 0, 6, 14, 1, "Support local customs enforcement by sweeping an area of space for suspicious activity.");
            MissionTemplate _mission_2 = new MissionTemplate("Intercept", 1, 25000, 2, 6, 14, 1, "Intercept a known enemy force and engage it before it can continue its mission.");
            MissionTemplate _mission_3 = new MissionTemplate("Guard", 5, 25000, 2, 6, 14, 1, "Defend employer's assets against trouble for a set duration.");
        }

        public static void GenerateNewMissions(CompanyRecord company)
        {
            for(int i=0;i<company.RollNDice(2, 3); ++i)
            {
                MissionTemplate chosenType = null;
                int totalseeds = 0;
                foreach(String key in MissionTemplate.MissionTemplates.Keys)
                {
                    totalseeds += MissionTemplate.MissionTemplates[key].Rarity;
                }
                int selection = seed.Next() % totalseeds;
                
                foreach(String key in MissionTemplate.MissionTemplates.Keys)
                {
                    selection -= MissionTemplate.MissionTemplates[key].Rarity;
                    if(selection < 0)
                    {
                        chosenType = MissionTemplate.MissionTemplates[key];
                    }
                }
                Mission m = chosenType.GenerateMission(company);
                company.Missions.Add(m);
            }
        }
        public static Pilot StartingPilot(CompanyRecord company)
        {
            string callsign = "Spiff";
            string firstname = "Tracer";
            string lastname = "Bullet";
            int startingXp = 0;
            int numQuirks = 0;

            startingXp = company.RollNDice(10-company.Difficulty, 100);
            numQuirks = company.RollNDice(5-company.Difficulty, 2);
            callsign = callsign + numQuirks.ToString();
            return new Pilot(callsign, firstname, lastname, startingXp, numQuirks);
        }
        public static Ship StartingShip(CompanyRecord company)
        {

            int totalseeds = 0;
            ShipType chosenType = null;
            foreach(String key in ShipType.ShipTypes.Keys)
            {
                totalseeds += ShipType.ShipTypes[key].rarity;
            }
            int selection = company.seed.Next() % totalseeds;
            
            foreach(String key in ShipType.ShipTypes.Keys)
            {
                selection -= ShipType.ShipTypes[key].rarity;
                if(selection < 0)
                {
                    chosenType = ShipType.ShipTypes[key];
                }
            }
            

            return new Ship(chosenType.identifier, chosenType.name, chosenType.armor, chosenType.structure, chosenType.shipclass, chosenType.modCpu + chosenType.shipclass.baseCpu,  chosenType.modEng + chosenType.shipclass.baseEng,  chosenType.modWep + chosenType.shipclass.baseWep);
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
            public ShipClass shipclass = null;

            public static Dictionary<String, ShipType> ShipTypes = new Dictionary<String, ShipType>();

            public ShipType(String i, String n, ShipClass sc, int a, int s, int r, int mc, int me, int mw)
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
                if (ShipTypes.GetValueOrDefault(this.identifier, null) == null)
                {
                    ShipTypes.Add(this.identifier, this);
                }
            }
        }
    }
    public class CardPool
    {
        public Dictionary<string, string[]> CardTemplates;
        public Dictionary<string, string[]> CardsRemaining;
        public List<string> CardsInPool;

        public static CardPool DEFAULT_POOL = new CardPool(1);

        public CardPool(int poolId)
        {
            CardTemplates = new Dictionary<string, string[]>();
            CardsRemaining = new Dictionary<string, string[]>();
            if(poolId == 1)
            {
                CardTemplates.Add("Nothing1", ["Nothing", "Your pilots detect an inbound ship. When hailed, it changes course to avoid the squadron.", MissionCard.CARD_OPTION_ACCEPT]);
                CardTemplates.Add("Nothing2", ["Nothing", "Your pilots chatter idly about their romantic conquests at the last port on what's supposed to be a recorded operations channel.", MissionCard.CARD_OPTION_ACCEPT]);
                CardTemplates.Add("Nothing3", ["Nothing", "Your employer sends a message demanding your status. You divert your attention from the tactical plot to draft a diplomatic response.", MissionCard.CARD_OPTION_ACCEPT]);
            }
            foreach(string key in CardTemplates.Keys)
            {
                CardsRemaining.Add(key, CardTemplates[key]);
            }
        }
        public MissionCard Draw(Boolean replacement=false)
        {
            int choice = Generator.seed.Next() % CardsRemaining.Keys.Count;
            string selection = CardsRemaining.Keys.ToArray()[choice];

            string[] template = CardsRemaining[selection];
            if(!replacement)
            {
                CardsRemaining.Remove(selection);
                if(CardsRemaining.Keys.Count == 0)
                {
                    foreach(string key in CardTemplates.Keys)
                    {
                        CardsRemaining.Add(key, CardTemplates[key]);
                    }
                }
            }
            return new MissionCard(template[0], template[1], template[2]);
        } 
    }
}