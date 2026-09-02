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

        public GameOverScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();

            // Only one action – return to main menu
            if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space) || IsPressed(kb, Keys.Escape))
            {
                _game.ResetGameState();
                _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
            }

            _prevKeyboard = kb;
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            // Title
            string title = "COMPANY BANKRUPT";
            Vector2 titleSize = _fonts[0].MeasureString(title);
            spriteBatch.DrawString(_fonts[0], title,
                new Vector2((width - titleSize.X) / 2, 120), Color.OrangeRed);

            // Flavor text
            string line1 = "The bills came due and the accounts were empty.";
            string line2 = "Creditors seized the mothership. The crew dispersed.";
            string line3 = "Your company is finished.";

            spriteBatch.DrawString(_fonts[1], line1, new Vector2(120, 200), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], line2, new Vector2(120, 240), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], line3, new Vector2(120, 280), Color.LightGray);

            // Final score
            string scoreText = $"Final Score: {_game.Company.RunScore}";
            Vector2 scoreSize = _fonts[0].MeasureString(scoreText);
            spriteBatch.DrawString(_fonts[0], scoreText,
                new Vector2((width - scoreSize.X) / 2, 360), Color.Yellow);

            // Main Menu button
            string button = "> Main Menu <";
            Vector2 buttonSize = _fonts[0].MeasureString(button);
            spriteBatch.DrawString(_fonts[0], button,
                new Vector2((width - buttonSize.X) / 2, 450), Color.White);

            // Hint
            spriteBatch.DrawString(_fonts[1], "Press Enter or Escape to return to the Main Menu",
                new Vector2(120, height - 50), Color.DarkGray, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
        }
    }
}