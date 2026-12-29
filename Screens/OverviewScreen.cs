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

        private int _selectedIndex = 2; // 0 = Game Menu, 1 = Advance Day, 2-8 = bottom buttons
        private int _hoveredIndex = -1;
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
                _selectedIndex = Math.Min(8, _selectedIndex + 1);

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
            if (_hoveredIndex >= 0)
                _selectedIndex = _hoveredIndex;

            if (IsPressed(kb, Keys.Escape))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                SelectOption(_selectedIndex);
            else if (IsLeftMouseButtonPressed(mouse) && _hoveredIndex >= 0 && CanActivate(_hoveredIndex))
                SelectOption(_hoveredIndex);

            _previousKeyboard = kb;
            _previousMouse = mouse;
        }

        private void LayoutButtons()
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            _buttonAreas[0] = MeasureWrapped("[ Menu ]", 40, 25);
            _buttonAreas[1] = MeasureWrapped("Advance Day", width - 180, 25);

            float bottomY = height - 70;
            float spacing = width / 7f;
            float startX = spacing * 0.6f;

            for (int i = 0; i < _bottomButtons.Length; i++)
            {
                string label = _bottomButtons[i];
                Vector2 marked = _fonts[0].MeasureString($"> {label} <");
                Vector2 plain = _fonts[0].MeasureString(label);
                float w = Math.Max(marked.X, plain.X);
                float h = Math.Max(marked.Y, plain.Y);
                float centerX = startX + i * spacing;
                _buttonAreas[i + 2] = MakeRect(centerX - w / 2f, bottomY, w, h);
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
                case 8: // Engineering
                    _game.ChangeScreen(new PlaceholderScreen(_game, _fonts, "Engineering", this));
                    break;
            }
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            DrawButton(spriteBatch, "[ Menu ]", _buttonAreas[0], IsHot(0));

            string dayText = $"Day {_game.Company.CurrentDay}";
            spriteBatch.DrawString(_fonts[0], dayText, new Vector2(width - 280, 25), Color.LightGray);

            DrawButton(spriteBatch, "Advance Day", _buttonAreas[1], IsHot(1));

            if (_game.Company.HasActiveEvent)
            {
                spriteBatch.DrawString(_fonts[1], "EVENT ACTIVE",
                    new Vector2(width - 280, 55), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }
            else if (_game.Company.HasActiveCard)
            {
                spriteBatch.DrawString(_fonts[1], "MISSION ACTIVE",
                    new Vector2(width - 280, 55), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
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
                bool focused = IsHot(i + 2);

                Color color;
                if (!enabled)
                    color = Color.DarkGray;
                else if (focused)
                    color = Color.Yellow;
                else if (emphasized)
                    color = Color.Green;
                else
                    color = Color.LightGray;

                string text = _bottomButtons[i];
                if (focused && enabled)
                    text = $"> {text} <";

                Vector2 size = _fonts[0].MeasureString(text);
                Rectangle area = _buttonAreas[i + 2];
                Vector2 pos = new Vector2(area.X + (area.Width - size.X) / 2f, area.Y);
                spriteBatch.DrawString(_fonts[0], text, pos, color);
            }

            spriteBatch.DrawString(_fonts[1], "L/R Navigate   |   Enter Select   |   Esc = Game Menu",
                new Vector2(40, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
        }

        private bool IsHot(int index)
        {
            return _hoveredIndex == index || (_hoveredIndex < 0 && _selectedIndex == index);
        }

        private void DrawButton(SpriteBatch sb, string text, Rectangle area, bool focused)
        {
            string display = focused ? $"[ {text} ]" : $"  {text}  ";
            sb.DrawString(_fonts[0], display, new Vector2(area.X, area.Y), focused ? Color.Yellow : Color.White);
        }
    }
}
