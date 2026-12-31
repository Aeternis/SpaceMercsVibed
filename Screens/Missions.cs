using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceMercsVibed
{
    public class MissionsScreen : IScreen
    {
        private enum HitKind { Menu, Mission, Accept, Back }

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
        private int _focusedControl = 0; // 0 = list, 1 = Accept button, 2 = Back
        private bool _hasHover;
        private HitButton _hover;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;

        public MissionsScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            var missions = AvailableMissions();
            if (missions.Count == 0) _selectedIndex = -1;
            else _selectedIndex = Math.Clamp(_selectedIndex, 0, missions.Count - 1);
        }

        public void Unload() { }

        private List<Mission> AvailableMissions()
        {
            return _game.Company.Missions
                .Where(m => _game.Company.IsPosted(m))
                .ToList();
        }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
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

            LayoutButtons(missions);
            int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
            _hasHover = hit >= 0;
            if (_hasHover)
                _hover = _buttons[hit];

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.M) || (clicked && _hover.Kind == HitKind.Menu))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                ActivateFocused(missions);
            else if (clicked && _hover.Kind == HitKind.Mission)
            {
                _focusedControl = 0;
                _selectedIndex = _hover.Index;
            }
            else if (clicked && _hover.Kind == HitKind.Accept)
            {
                _focusedControl = 1;
                AcceptSelected(missions);
            }
            else if (clicked && _hover.Kind == HitKind.Back)
            {
                _focusedControl = 2;
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            }

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void ActivateFocused(List<Mission> missions)
        {
            if (_focusedControl == 1)
                AcceptSelected(missions);
            else if (_focusedControl == 2)
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
        }

        private void AcceptSelected(List<Mission> missions)
        {
            if (missions.Count > 0 && _selectedIndex >= 0 && _selectedIndex < missions.Count)
                _game.ChangeScreen(new MissionDeployScreen(_game, _fonts, missions[_selectedIndex]));
        }

        private void LayoutButtons(List<Mission> missions)
        {
            _buttons.Clear();
            var viewport = _game.GraphicsDevice.Viewport;
            _buttons.Add(new HitButton
            {
                Area = UiPointer.Measure(_fonts[0], "Game Menu (M)", 40, 25),
                Kind = HitKind.Menu
            });

            int leftX = 50;
            int listY = 90;
            int rightX = viewport.Width / 2 + 20;
            float rowWidth = Math.Max(40, rightX - leftX - 16);
            for (int i = 0; i < missions.Count; i++)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(leftX, listY + i * 48, rowWidth, 48),
                    Kind = HitKind.Mission,
                    Index = i
                });
            }

            float buttonY = viewport.Height - 70;
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], "> Accept Mission <", "  Accept Mission  ", 50, buttonY),
                Kind = HitKind.Accept
            });
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], "> Back <", "  Back  ", 320, buttonY),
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
            spriteBatch.DrawString(_fonts[0], "Game Menu (M)", new Vector2(40, 25), menuHot ? Color.Yellow : Color.Gray);
            spriteBatch.DrawString(_fonts[0], "MISSIONS", new Vector2(width / 2 - 60, 25), Color.White);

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
                    bool selected = i == _selectedIndex;
                    bool hovered = _hasHover && _hover.Kind == HitKind.Mission && _hover.Index == i;
                    bool listFocused = selected && _focusedControl == 0;
                    Color color = (hovered || listFocused) ? Color.Yellow : selected ? Color.White : Color.LightGray;
                    string prefix = listFocused ? "> " : (selected ? "* " : "  ");

                    var m = missions[i];
                    spriteBatch.DrawString(_fonts[1], prefix + m.Name, new Vector2(leftX, listY + i * 48), color);

                    string sub = $"    Diff {m.Difficulty}  |  {m.CombatEstimate()}  |  {m.Duration} days  |  Pay {m.Pay}";
                    Color subColor = (hovered || listFocused) ? Color.Yellow : selected ? Color.Gray : Color.DarkGray;
                    spriteBatch.DrawString(_fonts[1], sub, new Vector2(leftX, listY + i * 48 + 22),
                        subColor, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
                }
            }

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
                spriteBatch.DrawString(_fonts[1], $"Difficulty: {m.Difficulty}    {m.CombatEstimate()}", new Vector2(rightX, detailY), Color.Orange);
                detailY += 32;
                spriteBatch.DrawString(_fonts[1], $"Duration: {m.Duration} days", new Vector2(rightX, detailY), Color.LightBlue);
                detailY += 32;
                spriteBatch.DrawString(_fonts[1], $"Max Ships: {m.MaxShips}", new Vector2(rightX, detailY), Color.Gray);
            }

            float buttonY = height - 70;

            bool acceptFocused = _focusedControl == 1;
            bool acceptLit = acceptFocused || (_hasHover && _hover.Kind == HitKind.Accept);
            bool acceptEnabled = missions.Count > 0 && _selectedIndex >= 0;
            Color acceptColor = !acceptEnabled ? Color.DarkGray : (acceptLit ? Color.Yellow : Color.LightGreen);
            string acceptText = acceptFocused ? "> Accept Mission <" : "  Accept Mission  ";
            spriteBatch.DrawString(_fonts[1], acceptText, new Vector2(50, buttonY), acceptColor);

            bool backFocused = _focusedControl == 2;
            bool backLit = backFocused || (_hasHover && _hover.Kind == HitKind.Back);
            Color backColor = backLit ? Color.Yellow : Color.LightGray;
            string backText = backFocused ? "> Back <" : "  Back  ";
            spriteBatch.DrawString(_fonts[1], backText, new Vector2(320, buttonY), backColor);

            spriteBatch.DrawString(_fonts[1], "U/D Select   |   Tab = Switch   |   Enter = Accept   |   Esc = Overview   |   M = Game Menu",
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
        }
    }
}
