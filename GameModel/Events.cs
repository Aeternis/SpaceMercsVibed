using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.Design;
using System.IO;
using System.IO.Compression;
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

        public static Dictionary<string, GameEvent> AllGameEvents = new Dictionary<string, GameEvent>();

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
                    Choices.Add(new CardChoice(choices[i]));
                }
            }
            else
            {
                throw new ArgumentException("Cannot instantiate a GameEvent with zero choices: "+title);
            }
        }
        public string Resolve(CardChoice selection, CompanyRecord c)
        {
            if (selection != null)
                selection.ChooseOption(c);
            Advance(c);
            string retval = selection != null ? selection.ResolutionText : "";
            if (retval == "") retval = "Event Resolved.";
            return retval;
        }

        // The choice's effects have already run. Move to the follow-up event, or close this one.
        public void Advance(CompanyRecord c)
        {
            if (c == null)
                return;
            if (SequentialEvent != null)
                c.ActiveEvent = SequentialEvent;
            else
                c.ActiveEvent = null;
            c.ActiveEventChoice = -1;
        }
    }
    public class CardChoice
    {
        public string Text;
        public string ResolutionText;
        public List<string> SideEffects;

        //public static Dictionary<String, CardChoice> AllCardChoices = new Dictionary<String, CardChoice>();
        public bool IsEnabled(CompanyRecord c)
        {
            return true;
        }
        public CardChoice Clone()
        {
            CardChoice ret = new CardChoice(this.Text);
            ret.ResolutionText = this.ResolutionText;
            if (SideEffects != null)
            {
                for (int i = 0; i < SideEffects.Count; i++)
                    ret.SideEffects.Add(SideEffects[i]);
            }
            return ret;
        }
        public bool ChooseOption(CompanyRecord C)
        {
            if (SideEffects == null)
                return true;
            for (int i = 0; i < SideEffects.Count; i++)
            {
                string key = SideEffects[i];
                if (string.IsNullOrWhiteSpace(key))
                    continue;
                if (!EffectRegistry.CompanyLevelEffects.TryGetValue(key, out Action<CompanyRecord> effect) || effect == null)
                    throw new InvalidOperationException("Action key '" + key + "' was not found in ActionRegistry.AllActions.");
                effect.Invoke(C);
            }
            return true;
        }
        public void RequireKnownEffects()
        {
            if (SideEffects == null)
                return;
            for (int i = 0; i < SideEffects.Count; i++)
            {
                string key = SideEffects[i];
                if (string.IsNullOrWhiteSpace(key))
                    continue;
                if (!EffectRegistry.CompanyLevelEffects.ContainsKey(key))
                    throw new InvalidOperationException("Action key '" + key + "' was not found in ActionRegistry.AllActions.");
            }
        }
        public CardChoice()
        {
            Text = "";
            ResolutionText = "";
            SideEffects = new();
        }
        public CardChoice(string text)
        {
            Text = text;
            ResolutionText = "";
            SideEffects = new();
        }
        public CardChoice(string title, string resolution, string sideEffect)
        {
            Text = title;
            ResolutionText = resolution;
            SideEffects = new();
            if (!string.IsNullOrWhiteSpace(sideEffect))
                SideEffects.Add(sideEffect);
        }
        public string getResolutionText()
        {
            return this.ResolutionText;
        }
    }
    public class MissionCard
    {
        public string Name; // unique name
        public string Text;
        public string Title; // display title
        public bool AdvancesDay = false;
        public int ResolvedIndex = -1;

        public List<CardChoice> Choices;

        public MissionCard()
        {
            Name="";
            Text="";
            Choices = new List<CardChoice>();
        }
        public MissionCard(string title, string text, string cardoption)
        {
            Title=title;
            Text=text;
            Choices = new List<CardChoice>();
            ResolvedIndex = -1;
            if(!cardoption.Equals(""))
            {
                string[] options = cardoption.Split("/");
                foreach(string opt in options)
                {
                    Choices.Add(new CardChoice(opt).Clone());
                }
            }
        }
        
        public MissionCard(string name, string title, string text, List<CardChoice> cardoptionlist)
        {
            Name=name;
            Title=title;
            Text=text;
            Choices = new();
            ResolvedIndex = -1;
            foreach(CardChoice choice in cardoptionlist)
            {
                Choices.Add(choice.Clone());
            }
            if(Choices.Count == 0)
            {
                throw new ArgumentException("Can't initialize a mission card with 0 choices: "+name);
            }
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

        public List<string> CardNames;
        public CardPool CardPool = null;

        public static Dictionary<String, MissionTemplate> AllMissionTemplates = new Dictionary<String, MissionTemplate>();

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
            CardNames = [];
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
            if (AllMissionTemplates.GetValueOrDefault(this.Name, null) == null)
            {
                AllMissionTemplates.Add(this.Name, this);
            }
            CardNames = [];
        }
        public Mission GenerateMission(CompanyRecord c, Generator g)
        {
            if(this.CardPool == null)
            {
                this.CardPool = new CardPool(this.CardNames);
            }
            int duration = Duration;
            string closingCard = null;
            if (string.Equals(Name, "Intercept Hostiles", StringComparison.OrdinalIgnoreCase))
            {
                // About half the length of a patrol or guard contract, in days and in cards.
                duration = Math.Max(1, Duration / 2);
                closingCard = "Intercept";
            }
            int fudged_duration = duration + g.RollDie(4)-2;
            fudged_duration = (fudged_duration < 1)?1:fudged_duration;
            int fudged_pay = BasePay + ((BasePay / 100) * (g.RollDie(30)-15));
            int fudged_difficulty = Difficulty + c.DifficultyVariance();
            int cards = g.RollNDice(fudged_duration, 4);
            return new Mission(Name, Description, fudged_duration, cards, fudged_pay, BasePay, fudged_difficulty, MaxShips, c.CurrentDay, c.CurrentDay+PostDuration, CardPool, g, closingCard);
        }
    }
    public class RewardCollection
    {
        public bool rewarded = false;
        public int credits = 0;
        public List<ShipWeapon> weapons = new();
        public List<ShipModule> modules = new();
        public List<Pilot> pilots = new();
        public List<Ship> ships = new();

        public void Add(ShipWeapon w)
        {
            this.weapons.Add(w);
            DatasphereLibrary.NoteWeapon(w);
        }
        public void Add(ShipModule m)
        {
            this.modules.Add(m);
            DatasphereLibrary.NoteModule(m);
        }
        public void AddCredits(int value)
        {
            this.credits += value;
        }
        public void Add(Pilot pilot)
        {
            if (pilot == null)
                return;
            if (pilots == null)
                pilots = new List<Pilot>();
            pilots.Add(pilot);
        }
        public void Add(Ship ship)
        {
            if (ship == null)
                return;
            if (ships == null)
                ships = new List<Ship>();
            ships.Add(ship);
        }
        public List<string> DisplayRewards()
        {
            List<string> ret = new();
            if(this.credits < 0) ret.Add($"Credits Lost: {this.credits}");
            else if(this.credits > 0) ret.Add($"Credits Gained: {this.credits}");
            if(this.weapons.Count > 0) ret.Add("Weapons Found:");
            foreach (ShipWeapon wep in this.weapons)
            {
                ret.Add($"    - {wep.DisplayName()}");
            }
            if(this.modules.Count > 0) ret.Add("Modules Found:");
            foreach (ShipModule mod in this.modules)
            {
                ret.Add($"    - {mod.DisplayName()}");
            }
            if (pilots != null && pilots.Count > 0)
            {
                ret.Add("Pilots Recruited:");
                for (int i = 0; i < pilots.Count; i++)
                {
                    Pilot pilot = pilots[i];
                    string call = pilot == null || string.IsNullOrEmpty(pilot.PilotCallsign) ? "Unknown" : pilot.PilotCallsign;
                    ret.Add($"    - {call}");
                }
            }
            if (ships != null && ships.Count > 0)
            {
                ret.Add("Ships Acquired:");
                for (int i = 0; i < ships.Count; i++)
                {
                    Ship ship = ships[i];
                    string name = ship == null ? "Unknown" : ship.DisplayName();
                    if (string.IsNullOrEmpty(name))
                        name = "Unknown";
                    ret.Add($"    - {name}");
                }
            }
            return ret;
        }

        public int SummaryHeight()
        {
            int height = 0;
            List<RewardLine> lines = Lines();
            for (int i = 0; i < lines.Count; i++)
                height += lines[i].Ship != null ? 36 : 25;
            return height;
        }

        public void DrawSummary(SpriteBatch spriteBatch, SpriteFont font, ContentManager content, float x, float startY, Color color)
        {
            if (spriteBatch == null || font == null)
                return;
            float y = startY;
            List<RewardLine> lines = Lines();
            for (int i = 0; i < lines.Count; i++)
            {
                RewardLine line = lines[i];
                if (line.Ship != null)
                {
                    y += 36f;
                    float textX = x + 16f;
                    ShipSprites.DrawIcon(spriteBatch, content, line.Ship.Sprite, new Vector2(x + 16f, y), ShipSprites.PlayerColor);
                    textX += ShipSprites.IconSize + 6f;
                    float textH = font.MeasureString("Ay").Y;
                    spriteBatch.DrawString(font, line.Text, new Vector2(textX, y + (ShipSprites.IconSize - textH) * 0.5f), color);
                }
                else
                {
                    y += 25f;
                    spriteBatch.DrawString(font, line.Text, new Vector2(x, y), color);
                }
            }
        }

        List<RewardLine> Lines()
        {
            List<RewardLine> ret = new();
            if (credits < 0)
                ret.Add(new RewardLine("Credits Lost: " + credits, null));
            else if (credits > 0)
                ret.Add(new RewardLine("Credits Gained: " + credits, null));
            if (weapons.Count > 0)
                ret.Add(new RewardLine("Weapons Found:", null));
            foreach (ShipWeapon wep in weapons)
                ret.Add(new RewardLine("    - " + wep.DisplayName(), null));
            if (modules.Count > 0)
                ret.Add(new RewardLine("Modules Found:", null));
            foreach (ShipModule mod in modules)
                ret.Add(new RewardLine("    - " + mod.DisplayName(), null));
            if (pilots != null && pilots.Count > 0)
            {
                ret.Add(new RewardLine("Pilots Recruited:", null));
                for (int i = 0; i < pilots.Count; i++)
                {
                    Pilot pilot = pilots[i];
                    string call = pilot == null || string.IsNullOrEmpty(pilot.PilotCallsign) ? "Unknown" : pilot.PilotCallsign;
                    ret.Add(new RewardLine("    - " + call, null));
                }
            }
            if (ships != null && ships.Count > 0)
            {
                ret.Add(new RewardLine("Ships Acquired:", null));
                for (int i = 0; i < ships.Count; i++)
                {
                    Ship ship = ships[i];
                    string name = ship == null ? "Unknown" : ship.DisplayName();
                    if (string.IsNullOrEmpty(name))
                        name = "Unknown";
                    ret.Add(new RewardLine(name, ship));
                }
            }
            return ret;
        }

        struct RewardLine
        {
            public string Text;
            public Ship Ship;
            public RewardLine(string text, Ship ship)
            {
                Text = text;
                Ship = ship;
            }
        }
    }
    public class Mission
    {
        public string Name = "";
        public string Description = "";
        public int Pay = 0;
        public int BasePay = 0;
        public bool Failed = false;
        public int FailureFee = 0;
        public int Difficulty = 0;
        public int Duration = 0;
        public int MaxShips = 6;
        public int DayPosted = 0;
        public int DayExpires = 0;
        public int NumCards = 0;
        public int CombatCount = 0;
        public int ReportedCombatMin = 0;
        public int ReportedCombatMax = 0;
        public RewardCollection Reward = new();
        public List<MissionCard> CardDeck;

        public Mission()
        {
            CardDeck = new List<MissionCard>();
            Reward ??= new RewardCollection();
        }

        public Mission(string name, string description, int days, int cards, int pay, int basePay, int difficulty, int maxships, int dayposted, int dayexpires, CardPool pool, Generator g, string closingCard = null)
        {
            Name = name;
            Duration = days;
            Pay = pay;
            BasePay = basePay;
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
            
            int drawCount = NumCards;
            if (!string.IsNullOrEmpty(closingCard) && drawCount > 0)
                drawCount = NumCards - 1;
            for(int i=0; i<drawCount; ++i)
            {
                MissionCard newCard = pool.Draw(g);
                if(cardsAdvanceDays[i])
                {
                    newCard.AdvancesDay = true;
                }
                CardDeck.Add(newCard);
            }
            if (!string.IsNullOrEmpty(closingCard) && NumCards > 0)
            {
                MissionCard closing = InstantiateCard(closingCard);
                if (cardsAdvanceDays[NumCards - 1])
                    closing.AdvancesDay = true;
                CardDeck.Add(closing);
            }
            RecordCombats(g);
        }

        static MissionCard InstantiateCard(string name)
        {
            if (CardTemplate.AllCardTemplates == null
                || !CardTemplate.AllCardTemplates.TryGetValue(name, out CardTemplate template)
                || template == null)
                throw new ArgumentException("Invalid card name: " + name);
            return new MissionCard(template.Name, template.Title, template.Text, template.CardChoices);
        }

        public void RecordCombats(Generator g)
        {
            CombatCount = CountCombatCards(CardDeck);
            int drop = 0;
            if (g != null && g.seed != null)
                drop = g.seed.Next() % 4;
            int low = CombatCount - drop;
            if (low < 0)
                low = 0;
            if (IsInterceptHostiles() && low < 1)
                low = 1;

            int high = CombatCount;
            int span = CombatCount + 1;
            if (g != null && g.seed != null && span > 0)
                high = CombatCount + (g.seed.Next() % span);
            if (high < 1)
                high = 1;

            ReportedCombatMin = low;
            ReportedCombatMax = high;
        }

        public string CombatEstimate()
        {
            if (ReportedCombatMin == CombatCount && ReportedCombatMax == CombatCount)
                return CombatCount + " combats";
            return ReportedCombatMin + "-" + ReportedCombatMax + " Combats";
        }

        public bool IsInterceptHostiles()
        {
            return string.Equals(Name, "Intercept Hostiles", StringComparison.OrdinalIgnoreCase);
        }

        public static int CountCombatCards(List<MissionCard> deck)
        {
            int count = 0;
            if (deck == null)
                return 0;
            for (int i = 0; i < deck.Count; i++)
            {
                if (CardOffersCombat(deck[i]))
                    count++;
            }
            return count;
        }

        public static bool IsCombatEffect(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return false;
            if (string.Equals(key, "Combat", StringComparison.Ordinal))
                return true;
            return key.StartsWith("Combat ", StringComparison.Ordinal);
        }

        public static bool CardOffersCombat(MissionCard card)
        {
            if (card?.Choices == null)
                return false;
            for (int i = 0; i < card.Choices.Count; i++)
            {
                CardChoice choice = card.Choices[i];
                if (choice?.SideEffects == null)
                    continue;
                for (int s = 0; s < choice.SideEffects.Count; s++)
                {
                    if (IsCombatEffect(choice.SideEffects[s]))
                        return true;
                }
            }
            return false;
        }

        public void Fail()
        {
            if (Failed)
                return;
            Failed = true;
            FailureFee = BasePay * 10 / 100;
        }

        // Cards the company has already moved past. The current card index is that count.
        public int CompletedCardCount(int activeCard)
        {
            int total = CardDeck == null ? 0 : CardDeck.Count;
            if (activeCard < 0)
                return 0;
            if (activeCard > total)
                return total;
            return activeCard;
        }

        // Cards keep ResolvedIndex after they are played. A later deployment
        // should open on the next card that still needs a choice.
        public int FirstUnresolvedIndex()
        {
            if (CardDeck == null)
                return 0;
            for (int i = 0; i < CardDeck.Count; i++)
            {
                MissionCard card = CardDeck[i];
                if (card == null || card.ResolvedIndex < 0)
                    return i;
            }
            return CardDeck.Count;
        }
    }
    public class MothershipProblem
    {
        public string name = "";
        public int cost = 0;

    }
}