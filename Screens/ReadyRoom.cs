using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using SpaceMercsVibed;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class ReadyRoomScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private int _selectedIndex = 0;
        private KeyboardState _prevKeyboard;

        public ReadyRoomScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            // Make sure the selection is valid
            if (_game.Company.Pilots.Count == 0)
                _selectedIndex = -1;
            else
                _selectedIndex = Math.Clamp(_selectedIndex, 0, _game.Company.Pilots.Count - 1);
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var pilots = _game.Company.Pilots;

            // Navigation in the list
            if (pilots.Count > 0)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _selectedIndex = Math.Max(0, _selectedIndex - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _selectedIndex = Math.Min(pilots.Count - 1, _selectedIndex + 1);
            }

            // Back to Overview
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
            {
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            }

            // Open In-Game Menu
            if (IsPressed(kb, Keys.Tab) || (IsPressed(kb, Keys.Enter) && kb.IsKeyDown(Keys.LeftControl)))
            {
                // Optional: you can also make a dedicated key later
            }

            // Top-left Game Menu button (we'll treat Left Ctrl + M or just make Escape open it? 
            // For consistency with Overview, let's use a dedicated key or the same pattern)
            // For now: pressing "M" opens the game menu
            if (IsPressed(kb, Keys.M))
            {
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this)); // return to Ready Room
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

            // ===== Top Bar =====
            DrawButton(spriteBatch, "Game Menu", 40, 25, false); // visual only for now
            spriteBatch.DrawString(_fonts[0], "READY ROOM", new Vector2(width / 2 - 80, 25), Color.White);

            // ===== Left Panel – Pilot List =====
            int leftX = 50;
            int listStartY = 90;

            spriteBatch.DrawString(_fonts[0], "Pilots", new Vector2(leftX, listStartY - 35), Color.CornflowerBlue);

            var pilots = _game.Company.Pilots;

            if (pilots.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(No pilots assigned)", new Vector2(leftX, listStartY), Color.Gray);
            }
            else
            {
                for (int i = 0; i < pilots.Count; i++)
                {
                    bool selected = (i == _selectedIndex);
                    Color color = selected ? Color.Yellow : Color.LightGray;
                    string prefix = selected ? "> " : "  ";

                    spriteBatch.DrawString(_fonts[0], prefix + pilots[i].PilotCallsign,
                        new Vector2(leftX, listStartY + i * 32), color);
                }
            }

            // ===== Right Panel – Details =====
            int rightX = width / 2 + 40;
            int detailY = 90;

            spriteBatch.DrawString(_fonts[0], "Pilot Details", new Vector2(rightX, detailY - 35), Color.CornflowerBlue);

            if (pilots.Count > 0 && _selectedIndex >= 0 && _selectedIndex < pilots.Count)
            {
                var pilot = pilots[_selectedIndex];

                spriteBatch.DrawString(_fonts[1], "Name:", new Vector2(rightX, detailY), Color.Gray);
                spriteBatch.DrawString(_fonts[1], pilot.PilotCallsign, new Vector2(rightX + 120, detailY), Color.White);

                detailY += 40;
                spriteBatch.DrawString(_fonts[1], "Experience:", new Vector2(rightX, detailY), Color.Gray);
                spriteBatch.DrawString(_fonts[1], pilot.Experience.ToString("N0"), new Vector2(rightX + 120, detailY), Color.White);

                // Future stats can be added here easily
            }
            else
            {
                spriteBatch.DrawString(_fonts[1], "Select a pilot to view details.", new Vector2(rightX, detailY), Color.Gray);
            }

            // ===== Bottom Bar =====
            float bottomY = height - 60;
            DrawButton(spriteBatch, "Back", 50, bottomY, true); // always show as available

            // Hint
            spriteBatch.DrawString(_fonts[1], "U/D Select Pilot   |   Esc / Back = Overview   |   M = Game Menu",
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
        }

        private void DrawButton(SpriteBatch sb, string text, float x, float y, bool focused)
        {
            string display = focused ? $"[ {text} ]" : $"  {text}  ";
            sb.DrawString(_fonts[1], display, new Vector2(x, y), focused ? Color.Yellow : Color.White);
        }
    }
}