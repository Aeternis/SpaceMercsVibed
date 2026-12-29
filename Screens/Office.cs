using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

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

        private enum HitKind { Menu, Tab, Pay, Commander, Mothership, Save, Revert }

        private struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        // Customization editing
        private string _editCommanderName;
        private string _editMothershipName;
        private int _customFocus = 0; // 0 = Commander field, 1 = Mothership field, 2 = Save, 3 = Revert
        private int _financialFocus = 0; // 0 = nothing special, 1 = Pay the Bills button

        private readonly List<HitButton> _buttons = new();
        private bool _hasHover;
        private HitButton _hover;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;

        private const int ContentX = 380;
        private const int ContentY = 90;

        public OfficeScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();

            // Load current values for editing
            _editCommanderName = _game.Company.CommanderName;
            _editMothershipName = _game.Company.MothershipName;
            if(_game.Company.BillsDue)
            {
                // start selecting the content area, selecting "Authorize Payment"
                _focusArea = 1;
                _financialFocus = 1;
            }
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();

            if ((IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back)) && !_game.Company.BillsDue)
            {
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                return;
            }

            if (IsPressed(kb, Keys.M) && !_game.Company.BillsDue)
            {
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
                return;
            }

            if (IsPressed(kb, Keys.Tab))
                _focusArea = 1 - _focusArea;

            if (_focusArea == 0)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _selectedTab = Math.Max(0, _selectedTab - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _selectedTab = Math.Min(_tabs.Length - 1, _selectedTab + 1);
            }
            else if (_selectedTab == 0)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W) ||
                    IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _financialFocus = 1;
            }
            else if (_selectedTab == 3)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _customFocus = Math.Max(0, _customFocus - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _customFocus = Math.Min(3, _customFocus + 1);
            }

            LayoutButtons();
            int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
            _hasHover = hit >= 0;
            if (_hasHover)
            {
                _hover = _buttons[hit];
                PreviewHover(_hover);
            }

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            if (clicked && _hover.Kind == HitKind.Menu && !_game.Company.BillsDue)
            {
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
                return;
            }

            if (clicked)
                ActivatePointer(_hover);
            else if (_focusArea == 1 && _selectedTab == 0 &&
                     (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) &&
                     _financialFocus == 1)
            {
                if (PayBills())
                    return;
            }
            else if (_focusArea == 1 && _selectedTab == 3)
            {
                if (_customFocus == 0)
                    HandleTextInput(kb, ref _editCommanderName);
                else if (_customFocus == 1)
                    HandleTextInput(kb, ref _editMothershipName);

                if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                {
                    if (_customFocus == 2)
                        SaveCustomization();
                    else if (_customFocus == 3)
                        RevertCustomization();
                }
            }

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void PreviewHover(HitButton button)
        {
            switch (button.Kind)
            {
                case HitKind.Tab:
                    _focusArea = 0;
                    _selectedTab = button.Index;
                    break;
                case HitKind.Pay:
                    _focusArea = 1;
                    _selectedTab = 0;
                    _financialFocus = 1;
                    break;
                case HitKind.Commander:
                    _focusArea = 1;
                    _selectedTab = 3;
                    _customFocus = 0;
                    break;
                case HitKind.Mothership:
                    _focusArea = 1;
                    _selectedTab = 3;
                    _customFocus = 1;
                    break;
                case HitKind.Save:
                    _focusArea = 1;
                    _selectedTab = 3;
                    _customFocus = 2;
                    break;
                case HitKind.Revert:
                    _focusArea = 1;
                    _selectedTab = 3;
                    _customFocus = 3;
                    break;
            }
        }

        private void ActivatePointer(HitButton button)
        {
            switch (button.Kind)
            {
                case HitKind.Tab:
                    _focusArea = 0;
                    _selectedTab = button.Index;
                    break;
                case HitKind.Pay:
                    PayBills();
                    break;
                case HitKind.Commander:
                    _focusArea = 1;
                    _selectedTab = 3;
                    _customFocus = 0;
                    break;
                case HitKind.Mothership:
                    _focusArea = 1;
                    _selectedTab = 3;
                    _customFocus = 1;
                    break;
                case HitKind.Save:
                    SaveCustomization();
                    break;
                case HitKind.Revert:
                    RevertCustomization();
                    break;
            }
        }

        private bool PayBills()
        {
            if (!_game.Company.BillsDue)
                return false;

            int cost = _game.Company.GetTotalMonthlyCost();
            if (!_game.Company.PayBill(cost))
            {
                _game.ChangeScreen(new GameOverScreen(_game, _fonts));
                return true;
            }

            _game.Company.BillsDue = false;
            return false;
        }

        private void SaveCustomization()
        {
            _game.Company.CommanderName = _editCommanderName;
            _game.Company.MothershipName = _editMothershipName;
        }

        private void RevertCustomization()
        {
            _editCommanderName = _game.Company.CommanderName;
            _editMothershipName = _game.Company.MothershipName;
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            if (!_game.Company.BillsDue)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.Measure(_fonts[1], "Game Menu (M)", 40, 25),
                    Kind = HitKind.Menu
                });
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                Vector2 size = _fonts[1].MeasureString("> " + _tabs[i]);
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(50, 90 + i * 36, size.X, size.Y),
                    Kind = HitKind.Tab,
                    Index = i
                });
            }

            if (_selectedTab == 0)
            {
                float w = 0;
                float h = 0;
                string[] labels =
                {
                    "> Authorize Payment <",
                    "  Authorize Payment  ",
                    "> Bankrupt (end run) <",
                    "  Bankrupt (end run)  "
                };
                foreach (string label in labels)
                {
                    Vector2 size = _fonts[1].MeasureString(label);
                    w = Math.Max(w, size.X);
                    h = Math.Max(h, size.Y);
                }
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(ContentX, FinancialButtonY(ContentY), w, h),
                    Kind = HitKind.Pay
                });
            }
            else if (_selectedTab == 3)
            {
                Rectangle box = UiPointer.Measure(_fonts[1], "[" + new string('M', 20) + "]", 0, 0);
                float boxWidth = Math.Min(box.Width, 280);
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(ContentX + 220, ContentY, boxWidth, box.Height),
                    Kind = HitKind.Commander
                });
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(ContentX + 220, ContentY + 50, boxWidth, box.Height),
                    Kind = HitKind.Mothership
                });
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MeasureStable(_fonts[1], "> Save <", "  Save  ", ContentX, ContentY + 120),
                    Kind = HitKind.Save
                });
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MeasureStable(_fonts[1], "> Revert <", "  Revert  ", ContentX + 160, ContentY + 120),
                    Kind = HitKind.Revert
                });
            }
        }

        private static int FinancialButtonY(int contentY)
        {
            return contentY + 45 + 40 + 32 + 32 + 32 + 40 + 50 + 50;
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
            if (!_game.Company.BillsDue)
            {
                bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
                spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25), menuHot ? Color.Yellow : Color.Gray);
            }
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

                    int totalSalary =  _game.Company.GetTotalPilotSalary();
                    int totalShipUpkeep =  _game.Company.GetTotalShipUpkeep();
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
                    y = FinancialButtonY(contentY);

                    // Pay the Bills button
                    bool buttonFocused = _focusArea == 1 && _financialFocus == 1;
                    bool buttonEnabled = billsDue;
                    bool bankruptcyProjected = _game.Company.BankruptcyProjected;
                    string buttonText = "  Authorize Payment  ";

                    Color buttonColor;
                    if (bankruptcyProjected)
                    {
                        buttonText = "  Bankrupt (end run)  ";
                    }
                    if (!buttonEnabled) {
                        buttonColor = Color.DarkGray ;
                    } 
                    else if (buttonFocused && bankruptcyProjected)
                    {
                        buttonColor = Color.DarkRed;
                        buttonText = "> Bankrupt (end run) <";
                    }
                    else if (buttonFocused){
                        buttonColor = Color.Yellow;
                        buttonText = "> Authorize Payment <";
                    }
                    else
                        buttonColor = Color.LightGreen;


                    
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