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
        private Texture2D _office;
        private Texture2D _pixel;

        private const int ContentY = 90;

        public OfficeScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            try
            {
                _office = _game.Content.Load<Texture2D>("Office");
            }
            catch (Exception)
            {
                _office = null;
            }
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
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

        public void Unload()
        {
            _pixel?.Dispose();
            _pixel = null;
        }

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
                _hover = _buttons[hit];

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

        private void ActivatePointer(HitButton button)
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
                    _focusArea = 1;
                    _selectedTab = 3;
                    _customFocus = 2;
                    SaveCustomization();
                    break;
                case HitKind.Revert:
                    _focusArea = 1;
                    _selectedTab = 3;
                    _customFocus = 3;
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
            int shift = DividedLayout.LeftShift(_fonts[0]);
            int contentX = DividedLayout.RightContentX(_game.GraphicsDevice.Viewport.Width);
            if (!_game.Company.BillsDue)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.Measure(_fonts[1], "Game Menu (M)", 40, 25 + shift),
                    Kind = HitKind.Menu
                });
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                Vector2 size = _fonts[1].MeasureString("> " + _tabs[i]);
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(50, 90 + shift + i * 36, size.X, size.Y),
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
                    Area = UiPointer.MakeRect(contentX, FinancialButtonY(ContentY), w, h),
                    Kind = HitKind.Pay
                });
            }
            else if (_selectedTab == 3)
            {
                Rectangle box = UiPointer.Measure(_fonts[1], "[" + new string('M', 20) + "]", 0, 0);
                float boxWidth = Math.Min(box.Width, 280);
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(contentX + 220, ContentY, boxWidth, box.Height),
                    Kind = HitKind.Commander
                });
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(contentX + 220, ContentY + 50, boxWidth, box.Height),
                    Kind = HitKind.Mothership
                });
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MeasureStable(_fonts[1], "> Save <", "  Save  ", contentX, ContentY + 120),
                    Kind = HitKind.Save
                });
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MeasureStable(_fonts[1], "> Revert <", "  Revert  ", contentX + 160, ContentY + 120),
                    Kind = HitKind.Revert
                });
            }
        }

        private void DrawOffice(SpriteBatch spriteBatch, int width, int height)
        {
            if (_office == null || _office.Width < 1 || _office.Height < 1)
                return;
            int split = DividedLayout.Split(width);
            var panel = new Rectangle(split, 0, width - split, height);
            float scale = Math.Max(panel.Width / (float)_office.Width, panel.Height / (float)_office.Height);
            float destW = _office.Width * scale;
            float destH = _office.Height * scale;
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
            if (srcX + srcW > _office.Width)
                srcW = _office.Width - srcX;
            if (srcY + srcH > _office.Height)
                srcH = _office.Height - srcY;
            if (srcW < 1f || srcH < 1f)
                return;
            var source = new Rectangle(
                (int)Math.Round(srcX),
                (int)Math.Round(srcY),
                Math.Max(1, (int)Math.Round(srcW)),
                Math.Max(1, (int)Math.Round(srcH)));
            if (source.Right > _office.Width)
                source.Width = _office.Width - source.X;
            if (source.Bottom > _office.Height)
                source.Height = _office.Height - source.Y;
            if (source.Width < 1 || source.Height < 1)
                return;
            spriteBatch.Draw(_office, panel, source, Color.White);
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
            DrawOffice(spriteBatch, width, height);

            // ===== Top Bar =====
            int shift = DividedLayout.LeftShift(_fonts[0]);
            DividedLayout.DrawTitle(spriteBatch, _fonts[0], "OFFICE", width);
            if (!_game.Company.BillsDue)
            {
                bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
                spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25 + shift), menuHot ? Color.Yellow : Color.Gray);
            }

            if (_game.Company.BillsDue)
            {
                spriteBatch.DrawString(_fonts[1], "MONTHLY BILLS ARE DUE!",
                    new Vector2(80, 55 + shift), Color.OrangeRed, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);
            }
            // ===== Left side – Tabs =====
            int leftX = 50;
            int tabStartY = 90 + shift;

            spriteBatch.DrawString(_fonts[0], "Office Sections", new Vector2(leftX, tabStartY - 35), Color.CornflowerBlue);

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool selected = (i == _selectedTab);
                bool focused = (_focusArea == 0 && selected);
                bool hovered = _hasHover && _hover.Kind == HitKind.Tab && _hover.Index == i;

                Color color = (hovered || focused) ? Color.Yellow :
                              selected ? Color.White : Color.Gray;

                string prefix = focused ? "> " : (selected ? "* " : "  ");
                spriteBatch.DrawString(_fonts[1], prefix + _tabs[i],
                    new Vector2(leftX, tabStartY + i * 36), color);
            }

            // ===== Right side – Content =====
            int rightX = DividedLayout.RightContentX(width);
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
                    var viewportPlate = _game.GraphicsDevice.Viewport;
                    DrawPlate(spriteBatch, FinancialBounds(rightX, contentY, credits, totalSalary, totalShipUpkeep, mothershipUpkeep, totalCost, billsDue), viewportPlate.Width, viewportPlate.Height);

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
                    bool buttonLit = buttonFocused || (_hasHover && _hover.Kind == HitKind.Pay);
                    bool buttonEnabled = billsDue;
                    bool bankruptcyProjected = _game.Company.BankruptcyProjected;
                    string buttonText = PayButtonText(buttonEnabled, buttonLit, buttonFocused, bankruptcyProjected);

                    Color buttonColor;
                    if (!buttonEnabled)
                        buttonColor = Color.DarkGray;
                    else if (bankruptcyProjected && buttonLit)
                        buttonColor = Color.DarkRed;
                    else if (buttonLit)
                        buttonColor = Color.Yellow;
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
            var viewport = _game.GraphicsDevice.Viewport;
            DrawPlate(sb, SampleBounds(x, y, lines), viewport.Width, viewport.Height);
            foreach (var line in lines)
            {
                sb.DrawString(_fonts[1], line, new Vector2(x, y), Color.LightGray);
                y += 32;
            }
        }

        private void DrawCustomization(SpriteBatch sb, int x, int y)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            DrawPlate(sb, CustomizationBounds(x, y), viewport.Width, viewport.Height);

            // Commander Name
            bool cmdFocused = (_focusArea == 1 && _customFocus == 0);
            bool cmdLit = cmdFocused || (_hasHover && _hover.Kind == HitKind.Commander);
            sb.DrawString(_fonts[1], "Commander Name:", new Vector2(x, y), Color.Gray);
            DrawTextBox(sb, _editCommanderName, x + 220, y, cmdLit, cmdFocused);
            y += 50;

            // Mothership Name
            bool shipFocused = (_focusArea == 1 && _customFocus == 1);
            bool shipLit = shipFocused || (_hasHover && _hover.Kind == HitKind.Mothership);
            sb.DrawString(_fonts[1], "Mothership Name:", new Vector2(x, y), Color.Gray);
            DrawTextBox(sb, _editMothershipName, x + 220, y, shipLit, shipFocused);
            y += 70;

            // Save / Revert buttons
            bool saveFocused = (_focusArea == 1 && _customFocus == 2);
            bool revertFocused = (_focusArea == 1 && _customFocus == 3);
            bool saveLit = saveFocused || (_hasHover && _hover.Kind == HitKind.Save);
            bool revertLit = revertFocused || (_hasHover && _hover.Kind == HitKind.Revert);

            string saveText = saveFocused ? "> Save <" : "  Save  ";
            string revertText = revertFocused ? "> Revert <" : "  Revert  ";

            sb.DrawString(_fonts[1], saveText, new Vector2(x, y), saveLit ? Color.Yellow : Color.LightGreen);
            sb.DrawString(_fonts[1], revertText, new Vector2(x + 160, y), revertLit ? Color.Yellow : Color.LightGray);
        }

        private void DrawTextBox(SpriteBatch sb, string text, float x, float y, bool lit, bool focused)
        {
            Color color = lit ? Color.Yellow : Color.White;
            sb.DrawString(_fonts[1], TextBoxLabel(text, focused), new Vector2(x, y), color);
        }

        private Rectangle FinancialBounds(int rightX, int contentY, int credits, int totalSalary, int totalShipUpkeep, int mothershipUpkeep, int totalCost, bool billsDue)
        {
            bool canAfford = credits >= totalCost;
            int y = contentY;
            Rectangle bounds = MeasureText(_fonts[0], "Monthly Financial Summary", rightX, y);
            y += 45;
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Company Credits:", rightX, y));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], credits.ToString("N0"), rightX + 280, y));
            y += 40;
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Pilot Salaries:", rightX, y));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], totalSalary.ToString("N0"), rightX + 280, y));
            y += 32;
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Ship Upkeep:", rightX, y));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], totalShipUpkeep.ToString("N0"), rightX + 280, y));
            y += 32;
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Mothership Upkeep:", rightX, y));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], mothershipUpkeep.ToString("N0"), rightX + 280, y));
            y += 40;
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Total Monthly Cost:", rightX, y));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], totalCost.ToString("N0"), rightX + 280, y));
            y += 50;
            string status = billsDue
                ? (canAfford ? "Bills are due. You can pay them now." : "Bills are due: insufficient funds!")
                : "No bills currently due.";
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[0], status, rightX, y));

            int buttonY = FinancialButtonY(contentY);
            bool buttonFocused = _focusArea == 1 && _financialFocus == 1;
            bool buttonLit = buttonFocused || (_hasHover && _hover.Kind == HitKind.Pay);
            bool bankruptcyProjected = _game.Company.BankruptcyProjected;
            string buttonText = PayButtonText(billsDue, buttonLit, buttonFocused, bankruptcyProjected);
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], buttonText, rightX, buttonY));
            if (!billsDue)
                bounds = Rectangle.Union(bounds, MeasureScaled(_fonts[1], "(Available when bills are due)", rightX, buttonY + 32, 0.8f));
            return bounds;
        }

        private Rectangle SampleBounds(int x, int y, string[] lines)
        {
            Rectangle bounds = default;
            bool any = false;
            foreach (string line in lines)
            {
                if (!string.IsNullOrEmpty(line))
                {
                    bounds = any ? Rectangle.Union(bounds, MeasureText(_fonts[1], line, x, y)) : MeasureText(_fonts[1], line, x, y);
                    any = true;
                }
                y += 32;
            }
            return bounds;
        }

        private Rectangle CustomizationBounds(int x, int y)
        {
            bool cmdFocused = _focusArea == 1 && _customFocus == 0;
            bool shipFocused = _focusArea == 1 && _customFocus == 1;
            bool saveFocused = _focusArea == 1 && _customFocus == 2;
            bool revertFocused = _focusArea == 1 && _customFocus == 3;
            Rectangle bounds = MeasureText(_fonts[1], "Commander Name:", x, y);
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], TextBoxLabel(_editCommanderName, cmdFocused), x + 220, y));
            y += 50;
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Mothership Name:", x, y));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], TextBoxLabel(_editMothershipName, shipFocused), x + 220, y));
            y += 70;
            string saveText = saveFocused ? "> Save <" : "  Save  ";
            string revertText = revertFocused ? "> Revert <" : "  Revert  ";
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], saveText, x, y));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], revertText, x + 160, y));
            return bounds;
        }

        private static string PayButtonText(bool enabled, bool lit, bool focused, bool bankruptcyProjected)
        {
            if (enabled && lit && focused)
                return bankruptcyProjected ? "> Bankrupt (end run) <" : "> Authorize Payment <";
            return bankruptcyProjected ? "  Bankrupt (end run)  " : "  Authorize Payment  ";
        }

        private static string TextBoxLabel(string text, bool focused)
        {
            string display = text ?? "";
            if (focused)
                display += "_";
            return "[" + display.PadRight(20) + "]";
        }

        private void DrawPlate(SpriteBatch spriteBatch, Rectangle bounds, int width, int height)
        {
            if (_pixel == null || _fonts[1] == null || bounds.Width < 1 || bounds.Height < 1)
                return;
            int contentTop = bounds.Y;
            bounds.Inflate(14, 10);
            int minX = DividedLayout.Split(width) + 8;
            if (bounds.X < minX)
            {
                bounds.Width -= minX - bounds.X;
                bounds.X = minX;
            }
            int maxRight = width - 8;
            if (bounds.Right > maxRight)
                bounds.Width = maxRight - bounds.X;
            float titleBottom = (ContentY - 35) + _fonts[1].MeasureString("Ay").Y;
            int belowTitle = (int)Math.Ceiling(titleBottom) + 2;
            int topLimit = Math.Min(contentTop, belowTitle);
            if (bounds.Y < topLimit)
            {
                bounds.Height -= topLimit - bounds.Y;
                bounds.Y = topLimit;
            }
            if (bounds.Bottom > height)
                bounds.Height = height - bounds.Y;
            if (bounds.Width < 1 || bounds.Height < 1)
                return;
            spriteBatch.Draw(_pixel, bounds, Color.Black * 0.75f);
            DrawRect(spriteBatch, bounds, new Color(64, 68, 76));
        }

        private Rectangle MeasureText(SpriteFont font, string text, float x, float y)
        {
            return MeasureScaled(font, text, x, y, 1f);
        }

        private static Rectangle MeasureScaled(SpriteFont font, string text, float x, float y, float scale)
        {
            Vector2 size = font.MeasureString(string.IsNullOrEmpty(text) ? " " : text) * scale;
            return new Rectangle((int)x, (int)y, Math.Max(1, (int)Math.Ceiling(size.X)), Math.Max(1, (int)Math.Ceiling(size.Y)));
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