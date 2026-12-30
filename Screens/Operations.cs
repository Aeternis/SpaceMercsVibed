using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class OperationsScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private enum HitKind { Menu, Choice, Continue, Collect }

        private struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        private const int ChoiceX = 80;
        private const int ChoiceTop = 295;
        private const int ChoiceStep = 36;
        private const int ContinueX = 80;
        private const int ContinueY = 255;

        private int _selectedChoice = 0;
        private readonly List<HitButton> _buttons = new();
        private bool _hasHover;
        private HitButton _hover;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;

        // After the last card is resolved we show a completion panel
        private bool _showingCompletion = false;

        public OperationsScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            _selectedChoice = 0;

            var company = _game.Company;

            // A choice with no resolution text can advance the day onto the
            // Office or Bridge before combat starts. Enter the fight once
            // Operations is open again and nothing is waiting on a resolution.
            bool waitingOnResolution = company.HasActiveCard
                && company.ActiveMission.CardDeck[company.ActiveMissionCard].ResolvedIndex >= 0;
            if (company.ActiveEncounter != null && !waitingOnResolution)
            {
                _game.ChangeScreen(new CombatScreen(_game, _fonts));
                return;
            }

            // A wiped squadron fails the contract. The summary replaces the rest of the deck.
            if (company.ActiveMission != null && company.ActiveMission.Failed)
            {
                _showingCompletion = true;
            }
            else if (company.ActiveMission != null &&
                (company.ActiveMission.CardDeck == null ||
                 company.ActiveMissionCard >= company.ActiveMission.CardDeck.Count))
            {
                _showingCompletion = true;
            }
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var company = _game.Company;

            if (company.HasActiveCard && !company.HasActiveEvent && !_showingCompletion)
            {
                var card = company.ActiveMission.CardDeck[company.ActiveMissionCard];
                int choiceCount = card.Choices?.Count ?? 0;
                if (choiceCount > 0)
                {
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                        _selectedChoice = Math.Max(0, _selectedChoice - 1);

                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                        _selectedChoice = Math.Min(choiceCount - 1, _selectedChoice + 1);
                }
            }

            LayoutButtons(company);
            int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
            _hasHover = hit >= 0;
            if (_hasHover)
            {
                _hover = _buttons[hit];
                if (_hover.Kind == HitKind.Choice)
                    _selectedChoice = _hover.Index;
            }

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
            {
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                return;
            }

            if (IsPressed(kb, Keys.M) || (clicked && _hover.Kind == HitKind.Menu))
            {
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
                return;
            }

            if (_showingCompletion)
            {
                if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space) ||
                    (clicked && _hover.Kind == HitKind.Collect))
                {
                    CompleteMission();
                    _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                }
            }
            else if (company.HasActiveCard && !company.HasActiveEvent)
            {
                if (clicked && _hover.Kind == HitKind.Choice)
                {
                    _selectedChoice = _hover.Index;
                    if (ConfirmChoice(company))
                        return;
                }
                else if (clicked && _hover.Kind == HitKind.Continue)
                {
                    if (ContinueAfterResolution(company, false))
                        return;
                }
                else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                {
                    if (ConfirmChoice(company))
                        return;
                }
            }

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private bool ConfirmChoice(CompanyRecord company)
        {
            var card = company.ActiveMission.CardDeck[company.ActiveMissionCard];
            int choiceCount = card.Choices?.Count ?? 0;
            if (choiceCount <= 0 || _selectedChoice < 0 || _selectedChoice >= choiceCount)
                return false;

            if (card.ResolvedIndex < 0)
            {
                var choice = card.Choices[_selectedChoice];
                if (!choice.IsEnabled(company))
                    return false;

                choice.ChooseOption(company);

                bool leftForDay = false;
                if (card.AdvancesDay)
                {
                    bool billsWereDue = company.BillsDue;
                    bool hadEvent = company.HasActiveEvent;
                    company.AdvanceDay(_game, _fonts);
                    leftForDay = (company.BillsDue && !billsWereDue)
                        || (company.HasActiveEvent && !hadEvent);
                }

                if (string.IsNullOrWhiteSpace(choice.getResolutionText()))
                    return ContinueAfterResolution(company, leftForDay);

                card.ResolvedIndex = _selectedChoice;
                return false;
            }

            return ContinueAfterResolution(company, false);
        }

        private void LayoutButtons(CompanyRecord company)
        {
            _buttons.Clear();
            _buttons.Add(new HitButton
            {
                Area = UiPointer.Measure(_fonts[1], "Game Menu (M)", 40, 25),
                Kind = HitKind.Menu
            });

            if (company.ActiveMission == null)
                return;

            if (_showingCompletion)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.Measure(_fonts[1], CollectLabel(), 60, CollectButtonY()),
                    Kind = HitKind.Collect
                });
                return;
            }

            if (!company.HasActiveCard)
                return;

            MissionCard card = company.ActiveMission.CardDeck[company.ActiveMissionCard];
            if (card.ResolvedIndex >= 0)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.Measure(_fonts[1], "> Continue", ContinueX, ContinueY),
                    Kind = HitKind.Continue
                });
                return;
            }

            if (card.Choices == null)
                return;

            for (int i = 0; i < card.Choices.Count; i++)
            {
                string label = card.Choices[i].Text ?? "Option";
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MeasureStable(_fonts[1], "> " + label, "  " + label, ChoiceX, ChoiceTop + i * ChoiceStep),
                    Kind = HitKind.Choice,
                    Index = i
                });
            }
        }

        private string CollectLabel()
        {
            Mission mission = _game.Company.ActiveMission;
            if (mission != null && mission.Failed)
                return "> Acknowledge & Return <";
            return "> Collect Pay & Return <";
        }

        private int CollectButtonY()
        {
            var mission = _game.Company.ActiveMission;
            int y = 120;
            y += 50;
            y += 40;
            List<string> rewardDisplay = mission.Reward.DisplayRewards();
            if (rewardDisplay.Count > 0)
                y += 25;
            y += 25 * rewardDisplay.Count;
            y += 35;
            y += 60;
            return y;
        }

        // Moves past a resolved card. If the day advance already opened another
        // screen, the card still advances but that screen stays up.
        private bool ContinueAfterResolution(CompanyRecord company, bool leaveScreenUp)
        {
            EffectRegistry.ClearRegistry();
            company.ActiveMissionCard++;

            if (!leaveScreenUp && company.ActiveEncounter != null)
            {
                _game.ChangeScreen(new CombatScreen(_game, _fonts));
                return true;
            }

            if (company.ActiveMission == null
                || company.ActiveMission.CardDeck == null
                || company.ActiveMissionCard >= company.ActiveMission.CardDeck.Count)
            {
                _showingCompletion = true;
            }
            else
            {
                _selectedChoice = 0;
            }
            return false;
        }

        private void CompleteMission()
        {
            var company = _game.Company;
            AwardMissionExperience(company);
            var reward = company.ActiveMission.Reward;

            if (company.ActiveMission.Failed)
                company.Credits -= company.ActiveMission.FailureFee;
            else
                company.Credits += company.ActiveMission.Pay;
            if(!reward.rewarded)
            {
                company.Credits += reward.credits;
                company.WeaponInventory.AddRange(reward.weapons);
                company.ModuleInventory.AddRange(reward.modules);
                reward.rewarded = true;
            }

            // Clear deployment
            company.DeployedShips.Clear();
            company.DeployedPilots.Clear();

            // The deck's cards stay resolved. Leaving the contract listed
            // would open every card on its result text the next time it is accepted.
            company.Missions.Remove(company.ActiveMission);
            EffectRegistry.ClearRegistry();

            // Clean up mission state
            company.ActiveMission = null;
            company.ActiveMissionCard = -1;
            // Operations will naturally become unavailable because IsOnMission is now false
        }

        // 20 XP per card already played, for every pilot who launched and is still with the company.
        private static void AwardMissionExperience(CompanyRecord company)
        {
            Mission mission = company.ActiveMission;
            if (mission == null || company.Pilots == null)
                return;

            int xp = 20 * mission.CompletedCardCount(company.ActiveMissionCard);
            List<Pilot> crew = new List<Pilot>();
            Ship[] ships = company.LastSquadronShips;
            Pilot[] pilots = company.LastSquadronPilots;
            if (ships != null && pilots != null)
            {
                int slots = ships.Length < pilots.Length ? ships.Length : pilots.Length;
                for (int i = 0; i < slots; i++)
                {
                    if (ships[i] == null)
                        continue;
                    RememberLivingPilot(company, crew, pilots[i]);
                }
            }
            if (company.DeployedPilots != null)
            {
                for (int i = 0; i < company.DeployedPilots.Count; i++)
                    RememberLivingPilot(company, crew, company.DeployedPilots[i]);
            }

            Random random = company.Generator?.seed;
            for (int i = 0; i < crew.Count; i++)
            {
                if (xp > 0)
                    crew[i].Experience += xp;
                crew[i].TryUnlockAdvanced(random);
            }
        }

        private static void RememberLivingPilot(CompanyRecord company, List<Pilot> crew, Pilot pilot)
        {
            if (pilot == null || crew.Contains(pilot) || !company.Pilots.Contains(pilot))
                return;
            crew.Add(pilot);
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;
            var company = _game.Company;

            // Top bar
            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25), menuHot ? Color.Yellow : Color.Gray);
            spriteBatch.DrawString(_fonts[0], "OPERATIONS", new Vector2(width / 2 - 70, 25), Color.White);

            if (company.ActiveMission == null)
            {
                spriteBatch.DrawString(_fonts[1], "The tactical plot is idle.", new Vector2(80, 120), Color.Gray);
                spriteBatch.DrawString(_fonts[1], "Accept a mission from the Missions board to begin.", new Vector2(80, 160), Color.DarkGray);
            }
            else if (_showingCompletion)
            {
                DrawCompletion(spriteBatch, width);
            }
            else if (company.HasActiveCard)
            {
                DrawCurrentCard(spriteBatch, width);
            }
            else
            {
                // Should not normally reach here
                spriteBatch.DrawString(_fonts[1], "Mission state error.", new Vector2(80, 120), Color.OrangeRed);
            }

            // Bottom hint
            bool combatPending = company.ActiveEncounter != null && company.HasActiveCard
                && company.ActiveMission.CardDeck[company.ActiveMissionCard].ResolvedIndex >= 0;
            string hint = _showingCompletion
                ? (company.ActiveMission != null && company.ActiveMission.Failed
                    ? "Enter = Acknowledge & Return to Overview"
                    : "Enter = Collect Pay & Return to Overview")
                : combatPending
                    ? "Enter = Begin Combat"
                    : "U/D Select Choice   |   Enter = Confirm   |   Esc = Overview   |   M = Game Menu";

            spriteBatch.DrawString(_fonts[1], hint,
                new Vector2(40, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
        }

        private void DrawCurrentCard(SpriteBatch sb, int width)
        {
            MissionCard card = _game.Company.ActiveMission.CardDeck[_game.Company.ActiveMissionCard];
            bool buttonsEnabled = true;

            int left = 60;
            int y = 90;

            // Card title
            sb.DrawString(_fonts[0], card.Title ?? "Event", new Vector2(left, y), Color.CornflowerBlue);
            y += 45;

            // Card body text (simple wrapping would be nicer later)
            if(card.ResolvedIndex >= 0)
            {
                string resolvedText = card.Choices[card.ResolvedIndex].getResolutionText();
                sb.DrawString(_fonts[1], resolvedText ?? "", new Vector2(left, y), Color.LightGray, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
                if(EffectRegistry.HasEffects())
                {
                    List<string> positiveEffects = EffectRegistry.GetRegistryEntries(EffectRegistry.POSITIVE_RESULT);
                    List<string> neutralEffects = EffectRegistry.GetRegistryEntries(EffectRegistry.NEUTRAL_RESULT);
                    List<string> negativeEffects = EffectRegistry.GetRegistryEntries(EffectRegistry.NEGATIVE_RESULT);
                    int temp_y = y;
                    
                    foreach(string st in positiveEffects)
                    {
                        y+=25;
                        sb.DrawString(_fonts[1], st ?? "", new Vector2(left+10, y), Color.LimeGreen, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
                    }
                    foreach(string st in neutralEffects)
                    {
                        y+=25;
                        sb.DrawString(_fonts[1], st ?? "", new Vector2(left+10, y), Color.LightGray, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
                    }
                    foreach(string st in negativeEffects)
                    {
                        y+=25;
                        sb.DrawString(_fonts[1], st ?? "", new Vector2(left+10, y), Color.Orange, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
                    }
                    y += 120 - y + temp_y;
                }
                else {
                    y += 120;
                }
                Color confirmColor = Color.Yellow;
                string confirmLabel = "> Continue";
                sb.DrawString(_fonts[1], confirmLabel, new Vector2(ContinueX, ContinueY), confirmColor);
                y += 36;
            }
            else
            {
                sb.DrawString(_fonts[1], card.Text ?? "", new Vector2(left, y), Color.LightGray, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
                y += 120;

                // Choices
                sb.DrawString(_fonts[0], "Options:", new Vector2(left, y), Color.White);
                y += 40;
            
                if (card.Choices == null || card.Choices.Count == 0)
                {
                    sb.DrawString(_fonts[1], "(No choices available)", new Vector2(left, y), Color.Gray);
                    return;
                }
                if (_game.Company.HasActiveEvent)
                {
                    sb.DrawString(_fonts[0], "EVENT PENDING", new Vector2(80, 80), Color.OrangeRed);
                    sb.DrawString(_fonts[1], "Resolve the active event on the Bridge before continuing the mission.",
                        new Vector2(80, 130), Color.LightGray);
                    // You can still draw the current mission card below in a dimmed style if you want
                    buttonsEnabled = false;
                }
                for (int i = 0; i < card.Choices.Count; i++)
                {
                    var choice = card.Choices[i];
                    bool enabled = choice.IsEnabled(_game.Company) && buttonsEnabled;
                    bool selected = (i == _selectedChoice);

                    Color color;
                    if (!enabled)
                        color = Color.DarkGray;
                    else if (selected)
                        color = Color.Yellow;
                    else
                        color = Color.LightGray;

                    string prefix = (selected && enabled) ? "> " : "  ";
                    string label = prefix + (choice.Text ?? "Option");

                    sb.DrawString(_fonts[1], label, new Vector2(ChoiceX, ChoiceTop + i * ChoiceStep), color);
                    y += 36;
                }
            }
        }

        private void DrawCompletion(SpriteBatch sb, int width)
        {
            var company = _game.Company;
            var mission = company.ActiveMission;

            int left = 60;
            int y = 120;

            bool failed = mission != null && mission.Failed;
            sb.DrawString(_fonts[0], failed ? "MISSION FAILED" : "MISSION COMPLETE", new Vector2(left, y),
                failed ? Color.OrangeRed : Color.LightGreen);
            y += 50;

            sb.DrawString(_fonts[0], mission?.Name ?? "Operation", new Vector2(left, y), Color.White);
            y += 40;

            if (failed)
                sb.DrawString(_fonts[1], $"Failure fee: {mission.FailureFee} credits", new Vector2(left, y), Color.Orange);
            else
                sb.DrawString(_fonts[1], $"Completion payment: {mission?.Pay ?? 0} credits", new Vector2(left, y), Color.LightGreen);
            
            List<string> rewardDisplay = mission.Reward.DisplayRewards();
            if(rewardDisplay.Count > 0)
            {
                y += 25;
                sb.DrawString(_fonts[1], failed ? "Other effects:" : "Additional Rewards:", new Vector2(left, y), Color.LightBlue);
            }
            foreach(string st in rewardDisplay)
            {
                y += 25;
                sb.DrawString(_fonts[1], st, new Vector2(left, y), Color.LightBlue);
            }

            y += 35;
            sb.DrawString(_fonts[1], "Deployed ships and pilots have returned to base.", new Vector2(left, y), Color.LightGray);
            y += 60;

            sb.DrawString(_fonts[1], CollectLabel(), new Vector2(left, CollectButtonY()), Color.Yellow);
        }
    }
}