using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace SpaceMercsVibed
{
    public class OfficeScreen : IScreen
    {
        private readonly Game1 _game;
        private readonly SpriteFont[] _fonts;

        // Tabs
        private readonly string[] _tabs = { "Financial Report", "Spending", "Faction Standing", "Customization" };
        private int _selectedTab = 0;

        // Focus: 0 = Tab list, 1 = Content area / buttons
        private int _focusArea = 0;

        // Customization editing
        private string _editCommanderName;
        private string _editMothershipName;
        private int _customFocus = 0; // 0 = Commander field, 1 = Mothership field, 2 = Save, 3 = Revert

        private KeyboardState _prevKeyboard;

        public OfficeScreen(Game1 game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();

            // Load current values for editing
            _editCommanderName = _game.Company.CommanderName;
            _editMothershipName = _game.Company.MothershipName;
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();

            // Switch focus area with Tab
            if (IsPressed(kb, Keys.Tab))
            {
                _focusArea = 1 - _focusArea; // toggle 0 ↔ 1
            }

            if (_focusArea == 0)
            {
                // Navigate tabs
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _selectedTab = Math.Max(0, _selectedTab - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _selectedTab = Math.Min(_tabs.Length - 1, _selectedTab + 1);
            }
            else // focusArea == 1 (content)
            {
                if (_selectedTab == 3) // Customization tab
                {
                    // Navigate fields/buttons
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                        _customFocus = Math.Max(0, _customFocus - 1);

                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                        _customFocus = Math.Min(3, _customFocus + 1);

                    // Text input
                    if (_customFocus == 0)
                        HandleTextInput(kb, ref _editCommanderName);
                    else if (_customFocus == 1)
                        HandleTextInput(kb, ref _editMothershipName);

                    // Buttons
                    if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                    {
                        if (_customFocus == 2) // Save
                        {
                            _game.Company.CommanderName = _editCommanderName;
                            _game.Company.MothershipName = _editMothershipName;
                        }
                        else if (_customFocus == 3) // Revert
                        {
                            _editCommanderName = _game.Company.CommanderName;
                            _editMothershipName = _game.Company.MothershipName;
                        }
                    }
                }
            }

            // Escape / Back → Overview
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

        private void HandleTextInput(KeyboardState kb, ref string target)
        {
            foreach (Keys key in Enum.GetValues(typeof(Keys)))
            {
                if (IsPressed(kb, key))
                {
                    char? c = KeyToChar(key, kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift));
                    if (c.HasValue && target.Length < 24)
                        target += c.Value;
                }
            }

            if (IsPressed(kb, Keys.Back) && target.Length > 0)
                target = target.Substring(0, target.Length - 1);
        }

        private char? KeyToChar(Keys key, bool shift)
        {
            if (key >= Keys.A && key <= Keys.Z)
            {
                char c = (char)('a' + (key - Keys.A));
                return shift ? char.ToUpper(c) : c;
            }
            if (key >= Keys.D0 && key <= Keys.D9)
                return (char)('0' + (key - Keys.D0));
            if (key == Keys.Space) return ' ';
            if (key == Keys.OemMinus) return shift ? '_' : '-';
            return null;
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            // ===== Top Bar =====
            spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25), Color.Gray);
            spriteBatch.DrawString(_fonts[0], "OFFICE", new Vector2(width / 2 - 50, 25), Color.White);

            // ===== Left side – Tabs =====
            int leftX = 50;
            int tabStartY = 90;

            spriteBatch.DrawString(_fonts[0], "Office Sections", new Vector2(leftX, tabStartY - 35), Color.CornflowerBlue);

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool selected = (i == _selectedTab);
                bool focused = (_focusArea == 0 && selected);

                Color color = focused ? Color.Yellow :
                              selected ? Color.White : Color.Gray;

                string prefix = focused ? "> " : (selected ? "* " : "  ");
                spriteBatch.DrawString(_fonts[1], prefix + _tabs[i],
                    new Vector2(leftX, tabStartY + i * 36), color);
            }

            // ===== Right side – Content =====
            int rightX = 380;
            int contentY = 90;

            spriteBatch.DrawString(_fonts[1], _tabs[_selectedTab], new Vector2(rightX, contentY - 35), Color.CornflowerBlue);

            switch (_selectedTab)
            {
                case 0: // Financial Report
                    DrawSampleText(spriteBatch, rightX, contentY,
                        "Financial Report (Sample)",
                        "Current Credits: 152,400",
                        "Monthly Income: +18,750",
                        "Monthly Expenses: -12,300",
                        "Net Change: +6,450",
                        "",
                        "This is placeholder data.");
                    break;

                case 1: // Spending
                    DrawSampleText(spriteBatch, rightX, contentY,
                        "Spending Overview (Sample)",
                        "Personnel: 4,200",
                        "Maintenance: 3,800",
                        "Supplies: 2,150",
                        "Other: 1,150",
                        "",
                        "Detailed spending controls will go here later.");
                    break;

                case 2: // Faction Standing
                    DrawSampleText(spriteBatch, rightX, contentY,
                        "Faction Standing (Sample)",
                        "Freelancer  : Neutral",
                        "Cardonan   : +12 (Friendly)",
                        "Brigand    : -25 (Hostile)",
                        "",
                        "More factions and reputation details coming soon.");
                    break;

                case 3: // Customization
                    DrawCustomization(spriteBatch, rightX, contentY);
                    break;
            }

            // ===== Bottom hint =====
            spriteBatch.DrawString(_fonts[1], "U/D Navigate   |   Tab = Switch panel   |   Enter = Activate   |   Esc = Overview   |   M = Game Menu",
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
        }

        private void DrawSampleText(SpriteBatch sb, int x, int y, params string[] lines)
        {
            foreach (var line in lines)
            {
                sb.DrawString(_fonts[1], line, new Vector2(x, y), Color.LightGray);
                y += 32;
            }
        }

        private void DrawCustomization(SpriteBatch sb, int x, int y)
        {
            // Commander Name
            bool cmdFocused = (_focusArea == 1 && _customFocus == 0);
            sb.DrawString(_fonts[1], "Commander Name:", new Vector2(x, y), Color.Gray);
            DrawTextBox(sb, _editCommanderName, x + 220, y, cmdFocused);
            y += 50;

            // Mothership Name
            bool shipFocused = (_focusArea == 1 && _customFocus == 1);
            sb.DrawString(_fonts[1], "Mothership Name:", new Vector2(x, y), Color.Gray);
            DrawTextBox(sb, _editMothershipName, x + 220, y, shipFocused);
            y += 70;

            // Save / Revert buttons
            bool saveFocused = (_focusArea == 1 && _customFocus == 2);
            bool revertFocused = (_focusArea == 1 && _customFocus == 3);

            string saveText = saveFocused ? "> Save <" : "  Save  ";
            string revertText = revertFocused ? "> Revert <" : "  Revert  ";

            sb.DrawString(_fonts[1], saveText, new Vector2(x, y), saveFocused ? Color.Yellow : Color.LightGreen);
            sb.DrawString(_fonts[1], revertText, new Vector2(x + 160, y), revertFocused ? Color.Yellow : Color.LightGray);
        }

        private void DrawTextBox(SpriteBatch sb, string text, float x, float y, bool focused)
        {
            string display = focused ? text + "_" : text;
            Color color = focused ? Color.Yellow : Color.White;
            sb.DrawString(_fonts[1], "[" + display.PadRight(20) + "]", new Vector2(x, y), color);
        }
    }
}