using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Linq;

namespace SpaceMercsVibed
{
    public class MissionsScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private int _selectedIndex = 0;
        private int _focusedControl = 0; // 0 = list, 1 = Accept button, 2 = Back
        private KeyboardState _prevKeyboard;

        public MissionsScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            var missions = AvailableMissions();
            if (missions.Count == 0) _selectedIndex = -1;
            else _selectedIndex = Math.Clamp(_selectedIndex, 0, missions.Count - 1);
        }

        public void Unload() { }

        private System.Collections.Generic.List<Mission> AvailableMissions()
        {
            // Only show missions that haven't expired
            return _game.Company.Missions
                .Where(m => m.DayExpires >= _game.Company.CurrentDay)
                .ToList();
        }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var missions = AvailableMissions();

            if (IsPressed(kb, Keys.Tab))
                _focusedControl = (_focusedControl + 1) % 3;

            if (_focusedControl == 0 && missions.Count > 0)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _selectedIndex = Math.Max(0, _selectedIndex - 1);
                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _selectedIndex = Math.Min(missions.Count - 1, _selectedIndex + 1);
            }
            else
            {
                if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _focusedControl = 1;
                if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _focusedControl = 2;
            }

            if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
            {
                if (_focusedControl == 1 && missions.Count > 0 && _selectedIndex >= 0)
                {
                    // Open deployment dialog
                    _game.ChangeScreen(new MissionDeployScreen(_game, _fonts, missions[_selectedIndex]));
                }
                else if (_focusedControl == 2)
                {
                    _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                }
            }

            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));

            if (IsPressed(kb, Keys.M))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));

            _prevKeyboard = kb;
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            spriteBatch.DrawString(_fonts[0], "Game Menu (M)", new Vector2(40, 25), Color.Gray);
            spriteBatch.DrawString(_fonts[0], "MISSIONS", new Vector2(width / 2 - 60, 25), Color.White);

            // Left – Mission list
            int leftX = 50;
            int listY = 90;

            spriteBatch.DrawString(_fonts[0], "Available Missions", new Vector2(leftX, listY - 35), Color.CornflowerBlue);

            var missions = AvailableMissions();

            if (missions.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(No missions available)", new Vector2(leftX, listY), Color.Gray);
            }
            else
            {
                for (int i = 0; i < missions.Count; i++)
                {
                    bool selected = (i == _selectedIndex && _focusedControl == 0);
                    Color color = selected ? Color.Yellow : Color.LightGray;
                    string prefix = selected ? "> " : "  ";

                    var m = missions[i];
                    spriteBatch.DrawString(_fonts[1], prefix + m.Name, new Vector2(leftX, listY + i * 48), color);

                    string sub = $"    Diff {m.Difficulty}  |  {m.Duration} days  |  Pay {m.Pay}";
                    spriteBatch.DrawString(_fonts[1], sub, new Vector2(leftX, listY + i * 48 + 22),
                        selected ? Color.Yellow : Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
                }
            }

            // Right – Details
            int rightX = width / 2 + 20;
            int detailY = 90;

            spriteBatch.DrawString(_fonts[0], "Mission Details", new Vector2(rightX, detailY - 35), Color.CornflowerBlue);

            if (missions.Count > 0 && _selectedIndex >= 0)
            {
                var m = missions[_selectedIndex];
                spriteBatch.DrawString(_fonts[1], m.Name, new Vector2(rightX, detailY), Color.White);
                detailY += 40;
                spriteBatch.DrawString(_fonts[1], m.Description, new Vector2(rightX, detailY), Color.LightGray, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);
                detailY += 80;
                spriteBatch.DrawString(_fonts[1], $"Pay: {m.Pay}", new Vector2(rightX, detailY), Color.LightGreen);
                detailY += 32;
                spriteBatch.DrawString(_fonts[1], $"Difficulty: {m.Difficulty}", new Vector2(rightX, detailY), Color.Orange);
                detailY += 32;
                spriteBatch.DrawString(_fonts[1], $"Duration: {m.Duration} days", new Vector2(rightX, detailY), Color.LightBlue);
                detailY += 32;
                spriteBatch.DrawString(_fonts[1], $"Max Ships: {m.MaxShips}", new Vector2(rightX, detailY), Color.Gray);
            }

            // Bottom buttons
            float buttonY = height - 70;

            bool acceptFocused = _focusedControl == 1;
            bool acceptEnabled = missions.Count > 0 && _selectedIndex >= 0;
            Color acceptColor = !acceptEnabled ? Color.DarkGray : (acceptFocused ? Color.Yellow : Color.LightGreen);
            string acceptText = acceptFocused ? "> Accept Mission <" : "  Accept Mission  ";
            spriteBatch.DrawString(_fonts[1], acceptText, new Vector2(50, buttonY), acceptColor);

            bool backFocused = _focusedControl == 2;
            Color backColor = backFocused ? Color.Yellow : Color.LightGray;
            string backText = backFocused ? "> Back <" : "  Back  ";
            spriteBatch.DrawString(_fonts[1], backText, new Vector2(320, buttonY), backColor);

            spriteBatch.DrawString(_fonts[1], "U/D Select   |   Tab = Switch   |   Enter = Accept   |   Esc = Overview   |   M = Game Menu",
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
        }
    }
}