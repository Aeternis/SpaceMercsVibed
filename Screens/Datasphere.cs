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
        private MouseState _previousMouse;
        private readonly IScreen _returnTo;
        private Rectangle _backArea;
        private bool _backHot;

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
            _previousMouse = Mouse.GetState();
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
            _backArea = UiPointer.Measure(_fonts[1], "Press Escape to return", 80, 450);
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
            _backArea = UiPointer.Measure(_fonts[1], "Press Escape to return", 80, 450);
            spriteBatch.DrawString(_fonts[0], "DATASPHERE - Encountered Units", new Vector2(80, 80), Color.Cyan);

            float y = 160;
            foreach (var unit in _units)
            {
                Color color = unit.Contains("Locked") ? Color.DarkGray : Color.LightGreen;
                spriteBatch.DrawString(_fonts[1], unit, new Vector2(100, y), color);
                y += _fonts[1].LineSpacing + 6;
            }

            spriteBatch.DrawString(_fonts[1], "Press Escape to return", new Vector2(80, 450),
                _backHot ? Color.Yellow : Color.Gray);
        }
    }
}
