using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace SpaceMercsVibed
{
    public class MainMenuScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private readonly string[] _options =
        {
            "New Game",
            "Load Game",
            "Datasphere",
            "Settings",
            "Quit"
        };

        private Rectangle[] _buttonAreas =
        {
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle()
        };

        private int _selectedIndex = 0;
        private int _hoveredIndex = -1;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;

        public MainMenuScreen(SpaceMercsGame game, SpriteFont[] fonts)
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
            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();
            LayoutButtons();

            if (!IsEnabled(_selectedIndex))
                _selectedIndex = NextEnabled(_selectedIndex, 1);

            if (IsKeyPressed(keyboard, Keys.Up) || IsKeyPressed(keyboard, Keys.W))
                _selectedIndex = NextEnabled(_selectedIndex, -1);
            else if (IsKeyPressed(keyboard, Keys.Down) || IsKeyPressed(keyboard, Keys.S))
                _selectedIndex = NextEnabled(_selectedIndex, 1);

            int hover = HitTest(mouse.Position);
            _hoveredIndex = hover >= 0 && IsEnabled(hover) ? hover : -1;
            if (_hoveredIndex >= 0)
                _selectedIndex = _hoveredIndex;

            if (IsKeyPressed(keyboard, Keys.Enter) || IsKeyPressed(keyboard, Keys.Space))
                SelectOption(_selectedIndex);
            else if (IsLeftMouseButtonPressed(mouse) && _hoveredIndex >= 0)
                SelectOption(_hoveredIndex);

            _previousKeyboard = keyboard;
            _previousMouse = mouse;
        }

        private void LayoutButtons()
        {
            float startY = 200;
            float lineHeight = _fonts[0].LineSpacing + 10;
            int width = _game.GraphicsDevice.Viewport.Width;

            for (int i = 0; i < _options.Length; i++)
            {
                string marked = $"> {_options[i]} <";
                string plain = $"  {_options[i]}  ";
                Vector2 markedSize = _fonts[0].MeasureString(marked);
                Vector2 plainSize = _fonts[0].MeasureString(plain);
                float w = Math.Max(markedSize.X, plainSize.X);
                float h = Math.Max(markedSize.Y, plainSize.Y);
                float x = (width - w) / 2f;
                float y = startY + i * lineHeight;
                _buttonAreas[i] = MakeRect(x, y, w, h);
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

        private bool IsLeftMouseButtonPressed(MouseState current)
        {
            return current.LeftButton == ButtonState.Pressed &&
                   _previousMouse.LeftButton == ButtonState.Released;
        }

        private bool IsKeyPressed(KeyboardState current, Keys key)
        {
            return current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);
        }

        private bool IsEnabled(int index)
        {
            if (index == 1)
                return SaveLibrary.HasAny();
            return index >= 0 && index < _options.Length;
        }

        private int NextEnabled(int from, int direction)
        {
            int index = from;
            for (int step = 0; step < _options.Length; step++)
            {
                index = (index + direction + _options.Length) % _options.Length;
                if (IsEnabled(index))
                    return index;
            }
            return from;
        }

        private void SelectOption(int index)
        {
            if (!IsEnabled(index))
                return;
            switch (index)
            {
                case 0: // New Game
                    _game.ChangeScreen(new NewGameSetupScreen(_game, _fonts));
                    break;

                case 1: // Load Game
                    _game.ChangeScreen(new LoadGameScreen(_game, _fonts));
                    break;

                case 2: // Datasphere
                    _game.ChangeScreen(new DatasphereScreen(_game, _fonts));
                    break;

                case 3: // Settings
                    _game.ChangeScreen(new SettingsScreen(_game, _fonts));
                    break;

                case 4: // Quit
                    _game.Exit();
                    break;
            }
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();

            string title = "MAIN MENU";
            Vector2 titleSize = _fonts[0].MeasureString(title);
            spriteBatch.DrawString(_fonts[0], title,
                new Vector2((_game.GraphicsDevice.Viewport.Width - titleSize.X) / 2, 80),
                Color.White);

            for (int i = 0; i < _options.Length; i++)
            {
                bool enabled = IsEnabled(i);
                bool hot = enabled && IsHot(i);
                Color color = !enabled ? Color.DarkGray : hot ? Color.Yellow : Color.Gray;
                string text = hot ? $"> {_options[i]} <" : $"  {_options[i]}  ";
                Vector2 size = _fonts[0].MeasureString(text);
                Rectangle area = _buttonAreas[i];
                Vector2 pos = new Vector2(area.X + (area.Width - size.X) / 2f, area.Y);
                spriteBatch.DrawString(_fonts[0], text, pos, color);
            }

            spriteBatch.DrawString(_fonts[1], "Arrow Keys / WASD to navigate  |  Enter to select",
                new Vector2(40, _game.GraphicsDevice.Viewport.Height - 40), Color.DarkGray);
        }

        private bool IsHot(int index)
        {
            return _hoveredIndex == index || (_hoveredIndex < 0 && _selectedIndex == index);
        }
    }
}
