using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class InGameMenuScreen : IScreen
    {
        enum Popup { None, Save, Overwrite }

        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;
        private int _selected = 0;
        private int _hovered = -1;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;
        private SpriteFont _titleFont;
        private IScreen _returnScreen;
        private Texture2D _pixel;

        private Popup _popup = Popup.None;
        private string _saveName = "";
        private string _error = "";
        private int _saveFocus = -1;
        private readonly List<SaveEntry> _recent = new();

        private Rectangle _panel;
        private Rectangle _nameBox;
        private Rectangle _saveButton;
        private Rectangle _cancelButton;
        private Rectangle _overwriteButton;
        private Rectangle _overwriteCancel;
        private readonly List<Rectangle> _recentAreas = new();

        private readonly string[] _options =
        {
            "Resume",
            "Save and Quit",
            "Load Game",
            "Datasphere",
            "Settings",
            "Quit to Main Menu"
        };
        private Rectangle[] _buttonAreas =
        {
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle(),
            new Rectangle()
        };

        public InGameMenuScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnScreen = null)
        {
            _game = game;
            _fonts = fonts;
            _returnScreen = returnScreen ?? new OverviewScreen(game, _fonts);
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            _titleFont = _game.Content.Load<SpriteFont>("BrunoAceSC");
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            if (!IsEnabled(_selected))
                _selected = NextEnabled(_selected, 1);
        }

        public void Unload()
        {
            _pixel?.Dispose();
            _pixel = null;
        }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();

            if (_popup != Popup.None)
            {
                LayoutPopup();
                UpdatePopup(kb, mouse);
                _prevKeyboard = kb;
                _prevMouse = mouse;
                return;
            }

            LayoutButtons();
            if (!IsEnabled(_selected))
                _selected = NextEnabled(_selected, 1);

            if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                _selected = NextEnabled(_selected, -1);

            if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                _selected = NextEnabled(_selected, 1);

            int hover = HitTest(mouse.Position);
            _hovered = hover >= 0 && IsEnabled(hover) ? hover : -1;

            if (IsPressed(kb, Keys.Escape))
                _game.ChangeScreen(_returnScreen);
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                Activate(_selected);
            else if (IsLeftMouseButtonPressed(mouse) && _hovered >= 0)
            {
                _selected = _hovered;
                Activate(_hovered);
            }

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        void UpdatePopup(KeyboardState kb, MouseState mouse)
        {
            bool clicked = IsLeftMouseButtonPressed(mouse);
            if (_popup == Popup.Overwrite)
            {
                if (IsPressed(kb, Keys.Escape))
                {
                    _popup = Popup.Save;
                    return;
                }
                if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Tab))
                    _saveFocus = _saveFocus == 0 ? 1 : 0;
                else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                {
                    if (_saveFocus == 0)
                        CommitSave();
                    else
                        _popup = Popup.Save;
                    return;
                }
                if (clicked && _overwriteButton.Contains(mouse.Position))
                {
                    _saveFocus = 0;
                    CommitSave();
                }
                else if (clicked && _overwriteCancel.Contains(mouse.Position))
                {
                    _saveFocus = 1;
                    _popup = Popup.Save;
                }
                return;
            }

            if (IsPressed(kb, Keys.Escape))
            {
                _popup = Popup.None;
                return;
            }
            if (IsPressed(kb, Keys.Tab) || IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.Right))
                _saveFocus = _saveFocus == 0 ? 1 : 0;
            else if (IsPressed(kb, Keys.Enter))
            {
                if (_saveFocus == 1)
                    _popup = Popup.None;
                else
                    AskSave();
                return;
            }
            else
                TypeName(kb);

            if (!clicked)
                return;
            for (int i = 0; i < _recentAreas.Count && i < _recent.Count; i++)
            {
                if (_recentAreas[i].Contains(mouse.Position))
                {
                    _saveName = _recent[i].Name ?? "";
                    _error = "";
                    return;
                }
            }
            if (_saveButton.Contains(mouse.Position))
            {
                _saveFocus = 0;
                AskSave();
            }
            else if (_cancelButton.Contains(mouse.Position))
            {
                _saveFocus = 1;
                _popup = Popup.None;
            }
        }

        void TypeName(KeyboardState kb)
        {
            bool shift = kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift);
            bool control = kb.IsKeyDown(Keys.LeftControl) || kb.IsKeyDown(Keys.RightControl);
            if (!control)
            {
                foreach (Keys key in Enum.GetValues(typeof(Keys)))
                {
                    if (!IsPressed(kb, key))
                        continue;
                    char? c = KeyToChar(key, shift);
                    if (c.HasValue && _saveName.Length < 64)
                    {
                        _saveName += c.Value;
                        _error = "";
                    }
                }
            }
            if (IsPressed(kb, Keys.Back) && _saveName.Length > 0)
            {
                _saveName = _saveName.Substring(0, _saveName.Length - 1);
                _error = "";
            }
        }

        static char? KeyToChar(Keys key, bool shift)
        {
            if (key >= Keys.A && key <= Keys.Z)
            {
                char c = (char)('a' + (key - Keys.A));
                return shift ? char.ToUpper(c) : c;
            }
            if (key >= Keys.D0 && key <= Keys.D9)
            {
                if (!shift)
                    return (char)('0' + (key - Keys.D0));
                if (key == Keys.D9)
                    return '(';
                if (key == Keys.D0)
                    return ')';
                return null;
            }
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
                return (char)('0' + (key - Keys.NumPad0));
            if (key == Keys.Space)
                return ' ';
            if (key == Keys.OemMinus)
                return shift ? '_' : '-';
            if (key == Keys.OemPeriod || key == Keys.Decimal)
                return '.';
            return null;
        }

        void AskSave()
        {
            if (!NameIsValid())
                return;
            if (SaveLibrary.Exists(_saveName))
            {
                _popup = Popup.Overwrite;
                _saveFocus = 0;
                return;
            }
            CommitSave();
        }

        void CommitSave()
        {
            try
            {
                SaveLibrary.Write(_game.Company, _saveName);
                _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
            }
            catch (Exception)
            {
                _error = "Could not save the game.";
                _popup = Popup.Save;
            }
        }

        bool NameIsValid()
        {
            return SaveLibrary.TryStem(_saveName, out _);
        }

        void OpenSave()
        {
            if (CombatActive())
                return;
            _popup = Popup.Save;
            _saveName = "";
            _error = "";
            _saveFocus = 0;
            _recent.Clear();
            List<SaveEntry> all = SaveLibrary.List();
            for (int i = 0; i < all.Count && i < 10; i++)
                _recent.Add(all[i]);
        }

        bool CombatActive()
        {
            return _game.Company != null && _game.Company.ActiveEncounter != null;
        }

        bool IsEnabled(int index)
        {
            if (index == 1)
                return !CombatActive();
            if (index == 2)
                return SaveLibrary.HasAny();
            return index >= 0 && index < _options.Length;
        }

        int NextEnabled(int from, int direction)
        {
            int i = from;
            for (int step = 0; step < _options.Length; step++)
            {
                i += direction;
                if (i < 0 || i >= _options.Length)
                    return from;
                if (IsEnabled(i))
                    return i;
            }
            return from;
        }

        private void LayoutButtons()
        {
            for (int i = 0; i < _options.Length; i++)
            {
                string marked = $"> {_options[i]} <";
                string plain = $"  {_options[i]}";
                Vector2 markedSize = _fonts[0].MeasureString(marked);
                Vector2 plainSize = _fonts[0].MeasureString(plain);
                float w = Math.Max(markedSize.X, plainSize.X);
                float h = Math.Max(markedSize.Y, plainSize.Y);
                _buttonAreas[i] = MakeRect(120, 160 + i * 40, w, h);
            }
        }

        void LayoutPopup()
        {
            Viewport view = _game.GraphicsDevice.Viewport;
            int rowH = _fonts[1].LineSpacing + 4;
            if (rowH < 20)
                rowH = 20;
            int w = 640;
            int h = 168 + Math.Max(1, _recent.Count) * rowH + 88;
            int x = (view.Width - w) / 2;
            int y = (view.Height - h) / 2;
            if (y < 24)
                y = 24;
            _panel = new Rectangle(x, y, w, h);
            _nameBox = new Rectangle(x + 36, y + 92, w - 72, 32);
            _recentAreas.Clear();
            int listTop = _nameBox.Bottom + 16;
            for (int i = 0; i < _recent.Count && i < 10; i++)
                _recentAreas.Add(new Rectangle(x + 36, listTop + i * rowH, w - 72, rowH));
            int by = _panel.Bottom - 52;
            _saveButton = new Rectangle(x + 36, by, 160, 32);
            _cancelButton = new Rectangle(x + 220, by, 160, 32);

            int ow = 520;
            int oh = 170;
            int ox = (view.Width - ow) / 2;
            int oy = (view.Height - oh) / 2;
            _overwriteButton = new Rectangle(ox + 36, oy + oh - 56, 180, 32);
            _overwriteCancel = new Rectangle(ox + 240, oy + oh - 56, 160, 32);
        }

        private int HitTest(Point pos)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _buttonAreas.Length; i++)
            {
                Rectangle rect = _buttonAreas[i];
                if (rect.Width <= 0 || !rect.Contains(pos))
                    continue;

                float dx = pos.X - (rect.X + rect.Width / 2f);
                float dy = pos.Y - (rect.Y + rect.Height / 2f);
                float dist = dx * dx + dy * dy;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }
            return best;
        }

        private static Rectangle MakeRect(float x, float y, float w, float h)
        {
            return new Rectangle(
                (int)Math.Floor(x),
                (int)Math.Floor(y),
                Math.Max(1, (int)Math.Ceiling(w)),
                Math.Max(1, (int)Math.Ceiling(h)));
        }

        private void Activate(int index)
        {
            if (!IsEnabled(index))
                return;
            switch (index)
            {
                case 0:
                    _game.ChangeScreen(_returnScreen);
                    break;
                case 1:
                    OpenSave();
                    break;
                case 2:
                    _game.ChangeScreen(new LoadGameScreen(_game, _fonts, _returnScreen, true));
                    break;
                case 3:
                    _game.ChangeScreen(new DatasphereScreen(_game, _fonts, _returnScreen));
                    break;
                case 4:
                    _game.ChangeScreen(new SettingsScreen(_game, _fonts, _returnScreen));
                    break;
                case 5:
                    _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
                    break;
            }
        }

        private bool IsLeftMouseButtonPressed(MouseState current)
        {
            return current.LeftButton == ButtonState.Pressed &&
                   _prevMouse.LeftButton == ButtonState.Released;
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();
            MainMenuScreen.DrawGameTitle(spriteBatch, _titleFont, 160f);

            for (int i = 0; i < _options.Length; i++)
            {
                bool enabled = IsEnabled(i);
                bool selected = i == _selected;
                bool lit = enabled && (selected || i == _hovered);
                Color c = !enabled ? Color.DarkGray : lit ? Color.Yellow : Color.Gray;
                string text = selected ? $"> {_options[i]} <" : $"  {_options[i]}";
                Vector2 size = _fonts[0].MeasureString(text);
                Rectangle area = _buttonAreas[i];
                Vector2 pos = new Vector2(area.X, area.Y + (area.Height - size.Y) / 2f);
                spriteBatch.DrawString(_fonts[0], text, pos, c);
            }

            if (_popup != Popup.None)
            {
                LayoutPopup();
                DrawSavePopup(spriteBatch);
            }
            if (_popup == Popup.Overwrite)
                DrawOverwrite(spriteBatch);
        }

        void DrawSavePopup(SpriteBatch spriteBatch)
        {
            Viewport view = _game.GraphicsDevice.Viewport;
            Fill(spriteBatch, new Rectangle(0, 0, view.Width, view.Height), new Color(0, 0, 0, 150));
            Fill(spriteBatch, _panel, new Color(8, 10, 16));
            DrawRect(spriteBatch, _panel, new Color(96, 108, 124));
            spriteBatch.DrawString(_fonts[0], "Save and Quit", new Vector2(_panel.X + 36, _panel.Y + 18), Color.White);
            spriteBatch.DrawString(_fonts[1], "Save name", new Vector2(_panel.X + 36, _panel.Y + 64), Color.Gray);
            DrawRect(spriteBatch, _nameBox, Color.Gray);
            string shown = _saveName + "_";
            spriteBatch.DrawString(_fonts[1], shown, new Vector2(_nameBox.X + 8, _nameBox.Y + 4), Color.White);

            Point mouse = Mouse.GetState().Position;
            for (int i = 0; i < _recent.Count && i < _recentAreas.Count; i++)
            {
                Rectangle area = _recentAreas[i];
                bool hot = area.Contains(mouse);
                string name = _recent[i].Name ?? "";
                spriteBatch.DrawString(_fonts[1], "  " + name, new Vector2(area.X, area.Y), hot ? Color.Yellow : Color.Gray);
            }

            bool valid = NameIsValid();
            bool saveChosen = _saveFocus == 0;
            bool cancelChosen = _saveFocus == 1;
            bool saveLit = valid && (saveChosen || _saveButton.Contains(mouse));
            bool cancelLit = cancelChosen || _cancelButton.Contains(mouse);
            spriteBatch.DrawString(_fonts[1], saveChosen ? "> Save <" : "  Save", new Vector2(_saveButton.X, _saveButton.Y), valid ? (saveLit ? Color.Yellow : Color.LightGray) : Color.DarkGray);
            spriteBatch.DrawString(_fonts[1], cancelChosen ? "> Cancel <" : "  Cancel", new Vector2(_cancelButton.X, _cancelButton.Y), cancelLit ? Color.Yellow : Color.LightGray);
            if (!string.IsNullOrEmpty(_error))
                spriteBatch.DrawString(_fonts[1], _error, new Vector2(_panel.X + 36, _saveButton.Y - 24), Color.Orange);
        }

        void DrawOverwrite(SpriteBatch spriteBatch)
        {
            Viewport view = _game.GraphicsDevice.Viewport;
            Fill(spriteBatch, new Rectangle(0, 0, view.Width, view.Height), new Color(0, 0, 0, 140));
            int w = 520;
            int h = 170;
            var panel = new Rectangle((view.Width - w) / 2, (view.Height - h) / 2, w, h);
            Fill(spriteBatch, panel, new Color(8, 10, 16));
            DrawRect(spriteBatch, panel, new Color(96, 108, 124));
            spriteBatch.DrawString(_fonts[1], "This will overwrite the existing save.", new Vector2(panel.X + 28, panel.Y + 36), Color.White);
            Point mouse = Mouse.GetState().Position;
            bool yesChosen = _saveFocus == 0;
            bool noChosen = _saveFocus == 1;
            bool yesLit = yesChosen || _overwriteButton.Contains(mouse);
            bool noLit = noChosen || _overwriteCancel.Contains(mouse);
            spriteBatch.DrawString(_fonts[1], yesChosen ? "> Overwrite <" : "  Overwrite", new Vector2(_overwriteButton.X, _overwriteButton.Y), yesLit ? Color.Yellow : Color.LightGray);
            spriteBatch.DrawString(_fonts[1], noChosen ? "> Cancel <" : "  Cancel", new Vector2(_overwriteCancel.X, _overwriteCancel.Y), noLit ? Color.Yellow : Color.LightGray);
        }

        void Fill(SpriteBatch spriteBatch, Rectangle rect, Color color)
        {
            if (_pixel == null || rect.Width < 1 || rect.Height < 1)
                return;
            spriteBatch.Draw(_pixel, rect, color);
        }

        void DrawRect(SpriteBatch spriteBatch, Rectangle rect, Color color)
        {
            if (_pixel == null || rect.Width < 1 || rect.Height < 1)
                return;
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), color);
        }
    }
}
