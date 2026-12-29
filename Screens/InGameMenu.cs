using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace SpaceMercsVibed
{
    public class InGameMenuScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;
        private int _selected = 0;
        private int _hovered = -1;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;
        private IScreen _returnScreen;

        private readonly string[] _options =
        {
            "Resume",
            "Save Game",
            "Load Game",
            "Datasphere",
            "Settings",
            "Quit to Main Menu"
        };
        private Rectangle[] _buttonAreas =
        {
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle()
        };

        public InGameMenuScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnScreen = null)
        {
            _game = game;
            _fonts = fonts;
            _returnScreen = returnScreen ?? new OverviewScreen(game, _fonts);
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
            LayoutButtons();

            if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                _selected = Math.Max(0, _selected - 1);

            if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                _selected = Math.Min(_options.Length - 1, _selected + 1);

            _hovered = HitTest(mouse.Position);
            if (_hovered >= 0)
                _selected = _hovered;

            if (IsPressed(kb, Keys.Escape))
                _game.ChangeScreen(_returnScreen);
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                Activate(_selected);
            else if (IsLeftMouseButtonPressed(mouse) && _hovered >= 0)
                Activate(_hovered);

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void LayoutButtons()
        {
            for (int i = 0; i < _options.Length; i++)
            {
                string marked = $"> {_options[i]} <";
                string plain = $"  {_options[i]}";
                Vector2 markedSize = _fonts[0].MeasureString(marked);
                Vector2 plainSize = _fonts[0].MeasureString(plain);
                float w = Math.Max(markedSize.X, plainSize.X);
                float h = Math.Max(markedSize.Y, plainSize.Y);
                _buttonAreas[i] = MakeRect(120, 160 + i * 40, w, h);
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

        private void Activate(int index)
        {
            switch (index)
            {
                case 0: // Resume
                    _game.ChangeScreen(_returnScreen);
                    break;
                case 1: // Save (placeholder)
                    break;
                case 2: // Load
                    _game.ChangeScreen(new LoadGameScreen(_game, _fonts, _returnScreen));
                    break;
                case 3: // Datasphere
                    _game.ChangeScreen(new DatasphereScreen(_game, _fonts, _returnScreen));
                    break;
                case 4: // Settings
                    _game.ChangeScreen(new SettingsScreen(_game, _fonts, _returnScreen));
                    break;
                case 5: // Quit to Main Menu
                    _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
                    break;
            }
        }

        private bool IsLeftMouseButtonPressed(MouseState current)
        {
            return current.LeftButton == ButtonState.Pressed &&
                   _prevMouse.LeftButton == ButtonState.Released;
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();
            spriteBatch.DrawString(_fonts[0], "GAME MENU", new Vector2(100, 80), Color.White);

            for (int i = 0; i < _options.Length; i++)
            {
                bool hot = i == _hovered || (_hovered < 0 && i == _selected);
                Color c = hot ? Color.Yellow : Color.Gray;
                string text = hot ? $"> {_options[i]} <" : $"  {_options[i]}";
                Vector2 size = _fonts[0].MeasureString(text);
                Rectangle area = _buttonAreas[i];
                Vector2 pos = new Vector2(area.X, area.Y + (area.Height - size.Y) / 2f);
                spriteBatch.DrawString(_fonts[0], text, pos, c);
            }
        }
    }
}
