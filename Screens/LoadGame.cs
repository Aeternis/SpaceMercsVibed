using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class LoadGameScreen : IScreen
    {
        private enum HitKind { Save, Back }

        private struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        // Dummy save files for now
        private readonly string[] _saveFiles =
        {
            "Save 01 - Chapter 3 - 12:45",
            "Save 02 - Chapter 1 - 03:22",
            "Save 03 - Chapter 5 - 41:07",
            "Empty Slot",
            "Empty Slot"
        };

        private readonly List<HitButton> _buttons = new();
        private int _selectedIndex = 0;
        private bool _hasHover;
        private HitButton _hover;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private readonly IScreen _returnTo;

        public LoadGameScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnTo = null)
        {
            _game = game;
            _fonts = fonts;
            _returnTo = returnTo ?? new MainMenuScreen(game, _fonts);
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
            LayoutButtons();

            if (IsKeyPressed(kb, Keys.Up) || IsKeyPressed(kb, Keys.W))
                _selectedIndex = Math.Max(0, _selectedIndex - 1);
            if (IsKeyPressed(kb, Keys.Down) || IsKeyPressed(kb, Keys.S))
                _selectedIndex = Math.Min(_saveFiles.Length - 1, _selectedIndex + 1);

            int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
            _hasHover = hit >= 0;
            if (_hasHover)
            {
                _hover = _buttons[hit];
                if (_hover.Kind == HitKind.Save)
                    _selectedIndex = _hover.Index;
            }

            bool clicked = UiPointer.LeftPressed(mouse, _previousMouse) && _hasHover;
            if (IsKeyPressed(kb, Keys.Escape) || IsKeyPressed(kb, Keys.Back) ||
                (clicked && _hover.Kind == HitKind.Back))
            {
                _game.ChangeScreen(_returnTo);
            }
            else if (IsKeyPressed(kb, Keys.Enter) || IsKeyPressed(kb, Keys.Space) ||
                     (clicked && _hover.Kind == HitKind.Save))
            {
                // Later: actually load the selected save
            }

            _previousKeyboard = kb;
            _previousMouse = mouse;
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            float y = 160;
            float step = _fonts[1].LineSpacing + 8;
            for (int i = 0; i < _saveFiles.Length; i++)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MeasureStable(_fonts[1], "> " + _saveFiles[i], "  " + _saveFiles[i], 120, y),
                    Kind = HitKind.Save,
                    Index = i
                });
                var row = _buttons[_buttons.Count - 1];
                row.Area.Height = Math.Max(row.Area.Height, (int)Math.Ceiling(step));
                _buttons[_buttons.Count - 1] = row;
                y += step;
            }

            string lead = "Enter = Load   |   ";
            float leadWidth = _fonts[1].MeasureString(lead).X;
            _buttons.Add(new HitButton
            {
                Area = UiPointer.Measure(_fonts[1], "Escape = Back", 100 + leadWidth, 450),
                Kind = HitKind.Back
            });
        }

        private bool IsKeyPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();
            spriteBatch.DrawString(_fonts[0], "LOAD GAME", new Vector2(100, 80), Color.White);

            bool backHot = _hasHover && _hover.Kind == HitKind.Back;
            float y = 160;
            float step = _fonts[1].LineSpacing + 8;
            for (int i = 0; i < _saveFiles.Length; i++)
            {
                bool hot = i == _selectedIndex && !backHot;
                Color color = hot ? Color.Yellow : Color.Gray;
                string prefix = hot ? "> " : "  ";
                spriteBatch.DrawString(_fonts[1], prefix + _saveFiles[i], new Vector2(120, y), color);
                y += step;
            }

            string lead = "Enter = Load   |   ";
            spriteBatch.DrawString(_fonts[1], lead, new Vector2(100, 450), Color.DarkGray);
            spriteBatch.DrawString(_fonts[1], "Escape = Back",
                new Vector2(100 + _fonts[1].MeasureString(lead).X, 450), backHot ? Color.Yellow : Color.DarkGray);
        }
    }
}
