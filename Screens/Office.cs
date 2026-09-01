using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace SpaceMercsVibed
{
    public class OfficeScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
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
        private int _financialFocus = 0; // 0 = nothing special, 1 = Pay the Bills button

        // Helper to calculate totals
        private int GetTotalPilotSalary()
        {
            int total = 0;
            foreach (var pilot in _game.Company.Pilots)
            total += pilot.Salary;
            return total;
        }

        private int GetTotalShipUpkeep()
        {
            int total = 0;
            foreach (var ship in _game.Company.Ships)
                total += ship.Upkeep;
            return total;
        }

        private int GetTotalMonthlyCost()
        {
            return GetTotalPilotSalary() + GetTotalShipUpkeep() + _game.Company.MothershipUpkeep;
        }

        private KeyboardState _prevKeyboard;

        public OfficeScreen(SpaceMercsGame game, SpriteFont[] fonts)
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

            // ----- Exit / Menu handling -----
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
            {
                if (!_game.Company.BillsDue)
                {
                    _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                    return;
                }
                // else: ignore – player must pay first
            }

            if (IsPressed(kb, Keys.M))
            {
                if (!_game.Company.BillsDue)
                {
                    _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
                    return;
                }
                // else: ignore Game Menu while bills are unpaid - can't save game
            }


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
                    if (_selectedTab == 0) // Financial Report
                    {
                        // Only one interactive control right now
                        if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W) ||
                        IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                        {
                            _financialFocus = 1; // focus the Pay button
                        }

                        if ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _financialFocus == 1)
                        {
                            if (_game.Company.BillsDue)
                            {
                                int cost = GetTotalMonthlyCost();
                                if(!_game.Company.PayBill(cost))
                                {
                                    // couldn't pay the bills - game over.
                                     _game.ChangeScreen(new GameOverScreen(_game, _fonts));
                                } else
                                {
                                    _game.Company.BillsDue = false;
                                }
                            }
                        }
                    } 
                    else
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
            if(!_game.Company.BillsDue) spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25), Color.Gray);
            spriteBatch.DrawString(_fonts[0], "OFFICE", new Vector2(width / 2 - 50, 25), Color.White);

            // Near the top of Draw(), after the title
            if (_game.Company.BillsDue)
            {
                spriteBatch.DrawString(_fonts[1], "MONTHLY BILLS ARE DUE!",
                    new Vector2(80, 55), Color.OrangeRed, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);
            }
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

                    int totalSalary = GetTotalPilotSalary();
                    int totalShipUpkeep = GetTotalShipUpkeep();
                    int mothershipUpkeep = _game.Company.MothershipUpkeep;
                    int totalCost = totalSalary + totalShipUpkeep + mothershipUpkeep;
                    int credits = _game.Company.Credits;

                    bool canAfford = credits >= totalCost;
                    bool billsDue = _game.Company.BillsDue;

                    int y = contentY;

                    // Header
                    spriteBatch.DrawString(_fonts[0], "Monthly Financial Summary", new Vector2(rightX, y), Color.White);
                    y += 45;

                    // Credits
                    Color creditsColor = canAfford ? Color.LightGreen : Color.OrangeRed;
                    spriteBatch.DrawString(_fonts[1], "Company Credits:", new Vector2(rightX, y), Color.Gray);
                    spriteBatch.DrawString(_fonts[1], credits.ToString("N0"), new Vector2(rightX + 280, y), creditsColor);
                    y += 40;

                    // Breakdown
                    spriteBatch.DrawString(_fonts[1], "Pilot Salaries:", new Vector2(rightX, y), Color.Gray);
                    spriteBatch.DrawString(_fonts[1], totalSalary.ToString("N0"), new Vector2(rightX + 280, y), Color.LightGray);
                    y += 32;

                    spriteBatch.DrawString(_fonts[1], "Ship Upkeep:", new Vector2(rightX, y), Color.Gray);
                    spriteBatch.DrawString(_fonts[1], totalShipUpkeep.ToString("N0"), new Vector2(rightX + 280, y), Color.LightGray);
                    y += 32;

                    spriteBatch.DrawString(_fonts[1], "Mothership Upkeep:", new Vector2(rightX, y), Color.Gray);
                    spriteBatch.DrawString(_fonts[1], mothershipUpkeep.ToString("N0"), new Vector2(rightX + 280, y), Color.LightGray);
                    y += 40;

                    // Total
                    spriteBatch.DrawString(_fonts[1], "Total Monthly Cost:", new Vector2(rightX, y), Color.White);
                    spriteBatch.DrawString(_fonts[1], totalCost.ToString("N0"), new Vector2(rightX + 280, y),
                    canAfford ? Color.LightGray : Color.OrangeRed);
                    y += 50;

                    // Status line
                    if (billsDue)
                    {
                        string status = canAfford
                        ? "Bills are due. You can pay them now."
                        : "Bills are due: insufficient funds!";
                        Color statusColor = canAfford ? Color.Yellow : Color.OrangeRed;
                        spriteBatch.DrawString(_fonts[0], status, new Vector2(rightX, y), statusColor);
                    }
                    else
                    {
                        spriteBatch.DrawString(_fonts[0], "No bills currently due.", new Vector2(rightX, y), Color.DarkGray);
                    }
                    y += 50;

                    // Pay the Bills button
                    bool buttonFocused = (_focusArea == 1 && _financialFocus == 1);
                    bool buttonEnabled = billsDue;

                    Color buttonColor;
                    if (!buttonEnabled)
                    buttonColor = Color.DarkGray ;
                    else if (buttonFocused)
                    buttonColor = Color.Yellow;
                    else
                    buttonColor = Color.LightGreen;

                    string buttonText = buttonFocused ? "> Pay the Bills <" : " Pay the Bills ";
                    spriteBatch.DrawString(_fonts[1], buttonText, new Vector2(rightX, y), buttonColor);

                    if (!buttonEnabled)
                    {
                        spriteBatch.DrawString(_fonts[1], "(Available when bills are due)", new Vector2(rightX, y + 32), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
                    }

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
            string hint = _game.Company.BillsDue
                ? "U/D Navigate   |   Tab = Switch panel   |   Enter = Activate   | Pay Bills to Continue! "
                : "U/D Navigate   |   Tab = Switch panel   |   Enter = Activate   |   Esc = Overview   |   M = Game Menu";

            spriteBatch.DrawString(_fonts[1], hint,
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