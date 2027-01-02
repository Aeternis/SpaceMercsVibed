using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    public class GameOverScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;
        private Rectangle _menuArea;
        private bool _menuHot;
        private bool _keysOwn = true;
        private readonly bool _abandoned;

        public GameOverScreen(SpaceMercsGame game, SpriteFont[] fonts, bool abandoned = false)
        {
            _game = game;
            _fonts = fonts;
            _abandoned = abandoned;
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
            LayoutButton();

            if (UiInput.Moved(mouse, _prevMouse))
            {
                _menuHot = _menuArea.Contains(mouse.Position);
                if (_menuHot)
                    _keysOwn = false;
            }
            if (UiInput.AllowArrows(mouse, _prevMouse, _menuHot)
                && (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.Right)
                    || IsPressed(kb, Keys.W) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.S) || IsPressed(kb, Keys.D)))
            {
                _keysOwn = true;
                _menuHot = false;
            }
            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _menuHot;
            if (clicked || IsPressed(kb, Keys.Escape) || ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _keysOwn))
            {
                _game.ResetGameState();
                _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
            }

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void LayoutButton()
        {
            Rectangle box = UiChrome.Measure(_fonts[0], "Main Menu", 0, 0);
            int width = _game.GraphicsDevice.Viewport.Width;
            _menuArea = new Rectangle((width - box.Width) / 2, 450, box.Width, box.Height);
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButton();
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            string title = _abandoned ? "SHIP ABANDONED" : "COMPANY BANKRUPT";
            Vector2 titleSize = _fonts[0].MeasureString(title);
            spriteBatch.DrawString(_fonts[0], title,
                new Vector2((width - titleSize.X) / 2, 120), Color.OrangeRed);

            string line1 = _abandoned
                ? "Life support failed and the abandonment clock ran out."
                : "The bills came due and the accounts were empty.";
            string line2 = _abandoned
                ? "The crew left the mothership."
                : "Creditors seized the mothership. The crew dispersed.";
            string line3 = "Your company is finished.";

            spriteBatch.DrawString(_fonts[1], line1, new Vector2(120, 200), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], line2, new Vector2(120, 240), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], line3, new Vector2(120, 280), Color.LightGray);

            string scoreText = $"Final Score: {_game.Company.RunScore}";
            Vector2 scoreSize = _fonts[0].MeasureString(scoreText);
            spriteBatch.DrawString(_fonts[0], scoreText,
                new Vector2((width - scoreSize.X) / 2, 360), Color.Yellow);

            UiChrome.Draw(spriteBatch, _game.Pixel, _fonts[0], "Main Menu", _menuArea, _menuHot, _keysOwn);

            spriteBatch.DrawString(_fonts[1], "Press Enter or Escape to return to the Main Menu",
                new Vector2(120, height - 50), Color.DarkGray, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
        }
    }
}
