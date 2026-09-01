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
        private KeyboardState _prevKeyboard;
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

        public InGameMenuScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnScreen = null)
        {
            _game = game;
            _fonts = fonts;
            _returnScreen = returnScreen ?? new OverviewScreen(game, _fonts);
        }

        public void Load() => _prevKeyboard = Keyboard.GetState();
        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();

            if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                _selected = Math.Max(0, _selected - 1);
            if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                _selected = Math.Min(_options.Length - 1, _selected + 1);

            if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
            {
                switch (_selected)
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

            if (IsPressed(kb, Keys.Escape))
                _game.ChangeScreen(_returnScreen);

            _prevKeyboard = kb;
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            // Dark overlay effect (simple)
            spriteBatch.DrawString(_fonts[0], "GAME MENU", new Vector2(100, 80), Color.White);

            for (int i = 0; i < _options.Length; i++)
            {
                Color c = (i == _selected) ? Color.Yellow : Color.Gray;
                string text = (i == _selected) ? $"> {_options[i]} <" : $"  {_options[i]}";
                spriteBatch.DrawString(_fonts[0], text, new Vector2(120, 160 + i * 40), c);
            }
        }
    }
}