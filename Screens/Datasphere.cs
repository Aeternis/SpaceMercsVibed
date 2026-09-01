using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    public class DatasphereScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;
        private KeyboardState _previousKeyboard;
        private readonly IScreen _returnTo;

        // Dummy encountered units
        private readonly string[] _units =
        {
            "Unit: Scout Drone          - Encountered",
            "Unit: Heavy Walker         - Encountered",
            "Unit: Shadow Infiltrator   - Locked",
            "Unit: Arcane Construct     - Locked",
            "Unit: Titan Core           - Locked"
        };

        public DatasphereScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnTo = null)
        {
            _game = game;
            _fonts = fonts;
            _returnTo = returnTo ?? new MainMenuScreen(game, fonts);
        }

        public void Load()
        {
            _previousKeyboard = Keyboard.GetState(); 
        }
        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            if (IsKeyPressed(kb, Keys.Escape) || IsKeyPressed(kb, Keys.Back))
            {
                _game.ChangeScreen(_returnTo);
            }
            _previousKeyboard = kb;
        }

        private bool IsKeyPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);


       public void Draw(SpriteBatch spriteBatch)
        {
            spriteBatch.DrawString(_fonts[0], "DATASPHERE - Encountered Units", new Vector2(80, 80), Color.Cyan);

            float y = 160;
            foreach (var unit in _units)
            {
                Color color = unit.Contains("Locked") ? Color.DarkGray : Color.LightGreen;
                spriteBatch.DrawString(_fonts[1], unit, new Vector2(100, y), color);
                y += _fonts[1].LineSpacing + 6;
            }

            spriteBatch.DrawString(_fonts[1], "Press Escape to return", new Vector2(80, 450), Color.Gray);
        }
    }
}