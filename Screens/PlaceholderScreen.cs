using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    public class PlaceholderScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;
        private readonly string _roomName;
        private KeyboardState _prevKeyboard;
        private IScreen _returnScreen;

        public PlaceholderScreen(SpaceMercsGame game, SpriteFont[] font, string roomName, IScreen returnScreen)
        {
            _game = game;
            _fonts = font;
            _roomName = roomName;
            _returnScreen = returnScreen;
        }

        public void Load() => _prevKeyboard = Keyboard.GetState();
        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back) || IsPressed(kb, Keys.Enter))
            {
                _game.ChangeScreen(_returnScreen);
            }
            _prevKeyboard = kb;
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            spriteBatch.DrawString(_fonts[0], _roomName.ToUpper(), new Vector2(80, 80), Color.White);
            spriteBatch.DrawString(_fonts[1], "This location is under construction.", new Vector2(80, 140), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], "Press Escape or Enter to return.", new Vector2(80, 200), Color.Gray);
        }
    }
}