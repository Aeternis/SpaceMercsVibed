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

        private int _selectedChoice = 0;
        private KeyboardState _prevKeyboard;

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
            _selectedChoice = 0;

            var company = _game.Company;

            // If the mission is finished (no more cards) show completion
            if (company.ActiveMission != null &&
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
            var company = _game.Company;

            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
            {
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                return;
            }

            if (IsPressed(kb, Keys.M))
            {
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
                return;
            }

            if (_showingCompletion)
            {
                // Only action is to collect reward / close
                if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                {
                    CompleteMission();
                    _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                }
            }
            // Near the top of the card-handling block

            else if (company.HasActiveCard && !_game.Company.HasActiveEvent)
            {
                var card = company.ActiveMission.CardDeck[company.ActiveMissionCard];
                int choiceCount = card.Choices?.Count ?? 0;

                if (choiceCount > 0)
                {
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                        _selectedChoice = Math.Max(0, _selectedChoice - 1);

                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                        _selectedChoice = Math.Min(choiceCount - 1, _selectedChoice + 1);

                    if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                    {
                        if (card.ResolvedIndex < 0)
                        {
                            var choice = card.Choices[_selectedChoice];
                            if(choice.IsEnabled(company))
                            {
                                // Trigger side effects (combat, ship damage/repair, etc.)
                                choice.ChooseOption(company);

                                if(card.AdvancesDay) company.AdvanceDay(_game, _fonts);

                                card.ResolvedIndex = _selectedChoice;
                            }
                        } 
                        else
                        {
                            // Advance to next card
                            EffectRegistry.ClearRegistry();
                            company.ActiveMissionCard++;

                            // Check if mission is finished
                            if (company.ActiveMissionCard >= company.ActiveMission.CardDeck.Count)
                            {
                                _showingCompletion = true;
                            }
                            else
                            {
                                _selectedChoice = 0; // reset selection for next card
                            }
                        }
                    }
                }
            }

            _prevKeyboard = kb;
        }

        private void CompleteMission()
        {
            var company = _game.Company;
            var reward = company.ActiveMission.Reward;
            if (company.ActiveMission == null) return;

            // Pay the player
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

            // Clean up mission state
            company.ActiveMission = null;
            company.ActiveMissionCard = -1;
            // Operations will naturally become unavailable because IsOnMission is now false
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
            spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25), Color.Gray);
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
            string hint = _showingCompletion
                ? "Enter = Collect Pay & Return to Overview"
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
                sb.DrawString(_fonts[1], confirmLabel, new Vector2(left + 20, y), confirmColor);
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

                    sb.DrawString(_fonts[1], label, new Vector2(left + 20, y), color);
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

            sb.DrawString(_fonts[0], "MISSION COMPLETE", new Vector2(left, y), Color.LightGreen);
            y += 50;

            sb.DrawString(_fonts[0], mission?.Name ?? "Operation", new Vector2(left, y), Color.White);
            y += 40;

            sb.DrawString(_fonts[1], $"Completion payment: {mission?.Pay ?? 0} credits", new Vector2(left, y), Color.LightGreen);
            
            List<string> rewardDisplay = mission.Reward.DisplayRewards();
            if(rewardDisplay.Count > 0)
            {
                y += 25;
                sb.DrawString(_fonts[1], $"Additional Rewards:", new Vector2(left, y), Color.LightBlue);
            }
            foreach(string st in rewardDisplay)
            {
                y += 25;
                sb.DrawString(_fonts[1], st, new Vector2(left, y), Color.LightBlue);
            }

            y += 35;
            sb.DrawString(_fonts[1], "Deployed ships and pilots have returned to base.", new Vector2(left, y), Color.LightGray);
            y += 60;

            sb.DrawString(_fonts[1], "> Collect Pay & Return <", new Vector2(left, y), Color.Yellow);
        }
    }
}