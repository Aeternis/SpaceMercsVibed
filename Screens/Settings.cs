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
        private bool _keysOwn = true;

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
            _backArea = UiChrome.Measure(_fonts[1], "Back", 100, 220);
            if (UiInput.Moved(mouse, _previousMouse))
            {
                _backHot = _backArea.Contains(mouse.Position);
                if (_backHot)
                    _keysOwn = false;
            }
            if (UiInput.AllowArrows(mouse, _previousMouse, _backHot)
                && (IsKeyPressed(kb, Keys.Up) || IsKeyPressed(kb, Keys.Down) || IsKeyPressed(kb, Keys.Left) || IsKeyPressed(kb, Keys.Right)))
            {
                _keysOwn = true;
                _backHot = false;
            }

            if (IsKeyPressed(kb, Keys.Escape) || IsKeyPressed(kb, Keys.Back)
                || (IsKeyPressed(kb, Keys.Enter) && _keysOwn)
                || (UiPointer.LeftPressed(mouse, _previousMouse) && _backHot))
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
            _backArea = UiChrome.Measure(_fonts[1], "Back", 100, 220);
            spriteBatch.DrawString(_fonts[0], "SETTINGS", new Vector2(100, 100), Color.White);
            spriteBatch.DrawString(_fonts[1], "Audio, Graphics, Controls, etc. will go here.", new Vector2(100, 160), Color.LightGray);
            UiChrome.Draw(spriteBatch, _game.Pixel, _fonts[1], "Back", _backArea, _backHot, _keysOwn);
        }
    }
}
