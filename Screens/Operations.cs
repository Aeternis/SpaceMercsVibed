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

        private enum HitKind { Menu, Choice, Continue, Collect, Pilot, Ship }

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
        private bool _keysOwn = true;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;
        private Texture2D _pixel;
        private Texture2D _operations;
        private readonly ShipSchematicView _schematic = new();

        private struct SquadronRow
        {
            public Pilot Pilot;
            public Ship Ship;
            public string CallsignText;
            public string Identifier;
            public Rectangle Callsign;
            public Rectangle ShipHit;
            public float TextY;
            public float IconX;
            public float IconY;
            public float IdX;
        }

        // After the last card is resolved we show a completion panel
        private bool _showingCompletion = false;

        public OperationsScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _schematic.Attach(_pixel, _fonts[1], _game.Content);
            try
            {
                _operations = _game.Content.Load<Texture2D>("Operations");
            }
            catch (Exception)
            {
                _operations = null;
            }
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

        public void Unload()
        {
            _pixel?.Dispose();
            _pixel = null;
        }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var company = _game.Company;

            LayoutButtons(company);
            if (UiInput.Moved(mouse, _prevMouse))
            {
                int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
                _hasHover = hit >= 0;
                if (_hasHover)
                {
                    _hover = _buttons[hit];
                    _keysOwn = false;
                }
            }

            bool allow = UiInput.AllowArrows(mouse, _prevMouse, _hasHover);
            bool up = IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W);
            bool down = IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S);
            bool choices = false;
            int choiceCount = 0;
            bool continueMode = false;
            if (company.HasActiveCard && !company.HasActiveEvent && !_showingCompletion)
            {
                var card = company.ActiveMission.CardDeck[company.ActiveMissionCard];
                choiceCount = card.Choices?.Count ?? 0;
                choices = card.ResolvedIndex < 0 && choiceCount > 0;
                continueMode = card.ResolvedIndex >= 0;
            }
            if (allow && choices && (up || down))
            {
                if (up)
                    _selectedChoice = Math.Max(0, _selectedChoice - 1);
                if (down)
                    _selectedChoice = Math.Min(choiceCount - 1, _selectedChoice + 1);
                ClaimKeys();
            }

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            bool confirm = _keysOwn && (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space));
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
                if (confirm || (clicked && _hover.Kind == HitKind.Collect))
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
                    if (ContinueAfterResolution(company))
                        return;
                }
                else if (confirm && (choices || continueMode))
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

                if (string.IsNullOrWhiteSpace(choice.getResolutionText()))
                    return ContinueAfterResolution(company);

                card.ResolvedIndex = _selectedChoice;
                return false;
            }

            return ContinueAfterResolution(company);
        }

        private void LayoutButtons(CompanyRecord company)
        {
            _buttons.Clear();
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Game Menu", 40, 25),
                Kind = HitKind.Menu
            });
            LayoutSquadron(company);

            if (company.ActiveMission == null)
                return;

            if (_showingCompletion)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiChrome.Measure(_fonts[1], CollectLabel(), 60, CollectButtonY()),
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
                    Area = UiChrome.Measure(_fonts[1], "Continue", ContinueX, ContinueY),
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
                return "Acknowledge & Return";
            return "Collect Pay & Return";
        }

        private int CollectButtonY()
        {
            var mission = _game.Company.ActiveMission;
            int y = 120;
            y += 50;
            y += 40;
            int rewardHeight = mission.Reward != null ? mission.Reward.SummaryHeight() : 0;
            if (rewardHeight > 0)
                y += 25 + rewardHeight;
            y += 35;
            y += 60;
            return y;
        }

        // Leaves the result, then advances the day. If that opens Office or
        // Bridge, the card still advances but that screen stays up.
        private bool ContinueAfterResolution(CompanyRecord company)
        {
            MissionCard finished = null;
            if (company.HasActiveCard)
                finished = company.ActiveMission.CardDeck[company.ActiveMissionCard];

            EffectRegistry.ClearRegistry();
            company.ActiveMissionCard++;

            bool leftForDay = false;
            if (finished != null && finished.AdvancesDay)
            {
                bool billsWereDue = company.BillsDue;
                bool hadEvent = company.HasActiveEvent;
                company.AdvanceDay(_game, _fonts);
                if (company.RunAbandoned)
                    return true;
                leftForDay = (company.BillsDue && !billsWereDue)
                    || (company.HasActiveEvent && !hadEvent)
                    || company.FinishedRepair != null;
            }

            if (!leftForDay && company.ActiveEncounter != null)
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
                if (reward.pilots != null)
                {
                    if (company.Pilots == null)
                        company.Pilots = new List<Pilot>();
                    for (int i = 0; i < reward.pilots.Count; i++)
                    {
                        if (reward.pilots[i] != null)
                            company.Pilots.Add(reward.pilots[i]);
                    }
                }
                if (reward.ships != null)
                {
                    if (company.Ships == null)
                        company.Ships = new List<Ship>();
                    for (int i = 0; i < reward.ships.Count; i++)
                    {
                        if (reward.ships[i] != null)
                            company.Ships.Add(reward.ships[i]);
                    }
                }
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

        private void ClaimKeys()
        {
            _keysOwn = true;
            _hasHover = false;
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;
            DrawOperations(spriteBatch, width, height);
            var company = _game.Company;

            // Top bar
            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            Rectangle menuArea = UiChrome.Measure(_fonts[1], "Game Menu", 40, 25);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Game Menu", menuArea, menuHot, false);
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

            DrawSquadron(spriteBatch, width, height);
            DrawSquadronPopup(spriteBatch, viewport);
        }

        private void DrawCurrentCard(SpriteBatch sb, int width)
        {
            MissionCard card = _game.Company.ActiveMission.CardDeck[_game.Company.ActiveMissionCard];
            bool buttonsEnabled = true;
            DrawCardPlates(sb, width, card);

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
                    int temp_y = y;
                    EffectRegistry.DrawConsequences(sb, _fonts[1], left, y, _game.Content);
                    y = temp_y + 120;
                }
                else {
                    y += 120;
                }
                Rectangle continueArea = UiChrome.Measure(_fonts[1], "Continue", ContinueX, ContinueY);
                UiChrome.Draw(sb, _pixel, _fonts[1], "Continue", continueArea,
                    _hasHover && _hover.Kind == HitKind.Continue, _keysOwn);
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
                    bool selected = i == _selectedChoice;
                    bool hovered = _hasHover && _hover.Kind == HitKind.Choice && _hover.Index == i;
                    bool keyed = _keysOwn && selected && enabled;

                    Color color;
                    if (!enabled)
                        color = Color.DarkGray;
                    else if (keyed || hovered)
                        color = Color.Yellow;
                    else
                        color = Color.LightGray;

                    string prefix = keyed ? "> " : "  ";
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
            
            int rewardHeight = mission?.Reward != null ? mission.Reward.SummaryHeight() : 0;
            if(rewardHeight > 0)
            {
                y += 25;
                sb.DrawString(_fonts[1], failed ? "Other effects:" : "Additional Rewards:", new Vector2(left, y), Color.LightBlue);
                mission.Reward.DrawSummary(sb, _fonts[1], _game.Content, left, y, Color.LightBlue);
                y += rewardHeight;
            }

            y += 35;
            sb.DrawString(_fonts[1], "Deployed ships and pilots have returned to base.", new Vector2(left, y), Color.LightGray);
            y += 60;

            Rectangle collectArea = UiChrome.Measure(_fonts[1], CollectLabel(), 60, CollectButtonY());
            UiChrome.Draw(sb, _pixel, _fonts[1], CollectLabel(), collectArea,
                _hasHover && _hover.Kind == HitKind.Collect, _keysOwn);
        }

        private void DrawOperations(SpriteBatch spriteBatch, int width, int height)
        {
            if (_operations == null || _operations.Width < 1 || _operations.Height < 1)
                return;
            var panel = new Rectangle(0, 0, width, height);
            float scale = Math.Max(panel.Width / (float)_operations.Width, panel.Height / (float)_operations.Height);
            float destW = _operations.Width * scale;
            float destH = _operations.Height * scale;
            float destX = panel.X + (panel.Width - destW) * 0.5f;
            float destY = panel.Y + (panel.Height - destH) * 0.5f;
            float srcX = (panel.X - destX) / scale;
            float srcY = (panel.Y - destY) / scale;
            float srcW = panel.Width / scale;
            float srcH = panel.Height / scale;
            if (srcX < 0f)
            {
                srcW += srcX;
                srcX = 0f;
            }
            if (srcY < 0f)
            {
                srcH += srcY;
                srcY = 0f;
            }
            if (srcX + srcW > _operations.Width)
                srcW = _operations.Width - srcX;
            if (srcY + srcH > _operations.Height)
                srcH = _operations.Height - srcY;
            if (srcW < 1f || srcH < 1f)
                return;
            var source = new Rectangle(
                (int)Math.Round(srcX),
                (int)Math.Round(srcY),
                Math.Max(1, (int)Math.Round(srcW)),
                Math.Max(1, (int)Math.Round(srcH)));
            if (source.Right > _operations.Width)
                source.Width = _operations.Width - source.X;
            if (source.Bottom > _operations.Height)
                source.Height = _operations.Height - source.Y;
            if (source.Width < 1 || source.Height < 1)
                return;
            spriteBatch.Draw(_operations, panel, source, Color.White);
        }

        private void DrawCardPlates(SpriteBatch spriteBatch, int width, MissionCard card)
        {
            if (_pixel == null || card == null || _fonts[0] == null || _fonts[1] == null)
                return;
            int height = _game.GraphicsDevice.Viewport.Height;
            int left = 60;
            int textY = 90;
            Rectangle textBounds = MeasureText(_fonts[0], card.Title ?? "Event", left, textY);
            int bodyY = textY + 45;
            if (card.ResolvedIndex >= 0 && card.Choices != null
                && card.ResolvedIndex < card.Choices.Count)
            {
                string resolvedText = card.Choices[card.ResolvedIndex].getResolutionText() ?? "";
                textBounds = Rectangle.Union(textBounds, MeasureScaled(_fonts[1], resolvedText, left, bodyY, 0.95f));
                if (EffectRegistry.HasEffects())
                {
                    Rectangle results = EffectRegistry.MeasureConsequences(_fonts[1], left, bodyY);
                    if (results.Width > 0 && results.Height > 0)
                        textBounds = Rectangle.Union(textBounds, results);
                }
                textBounds = Rectangle.Union(textBounds, UiChrome.Measure(_fonts[1], "Continue", ContinueX, ContinueY));
            }
            else
            {
                textBounds = Rectangle.Union(textBounds, MeasureScaled(_fonts[1], card.Text ?? "", left, bodyY, 0.95f));
                if (_game.Company.HasActiveEvent)
                {
                    textBounds = Rectangle.Union(textBounds, MeasureText(_fonts[0], "EVENT PENDING", 80, 80));
                    textBounds = Rectangle.Union(textBounds, MeasureText(_fonts[1],
                        "Resolve the active event on the Bridge before continuing the mission.", 80, 130));
                }
            }
            DrawPlate(spriteBatch, textBounds, width, height);

            if (card.ResolvedIndex >= 0)
                return;

            int optionsY = bodyY + 120;
            Rectangle choiceBounds = MeasureText(_fonts[0], "Options:", left, optionsY);
            if (card.Choices == null || card.Choices.Count == 0)
            {
                choiceBounds = Rectangle.Union(choiceBounds,
                    MeasureText(_fonts[1], "(No choices available)", left, optionsY + 40));
            }
            else
            {
                for (int i = 0; i < card.Choices.Count; i++)
                {
                    string label = "> " + (card.Choices[i].Text ?? "Option");
                    choiceBounds = Rectangle.Union(choiceBounds,
                        MeasureText(_fonts[1], label, ChoiceX, ChoiceTop + i * ChoiceStep));
                }
            }
            DrawPlate(spriteBatch, choiceBounds, width, height);
        }

        private void DrawPlate(SpriteBatch spriteBatch, Rectangle bounds, int width, int height)
        {
            if (_pixel == null || bounds.Width < 1 || bounds.Height < 1)
                return;
            bounds.Inflate(14, 10);
            int minX = 20;
            int minY = 70;
            int maxRight = width - 20;
            int maxBottom = height - 48;
            if (bounds.X < minX)
            {
                bounds.Width -= minX - bounds.X;
                bounds.X = minX;
            }
            if (bounds.Y < minY)
            {
                bounds.Height -= minY - bounds.Y;
                bounds.Y = minY;
            }
            if (bounds.Right > maxRight)
                bounds.Width = maxRight - bounds.X;
            if (bounds.Bottom > maxBottom)
                bounds.Height = maxBottom - bounds.Y;
            if (bounds.Width < 1 || bounds.Height < 1)
                return;
            spriteBatch.Draw(_pixel, bounds, Color.Black * 0.75f);
            DrawRect(spriteBatch, bounds, new Color(64, 68, 76));
        }

        private Rectangle MeasureText(SpriteFont font, string text, float x, float y)
        {
            return MeasureScaled(font, text, x, y, 1f);
        }

        private Rectangle MeasureScaled(SpriteFont font, string text, float x, float y, float scale)
        {
            Vector2 size = font.MeasureString(string.IsNullOrEmpty(text) ? " " : text) * scale;
            return new Rectangle((int)x, (int)y, Math.Max(1, (int)Math.Ceiling(size.X)), Math.Max(1, (int)Math.Ceiling(size.Y)));
        }

        private void LayoutSquadron(CompanyRecord company)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            List<SquadronRow> rows = BuildSquadron(company, viewport.Width, viewport.Height);
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Pilot != null && rows[i].Callsign.Width > 0)
                {
                    _buttons.Add(new HitButton
                    {
                        Area = rows[i].Callsign,
                        Kind = HitKind.Pilot,
                        Index = i
                    });
                }
                if (rows[i].Ship != null && rows[i].ShipHit.Width > 0)
                {
                    _buttons.Add(new HitButton
                    {
                        Area = rows[i].ShipHit,
                        Kind = HitKind.Ship,
                        Index = i
                    });
                }
            }
        }

        private List<SquadronRow> BuildSquadron(CompanyRecord company, int width, int height)
        {
            var rows = new List<SquadronRow>();
            if (company == null || _fonts == null || _fonts.Length < 2 || _fonts[1] == null)
                return rows;
            int shipCount = company.DeployedShips?.Count ?? 0;
            int pilotCount = company.DeployedPilots?.Count ?? 0;
            int count = shipCount > pilotCount ? shipCount : pilotCount;
            if (count == 0)
                return rows;

            SpriteFont font = _fonts[1];
            float lineH = font.MeasureString("Ay").Y;
            const int rowStep = 36;
            float sepW = font.MeasureString(" - ").X;
            var drafts = new List<SquadronRow>();
            float maxW = 0f;
            for (int i = 0; i < count; i++)
            {
                Pilot pilot = i < pilotCount ? company.DeployedPilots[i] : null;
                Ship ship = i < shipCount ? company.DeployedShips[i] : null;
                string callsign = pilot == null || string.IsNullOrEmpty(pilot.PilotCallsign) ? "" : pilot.PilotCallsign;
                string identifier = ShipIdentifier(ship);
                if (pilot == null && ship == null)
                    continue;
                if (callsign.Length == 0 && ship == null)
                    continue;
                float callW = callsign.Length == 0 ? 0f : font.MeasureString(callsign).X;
                float idW = identifier.Length == 0 ? 0f : font.MeasureString(identifier).X;
                bool showSep = callsign.Length > 0 && ship != null;
                float iconW = ship != null ? ShipSprites.IconSize + 6f : 0f;
                float rowW = callW + (showSep ? sepW : 0f) + iconW + idW;
                if (rowW > maxW)
                    maxW = rowW;
                drafts.Add(new SquadronRow
                {
                    Pilot = pilot,
                    Ship = ship,
                    CallsignText = callsign,
                    Identifier = identifier
                });
            }
            if (drafts.Count == 0 || maxW < 1f)
                return rows;

            float contentRight = width - 34f;
            float contentBottom = height - 58f;
            float contentLeft = contentRight - maxW;
            float contentTop = contentBottom - drafts.Count * rowStep;
            for (int i = 0; i < drafts.Count; i++)
            {
                SquadronRow row = drafts[i];
                float rowY = contentTop + i * rowStep;
                row.TextY = rowY + (rowStep - lineH) * 0.5f;
                float x = contentLeft;
                float callW = row.CallsignText.Length == 0 ? 0f : font.MeasureString(row.CallsignText).X;
                if (callW > 0f)
                {
                    row.Callsign = UiPointer.MakeRect(x, rowY, callW, rowStep);
                    x += callW;
                }
                if (row.CallsignText.Length > 0 && row.Ship != null)
                    x += sepW;
                if (row.Ship != null)
                {
                    float idW = row.Identifier.Length == 0 ? 0f : font.MeasureString(row.Identifier).X;
                    row.IconX = x;
                    row.IconY = rowY + (rowStep - ShipSprites.IconSize) * 0.5f;
                    row.IdX = x + ShipSprites.IconSize + 6f;
                    row.ShipHit = UiPointer.MakeRect(x, rowY, ShipSprites.IconSize + 6f + idW, rowStep);
                }
                rows.Add(row);
            }
            return rows;
        }

        private static string ShipIdentifier(Ship ship)
        {
            if (ship == null)
                return "";
            if (!string.IsNullOrEmpty(ship.Identifier))
                return ship.Identifier;
            if (!string.IsNullOrEmpty(ship.Name))
                return ship.Name;
            return "";
        }

        private void DrawSquadron(SpriteBatch spriteBatch, int width, int height)
        {
            List<SquadronRow> rows = BuildSquadron(_game.Company, width, height);
            if (rows.Count == 0)
                return;
            Rectangle bounds = Rectangle.Empty;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Callsign.Width > 0)
                    bounds = bounds.Width > 0 ? Rectangle.Union(bounds, rows[i].Callsign) : rows[i].Callsign;
                if (rows[i].ShipHit.Width > 0)
                    bounds = bounds.Width > 0 ? Rectangle.Union(bounds, rows[i].ShipHit) : rows[i].ShipHit;
            }
            DrawPlate(spriteBatch, bounds, width, height);

            SpriteFont font = _fonts[1];
            for (int i = 0; i < rows.Count; i++)
            {
                SquadronRow row = rows[i];
                bool pilotHot = _hasHover && _hover.Kind == HitKind.Pilot && _hover.Index == i;
                bool shipHot = _hasHover && _hover.Kind == HitKind.Ship && _hover.Index == i;
                if (row.CallsignText.Length > 0)
                    spriteBatch.DrawString(font, row.CallsignText, new Vector2(row.Callsign.X, row.TextY),
                        pilotHot ? Color.Yellow : Color.LightGray);
                if (row.CallsignText.Length > 0 && row.Ship != null)
                    spriteBatch.DrawString(font, " - ", new Vector2(row.Callsign.Right, row.TextY), Color.LightGray);
                if (row.Ship == null)
                    continue;
                ShipSprites.DrawIcon(spriteBatch, _game.Content, row.Ship.Sprite, new Vector2(row.IconX, row.IconY));
                if (row.Identifier.Length > 0)
                    spriteBatch.DrawString(font, row.Identifier, new Vector2(row.IdX, row.TextY),
                        shipHot ? Color.Yellow : Color.LightGray);
            }
        }

        private void DrawSquadronPopup(SpriteBatch spriteBatch, Viewport viewport)
        {
            if (_pixel == null || !_hasHover || (_hover.Kind != HitKind.Pilot && _hover.Kind != HitKind.Ship))
            {
                _schematic.Hide();
                return;
            }
            List<SquadronRow> rows = BuildSquadron(_game.Company, viewport.Width, viewport.Height);
            if (_hover.Index < 0 || _hover.Index >= rows.Count)
            {
                _schematic.Hide();
                return;
            }
            SquadronRow row = rows[_hover.Index];
            if (_hover.Kind == HitKind.Ship)
            {
                Ship ship = row.Ship;
                if (ship == null || ship.components == null || ship.components.Count < 4 || ship.components.Count > 6)
                {
                    _schematic.Hide();
                    return;
                }
                DrawShipPopup(spriteBatch, viewport, ship, row.ShipHit);
                return;
            }

            _schematic.Hide();
            if (row.Pilot != null)
                DrawPilotPopup(spriteBatch, viewport, row.Pilot, row.Callsign);
        }

        private void DrawShipPopup(SpriteBatch spriteBatch, Viewport viewport, Ship ship, Rectangle anchor)
        {
            if (_fonts == null || _fonts.Length < 2 || _fonts[1] == null)
                return;

            int side = ShipSchematicView.HangarChevronSide(viewport.Width, viewport.Height) / 2;
            if (side < 140)
                side = 140;

            float textW = 0f;
            for (int i = 0; i < ship.components.Count; i++)
            {
                ShipComponent part = ship.components[i];
                if (part == null || string.IsNullOrEmpty(part.Name))
                    continue;
                float partW = _fonts[1].MeasureString(ShipSchematicView.CompactComponentName(part.Name)).X;
                if (partW > textW)
                    textW = partW;
            }

            int panelW = (int)Math.Ceiling(MathF.Max(side + 48f, textW + 28f));
            int panelH = side + 32;
            Rectangle panel = PlacePopup(viewport, anchor, panelW, panelH);
            spriteBatch.Draw(_pixel, panel, new Color(8, 10, 16) * 0.92f);
            DrawRect(spriteBatch, panel, new Color(96, 108, 124));
            float centerX = panel.X + panel.Width * 0.5f;
            float centerY = panel.Y + panel.Height * 0.5f;
            _schematic.Draw(spriteBatch, ship, centerX, centerY, side, true);
        }

        private void DrawPilotPopup(SpriteBatch spriteBatch, Viewport viewport, Pilot pilot, Rectangle anchor)
        {
            if (_fonts == null || _fonts.Length < 2 || _fonts[1] == null || pilot == null)
                return;

            pilot.Behaviors.Sort();
            string callsign = string.IsNullOrWhiteSpace(pilot.PilotCallsign) ? "Unknown" : pilot.PilotCallsign;
            string personal = pilot.PersonalName();
            const float nameScale = 0.8f;
            var lines = new List<(string Text, Color Color)>();
            lines.Add(("Experience: " + pilot.Experience.ToString("N0"), Color.White));
            for (int i = 0; i < pilot.Behaviors.Count; i++)
            {
                int behavior = pilot.Behaviors[i];
                bool isDefault = behavior == pilot.DefaultBehavior;
                string line = NpcPilot.BehaviorName(behavior);
                if (isDefault)
                    line += "   (default)";
                lines.Add((line, isDefault ? Color.Yellow : Color.LightGray));
            }

            float textW = _fonts[1].MeasureString(callsign).X;
            float lineH = _fonts[1].MeasureString("Ay").Y;
            if (personal.Length > 0)
            {
                float nameW = _fonts[1].MeasureString(personal).X * nameScale;
                if (nameW > textW)
                    textW = nameW;
            }
            for (int i = 0; i < lines.Count; i++)
            {
                float partW = _fonts[1].MeasureString(lines[i].Text).X;
                if (partW > textW)
                    textW = partW;
            }

            int panelW = (int)Math.Ceiling(textW) + 28;
            if (panelW < 160)
                panelW = 160;
            int step = (int)Math.Ceiling(lineH) + 6;
            int header = (int)Math.Ceiling(lineH);
            if (personal.Length > 0)
                header += 2 + (int)Math.Ceiling(lineH * nameScale);
            int panelH = 16 + header + 6 + lines.Count * step;
            Rectangle panel = PlacePopup(viewport, anchor, panelW, panelH);
            spriteBatch.Draw(_pixel, panel, new Color(8, 10, 16) * 0.92f);
            DrawRect(spriteBatch, panel, new Color(96, 108, 124));
            float y = panel.Y + 8;
            spriteBatch.DrawString(_fonts[1], callsign, new Vector2(panel.X + 14, y), Color.White);
            y += lineH;
            if (personal.Length > 0)
            {
                y += 2f;
                spriteBatch.DrawString(_fonts[1], personal, new Vector2(panel.X + 14, y), Color.Gray,
                    0f, Vector2.Zero, nameScale, SpriteEffects.None, 0f);
                y += lineH * nameScale;
            }
            y += 6f;
            for (int i = 0; i < lines.Count; i++)
            {
                spriteBatch.DrawString(_fonts[1], lines[i].Text, new Vector2(panel.X + 14, y), lines[i].Color);
                y += step;
            }
        }

        // Keep the popup off the hovered name. Covering that name would dismiss it.
        private static Rectangle PlacePopup(Viewport viewport, Rectangle anchor, int panelW, int panelH)
        {
            const int gap = 8;
            int y = anchor.IsEmpty ? gap : anchor.Y;
            if (y + panelH > viewport.Height - gap)
                y = viewport.Height - gap - panelH;
            if (y < gap)
                y = gap;

            if (!anchor.IsEmpty)
            {
                int rightX = anchor.Right + gap;
                if (rightX + panelW <= viewport.Width - gap)
                {
                    Rectangle right = new Rectangle(rightX, y, panelW, panelH);
                    if (!right.Intersects(anchor))
                        return right;
                }

                int leftX = anchor.X - gap - panelW;
                if (leftX >= gap)
                {
                    Rectangle left = new Rectangle(leftX, y, panelW, panelH);
                    if (!left.Intersects(anchor))
                        return left;
                }
            }

            int x = anchor.IsEmpty ? gap : anchor.X;
            if (x + panelW > viewport.Width - gap)
                x = viewport.Width - gap - panelW;
            if (x < gap)
                x = gap;

            if (!anchor.IsEmpty)
            {
                int belowY = anchor.Bottom + gap;
                if (belowY + panelH <= viewport.Height - gap)
                {
                    Rectangle below = new Rectangle(x, belowY, panelW, panelH);
                    if (!below.Intersects(anchor))
                        return below;
                }

                int aboveY = anchor.Y - gap - panelH;
                if (aboveY >= gap)
                {
                    Rectangle above = new Rectangle(x, aboveY, panelW, panelH);
                    if (!above.Intersects(anchor))
                        return above;
                }
            }

            return new Rectangle(x, y, panelW, panelH);
        }

        private void DrawRect(SpriteBatch spriteBatch, Rectangle rect, Color color)
        {
            if (_pixel == null || rect.Width < 1 || rect.Height < 1)
                return;
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), color);
        }
    }
}