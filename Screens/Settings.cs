using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    public class SettingsScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private readonly IScreen _returnTo;
        private Rectangle _backArea;
        private bool _backHot;

        public SettingsScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnTo = null)
        {
            _game = game;
            _fonts = fonts;
            _returnTo = returnTo ?? new MainMenuScreen(game, _fonts);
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
            _backArea = UiPointer.Measure(_fonts[1], "Press Escape to return to Main Menu", 100, 220);
            _backHot = _backArea.Contains(mouse.Position);

            if (IsKeyPressed(kb, Keys.Escape) || IsKeyPressed(kb, Keys.Back) ||
                (UiPointer.LeftPressed(mouse, _previousMouse) && _backHot))
            {
                _game.ChangeScreen(_returnTo);
            }

            _previousKeyboard = kb;
            _previousMouse = mouse;
        }

        private bool IsKeyPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            _backArea = UiPointer.Measure(_fonts[1], "Press Escape to return to Main Menu", 100, 220);
            spriteBatch.DrawString(_fonts[0], "SETTINGS", new Vector2(100, 100), Color.White);
            spriteBatch.DrawString(_fonts[1], "Audio, Graphics, Controls, etc. will go here.", new Vector2(100, 160), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], "Press Escape to return to Main Menu", new Vector2(100, 220),
                _backHot ? Color.Yellow : Color.Gray);
        }
    }
}
