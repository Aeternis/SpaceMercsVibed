using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace SpaceMercsVibed
{
    public class OverviewScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private int _selectedIndex = 2; // 0 = Game Menu, 1 = Advance Day, 2-9 = bottom buttons
        private int _hoveredIndex = -1;
        private bool _keysOwn = true;
        private float _barScale = 1f;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private Texture2D _pixel;
        private Texture2D _mothership;

        private readonly string[] _bottomButtons =
        {
            "Bridge",
            "Office",
            "Personnel",
            "Hangar",
            "Missions",
            "Command",
            "Fabricator",
            "Mothership"
        };
        private Rectangle[] _buttonAreas =
        {
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle()
        };

        public OverviewScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _previousKeyboard = Keyboard.GetState();
            _previousMouse = Mouse.GetState();
            _game.Stars.Load(_game.GraphicsDevice);
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            try
            {
                _mothership = _game.Content.Load<Texture2D>("BaseMothership");
            }
            catch (Exception)
            {
                _mothership = null;
            }
        }

        public void Unload()
        {
            _pixel?.Dispose();
            _pixel = null;
        }

        public void Update(GameTime gameTime)
        {
            _game.Stars.Update(gameTime);
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
            LayoutButtons();

            if (UiInput.Moved(mouse, _previousMouse))
            {
                int hover = HitTest(mouse.Position);
                _hoveredIndex = hover >= 0 && CanActivate(hover) ? hover : -1;
                if (_hoveredIndex >= 0)
                    _keysOwn = false;
            }

            if (UiInput.AllowArrows(mouse, _previousMouse, _hoveredIndex >= 0))
            {
                bool movedKeys = false;
                if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A))
                {
                    _selectedIndex = Math.Max(0, _selectedIndex - 1);
                    movedKeys = true;
                }
                if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D))
                {
                    _selectedIndex = Math.Min(9, _selectedIndex + 1);
                    movedKeys = true;
                }
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                {
                    if (_selectedIndex >= 2)
                        _selectedIndex = 0;
                    movedKeys = true;
                }
                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                {
                    if (_selectedIndex < 2)
                        _selectedIndex = 2;
                    movedKeys = true;
                }
                if (movedKeys)
                    ClaimKeys();
            }

            if (IsPressed(kb, Keys.Escape))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts));
            else if ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _keysOwn)
                SelectOption(_selectedIndex);
            else if (IsLeftMouseButtonPressed(mouse) && _hoveredIndex >= 0)
                SelectOption(_hoveredIndex);

            _previousKeyboard = kb;
            _previousMouse = mouse;
        }

        private void LayoutButtons()
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            _buttonAreas[0] = UiChrome.Measure(_fonts[1], "Menu", 40, DividedLayout.TitleY);
            Rectangle advance = UiChrome.Measure(_fonts[0], "Advance Day", 0, 18);
            advance.X = width - 16 - advance.Width;
            _buttonAreas[1] = advance;

            float gap = 18f;
            int count = _bottomButtons.Length;
            float textHeight = 0f;
            float total = 0f;
            float[] widths = new float[count];
            for (int i = 0; i < count; i++)
            {
                Rectangle sample = UiChrome.Measure(_fonts[0], _bottomButtons[i], 0, 0, 1f);
                widths[i] = sample.Width;
                textHeight = sample.Height;
                total += widths[i];
            }
            total += gap * (count - 1);
            float available = width - 48f;
            _barScale = total > available && total > 1f ? available / total : 1f;

            float row = total * _barScale;
            float x = (width - row) / 2f;
            float bottomY = height - 78;
            for (int i = 0; i < count; i++)
            {
                float w = widths[i] * _barScale;
                float h = Math.Max(1f, textHeight * _barScale);
                _buttonAreas[i + 2] = MakeRect(x, bottomY, w, h);
                x += w + gap * _barScale;
            }
        }

        private int HitTest(Point pos)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _buttonAreas.Length; i++)
            {
                Rectangle rect = _buttonAreas[i];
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

        // Grayed destinations ignore the click. Keyboard confirmation still goes through SelectOption.
        private bool CanActivate(int index)
        {
            if (index == 1)
                return !_game.Company.HasActiveCard && !_game.Company.HasActiveEvent;
            if (index == 6)
                return !_game.Company.IsOnMission;
            if (index == 7)
                return _game.Company.IsOnMission;
            return index >= 0;
        }

        private bool IsLeftMouseButtonPressed(MouseState current)
        {
            return current.LeftButton == ButtonState.Pressed &&
                   _previousMouse.LeftButton == ButtonState.Released;
        }

        private void SelectOption(int selectedIndex)
        {
            switch (selectedIndex)
            {
                case 0: // Game Menu
                    _game.ChangeScreen(new InGameMenuScreen(_game, _fonts));
                    break;

                case 1: // Advance Day
                    if (!_game.Company.HasActiveCard && !_game.Company.HasActiveEvent)
                        _game.Company.AdvanceDay(_game, _fonts);
                    break;
                case 2: // Bridge
                    _game.ChangeScreen(new BridgeScreen(_game, _fonts));
                    break;
                case 3: // Office
                    _game.ChangeScreen(new OfficeScreen(_game, _fonts));
                    break;
                case 4: // Personnel
                    _game.ChangeScreen(new ReadyRoomScreen(_game, _fonts));
                    break;
                case 5: // Hangar
                    _game.ChangeScreen(new HangarScreen(_game, _fonts));
                    break;
                case 6: // Missions
                    _game.ChangeScreen(new MissionsScreen(_game, _fonts));
                    break;
                case 7: // Command
                    if (_game.Company.ActiveMission != null)
                        _game.ChangeScreen(new OperationsScreen(_game, _fonts));
                    break;
                case 8: // Fabricator
                    _game.ChangeScreen(new FabricatorScreen(_game, _fonts));
                    break;
                case 9: // Mothership
                    _game.ChangeScreen(new MothershipScreen(_game, _fonts));
                    break;
            }
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();
            int width = _game.GraphicsDevice.Viewport.Width;
            int height = _game.GraphicsDevice.Viewport.Height;
            _game.Stars.Draw(spriteBatch);
            DrawMothership(spriteBatch, width, height);

            string dayText = _game.Company.CalendarLabel;
            string billText = _game.Company.BillsCountdownLabel();
            Vector2 daySize = _fonts[0].MeasureString(string.IsNullOrEmpty(dayText) ? " " : dayText);
            Vector2 billSize = _fonts[1].MeasureString(string.IsNullOrEmpty(billText) ? " " : billText);
            float right = _buttonAreas[1].X - 24;
            float dayX = right - daySize.X;
            float billX = right - billSize.X;
            float dateY = 25;
            float billY = dateY + daySize.Y - 4;
            float creditsY = _buttonAreas[1].Bottom + 8;
            float underBills = billY + _fonts[1].LineSpacing + 4;
            if (underBills > creditsY)
                creditsY = underBills;
            float clusterLeft = dayX < billX ? dayX : billX;
            string creditsText = "Credits: " + _game.Company.Credits.ToString("N0");
            string abandon = _game.Company.AbandonmentLabel();
            const float markW = 26f;
            const float markH = 24f;
            float abandonY = creditsY + _fonts[1].LineSpacing + 8;
            float abandonX = 0f;
            float markX = 0f;
            float noteY = creditsY + _fonts[1].LineSpacing + 4;
            if (!string.IsNullOrEmpty(abandon))
            {
                Vector2 abandonSize = _fonts[0].MeasureString(abandon);
                abandonX = right - abandonSize.X;
                markX = abandonX - 8f - markW;
                noteY = abandonY + abandonSize.Y + 4;
            }
            float noteX = clusterLeft;
            string note = null;
            if (_game.Company.HasActiveEvent)
                note = "EVENT ACTIVE";
            else if (_game.Company.HasActiveCard)
                note = "MISSION ACTIVE";

            Rectangle plate = DrawStatusPlate(spriteBatch, width, dayText, dayX, dateY, billText, billX, billY, creditsText, creditsY, note, noteX, noteY, abandon, abandonX, abandonY, markX, markW, markH);
            DrawWorkIndicators(spriteBatch, width, plate);
            DrawBottomBar(spriteBatch, width, height);

            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Menu", _buttonAreas[0], _hoveredIndex == 0, _keysOwn && _selectedIndex == 0);

            spriteBatch.DrawString(_fonts[0], dayText, new Vector2(dayX, dateY), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], billText, new Vector2(billX, billY), Color.Gray);

            UiChrome.Draw(spriteBatch, _pixel, _fonts[0], "Advance Day", _buttonAreas[1],
                _hoveredIndex == 1, _keysOwn && _selectedIndex == 1, CanActivate(1));

            int credits = _game.Company.Credits;
            float creditsWidth = _fonts[1].MeasureString(creditsText).X;
            float creditsX = plate.Width > 0
                ? plate.X + (plate.Width - creditsWidth) / 2f
                : clusterLeft;
            spriteBatch.DrawString(_fonts[1], creditsText,
                new Vector2(creditsX, creditsY), CreditsColor(credits, _game.Company.GetTotalMonthlyCost()));

            if (!string.IsNullOrEmpty(abandon))
            {
                DrawWarningTriangle(spriteBatch, markX, abandonY + 4f, markW, markH);
                spriteBatch.DrawString(_fonts[0], abandon, new Vector2(abandonX, abandonY), Color.Red);
            }

            if (note != null)
            {
                spriteBatch.DrawString(_fonts[1], note,
                    new Vector2(noteX, noteY), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }

            for (int i = 0; i < _bottomButtons.Length; i++)
            {
                bool isMissions = (i == 4);
                bool isOperations = (i == 5);

                bool enabled = true;
                if (isMissions && _game.Company.IsOnMission) enabled = false;
                if (isOperations && !_game.Company.IsOnMission) enabled = false;
                int index = i + 2;
                UiChrome.Draw(spriteBatch, _pixel, _fonts[0], _bottomButtons[i], _buttonAreas[index],
                    _hoveredIndex == index, _keysOwn && _selectedIndex == index, enabled, _barScale);
            }

            spriteBatch.DrawString(_fonts[1], "L/R Navigate   |   Enter Select   |   Esc = Game Menu",
                new Vector2(40, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
        }

        // Center of the hull, one third of the window width in from the left.
        private void DrawMothership(SpriteBatch spriteBatch, int width, int height)
        {
            if (_mothership == null || _mothership.Width < 1 || _mothership.Height < 1)
                return;
            var origin = new Vector2(_mothership.Width * 0.5f, _mothership.Height * 0.5f);
            var pos = new Vector2(width / 3f, height * 0.5f);
            spriteBatch.Draw(_mothership, pos, null, Color.White, 0f, origin, 1f, SpriteEffects.None, 0f);
        }

        private static Color CreditsColor(int credits, int bill)
        {
            long balance = credits;
            long due = bill;
            if (balance < due)
                return Color.Red;
            if (balance < due * 3)
                return Color.Orange;
            if (balance < due * 6)
                return Color.Yellow;
            return Color.LightGreen;
        }

        private void DrawWarningTriangle(SpriteBatch spriteBatch, float x, float y, float width, float height)
        {
            if (_pixel == null || width < 2f || height < 2f)
                return;
            int rows = (int)Math.Round(height);
            if (rows < 2)
                rows = 2;
            for (int i = 0; i < rows; i++)
            {
                float t = rows == 1 ? 1f : i / (float)(rows - 1);
                int lineW = Math.Max(1, (int)Math.Round(width * t));
                int lineX = (int)Math.Round(x + (width - lineW) / 2f);
                spriteBatch.Draw(_pixel, new Rectangle(lineX, (int)Math.Round(y) + i, lineW, 1), Color.Orange);
            }
            if (_fonts[1] == null)
                return;
            Vector2 glyph = _fonts[1].MeasureString("!");
            float scale = 0.85f;
            float gx = x + (width - glyph.X * scale) / 2f;
            float gy = y + height * 0.58f - glyph.Y * scale * 0.5f;
            spriteBatch.DrawString(_fonts[1], "!", new Vector2(gx, gy), Color.Black, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        private Rectangle DrawStatusPlate(SpriteBatch spriteBatch, int width, string dayText, float dayX, float dateY, string billText, float billX, float billY, string creditsText, float creditsY, string note, float noteX, float noteY, string abandon, float abandonX, float abandonY, float markX, float markW, float markH)
        {
            if (_pixel == null || _fonts[0] == null || _fonts[1] == null)
                return Rectangle.Empty;
            Rectangle bounds = _buttonAreas[1];
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[0], dayText, dayX, dateY, 1f));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], billText, billX, billY, 1f));
            if (!string.IsNullOrEmpty(note))
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], note, noteX, noteY, 0.8f));
            if (!string.IsNullOrEmpty(abandon))
            {
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[0], abandon, abandonX, abandonY, 1f));
                bounds = Rectangle.Union(bounds, new Rectangle((int)Math.Floor(markX), (int)Math.Floor(abandonY), (int)Math.Ceiling(markW), (int)Math.Ceiling(markH)));
            }
            Rectangle creditsMeasure = MeasureText(_fonts[1], creditsText, 0, creditsY, 1f);
            if (creditsMeasure.Width > bounds.Width)
            {
                int extra = creditsMeasure.Width - bounds.Width;
                bounds.X -= extra / 2;
                bounds.Width += extra;
            }
            bounds = Rectangle.Union(bounds, new Rectangle(bounds.X, creditsMeasure.Y, Math.Max(1, bounds.Width), creditsMeasure.Height));
            bounds.Inflate(14, 10);
            int maxRight = width - 8;
            if (bounds.Right > maxRight)
                bounds.Width = maxRight - bounds.X;
            if (bounds.Y < 8)
            {
                bounds.Height -= 8 - bounds.Y;
                bounds.Y = 8;
            }
            int minX = _buttonAreas[0].Right + 16;
            if (bounds.X < minX)
            {
                bounds.Width -= minX - bounds.X;
                bounds.X = minX;
            }
            if (bounds.Width < 1 || bounds.Height < 1)
                return Rectangle.Empty;
            spriteBatch.Draw(_pixel, bounds, Color.Black * 0.75f);
            DrawRect(spriteBatch, bounds, new Color(64, 68, 76));
            return bounds;
        }

        private void DrawWorkIndicators(SpriteBatch spriteBatch, int width, Rectangle plate)
        {
            if (_pixel == null || _fonts[1] == null)
                return;
            CompanyRecord company = _game.Company;
            if (company == null)
                return;
            var lines = new (string Label, string Status, Color Color)[]
            {
                WorkLine("Hangar", HangarWorkStatus(company)),
                WorkLine("Fabricator", FabricatorWorkStatus(company)),
                WorkLine("Maintenance", MaintenanceWorkStatus(company))
            };
            float lineH = _fonts[1].LineSpacing;
            float textW = 0f;
            for (int i = 0; i < lines.Length; i++)
            {
                float w = _fonts[1].MeasureString(lines[i].Label + lines[i].Status).X;
                if (w > textW)
                    textW = w;
            }
            const int padX = 14;
            const int padY = 10;
            int boxW = (int)Math.Ceiling(textW) + padX * 2;
            int boxH = (int)Math.Ceiling(lineH * lines.Length) + padY * 2;
            int right = plate.Width > 0 ? plate.Right : width - 8;
            int top = plate.Width > 0 ? plate.Bottom + 5 : 8;
            var box = new Rectangle(right - boxW, top, boxW, boxH);
            if (box.X < 8)
                box.X = 8;
            spriteBatch.Draw(_pixel, box, Color.Black * 0.75f);
            DrawRect(spriteBatch, box, new Color(64, 68, 76));
            float y = box.Y + padY;
            float x = box.X + padX;
            for (int i = 0; i < lines.Length; i++)
            {
                spriteBatch.DrawString(_fonts[1], lines[i].Label, new Vector2(x, y), Color.White);
                float statusX = x + _fonts[1].MeasureString(lines[i].Label).X;
                spriteBatch.DrawString(_fonts[1], lines[i].Status, new Vector2(statusX, y), lines[i].Color);
                y += lineH;
            }
        }

        private static (string Label, string Status, Color Color) WorkLine(string name, (string Status, Color Color) status)
        {
            return (name + ": ", status.Status, status.Color);
        }

        private static (string Status, Color Color) HangarWorkStatus(CompanyRecord company)
        {
            RepairOrder order = company.ActiveRepair;
            if (order != null)
                return (RepairWork.DayLabel(order.DaysRemaining < 0 ? 0 : order.DaysRemaining), Color.White);
            if (!company.CanRepairShip)
                return ("[BROKEN]", Color.Yellow);
            return ("[IDLE]", Color.Orange);
        }

        private static (string Status, Color Color) FabricatorWorkStatus(CompanyRecord company)
        {
            FabricationJob job = company.ActiveFabrication;
            if (job != null)
                return (RepairWork.DayLabel(job.DaysRemaining < 0 ? 0 : job.DaysRemaining), Color.White);
            if (!company.CanFabricate)
                return ("[BROKEN]", Color.Yellow);
            return ("[IDLE]", Color.Orange);
        }

        private static (string Status, Color Color) MaintenanceWorkStatus(CompanyRecord company)
        {
            MothershipInstallation work = MothershipInstallation.FindWork(company.Installations);
            if (work == null)
                return ("[IDLE]", Color.Orange);
            int days = work.EstimatedDays(company.MaintenanceEfficiency);
            if (days < 0)
                return ("--", Color.White);
            return (RepairWork.DayLabel(days), Color.White);
        }

        private void DrawBottomBar(SpriteBatch spriteBatch, int width, int height)
        {
            if (_pixel == null || width < 1)
                return;
            int top = height - 86;
            if (top < 0)
                top = 0;
            var bar = new Rectangle(0, top, width, height - top);
            spriteBatch.Draw(_pixel, bar, Color.Black * 0.75f);
            spriteBatch.Draw(_pixel, new Rectangle(0, top, width, 1), new Color(64, 68, 76));
        }

        private static Rectangle MeasureText(SpriteFont font, string text, float x, float y, float scale)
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

        private void ClaimKeys()
        {
            _keysOwn = true;
            _hoveredIndex = -1;
        }
    }
}
