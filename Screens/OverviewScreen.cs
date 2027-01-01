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
        private float _barScale = 1f;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private Texture2D _pixel;
        private Texture2D _mothership;

        private readonly string[] _bottomButtons =
        {
            "Office",
            "Ready Room",
            "Bridge",
            "Hangar",
            "Missions",
            "Operations",
            "Fabricator",
            "Engineering"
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

            if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A))
                _selectedIndex = Math.Max(0, _selectedIndex - 1);

            if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D))
                _selectedIndex = Math.Min(9, _selectedIndex + 1);

            if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
            {
                if (_selectedIndex >= 2)
                    _selectedIndex = 0;
            }
            if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
            {
                if (_selectedIndex < 2)
                    _selectedIndex = 2;
            }

            _hoveredIndex = HitTest(mouse.Position);

            if (IsPressed(kb, Keys.Escape))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                SelectOption(_selectedIndex);
            else if (IsLeftMouseButtonPressed(mouse) && _hoveredIndex >= 0 && CanActivate(_hoveredIndex))
            {
                _selectedIndex = _hoveredIndex;
                SelectOption(_hoveredIndex);
            }

            _previousKeyboard = kb;
            _previousMouse = mouse;
        }

        private void LayoutButtons()
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            _buttonAreas[0] = MeasureWrapped("[ Menu ]", 40, 25);
            Rectangle advance = MeasureWrapped("Advance Day", 0, 25);
            advance.X = width - 28 - advance.Width;
            advance.Y = 25;
            _buttonAreas[1] = advance;

            float gap = 18f;
            int count = _bottomButtons.Length;
            float textHeight = 0f;
            float total = 0f;
            float[] widths = new float[count];
            for (int i = 0; i < count; i++)
            {
                string label = _bottomButtons[i];
                Vector2 marked = _fonts[0].MeasureString($"> {label} <");
                Vector2 plain = _fonts[0].MeasureString($"  {label}  ");
                widths[i] = Math.Max(marked.X, plain.X);
                textHeight = Math.Max(textHeight, Math.Max(marked.Y, plain.Y));
                total += widths[i];
            }
            total += gap * (count - 1);
            float available = width - 48f;
            _barScale = total > available && total > 1f ? available / total : 1f;

            float row = total * _barScale;
            float x = (width - row) / 2f;
            float bottomY = height - 70;
            for (int i = 0; i < count; i++)
            {
                float w = widths[i] * _barScale;
                float h = Math.Max(1f, textHeight * _barScale);
                _buttonAreas[i + 2] = MakeRect(x, bottomY, w, h);
                x += w + gap * _barScale;
            }
        }

        private Rectangle MeasureWrapped(string text, int x, int y)
        {
            Vector2 marked = _fonts[0].MeasureString($"[ {text} ]");
            Vector2 plain = _fonts[0].MeasureString($"  {text}  ");
            float w = Math.Max(marked.X, plain.X);
            float h = Math.Max(marked.Y, plain.Y);
            return MakeRect(x, y, w, h);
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
                case 2: // Office
                    _game.ChangeScreen(new OfficeScreen(_game, _fonts));
                    break;
                case 3: // Ready Room
                    _game.ChangeScreen(new ReadyRoomScreen(_game, _fonts));
                    break;
                case 4: // Bridge
                    _game.ChangeScreen(new BridgeScreen(_game, _fonts));
                    break;
                case 5: // Hangar
                    _game.ChangeScreen(new HangarScreen(_game, _fonts));
                    break;
                case 6: // Missions
                    _game.ChangeScreen(new MissionsScreen(_game, _fonts));
                    break;
                case 7: // Operations
                    if (_game.Company.ActiveMission != null)
                        _game.ChangeScreen(new OperationsScreen(_game, _fonts));
                    break;
                case 8: // Fabricator
                    _game.ChangeScreen(new PlaceholderScreen(_game, _fonts, "Fabricator", this));
                    break;
                case 9: // Engineering
                    _game.ChangeScreen(new PlaceholderScreen(_game, _fonts, "Engineering", this));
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
            float noteY = creditsY + _fonts[1].LineSpacing + 4;
            float noteX = clusterLeft;
            string note = null;
            if (_game.Company.HasActiveEvent)
                note = "EVENT ACTIVE";
            else if (_game.Company.HasActiveCard)
                note = "MISSION ACTIVE";

            Rectangle plate = DrawStatusPlate(spriteBatch, width, dayText, dayX, dateY, billText, billX, billY, creditsText, creditsY, note, noteX, noteY);
            DrawBottomBar(spriteBatch, width, height);

            DrawButton(spriteBatch, "[ Menu ]", _buttonAreas[0], _selectedIndex == 0, IsLit(0));

            spriteBatch.DrawString(_fonts[0], dayText, new Vector2(dayX, dateY), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], billText, new Vector2(billX, billY), Color.Gray);

            DrawButton(spriteBatch, "Advance Day", _buttonAreas[1], _selectedIndex == 1, IsLit(1));

            int credits = _game.Company.Credits;
            float creditsWidth = _fonts[1].MeasureString(creditsText).X;
            float creditsX = plate.Width > 0
                ? plate.X + (plate.Width - creditsWidth) / 2f
                : clusterLeft;
            spriteBatch.DrawString(_fonts[1], creditsText,
                new Vector2(creditsX, creditsY), CreditsColor(credits, _game.Company.GetTotalMonthlyCost()));

            if (note != null)
            {
                spriteBatch.DrawString(_fonts[1], note,
                    new Vector2(noteX, noteY), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }

            for (int i = 0; i < _bottomButtons.Length; i++)
            {
                bool isBridge = (i == 2);
                bool isMissions = (i == 4);
                bool isOperations = (i == 5);

                bool enabled = true;
                bool emphasized = false;
                if (isMissions && _game.Company.IsOnMission) enabled = false;
                if (isOperations && !_game.Company.IsOnMission) enabled = false;
                if (isOperations && _game.Company.IsOnMission) emphasized = true;
                if (isBridge && _game.Company.HasActiveEvent) emphasized = true;
                bool selected = _selectedIndex == i + 2;
                bool lit = IsLit(i + 2);

                Color color;
                if (!enabled)
                    color = Color.DarkGray;
                else if (lit)
                    color = Color.Yellow;
                else if (emphasized)
                    color = Color.Green;
                else
                    color = Color.LightGray;

                string text = _bottomButtons[i];
                if (selected && enabled)
                    text = $"> {text} <";

                Vector2 size = _fonts[0].MeasureString(text) * _barScale;
                Rectangle area = _buttonAreas[i + 2];
                Vector2 pos = new Vector2(area.X + (area.Width - size.X) / 2f, area.Y);
                spriteBatch.DrawString(_fonts[0], text, pos, color, 0f, Vector2.Zero, _barScale, SpriteEffects.None, 0f);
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

        private Rectangle DrawStatusPlate(SpriteBatch spriteBatch, int width, string dayText, float dayX, float dateY, string billText, float billX, float billY, string creditsText, float creditsY, string note, float noteX, float noteY)
        {
            if (_pixel == null || _fonts[0] == null || _fonts[1] == null)
                return Rectangle.Empty;
            Rectangle bounds = _buttonAreas[1];
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[0], dayText, dayX, dateY, 1f));
            bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], billText, billX, billY, 1f));
            if (!string.IsNullOrEmpty(note))
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], note, noteX, noteY, 0.8f));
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

        private bool IsLit(int index)
        {
            return _hoveredIndex == index || _selectedIndex == index;
        }

        private void DrawButton(SpriteBatch sb, string text, Rectangle area, bool selected, bool lit)
        {
            string display = selected ? $"[ {text} ]" : $"  {text}  ";
            sb.DrawString(_fonts[0], display, new Vector2(area.X, area.Y), lit ? Color.Yellow : Color.White);
        }
    }
}
