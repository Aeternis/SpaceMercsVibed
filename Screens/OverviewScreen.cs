using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace SpaceMercsVibed
{
    public class OverviewScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private int _focusedIndex = 0; // 0 = Game Menu, 1 = Advance Day, 2-7 = bottom buttons
        private KeyboardState _prevKeyboard;

        private readonly string[] _bottomButtons =
        {
            "Office",
            "Ready Room",
            "Bridge",
            "Hangar",
            "Missions",
            "Operations",
            "Engineering"
        };

        public OverviewScreen(SpaceMercsGame game, SpriteFont[] fonts)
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

            // Navigation
            if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A))
                _focusedIndex = Math.Max(0, _focusedIndex - 1);

            if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D))
                _focusedIndex = Math.Min(8, _focusedIndex + 1);

            // Also allow Up/Down for top vs bottom
            if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
            {
                if (_focusedIndex >= 2)
                    _focusedIndex = 0; // jump to top bar
            }
            if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
            {
                if (_focusedIndex < 2)
                    _focusedIndex = 2; // jump to bottom bar
            }

            // Confirm
            if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
            {
                SelectCurrent();
            }

            // Quick Escape opens Game Menu
            if (IsPressed(kb, Keys.Escape))
            {
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts));
            }

            _prevKeyboard = kb;
        }

        private void SelectCurrent()
        {
            switch (_focusedIndex)
            {
                case 0: // Game Menu
                    _game.ChangeScreen(new InGameMenuScreen(_game, _fonts));
                    break;

                case 1: // Advance Day
                    // Block advancing while a mission card is waiting for a decision
                    if (!_game.Company.HasActiveCard && !_game.Company.HasActiveEvent)
                    {
                        _game.Company.AdvanceDay(_game, _fonts);
                        // Later: daily events, mission expiry checks, etc.
                    }
                    break;
                case 2: // Office
                    _game.ChangeScreen(new OfficeScreen(_game, _fonts));
                    break;
                case 3: // Ready Room
                    _game.ChangeScreen(new ReadyRoomScreen(_game, _fonts));
                    break;
                case 4: // Bridge
                    _game.ChangeScreen(new BridgeScreen(_game, _fonts));
                    break;
                case 5: // Hangar
                    _game.ChangeScreen(new HangarScreen(_game, _fonts));
                    break;
                case 6: // Missions
                    _game.ChangeScreen(new MissionsScreen(_game, _fonts));
                    break;
                case 7: // Operations
                    if (_game.Company.ActiveMission != null)
                        _game.ChangeScreen(new OperationsScreen(_game, _fonts));
                    break;
                case 8: // Engineering
                    _game.ChangeScreen(new PlaceholderScreen(_game, _fonts, "Engineering", this));
                    break;
            }
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            // ========== TOP BAR ==========
            // Game Menu (top-left)
            DrawButton(spriteBatch, "Game Menu", 40, 25, _focusedIndex == 0);

            // Day counter + Advance Day (top-right)
            string dayText = $"Day {_game.Company.CurrentDay}";
            Vector2 daySize = _fonts[0].MeasureString(dayText);
            spriteBatch.DrawString(_fonts[0], dayText, new Vector2(width - 280, 25), Color.LightGray);

            DrawButton(spriteBatch, "Advance Day", width - 180, 25, _focusedIndex == 1);
            // After drawing the Advance Day button
            
            if (_game.Company.HasActiveEvent)
            {
                spriteBatch.DrawString(_fonts[1], "EVENT ACTIVE",
                    new Vector2(width - 280, 55), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            } 
            else if (_game.Company.HasActiveCard)
            {
                spriteBatch.DrawString(_fonts[1], "MISSION ACTIVE",
                    new Vector2(width - 280, 55), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }

            // ========== CENTER (intentionally empty) ==========
            // Future: ship status, galaxy map, etc. will go here

            // ========== BOTTOM NAVIGATION BAR ==========
            float bottomY = height - 70;
            float spacing = width / 7f;
            float startX = spacing * 0.6f;

            for (int i = 0; i < _bottomButtons.Length; i++)
            {
                bool isBridge = (i == 2);
                bool isMissions = (i == 4);
                bool isOperations = (i == 5);

                bool enabled = true;
                bool emphasized = false;
                if (isMissions && _game.Company.IsOnMission) enabled = false;
                if (isOperations && !_game.Company.IsOnMission) enabled = false;
                if (isOperations && _game.Company.IsOnMission) emphasized = true;
                if (isBridge && _game.Company.HasActiveEvent) emphasized = true;
                bool focused = (_focusedIndex == i + 2);

                Color color;
                if (!enabled)
                    color = Color.DarkGray;
                else if (focused)
                    color = Color.Yellow;
                else if (emphasized)
                    color = Color.Green;
                else
                    color = Color.LightGray;

                string text = _bottomButtons[i];
                if (focused && enabled)
                    text = $"> {text} <";

                Vector2 size = _fonts[0].MeasureString(text);
                Vector2 pos = new Vector2(startX + i * spacing - size.X / 2, bottomY);

                spriteBatch.DrawString(_fonts[0], text, pos, color);
            }

            // Hint
            spriteBatch.DrawString(_fonts[1], "L/R Navigate   |   Enter Select   |   Esc = Game Menu",
                new Vector2(40, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
        }

        private void DrawButton(SpriteBatch sb, string text, float x, float y, bool focused)
        {
            string display = focused ? $"[ {text} ]" : $"  {text}  ";
            sb.DrawString(_fonts[0], display, new Vector2(x, y), focused ? Color.Yellow : Color.White);
        }
    }
}