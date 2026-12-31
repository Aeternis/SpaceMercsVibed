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
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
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
            int height = _game.GraphicsDevice.Viewport.Height;

            DrawButton(spriteBatch, "[ Menu ]", _buttonAreas[0], _selectedIndex == 0, IsLit(0));

            string dayText = _game.Company.CalendarLabel;
            string billText = _game.Company.BillsCountdownLabel();
            Vector2 daySize = _fonts[0].MeasureString(dayText);
            Vector2 billSize = _fonts[1].MeasureString(billText);
            float right = _buttonAreas[1].X - 24;
            float dayX = right - daySize.X;
            float billX = right - billSize.X;
            float dateY = 25;
            spriteBatch.DrawString(_fonts[0], dayText, new Vector2(dayX, dateY), Color.LightGray);
            float billY = dateY + daySize.Y - 4;
            spriteBatch.DrawString(_fonts[1], billText, new Vector2(billX, billY), Color.Gray);

            DrawButton(spriteBatch, "Advance Day", _buttonAreas[1], _selectedIndex == 1, IsLit(1));

            int credits = _game.Company.Credits;
            float creditsY = _buttonAreas[1].Bottom + 8;
            float underBills = billY + _fonts[1].LineSpacing + 4;
            if (underBills > creditsY)
                creditsY = underBills;
            float creditsX = dayX < billX ? dayX : billX;
            spriteBatch.DrawString(_fonts[1], "Credits: " + credits.ToString("N0"),
                new Vector2(creditsX, creditsY), credits < 0 ? Color.Orange : Color.LightGray);

            float noteY = creditsY + _fonts[1].LineSpacing + 4;
            float noteX = dayX < billX ? dayX : billX;
            if (_game.Company.HasActiveEvent)
            {
                spriteBatch.DrawString(_fonts[1], "EVENT ACTIVE",
                    new Vector2(noteX, noteY), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }
            else if (_game.Company.HasActiveCard)
            {
                spriteBatch.DrawString(_fonts[1], "MISSION ACTIVE",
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
