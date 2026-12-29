using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    public class SpaceMercsGame : Game
    {

        public CompanyRecord Company { get; set; } = new CompanyRecord();
        private GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;
        private SpriteFont[] _fonts;


        // Current active screen 
        private IScreen _currentScreen;

        public SpaceMercsGame()
        {
            _graphics = new GraphicsDeviceManager(this);
            
            // Set your desired window size here
            _graphics.PreferredBackBufferWidth = 1400;   // Width
            _graphics.PreferredBackBufferHeight = 1024;   // Height
            
            // Optional but often needed, especially on DesktopGL
            _graphics.ApplyChanges();

            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.Title = "Space Mercs";
        }
        public void ResetGameState()
        {
            this.Company = new CompanyRecord();
        }
        protected override void Initialize()
        {
            base.Initialize();
        }

        protected override void LoadContent()
        {
            _spriteBatch = new SpriteBatch(GraphicsDevice);
            _fonts = [Content.Load<SpriteFont>("Ubuntu"),
                      Content.Load<SpriteFont>("Ubuntu_Paragraph")
            ];

                        
            var cursorTexture = Content.Load<Texture2D>("cursor2");

            // hotspot = the exact pixel that is the “tip” of the cursor (usually near top-left)
            Mouse.SetCursor(MouseCursor.FromTexture2D(cursorTexture, 6, 6));

            IsMouseVisible = true;   // keep the (now custom) cursor visible

            // Start on the main menu
            ChangeScreen(new MainMenuScreen(this, _fonts));
        }

        public void ChangeScreen(IScreen newScreen)
        {
            _currentScreen?.Unload();
            _currentScreen = newScreen;
            _currentScreen.Load();
        }

        protected override void Update(GameTime gameTime)
        {
            // Global escape to quit (optional)
            if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed ||
                Keyboard.GetState().IsKeyDown(Keys.Escape))
            {
                // Only quit if we're on the main menu; otherwise let screens handle Escape
            }

            _currentScreen?.Update(gameTime);
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(Color.Black);

            _spriteBatch.Begin();
            _currentScreen?.Draw(_spriteBatch);
            _spriteBatch.End();

            base.Draw(gameTime);
        }
    }
}