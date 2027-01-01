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
        private bool _keysOwn = true;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private SpriteFont _titleFont;

        public MainMenuScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _previousKeyboard = Keyboard.GetState();
            _previousMouse = Mouse.GetState();
            _game.Stars.Load(_game.GraphicsDevice);
            _titleFont = _game.Content.Load<SpriteFont>("BrunoAceSC");
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            _game.Stars.Update(gameTime);
            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();
            LayoutButtons();

            if (!IsEnabled(_selectedIndex))
                _selectedIndex = NextEnabled(_selectedIndex, 1);

            if (UiInput.Moved(mouse, _previousMouse))
            {
                int hover = HitTest(mouse.Position);
                _hoveredIndex = hover >= 0 && IsEnabled(hover) ? hover : -1;
                if (_hoveredIndex >= 0)
                    _keysOwn = false;
            }

            if (UiInput.AllowArrows(mouse, _previousMouse, _hoveredIndex >= 0))
            {
                if (IsKeyPressed(keyboard, Keys.Up) || IsKeyPressed(keyboard, Keys.W))
                {
                    _selectedIndex = NextEnabled(_selectedIndex, -1);
                    ClaimKeys();
                }
                else if (IsKeyPressed(keyboard, Keys.Down) || IsKeyPressed(keyboard, Keys.S))
                {
                    _selectedIndex = NextEnabled(_selectedIndex, 1);
                    ClaimKeys();
                }
            }

            if ((IsKeyPressed(keyboard, Keys.Enter) || IsKeyPressed(keyboard, Keys.Space)) && _keysOwn)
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
            int maxW = 1;
            int boxH = 1;
            for (int i = 0; i < _options.Length; i++)
            {
                Rectangle box = UiChrome.Measure(_fonts[0], _options[i], 0, 0);
                if (box.Width > maxW)
                    maxW = box.Width;
                boxH = box.Height;
            }

            float x = (width - maxW) / 2f;
            for (int i = 0; i < _options.Length; i++)
            {
                float y = startY + i * lineHeight;
                _buttonAreas[i] = new Rectangle((int)x, (int)y, maxW, boxH);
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

        private void ClaimKeys()
        {
            _keysOwn = true;
            _hoveredIndex = -1;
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
            _game.Stars.Draw(spriteBatch);
            LayoutButtons();

            DrawGameTitle(spriteBatch, _titleFont, 200f);

            for (int i = 0; i < _options.Length; i++)
            {
                UiChrome.Draw(spriteBatch, _game.Pixel, _fonts[0], _options[i], _buttonAreas[i],
                    _hoveredIndex == i, _keysOwn && _selectedIndex == i, IsEnabled(i));
            }

            spriteBatch.DrawString(_fonts[1], "Arrow Keys / WASD to navigate  |  Enter to select",
                new Vector2(40, _game.GraphicsDevice.Viewport.Height - 40), Color.DarkGray);
        }

        public static readonly Color RoguesColor = new Color(166, 84, 42);

        public static void DrawGameTitle(SpriteBatch spriteBatch, SpriteFont font, float aboveY)
        {
            if (spriteBatch == null || font == null)
                return;
            const string silver = "Silver Strand ";
            const string rogues = "Rogues";
            Vector2 silverSize = font.MeasureString(silver);
            Vector2 roguesSize = font.MeasureString(rogues);
            float width = spriteBatch.GraphicsDevice.Viewport.Width;
            float blockH = Math.Max(silverSize.Y, roguesSize.Y);
            float x = (width - silverSize.X - roguesSize.X) / 2f;
            float y = (aboveY - blockH) / 2f;
            if (y < 12f)
                y = 12f;
            spriteBatch.DrawString(font, silver, new Vector2(x, y), new Color(196, 198, 204));
            spriteBatch.DrawString(font, rogues, new Vector2(x + silverSize.X, y), RoguesColor);
        }

    }
}
