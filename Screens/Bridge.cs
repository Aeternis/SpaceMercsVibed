using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class BridgeScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private readonly string[] _tabs = { "Navigation", "Communications", "Event", "Trade" };
        private int _selectedTab = 1; // Start on Communications (the only one enabled by default)

        // 0 = Tab list, 1 = Content area
        private int _focusArea = 0;

        // Communications specific
        private List<CommMessage> _currentMessages = new List<CommMessage>();
        private int _selectedMessage = 0;
        private int _lastGeneratedDay = -1;
        // Add near the top of BridgeScreen
        private int _eventChoiceIndex = 0;

        private KeyboardState _prevKeyboard;

        public BridgeScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
           _prevKeyboard = Keyboard.GetState();

            if (_game.Company.HasActiveEvent)
                _selectedTab = 2;   // jump straight to Events
            else if (!IsTabUnlocked(_selectedTab))
                _selectedTab = 1;   // fallback to Communications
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

            // Always add a few messages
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

    public void Update(GameTime gameTime)
    {
        var kb = Keyboard.GetState();
        GenerateCommsIfNeeded(); // in case the day advanced while on this screen

        // Tab switches focus area
        if (IsPressed(kb, Keys.Tab))
        {
            _focusArea = 1 - _focusArea;
        }

        if (_focusArea == 0)
        {
            // Navigate tabs (only land on unlocked ones)
            if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
            MoveTab(-1);

            if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
            MoveTab(1);
                    // When moving onto the Event tab
            if (_selectedTab == 2)
                _eventChoiceIndex = 0;
            }
        else // Content area
        {
            if (_selectedTab == 1) // Communications
            {
                if (_currentMessages.Count > 0)
                {
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _selectedMessage = Math.Max(0, _selectedMessage - 1);

                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _selectedMessage = Math.Min(_currentMessages.Count - 1, _selectedMessage + 1);

                    // Open Channel
                    if ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) &&
                    _currentMessages[_selectedMessage].HasOpenChannel)
                    {
                        // For now go to a placeholder event screen
                        _game.ChangeScreen(new PlaceholderScreen(_game, _fonts, "Comms Event", this));
                    }
                }
            }
            else if (_selectedTab == 2) // Events
            {
                var ev = _game.Company.ActiveEvent;
                if (ev?.Choices == null || ev.Choices.Count == 0)
                    return;

                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _eventChoiceIndex = Math.Max(0, _eventChoiceIndex - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _eventChoiceIndex = Math.Min(ev.Choices.Count - 1, _eventChoiceIndex + 1);

                if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                {
                    var choice = ev.Choices[_eventChoiceIndex];
                    if (choice.IsEnabled(_game.Company))
                    {
                        if(!choice.ChooseOption(_game.Company))
                        {
                            // some events directly trigger a game over.
                            _game.ChangeScreen(new GameOverScreen(_game, _fonts));
                        }

                        // Event resolved
                        _game.Company.ActiveEvent = null;
                        _eventChoiceIndex = 0;

                        // Optional: return to Overview after resolving
                        // _game.ChangeScreen(new OverviewScreen(_game, _font));
                    }
                }
            }
        }

        // Escape / Back
        if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
        {
            _game.ChangeScreen(new OverviewScreen(_game, _fonts));
        }

        // Game Menu
        if (IsPressed(kb, Keys.M))
        {
            _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
        }

        _prevKeyboard = kb;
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
            0 => _game.Company.CanNavigate,
            1 => _game.Company.CanTransmit,
            2 => _game.Company.HasActiveEvent,
            3 => _game.Company.CanNavigate,
            _ => false
        };
    }

    private bool IsPressed(KeyboardState current, Keys key)
        => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

    public void Draw(SpriteBatch spriteBatch)
    {
        var viewport = _game.GraphicsDevice.Viewport;
        int width = viewport.Width;
        int height = viewport.Height;

        // Top bar
        spriteBatch.DrawString(_fonts[0], "Game Menu (M)", new Vector2(40, 25), Color.Gray);
        spriteBatch.DrawString(_fonts[0], "BRIDGE", new Vector2(width / 2 - 50, 25), Color.White);

        // ===== Left – Tabs =====
        int leftX = 50;
        int tabY = 90;

        spriteBatch.DrawString(_fonts[0], "Bridge Stations", new Vector2(leftX, tabY - 35), Color.CornflowerBlue);

        for (int i = 0; i < _tabs.Length; i++)
        {
            bool unlocked = IsTabUnlocked(i);
            bool selected = (i == _selectedTab);
            bool focused = (_focusArea == 0 && selected);

            Color color;
            if (!unlocked)
            color = Color.DarkGray;
            else if (focused)
            color = Color.Yellow;
            else if (selected)
            color = Color.White;
            else
            color = Color.Gray;

            string prefix = focused ? "> " : (selected ? "* " : " ");
            string label = unlocked ? _tabs[i] : _tabs[i] + " (Locked)";

            spriteBatch.DrawString(_fonts[1], prefix + label, new Vector2(leftX, tabY + i * 36), color);
        }

        // ===== Right – Content =====
        int rightX = 420;
        int contentY = 90;

        spriteBatch.DrawString(_fonts[0], _tabs[_selectedTab], new Vector2(rightX, contentY - 35), Color.CornflowerBlue);

        if (!IsTabUnlocked(_selectedTab))
        {
            spriteBatch.DrawString(_fonts[1], "This station is currently offline.", new Vector2(rightX, contentY), Color.Gray);
        }
        else
        {
            switch (_selectedTab)
            {
                case 0: // Navigation
                spriteBatch.DrawString(_fonts[1], "Navigation systems online.", new Vector2(rightX, contentY), Color.LightGray);
                spriteBatch.DrawString(_fonts[1], "(Full navigation interface coming later)", new Vector2(rightX, contentY + 40), Color.Gray);
                break;

                case 1: // Communications
                DrawCommunications(spriteBatch, rightX, contentY);
                break;

                case 2: // Events
                {
                    var ev = _game.Company.ActiveEvent;

                    if (ev == null)
                    {
                        spriteBatch.DrawString(_fonts[1], "No active events.", new Vector2(rightX, contentY), Color.Gray);
                        break;
                    }

                    int y = contentY;

                    // Title
                    spriteBatch.DrawString(_fonts[0], ev.Title ?? "Event", new Vector2(rightX, y), Color.CornflowerBlue);
                    y += 45;

                    // Description
                    spriteBatch.DrawString(_fonts[1], ev.Description ?? "", new Vector2(rightX, y), Color.LightGray, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
                    y += 110;

                    // Choices
                    spriteBatch.DrawString(_fonts[1], "Options:", new Vector2(rightX, y), Color.White);
                    y += 40;

                    if (ev.Choices == null || ev.Choices.Count == 0)
                    {
                        spriteBatch.DrawString(_fonts[1], "(No choices)", new Vector2(rightX, y), Color.Gray);
                        break;
                    }

                    for (int i = 0; i < ev.Choices.Count; i++)
                    {
                        var choice = ev.Choices[i];
                        bool enabled = choice.IsEnabled(_game.Company);
                        bool selected = (_focusArea == 1 && i == _eventChoiceIndex);

                        Color color;
                        if (!enabled)
                            color = Color.DarkGray;
                        else if (selected)
                            color = Color.Yellow;
                        else
                            color = Color.LightGray;

                        string prefix = (selected && enabled) ? "> " : "  ";
                        string label = prefix + (choice.Text ?? "Option");

                        if (!enabled)
                            label += "  (Unavailable)";

                        spriteBatch.DrawString(_fonts[1], label, new Vector2(rightX + 20, y), color);
                        y += 36;
                    }

                    break;
                }

                case 3: // Trade
                spriteBatch.DrawString(_fonts[1], "Trade systems offline.", new Vector2(rightX, contentY), Color.LightGray);
                break;
            }
        }

        // Bottom hint
        spriteBatch.DrawString(_fonts[1], "U/D Navigate | Tab = Switch panel | Enter = Open Channel | Esc = Overview | M = Game Menu",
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

                Color color = selected ? Color.Yellow : Color.LightGray;
                string prefix = selected ? "> " : " ";

                // Wrap long messages simply
                string text = prefix + msg.Text;
                sb.DrawString(_fonts[1], text, new Vector2(x, y), color, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);

                y += 34;

                if (msg.HasOpenChannel)
                {
                    string button = selected ? "[ Open Channel ]" : " Open Channel ";
                    Color btnColor = selected ? Color.LightGreen : Color.DarkGreen;
                    sb.DrawString(_fonts[1], button, new Vector2(x + 30, y), btnColor, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
                    y += 30;
                }

                y += 8;
            }
        }
    }

    // Simple helper class for messages
    public class CommMessage
    {
        public string Text { get; set; }
        public bool HasOpenChannel { get; set; }
    }
}