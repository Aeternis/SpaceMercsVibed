using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class HangarScreen : IScreen
    {
        private enum HitKind { Menu, Ship, Refit, Back }

        private struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private readonly List<HitButton> _buttons = new();
        private int _selectedIndex = 0;
        private int _focusedControl = 0; // 0 = ship list, 1 = Refit button, 2 = Back button
        private bool _hasHover;
        private HitButton _hover;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;

        public HangarScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();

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
            var mouse = Mouse.GetState();
            var ships = _game.Company.Ships;

            if (IsPressed(kb, Keys.Tab))
                _focusedControl = (_focusedControl + 1) % 3;

            if (_focusedControl == 0 && ships.Count > 0)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _selectedIndex = Math.Max(0, _selectedIndex - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _selectedIndex = Math.Min(ships.Count - 1, _selectedIndex + 1);
            }
            else
            {
                if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _focusedControl = 1;

                if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _focusedControl = 2;
            }

            LayoutButtons();
            int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
            _hasHover = hit >= 0;
            if (_hasHover)
            {
                _hover = _buttons[hit];
                if (_hover.Kind == HitKind.Ship)
                {
                    _focusedControl = 0;
                    _selectedIndex = _hover.Index;
                }
                else if (_hover.Kind == HitKind.Refit)
                    _focusedControl = 1;
                else if (_hover.Kind == HitKind.Back)
                    _focusedControl = 2;
            }

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.M) || (clicked && _hover.Kind == HitKind.Menu))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                ActivateFocused();
            else if (clicked && _hover.Kind == HitKind.Refit)
                ActivateRefit();
            else if (clicked && _hover.Kind == HitKind.Back)
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void ActivateFocused()
        {
            if (_focusedControl == 1)
                ActivateRefit();
            else if (_focusedControl == 2)
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
        }

        private void ActivateRefit()
        {
            var ships = _game.Company.Ships;
            if (ships.Count > 0 && _selectedIndex >= 0)
                _game.ChangeScreen(new PlaceholderScreen(_game, _fonts, "Refit Ship", this));
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            var viewport = _game.GraphicsDevice.Viewport;
            _buttons.Add(new HitButton
            {
                Area = UiPointer.Measure(_fonts[1], "Game Menu (M)", 40, 25),
                Kind = HitKind.Menu
            });

            int leftX = 50;
            int listStartY = 90;
            int rightX = viewport.Width / 2 + 20;
            float rowWidth = Math.Max(40, rightX - leftX - 16);
            var ships = _game.Company.Ships;
            for (int i = 0; i < ships.Count; i++)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(leftX, listStartY + i * 32, rowWidth, 32),
                    Kind = HitKind.Ship,
                    Index = i
                });
            }

            float buttonY = viewport.Height - 70;
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], "> Refit Ship <", "  Refit Ship  ", 50, buttonY),
                Kind = HitKind.Refit
            });
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], "> Back <", "  Back  ", 280, buttonY),
                Kind = HitKind.Back
            });
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25), menuHot ? Color.Yellow : Color.Gray);
            spriteBatch.DrawString(_fonts[0], "HANGAR", new Vector2(width / 2 - 50, 25), Color.White);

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
                foreach (ShipComponent c in ship.components)
                {
                    if (ArmorStr.Length > 0) ArmorStr += " | ";
                    ArmorStr += c.Armor;
                    if (StructureStr.Length > 0) StructureStr += " | ";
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
                    if (c.Weapons.Count + c.Modules.Count == 0)
                    {
                        DrawStat(spriteBatch, "-", "(NO EQUIPMENT)", rightX + 3, ref detailY);
                    }
                    else
                    {
                        foreach (ShipWeapon w in c.Weapons)
                        {
                            DrawStat(spriteBatch, "-", w.DisplayName(), rightX + 3, ref detailY);
                        }
                        foreach (ShipModule m in c.Modules)
                        {
                            DrawStat(spriteBatch, "-", m.DisplayName(), rightX + 3, ref detailY);
                        }
                    }
                }
            }
            else
            {
                spriteBatch.DrawString(_fonts[1], "Select a ship to view details.", new Vector2(rightX, detailY), Color.Gray);
            }

            float buttonY = height - 70;

            bool refitFocused = _focusedControl == 1;
            bool refitEnabled = ships.Count > 0 && _selectedIndex >= 0;
            Color refitColor = !refitEnabled ? Color.DarkGray :
                               refitFocused ? Color.Yellow : Color.LightGray;
            string refitText = refitFocused ? "> Refit Ship <" : "  Refit Ship  ";
            spriteBatch.DrawString(_fonts[1], refitText, new Vector2(50, buttonY), refitColor);

            bool backFocused = _focusedControl == 2;
            Color backColor = backFocused ? Color.Yellow : Color.LightGray;
            string backText = backFocused ? "> Back <" : "  Back  ";
            spriteBatch.DrawString(_fonts[1], backText, new Vector2(280, buttonY), backColor);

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
