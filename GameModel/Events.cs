using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Reflection.Metadata;
using System.Security;
using System.Security.Cryptography.X509Certificates;

namespace SpaceMercsVibed
{
    public class GameEvent
    {
        public string Title;
        public string Description;

        public GameEvent SequentialEvent = null;
        public List<CardChoice> Choices;

        public GameEvent()
        {
            Title="";
            Description="";
            Choices = new List<CardChoice>();
            SequentialEvent = null;
        }
        public GameEvent(string title, string description, string[] choices, string[] resolutiontexts, Action<CompanyRecord>[] sideeffects, GameEvent sequential)
        {
            Title=title;
            Description=description;
            Choices = new List<CardChoice>();
            SequentialEvent = sequential;
            
            if(choices.Count() > 0)
            {
                for(int i=0;i<choices.Count(); ++i)
                {
                    Choices.Add(new CardChoice(title+"_"+choices[i], choices[i]));
                }
            }
            else
            {
                Choices.Add(CardChoice.CARD_OPTION_OK);
            }
        }
        public string Resolve(CardChoice selection, CompanyRecord c)
        {
            selection.SideEffect?.Invoke(c);
            if(this.SequentialEvent != null)
            {
                c.ActiveEvent = SequentialEvent;
            }
            else
            {
                c.ActiveEvent = null;
            }
            string retval = selection.ResolutionText;
            if(retval == "") retval = "Event Resolved.";
            return retval;
        }
    }
    public class CardChoice
    {
        public static CardChoice CARD_OPTION_OK = new CardChoice("Continue", "Continue...");
        public static CardChoice CARD_OPTION_FIGHT = new CardChoice("Fight", "Fight!");
        public static CardChoice CARD_OPTION_ESCAPE = new CardChoice("Escape", "Escape!");
        public static CardChoice CARD_OPTION_INVESTIGATE = new CardChoice("Ignore", "Ignore");
        public static CardChoice CARD_OPTION_IGNORE = new CardChoice("Investigate", "Investigate");
        public string Text;
        public string ResolutionText;
        public Action<CompanyRecord> SideEffect;

        public static Dictionary<String, CardChoice> AllCardChoices = new Dictionary<String, CardChoice>();
        public bool IsEnabled(CompanyRecord c)
        {
            return true;
        }
        public bool ChooseOption(CompanyRecord C)
        {
            return true;
        }
        public CardChoice()
        {
            Text = "";
            ResolutionText = "";
            SideEffect = null;
        }
        public CardChoice(string title, string text)
        {
            Text = text;
            ResolutionText = "";
            SideEffect = null;
            AllCardChoices.Add(title, this);
        }
        public CardChoice(string title, string text, string resolution, Action<CompanyRecord> sideeffect)
        {
            Text = text;
            ResolutionText = resolution;
            SideEffect = sideeffect;
            AllCardChoices.Add(title, this);
        }
    }
    public class MissionCard
    {
        public string Name;
        public string Text;
        public bool advancesDay = false;

        public List<CardChoice> choices;

        public static Dictionary<string, MissionCard> CardDictionary = new Dictionary<String, MissionCard>();

        public MissionCard()
        {
            Name="";
            Text="";
            choices = new List<CardChoice>();
        }
        public MissionCard(string name, string text, string cardoption)
        {
            Name=name;
            Text=text;
            choices = new List<CardChoice>();
            if(!cardoption.Equals(""))
            {
                string[] options = cardoption.Split("/");
                foreach(string opt in options)
                {
                    choices.Add(new CardChoice(name+"_"+opt, opt));
                }
            }
            
            if (CardDictionary.GetValueOrDefault(this.Name, null) == null)
            {
                CardDictionary.Add(this.Name, this);
            }
        }
        
        public MissionCard(string name, string text, List<CardChoice> cardoptionlist)
        {
            Name=name;
            Text=text;
            choices = new List<CardChoice>();
            foreach(CardChoice choice in cardoptionlist)
            {
                choices.Add(choice);
            }
        }
        public void Resolve(CardChoice selection, CompanyRecord c)
        {
        }
    }    
    public class MissionTemplate
    {
        public string Name = "";
        public string Description = "";
        public int BasePay = 0;
        public int Difficulty = 0;
        public int Duration = 0;
        public int MaxShips = 6;
        public int PostDuration = 0;
        public int Rarity = 0;

        public CardPool CardPool;

        public static Dictionary<String, MissionTemplate> MissionTemplates = new Dictionary<String, MissionTemplate>();

        public MissionTemplate()
        {
            Name = "";
            Duration = 1;
            BasePay = 5000;
            Difficulty = 0;
            MaxShips = 6;
            PostDuration = 7;
            Description = "";
            Rarity = 1; 
            CardPool = CardPool.DEFAULT_POOL;
        }
        public MissionTemplate(string name, int days, int basepay, int difficulty, int maxships, int postduration, int rarity, string description)
        {
            Name = name;
            Duration = days;
            BasePay = basepay;
            Difficulty = difficulty;
            MaxShips = maxships;
            PostDuration = postduration;
            Description = description;
            Rarity = rarity; 
            if (MissionTemplates.GetValueOrDefault(this.Name, null) == null)
            {
                MissionTemplates.Add(this.Name, this);
            }
            CardPool = CardPool.DEFAULT_POOL;
        }
        public Mission GenerateMission(CompanyRecord c, Generator g)
        {
            int fudged_duration = Duration + g.RollDie(4)-2;
            fudged_duration = (fudged_duration < 1)?1:fudged_duration;
            int fudged_pay = BasePay + ((BasePay / 100) * (g.RollDie(30)-15));
            int fudged_difficulty = Difficulty + c.DifficultyVariance();
            int cards = g.RollNDice(fudged_duration, 4);
            return new Mission(Name, Description, fudged_duration, cards, fudged_pay, fudged_difficulty, MaxShips, c.CurrentDay, c.CurrentDay+PostDuration, CardPool, g);
        }
    }
    
    public class Mission
    {
        public string Name = "";
        public string Description = "";
        public int Pay = 0;
        public int Difficulty = 0;
        public int Duration = 0;
        public int MaxShips = 6;
        public int DayPosted = 0;
        public int DayExpires = 0;
        public int NumCards = 0;
        public List<MissionCard> CardDeck;

        public Mission(string name, string description, int days, int cards, int pay, int difficulty, int maxships, int dayposted, int dayexpires, CardPool pool, Generator g)
        {
            Name = name;
            Duration = days;
            Pay = pay;
            Difficulty = difficulty;
            MaxShips = maxships;
            DayPosted = dayposted;
            DayExpires = dayexpires;
            Description = description;
            NumCards = cards;
            CardDeck = new List<MissionCard>();
            if(NumCards > Duration) NumCards = Duration;
            Boolean[] cardsAdvanceDays = new Boolean[NumCards];
            for(int i=0;i<Duration;++i)
            {
                int index = (2 * i + 1) * NumCards / (2 * Duration);
                cardsAdvanceDays[index] = true;
            }
            
            for(int i=0; i<NumCards; ++i)
            {
                MissionCard newCard = pool.Draw(g);
                if(cardsAdvanceDays[i])
                {
                    newCard.advancesDay = true;
                }
                CardDeck.Add(newCard);
            }
        }
    }
    public class MothershipProblem
    {
        public string name = "";
        public int cost = 0;

    }
}