using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class BridgeScreen : IScreen
    {
        private const int MenuX = 40;
        private const int MenuY = 25;
        private const int TabX = 50;
        private const int TabY = 90;
        private const int TabStep = 36;
        private const int ContentX = 420;
        private const int ContentY = 90;

        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private static string[] _tabs = { "Back", "Navigation", "Communications", "Event", "Trade" };
        private static readonly int TAB_COMMUNICATIONS = 2;
        private static readonly int TAB_EVENT = 3;

        private enum ButtonKind
        {
            Menu,
            Tab,
            Message,
            Channel,
            EventChoice,
            EventContinue
        }

        private struct ScreenButton
        {
            public Rectangle Area;
            public ButtonKind Kind;
            public int Index;
        }

        private readonly List<ScreenButton> _buttons = new();
        private bool _hasHover;
        private ScreenButton _hover;

        private int _selectedTab = 2; // Start on Communications (the only one enabled by default)

        // 0 = Tab list, 1 = Content area
        private int _focusArea = 0;

        // Communications specific
        private List<CommMessage> _currentMessages = new List<CommMessage>();
        private int _selectedMessage = 0;
        private int _lastGeneratedDay = -1;
        private int _eventChoiceIndex = 0;

        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;

        public BridgeScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();

            if (_game.Company.HasActiveEvent)
                _selectedTab = TAB_EVENT;
            else if (!IsTabUnlocked(_selectedTab))
                _selectedTab = 1;
        }

        public void Unload() { }

        private void GenerateCommsIfNeeded()
        {
            int currentDay = _game.Company.CurrentDay;
            if (currentDay == _lastGeneratedDay && _currentMessages.Count > 0)
                return;

            _lastGeneratedDay = currentDay;
            _currentMessages.Clear();
            _selectedMessage = 0;

            // Simple day-based random chatter (you can expand this later)
            var rng = new Random(currentDay * 7919); // deterministic per day

            string[] flavor = new[]
            {
                "Local traffic control: \"All vessels maintain current headings.\"",
                "Unidentified signal: \"...static... anyone out there...?\"",
                "Merchant convoy: \"Looking for escort through the asteroid belt.\"",
                "Mining station: \"We have spare parts available for trade.\"",
                "Pirate warning: \"Raiders spotted near the jump point. Stay sharp.\"",
                "Friendly pilot: \"Nice ship you have there, Commander.\"",
                "Automated beacon: \"This system is under Cardonan observation.\"",
                "Distress call (weak): \"Life support failing... coordinates follow...\""
            };

            int count = 4 + rng.Next(3);
            for (int i = 0; i < count; i++)
            {
                bool hasChannel = rng.NextDouble() < 0.35; // ~35% chance of actionable message
                string text = flavor[rng.Next(flavor.Length)];

                _currentMessages.Add(new CommMessage
                {
                    Text = text,
                    HasOpenChannel = hasChannel
                });
            }
        }

        private bool IsLeftMouseButtonPressed(MouseState current)
        {
            return current.LeftButton == ButtonState.Pressed &&
                   _prevMouse.LeftButton == ButtonState.Released;
        }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
            GenerateCommsIfNeeded();

            if (IsPressed(kb, Keys.Tab))
                _focusArea = 1 - _focusArea;

            if (_focusArea == 0)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    MoveTab(-1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    MoveTab(1);

                // When moving onto the Event tab
                if (_selectedTab == TAB_EVENT)
                    _eventChoiceIndex = 0;
            }
            else if (_selectedTab == TAB_COMMUNICATIONS)
            {
                if (_currentMessages.Count > 0)
                {
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                        _selectedMessage = Math.Max(0, _selectedMessage - 1);

                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                        _selectedMessage = Math.Min(_currentMessages.Count - 1, _selectedMessage + 1);
                }
            }
            else if (_selectedTab == TAB_EVENT && !EventResolutionPending(out _))
            {
                var ev = _game.Company.ActiveEvent;
                if (ev?.Choices != null && ev.Choices.Count > 0)
                {
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                        _eventChoiceIndex = Math.Max(0, _eventChoiceIndex - 1);

                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                        _eventChoiceIndex = Math.Min(ev.Choices.Count - 1, _eventChoiceIndex + 1);
                }
            }

            LayoutButtons();
            int hoverIndex = HitTest(mouse.Position);
            _hasHover = hoverIndex >= 0;
            if (_hasHover)
                _hover = _buttons[hoverIndex];

            bool clicked = IsLeftMouseButtonPressed(mouse);
            bool confirm = IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space);

            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.M))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
            else if (clicked && _hasHover)
                Activate(_hover);
            else if (confirm)
                ConfirmFocusedContent();

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void Activate(ScreenButton button)
        {
            switch (button.Kind)
            {
                case ButtonKind.Menu:
                    _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
                    break;
                case ButtonKind.Tab:
                    if (IsTabUnlocked(button.Index))
                    {
                        _focusArea = 0;
                        _selectedTab = button.Index;
                    }
                    break;
                case ButtonKind.Message:
                    _focusArea = 1;
                    _selectedMessage = button.Index;
                    break;
                case ButtonKind.Channel:
                    _focusArea = 1;
                    _selectedMessage = button.Index;
                    OpenChannel();
                    break;
                case ButtonKind.EventChoice:
                    _focusArea = 1;
                    _eventChoiceIndex = button.Index;
                    ResolveEventChoice(button.Index);
                    break;
                case ButtonKind.EventContinue:
                    _focusArea = 1;
                    FinishEvent();
                    break;
            }
        }

        private void ConfirmFocusedContent()
        {
            if (_selectedTab == TAB_EVENT && EventResolutionPending(out _))
            {
                FinishEvent();
                return;
            }

            if (_focusArea != 1)
                return;

            if (_selectedTab == TAB_COMMUNICATIONS)
            {
                if (_selectedMessage >= 0 &&
                    _selectedMessage < _currentMessages.Count &&
                    _currentMessages[_selectedMessage].HasOpenChannel)
                    OpenChannel();
            }
            else if (_selectedTab == TAB_EVENT)
            {
                ResolveEventChoice(_eventChoiceIndex);
            }
        }

        private void OpenChannel()
        {
            _game.ChangeScreen(new PlaceholderScreen(_game, _fonts, "Comms Event", this));
        }

        private void ResolveEventChoice(int index)
        {
            CompanyRecord company = _game.Company;
            if (EventResolutionPending(out _))
            {
                FinishEvent();
                return;
            }

            GameEvent ev = company.ActiveEvent;
            if (ev?.Choices == null || index < 0 || index >= ev.Choices.Count)
                return;

            CardChoice choice = ev.Choices[index];
            if (!choice.IsEnabled(company))
                return;

            if (!choice.ChooseOption(company))
            {
                _game.ChangeScreen(new GameOverScreen(_game, _fonts));
                return;
            }

            if (string.IsNullOrWhiteSpace(choice.ResolutionText))
            {
                FinishEvent();
                return;
            }

            company.ActiveEventChoice = index;
            _focusArea = 1;
            _eventChoiceIndex = 0;
        }

        private void FinishEvent()
        {
            CompanyRecord company = _game.Company;
            EffectRegistry.ClearRegistry();
            GameEvent ev = company.ActiveEvent;
            _eventChoiceIndex = 0;
            if (ev != null)
                ev.Advance(company);
            else
                company.ActiveEventChoice = -1;
        }

        private bool EventResolutionPending(out int index)
        {
            index = -1;
            CompanyRecord company = _game.Company;
            GameEvent ev = company?.ActiveEvent;
            if (ev?.Choices == null)
                return false;
            int choice = company.ActiveEventChoice;
            if (choice < 0 || choice >= ev.Choices.Count)
                return false;
            index = choice;
            return true;
        }

        private void LayoutButtons()
        {
            _buttons.Clear();

            Vector2 menuSize = _fonts[0].MeasureString("Game Menu (M)");
            _buttons.Add(new ScreenButton
            {
                Area = MakeRect(MenuX, MenuY, menuSize.X, menuSize.Y),
                Kind = ButtonKind.Menu
            });

            for (int i = 0; i < _tabs.Length; i++)
            {
                string label = TabLabel(i);
                Vector2 size = _fonts[1].MeasureString("> " + label);
                _buttons.Add(new ScreenButton
                {
                    Area = MakeRect(TabX, TabY + i * TabStep, size.X, size.Y),
                    Kind = ButtonKind.Tab,
                    Index = i
                });
            }

            if (!IsTabUnlocked(_selectedTab))
                return;

            if (_selectedTab == TAB_COMMUNICATIONS)
                LayoutCommunications(ContentX, ContentY);
            else if (_selectedTab == TAB_EVENT)
                LayoutEventChoices(ContentX, ContentY);
        }

        private void LayoutCommunications(int x, int y)
        {
            for (int i = 0; i < _currentMessages.Count; i++)
            {
                CommMessage msg = _currentMessages[i];
                Vector2 textSize = _fonts[1].MeasureString("> " + msg.Text) * 0.9f;
                _buttons.Add(new ScreenButton
                {
                    Area = MakeRect(x, y, textSize.X, textSize.Y),
                    Kind = ButtonKind.Message,
                    Index = i
                });

                y += 34;
                if (msg.HasOpenChannel)
                {
                    Vector2 buttonSize = _fonts[1].MeasureString("[ Open Channel ]") * 0.85f;
                    _buttons.Add(new ScreenButton
                    {
                        Area = MakeRect(x + 30, y, buttonSize.X, buttonSize.Y),
                        Kind = ButtonKind.Channel,
                        Index = i
                    });
                    y += 30;
                }

                y += 8;
            }
        }

        private void LayoutEventChoices(int x, int startY)
        {
            var ev = _game.Company.ActiveEvent;
            if (ev?.Choices == null || ev.Choices.Count == 0)
                return;

            if (EventResolutionPending(out _))
            {
                int continueY = EventContinueY(startY);
                Vector2 size = _fonts[1].MeasureString("> Continue");
                _buttons.Add(new ScreenButton
                {
                    Area = MakeRect(x, continueY, size.X, size.Y),
                    Kind = ButtonKind.EventContinue
                });
                return;
            }

            int y = startY + 45 + 110 + 40;
            for (int i = 0; i < ev.Choices.Count; i++)
            {
                var choice = ev.Choices[i];
                string label = EventChoiceLabel(choice);
                Vector2 size = _fonts[1].MeasureString("> " + label);
                _buttons.Add(new ScreenButton
                {
                    Area = MakeRect(x + 20, y, size.X, size.Y),
                    Kind = ButtonKind.EventChoice,
                    Index = i
                });
                y += 36;
            }
        }

        private string TabLabel(int index)
        {
            return IsTabUnlocked(index) ? _tabs[index] : _tabs[index] + " (Locked)";
        }

        private string EventChoiceLabel(CardChoice choice)
        {
            bool enabled = choice.IsEnabled(_game.Company);
            string label = choice.Text ?? "Option";
            if (!enabled)
                label += "  (Unavailable)";
            return label;
        }

        private int HitTest(Point pos)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _buttons.Count; i++)
            {
                Rectangle rect = _buttons[i].Area;
                if (rect.Width <= 0 || !rect.Contains(pos))
                    continue;

                float dx = pos.X - (rect.X + rect.Width / 2f);
                float dy = pos.Y - (rect.Y + rect.Height / 2f);
                float dist = dx * dx + dy * dy;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }
            return best;
        }

        private static Rectangle MakeRect(float x, float y, float w, float h)
        {
            return new Rectangle(
                (int)Math.Floor(x),
                (int)Math.Floor(y),
                Math.Max(1, (int)Math.Ceiling(w)),
                Math.Max(1, (int)Math.Ceiling(h)));
        }

        private void MoveTab(int direction)
        {
            int attempts = 0;
            do
            {
                _selectedTab = (_selectedTab + direction + _tabs.Length) % _tabs.Length;
                attempts++;
            }
            while (!IsTabUnlocked(_selectedTab) && attempts < _tabs.Length);
        }

        private bool IsTabUnlocked(int index)
        {
            return index switch
            {
                0 => true,
                1 => _game.Company.CanNavigate,
                2 => _game.Company.CanTransmit,
                3 => _game.Company.HasActiveEvent,
                4 => _game.Company.CanNavigate,
                _ => false
            };
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            bool menuHot = _hasHover && _hover.Kind == ButtonKind.Menu;
            spriteBatch.DrawString(_fonts[0], "Game Menu (M)", new Vector2(MenuX, MenuY), menuHot ? Color.Yellow : Color.Gray);
            spriteBatch.DrawString(_fonts[0], "BRIDGE", new Vector2(width / 2 - 50, 25), Color.White);

            spriteBatch.DrawString(_fonts[0], "Bridge Stations", new Vector2(TabX, TabY - 35), Color.CornflowerBlue);

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool unlocked = IsTabUnlocked(i);
                bool selected = (i == _selectedTab);
                bool hovered = _hasHover && _hover.Kind == ButtonKind.Tab && _hover.Index == i;
                bool focused = (_focusArea == 0 && selected);

                Color color;
                if (!unlocked)
                    color = hovered ? Color.Gray : Color.DarkGray;
                else if (hovered || focused)
                    color = Color.Yellow;
                else if (selected)
                    color = Color.White;
                else
                    color = Color.Gray;

                string prefix = focused ? "> " : (selected ? "* " : " ");
                spriteBatch.DrawString(_fonts[1], prefix + TabLabel(i), new Vector2(TabX, TabY + i * TabStep), color);
            }

            spriteBatch.DrawString(_fonts[0], _tabs[_selectedTab], new Vector2(ContentX, ContentY - 35), Color.CornflowerBlue);

            if (!IsTabUnlocked(_selectedTab))
            {
                spriteBatch.DrawString(_fonts[1], "This station is currently offline.", new Vector2(ContentX, ContentY), Color.Gray);
            }
            else
            {
                switch (_selectedTab)
                {
                    case 1: // Navigation
                        spriteBatch.DrawString(_fonts[1], "Navigation systems online.", new Vector2(ContentX, ContentY), Color.LightGray);
                        spriteBatch.DrawString(_fonts[1], "(Full navigation interface coming later)", new Vector2(ContentX, ContentY + 40), Color.Gray);
                        break;

                    case 2: // Communications
                        DrawCommunications(spriteBatch, ContentX, ContentY);
                        break;

                    case 3: // Events
                        DrawEvent(spriteBatch, ContentX, ContentY);
                        break;

                    case 4: // Trade
                        spriteBatch.DrawString(_fonts[1], "Trade systems offline.", new Vector2(ContentX, ContentY), Color.LightGray);
                        break;
                }
            }

            string hint = "U/D Navigate | Tab = Switch panel | Enter = Open Channel | Esc = Overview | M = Game Menu";
            if (_selectedTab == TAB_EVENT && EventResolutionPending(out _))
                hint = "Enter = Continue | Esc = Overview | M = Game Menu";
            else if (_selectedTab == TAB_EVENT && _game.Company.HasActiveEvent)
                hint = "U/D Select Choice | Enter = Confirm | Esc = Overview | M = Game Menu";
            spriteBatch.DrawString(_fonts[1], hint,
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
        }

        private void DrawCommunications(SpriteBatch sb, int x, int y)
        {
            if (_currentMessages.Count == 0)
            {
                sb.DrawString(_fonts[1], "No communications at this time.", new Vector2(x, y), Color.Gray);
                return;
            }

            for (int i = 0; i < _currentMessages.Count; i++)
            {
                var msg = _currentMessages[i];
                bool selected = (_focusArea == 1 && i == _selectedMessage);
                bool messageHover = _hasHover && _hover.Kind == ButtonKind.Message && _hover.Index == i;
                bool channelHover = _hasHover && _hover.Kind == ButtonKind.Channel && _hover.Index == i;
                Color color = (selected || messageHover) ? Color.Yellow : Color.LightGray;
                string prefix = selected ? "> " : " ";
                sb.DrawString(_fonts[1], prefix + msg.Text, new Vector2(x, y), color, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);

                y += 34;

                if (msg.HasOpenChannel)
                {
                    string button = selected ? "[ Open Channel ]" : " Open Channel ";
                    Color btnColor = (selected || channelHover) ? Color.Yellow : Color.DarkGreen;
                    sb.DrawString(_fonts[1], button, new Vector2(x + 30, y), btnColor, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
                    y += 30;
                }

                y += 8;
            }
        }

        private int EventContinueY(int contentY)
        {
            int y = contentY + 45;
            string text = "";
            if (EventResolutionPending(out int index))
            {
                CardChoice choice = _game.Company.ActiveEvent.Choices[index];
                text = choice.getResolutionText() ?? "";
            }
            y += ResolutionBodyHeight(text);
            if (EffectRegistry.HasEffects())
                y += 25 * EffectLineCount();
            y += 36;
            return y;
        }

        private int ResolutionBodyHeight(string text)
        {
            string sample = string.IsNullOrEmpty(text) ? " " : text;
            Vector2 size = _fonts[1].MeasureString(sample) * 0.95f;
            return (int)Math.Ceiling(size.Y) + 8;
        }

        private static int EffectLineCount()
        {
            if (!EffectRegistry.HasEffects())
                return 0;
            return EffectRegistry.GetRegistryEntries(EffectRegistry.POSITIVE_RESULT).Count
                + EffectRegistry.GetRegistryEntries(EffectRegistry.NEUTRAL_RESULT).Count
                + EffectRegistry.GetRegistryEntries(EffectRegistry.NEGATIVE_RESULT).Count;
        }

        private void DrawEvent(SpriteBatch spriteBatch, int rightX, int contentY)
        {
            var ev = _game.Company.ActiveEvent;

            if (ev == null)
            {
                spriteBatch.DrawString(_fonts[1], "No active events.", new Vector2(rightX, contentY), Color.Gray);
                return;
            }

            int y = contentY;

            spriteBatch.DrawString(_fonts[0], ev.Title ?? "Event", new Vector2(rightX, y), Color.CornflowerBlue);
            y += 45;

            if (EventResolutionPending(out int resolved))
            {
                string resolvedText = ev.Choices[resolved].getResolutionText() ?? "";
                spriteBatch.DrawString(_fonts[1], resolvedText, new Vector2(rightX, y), Color.LightGray, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
                y += ResolutionBodyHeight(resolvedText);
                if (EffectRegistry.HasEffects())
                    y = EffectRegistry.DrawConsequences(spriteBatch, _fonts[1], rightX, y);
                y += 36;
                spriteBatch.DrawString(_fonts[1], "> Continue", new Vector2(rightX, y), Color.Yellow);
                return;
            }

            spriteBatch.DrawString(_fonts[1], ev.Description ?? "", new Vector2(rightX, y), Color.LightGray, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
            y += 110;

            spriteBatch.DrawString(_fonts[1], "Options:", new Vector2(rightX, y), Color.White);
            y += 40;

            if (ev.Choices == null || ev.Choices.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(No choices)", new Vector2(rightX, y), Color.Gray);
                return;
            }

            for (int i = 0; i < ev.Choices.Count; i++)
            {
                var choice = ev.Choices[i];
                bool enabled = choice.IsEnabled(_game.Company);
                bool selected = (_focusArea == 1 && i == _eventChoiceIndex);
                bool hovered = _hasHover && _hover.Kind == ButtonKind.EventChoice && _hover.Index == i;

                Color color;
                if (!enabled)
                    color = Color.DarkGray;
                else if (selected || hovered)
                    color = Color.Yellow;
                else
                    color = Color.LightGray;

                string prefix = (selected && enabled) ? "> " : "  ";
                spriteBatch.DrawString(_fonts[1], prefix + EventChoiceLabel(choice), new Vector2(rightX + 20, y), color);
                y += 36;
            }
        }

        public class CommMessage
        {
            public string Text { get; set; }
            public bool HasOpenChannel { get; set; }
        }
    }
}
