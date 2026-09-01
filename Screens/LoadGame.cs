using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace SpaceMercsVibed
{
    public class LoadGameScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        // Dummy save files for now
        private readonly string[] _saveFiles =
        {
            "Save 01 - Chapter 3 - 12:45",
            "Save 02 - Chapter 1 - 03:22",
            "Save 03 - Chapter 5 - 41:07",
            "Empty Slot",
            "Empty Slot"
        };

        private int _selectedIndex = 0;
        private KeyboardState _previousKeyboard;
        private readonly IScreen _returnTo;          // ← new

        public LoadGameScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnTo = null)
        {
            _game = game;
            _fonts = fonts;
            _returnTo = returnTo ?? new MainMenuScreen(game, _fonts);   // default to Main Menu
        }

        public void Load()
        {
            _previousKeyboard = Keyboard.GetState();
        }
        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();

            if (IsKeyPressed(kb, Keys.Up) || IsKeyPressed(kb, Keys.W))
            {
                _selectedIndex = Math.Max(0, _selectedIndex - 1);
            }
            if (IsKeyPressed(kb, Keys.Down) || IsKeyPressed(kb, Keys.S))
            {
                _selectedIndex = Math.Min(_saveFiles.Length - 1, _selectedIndex + 1);
            }

            if (IsKeyPressed(kb, Keys.Enter) || IsKeyPressed(kb, Keys.Space))
            {
                // Later: actually load the selected save
                // For now just go back or start the game
            }

            if (IsKeyPressed(kb, Keys.Escape) || IsKeyPressed(kb, Keys.Back))
            {
                _game.ChangeScreen(_returnTo);          // ← return to whoever opened us
            }

            _previousKeyboard = kb;
        }

        private bool IsKeyPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            spriteBatch.DrawString(_fonts[0], "LOAD GAME", new Vector2(100, 80), Color.White);

            float y = 160;
            for (int i = 0; i < _saveFiles.Length; i++)
            {
                Color color = (i == _selectedIndex) ? Color.Yellow : Color.Gray;
                string prefix = (i == _selectedIndex) ? "> " : "  ";
                spriteBatch.DrawString(_fonts[1], prefix + _saveFiles[i], new Vector2(120, y), color);
                y += _fonts[1].LineSpacing + 8;
            }

            spriteBatch.DrawString(_fonts[1], "Enter = Load   |   Escape = Back", new Vector2(100, 450), Color.DarkGray);
        }
    }
}