using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class HangarScreen : IScreen
    {
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private int _selectedIndex = 0;
        private int _focusedControl = 0; // 0 = ship list, 1 = Refit button, 2 = Back button
        private KeyboardState _prevKeyboard;

        public HangarScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();

            var ships = _game.Company.Ships;
            if (ships.Count == 0)
                _selectedIndex = -1;
            else
                _selectedIndex = Math.Clamp(_selectedIndex, 0, ships.Count - 1);
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var ships = _game.Company.Ships;

            // Switch between list and buttons
            if (IsPressed(kb, Keys.Tab))
            {
                _focusedControl = (_focusedControl + 1) % 3;
            }

            if (_focusedControl == 0 && ships.Count > 0)
            {
                // Navigate ship list
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _selectedIndex = Math.Max(0, _selectedIndex - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _selectedIndex = Math.Min(ships.Count - 1, _selectedIndex + 1);
            }
            else
            {
                // Navigate between Refit and Back
                if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _focusedControl = 1; // Refit

                if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _focusedControl = 2; // Back
            }

            // Confirm
            if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
            {
                if (_focusedControl == 1 && ships.Count > 0 && _selectedIndex >= 0)
                {
                    // Refit button → placeholder for now
                    _game.ChangeScreen(new PlaceholderScreen(_game, _fonts, "Refit Ship", this));
                }
                else if (_focusedControl == 2)
                {
                    _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                }
            }

            // Escape always returns to Overview
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
            {
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            }

            // Game Menu (M key for consistency with Ready Room)
            if (IsPressed(kb, Keys.M))
            {
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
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
            spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25), Color.Gray);
            spriteBatch.DrawString(_fonts[0], "HANGAR", new Vector2(width / 2 - 50, 25), Color.White);

            // ===== Left Panel – Ship List =====
            int leftX = 50;
            int listStartY = 90;

            spriteBatch.DrawString(_fonts[0], "Ships", new Vector2(leftX, listStartY - 35), Color.CornflowerBlue);

            var ships = _game.Company.Ships;

            if (ships.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(No ships in hangar)", new Vector2(leftX, listStartY), Color.Gray);
            }
            else
            {
                for (int i = 0; i < ships.Count; i++)
                {
                    bool selected = (i == _selectedIndex && _focusedControl == 0);
                    Color color = selected ? Color.Yellow : Color.LightGray;
                    string prefix = selected ? "> " : "  ";

                    string displayName = ships[i].DisplayName();

                    spriteBatch.DrawString(_fonts[1], prefix + displayName,
                        new Vector2(leftX, listStartY + i * 32), color);
                }
            }

            // ===== Right Panel – Ship Details =====
            int rightX = width / 2 + 20;
            int detailY = 90;

            spriteBatch.DrawString(_fonts[0], "Ship Details", new Vector2(rightX, detailY - 35), Color.CornflowerBlue);

            if (ships.Count > 0 && _selectedIndex >= 0 && _selectedIndex < ships.Count)
            {
                var ship = ships[_selectedIndex];

                DrawStat(spriteBatch, "Name:", ship.DisplayName(), rightX, ref detailY);
                DrawStat(spriteBatch, "Identifier:", ship.Identifier, rightX, ref detailY);

                detailY += 10;
                string ArmorStr = "";
                string StructureStr = "";
                foreach(ShipComponent c in ship.components)
                {
                    if(ArmorStr.Length > 0) ArmorStr += " | ";
                    ArmorStr += c.Armor;
                    if(StructureStr.Length > 0) StructureStr += " | ";
                    StructureStr += c.Structure;
                }

                DrawStat(spriteBatch, "Armor:", $"{ArmorStr}", rightX, ref detailY);
                DrawStat(spriteBatch, "Structure:", $"{StructureStr}", rightX, ref detailY);

                detailY += 10;

                DrawStat(spriteBatch, "POOLS:", $"WEP: {ship.WeaponPower} / {ship.MaxWeaponPower} | ENG: {ship.EnginePower} / {ship.MaxEnginePower} | CPU: {ship.ComputerPower} / {ship.MaxComputerPower}", rightX, ref detailY);

                detailY += 20;

                DrawSubHeader(spriteBatch, "---- COMPONENTS ---- ", rightX, ref detailY);
                foreach (ShipComponent c in ship.components)
                {
                    DrawStat(spriteBatch, c.Name, "", rightX, ref detailY);
                    detailY += 10;
                    if(c.Weapons.Count + c.Modules.Count == 0)
                    {
                        DrawStat(spriteBatch, "-", "(NO EQUIPMENT)", rightX+3, ref detailY);
                    } else
                    { 
                        foreach (ShipWeapon w in c.Weapons)
                        {
                            DrawStat(spriteBatch, "-", w.DisplayName(), rightX+3, ref detailY);   
                        }
                        foreach (ShipModule m in c.Modules)
                        {
                            DrawStat(spriteBatch, "-", m.DisplayName(), rightX+3, ref detailY);      
                        }
                    }
                }

            }
            else
            {
                spriteBatch.DrawString(_fonts[1], "Select a ship to view details.", new Vector2(rightX, detailY), Color.Gray);
            }

            // ===== Bottom Buttons =====
            float buttonY = height - 70;

            // Refit button
            bool refitFocused = _focusedControl == 1;
            bool refitEnabled = ships.Count > 0 && _selectedIndex >= 0;
            Color refitColor = !refitEnabled ? Color.DarkGray :
                               refitFocused ? Color.Yellow : Color.LightGray;
            string refitText = refitFocused ? "> Refit Ship <" : "  Refit Ship  ";
            spriteBatch.DrawString(_fonts[1], refitText, new Vector2(50, buttonY), refitColor);

            // Back button
            bool backFocused = _focusedControl == 2;
            Color backColor = backFocused ? Color.Yellow : Color.LightGray;
            string backText = backFocused ? "> Back <" : "  Back  ";
            spriteBatch.DrawString(_fonts[1], backText, new Vector2(280, buttonY), backColor);

            // Hint
            spriteBatch.DrawString(_fonts[1], "U/D Select Ship   |   Tab = Switch controls   |   Enter = Activate   |   Esc = Overview   |   M = Game Menu",
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
        }

        private void DrawStat(SpriteBatch sb, string label, string value, int x, ref int y)
        {
            sb.DrawString(_fonts[1], label, new Vector2(x, y), Color.Gray);
            sb.DrawString(_fonts[1], value, new Vector2(x + 180, y), Color.White);
            y += 32;
        }
        private void DrawSubHeader(SpriteBatch sb, string label, int x, ref int y)
        {
            sb.DrawString(_fonts[1], label, new Vector2(x, y), Color.Gray);
            y += 32;
        }
    }

}