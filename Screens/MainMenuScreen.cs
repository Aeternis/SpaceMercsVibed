using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using SpaceMercsVibed;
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

        private int _selectedIndex = 0;
        private KeyboardState _previousKeyboard;

        public MainMenuScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _previousKeyboard = Keyboard.GetState();
        }
        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var keyboard = Keyboard.GetState();

            // Move up
            if (IsKeyPressed(keyboard, Keys.Up) || IsKeyPressed(keyboard, Keys.W))
            {
                _selectedIndex--;
                if (_selectedIndex < 0)
                    _selectedIndex = _options.Length - 1;
            }

            // Move down
            if (IsKeyPressed(keyboard, Keys.Down) || IsKeyPressed(keyboard, Keys.S))
            {
                _selectedIndex++;
                if (_selectedIndex >= _options.Length)
                    _selectedIndex = 0;
            }

            // Confirm
            if (IsKeyPressed(keyboard, Keys.Enter) || IsKeyPressed(keyboard, Keys.Space))
            {
                SelectOption(_selectedIndex);
            }

            _previousKeyboard = keyboard;
        }

        private bool IsKeyPressed(KeyboardState current, Keys key)
        {
            return current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);
        }

        private void SelectOption(int index)
        {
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
            // Title
            string title = "MAIN MENU";
            Vector2 titleSize = _fonts[0].MeasureString(title);
            spriteBatch.DrawString(_fonts[0], title,
                new Vector2((_game.GraphicsDevice.Viewport.Width - titleSize.X) / 2, 80),
                Color.White);

            // Options
            float startY = 200;
            float lineHeight = _fonts[0].LineSpacing + 10;

            for (int i = 0; i < _options.Length; i++)
            {
                Color color = (i == _selectedIndex) ? Color.Yellow : Color.Gray;
                string text = (i == _selectedIndex) ? $"> {_options[i]} <" : $"  {_options[i]}  ";

                Vector2 size = _fonts[0].MeasureString(text);
                Vector2 pos = new Vector2(
                    (_game.GraphicsDevice.Viewport.Width - size.X) / 2,
                    startY + i * lineHeight);

                spriteBatch.DrawString(_fonts[0], text, pos, color);
            }

            // Hint
            spriteBatch.DrawString(_fonts[1], "Arrow Keys / WASD to navigate  |  Enter to select",
                new Vector2(40, _game.GraphicsDevice.Viewport.Height - 40), Color.DarkGray);
        }
    }
}