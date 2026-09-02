using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection.Metadata;
using System.Security;
using System.Security.Cryptography.X509Certificates;

namespace SpaceMercsVibed
{
    public class GameEvent
    {
        public string Title;
        public string Description;

        public List<CardChoice> Choices;
        public GameEvent(string title, string description, string cardoption, string[] custom_choices)
        {
            Title=title;
            Description=description;
            Choices = new List<CardChoice>();
            if(!cardoption.Equals(CardChoice.CARD_OPTION_NONE))
            {
                string[] options = cardoption.Split("/");
                foreach(string opt in options)
                {
                    Choices.Add(new CardChoice(opt));
                }
            }
            
            if(custom_choices.Count() > 0)
            {
                foreach(string opt in custom_choices)
                {
                    Choices.Add(new CardChoice(opt));
                }
            }
        }
        public void Resolve(CardChoice selection, CompanyRecord c)
        {
            
            c.ActiveEvent = null;
        }
    }
    public class CardChoice
    {
        public static string CARD_OPTION_NONE = "";
        public static string CARD_OPTION_OK = "Continue";
        public static string CARD_OPTION_FIGHT = "Fight!";
        public static string CARD_OPTION_FIGHT_OR_FLIGHT = "Fight!/Escape!";
        public static string CARD_OPTION_INVESTIGATE = "Ignore/Investigate";
        public static string CARD_OPTION_ACCEPT = "Accept/Decline";
        public string Text;
        public Boolean IsEnabled(CompanyRecord c)
        {
            return true;
        }
        public Boolean ChooseOption(CompanyRecord C)
        {
            return true;
        }
        public CardChoice(string text)
        {
            Text = text;
        }
    }
    public class MissionCard
    {


        public string Name;
        public string Text;
        public Boolean advancesDay = false;

        public List<CardChoice> choices;

        public static Dictionary<string, MissionCard> CardDictionary = new Dictionary<String, MissionCard>();

        public MissionCard(string name, string text, string cardoption)
        {
            Name=name;
            Text=text;
            choices = new List<CardChoice>();
            if(!cardoption.Equals(CardChoice.CARD_OPTION_NONE))
            {
                string[] options = cardoption.Split("/");
                foreach(string opt in options)
                {
                    choices.Add(new CardChoice(opt));
                }
            }
            
            if (CardDictionary.GetValueOrDefault(this.Name, null) == null)
            {
                CardDictionary.Add(this.Name, this);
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

        CardPool CardPool;

        public static Dictionary<String, MissionTemplate> MissionTemplates = new Dictionary<String, MissionTemplate>();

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
        public Mission GenerateMission(CompanyRecord c)
        {
            int fudged_duration = Duration + c.RollDie(4)-2;
            fudged_duration = (fudged_duration < 1)?1:fudged_duration;
            int fudged_pay = BasePay + ((BasePay / 100) * (c.RollDie(30)-15));
            int fudged_difficulty = Difficulty + c.DifficultyVariance();
            int cards = c.RollNDice(fudged_duration, 4);
            return new Mission(Name, Description, fudged_duration, cards, fudged_pay, fudged_difficulty, MaxShips, c.CurrentDay, c.CurrentDay+PostDuration, CardPool);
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

        public Mission(string name, string description, int days, int cards, int pay, int difficulty, int maxships, int dayposted, int dayexpires, CardPool pool)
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
                MissionCard newCard = pool.Draw();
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