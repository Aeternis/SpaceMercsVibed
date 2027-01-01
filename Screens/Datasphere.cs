using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    public class DatasphereScreen : IScreen
    {
        const int BarWidth = 16;
        const int Arrow = 16;

        enum Zone
        {
            Category = 0,
            Entry = 1,
            Back = 2
        }

        readonly SpaceMercsGame _game;
        readonly SpriteFont[] _fonts;
        readonly IScreen _returnTo;
        readonly bool _fromMainMenu;
        readonly ShipSchematicView _schematic = new();
        readonly string[] _categoryNames = { "Ships", "Modules", "Weapons" };

        DatasphereSnapshot _snap = new();
        Texture2D _pixel;
        KeyboardState _previousKeyboard;
        MouseState _previousMouse;
        Zone _focus = Zone.Category;
        bool _keysOwn = true;
        int _hoverZone = -1;
        int _hoverIndex = -1;
        int _category;
        int _entry = -1;
        int _scroll;
        bool _dragging;
        int _dragGrab;
        int _rowHeight = 22;
        int _visibleRows = 1;
        Ship _preview;
        string _previewKey = "";

        Rectangle _categoryPanel;
        Rectangle _entryPanel;
        Rectangle _detail;
        Rectangle _back;

        public DatasphereScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnTo = null)
        {
            _game = game;
            _fonts = fonts;
            _fromMainMenu = returnTo == null;
            _returnTo = returnTo ?? new MainMenuScreen(game, fonts);
        }

        public void Load()
        {
            _previousKeyboard = Keyboard.GetState();
            _previousMouse = Mouse.GetState();
            if (_fromMainMenu)
                _game.Stars.Load(_game.GraphicsDevice);
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _schematic.Attach(_pixel, _fonts[1], _game.Content);
            DataLoader.EnsureCatalogs();
            _snap = DatasphereLibrary.Read();
            _category = 0;
            _entry = _snap.Rows[0] != null && _snap.Rows[0].Count > 0 ? 0 : -1;
            _scroll = 0;
            _focus = Zone.Category;
            _dragging = false;
            _preview = null;
            _previewKey = "";
            RefreshPreview();
        }

        public void Unload()
        {
            _schematic.Hide();
            _pixel?.Dispose();
            _pixel = null;
        }

        public void Update(GameTime gameTime)
        {
            if (_fromMainMenu)
                _game.Stars.Update(gameTime);
            KeyboardState kb = Keyboard.GetState();
            MouseState mouse = Mouse.GetState();
            Layout();

            if (UiInput.Moved(mouse, _previousMouse))
            {
                _hoverZone = -1;
                _hoverIndex = -1;
                int categoryRow = CategoryAt(mouse.Position);
                int entryRow = EntryAt(mouse.Position);
                if (categoryRow >= 0)
                {
                    _hoverZone = 0;
                    _hoverIndex = categoryRow;
                }
                else if (entryRow >= 0)
                {
                    _hoverZone = 1;
                    _hoverIndex = entryRow;
                }
                else if (_back.Contains(mouse.Position))
                    _hoverZone = 2;
                if (_hoverZone >= 0)
                    _keysOwn = false;
            }

            if (IsPressed(kb, Keys.Escape))
            {
                Close();
                return;
            }

            bool allow = UiInput.AllowArrows(mouse, _previousMouse, _hoverZone >= 0);
            bool steered = false;
            if (allow && (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W)))
            {
                MoveVertical(-1);
                steered = true;
            }
            else if (allow && (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S)))
            {
                MoveVertical(1);
                steered = true;
            }
            else if (allow && (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A)))
            {
                CycleFocus(-1);
                steered = true;
            }
            else if (allow && (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D)))
            {
                CycleFocus(1);
                steered = true;
            }
            else if (IsPressed(kb, Keys.Tab))
            {
                CycleFocus(kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift) ? -1 : 1);
                steered = true;
            }
            if (steered)
                ClaimKeys();
            else if (_keysOwn && (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _focus == Zone.Back)
            {
                Close();
                return;
            }

            bool clicked = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
            var rows = CurrentRows();
            bool overflow = rows.Count > _visibleRows;
            if (_entryPanel.Contains(mouse.Position))
            {
                int wheel = mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue;
                int notches = wheel / 120;
                if (notches != 0)
                    ScrollBy(-notches);
            }

            if (!overflow)
                _dragging = false;
            else
            {
                Rectangle up = UpArrow();
                Rectangle down = DownArrow();
                Rectangle thumb = Thumb();
                if (clicked && up.Contains(mouse.Position))
                    ScrollBy(-3);
                else if (clicked && down.Contains(mouse.Position))
                    ScrollBy(3);
                else if (clicked && thumb.Contains(mouse.Position))
                {
                    _dragging = true;
                    _dragGrab = mouse.Y - thumb.Y;
                }
                if (_dragging)
                {
                    if (mouse.LeftButton != ButtonState.Pressed)
                        _dragging = false;
                    else
                        DragThumb(mouse.Y - _dragGrab);
                }
            }

            if (clicked && !_dragging)
            {
                if (_hoverZone == 0)
                {
                    _focus = Zone.Category;
                    SelectCategory(_hoverIndex);
                }
                else if (_hoverZone == 1)
                {
                    _focus = Zone.Entry;
                    _entry = _scroll + _hoverIndex;
                }
                else if (_hoverZone == 2)
                {
                    Close();
                    return;
                }
            }

            RefreshPreview();
            if (_preview != null)
                _schematic.UpdateTip(gameTime, mouse, true);
            else
                _schematic.ClearTip();

            _previousKeyboard = kb;
            _previousMouse = mouse;
        }

        void MoveVertical(int delta)
        {
            if (_focus == Zone.Category)
                SelectCategory(_category + delta);
            else if (_focus == Zone.Entry)
                MoveEntry(delta);
        }

        void SelectCategory(int index)
        {
            if (index < 0)
                index = 0;
            if (index > 2)
                index = 2;
            if (index == _category)
                return;
            _category = index;
            _scroll = 0;
            var rows = CurrentRows();
            _entry = rows.Count > 0 ? 0 : -1;
            _preview = null;
            _previewKey = "";
        }

        void MoveEntry(int delta)
        {
            var rows = CurrentRows();
            if (rows.Count == 0)
                return;
            int next = _entry < 0 ? 0 : _entry + delta;
            if (next < 0)
                next = 0;
            if (next >= rows.Count)
                next = rows.Count - 1;
            _entry = next;
            if (_entry < _scroll)
                _scroll = _entry;
            if (_entry >= _scroll + _visibleRows)
                _scroll = _entry - _visibleRows + 1;
            ScrollBy(0);
        }

        void CycleFocus(int direction)
        {
            int zone = ((int)_focus + direction) % 3;
            if (zone < 0)
                zone += 3;
            _focus = (Zone)zone;
        }

        void Close()
        {
            _game.ChangeScreen(_returnTo);
        }

        void RefreshPreview()
        {
            if (_category != (int)DatasphereCategory.Ships || _entry < 0 || _snap.Rows[0] == null || _entry >= _snap.Rows[0].Count)
            {
                if (_preview != null || _previewKey.Length > 0)
                {
                    _preview = null;
                    _previewKey = "";
                    _schematic.Hide();
                }
                return;
            }
            string key = _snap.Rows[0][_entry].Key;
            if (_previewKey == key)
                return;
            _previewKey = key;
            _preview = null;
            _schematic.Hide();
            if (ShipType.AllShipTypes != null && ShipType.AllShipTypes.TryGetValue(key, out ShipType type))
                _preview = DatasphereLibrary.CatalogCopy(type);
        }

        System.Collections.Generic.List<DatasphereRow> CurrentRows()
        {
            if (_snap.Rows == null || _category < 0 || _category > 2 || _snap.Rows[_category] == null)
                return new System.Collections.Generic.List<DatasphereRow>();
            return _snap.Rows[_category];
        }

        void ScrollBy(int delta)
        {
            int max = CurrentRows().Count - _visibleRows;
            if (max < 0)
                max = 0;
            int next = _scroll + delta;
            if (next < 0)
                next = 0;
            if (next > max)
                next = max;
            _scroll = next;
        }

        void DragThumb(int thumbTop)
        {
            int max = CurrentRows().Count - _visibleRows;
            if (max < 1)
            {
                _scroll = 0;
                return;
            }
            Rectangle track = Track();
            int thumbH = ThumbHeight(track.Height);
            int travel = track.Height - thumbH;
            if (travel < 1)
            {
                _scroll = 0;
                return;
            }
            float t = (thumbTop - track.Y) / (float)travel;
            if (t < 0f)
                t = 0f;
            if (t > 1f)
                t = 1f;
            _scroll = (int)MathF.Round(t * max);
        }

        void Layout()
        {
            Viewport view = _game.GraphicsDevice.Viewport;
            _rowHeight = _fonts[1].LineSpacing;
            if (_rowHeight < 20)
                _rowHeight = 20;
            int margin = 36;
            int top = 116;
            int bottom = view.Height - 84;
            if (bottom < top + 80)
                bottom = top + 80;
            int height = bottom - top;
            int col1 = 280;
            int col2 = 340;
            int gap = 18;
            _categoryPanel = new Rectangle(margin, top, col1, height);
            _entryPanel = new Rectangle(_categoryPanel.Right + gap, top, col2, height);
            int detailX = _entryPanel.Right + gap;
            _detail = new Rectangle(detailX, top, Math.Max(80, view.Width - margin - detailX), height);
            _back = UiChrome.Measure(_fonts[1], "Back", margin, view.Height - 70);
            int inner = _entryPanel.Height - 16;
            _visibleRows = inner / _rowHeight;
            if (_visibleRows < 1)
                _visibleRows = 1;
            ScrollBy(0);
        }

        int CategoryAt(Point pos)
        {
            for (int i = 0; i < _categoryNames.Length; i++)
            {
                if (CategoryRow(i).Contains(pos))
                    return i;
            }
            return -1;
        }

        int EntryAt(Point pos)
        {
            var rows = CurrentRows();
            int shown = Math.Min(_visibleRows, rows.Count - _scroll);
            for (int i = 0; i < shown; i++)
            {
                if (EntryRow(i).Contains(pos))
                    return i;
            }
            return -1;
        }

        Rectangle CategoryRow(int index)
        {
            return new Rectangle(_categoryPanel.X + 8, _categoryPanel.Y + 8 + index * _rowHeight, Math.Max(1, _categoryPanel.Width - 16), _rowHeight);
        }

        Rectangle EntryRow(int visibleIndex)
        {
            int width = _entryPanel.Width - 16;
            if (CurrentRows().Count > _visibleRows)
                width -= BarWidth + 6;
            return new Rectangle(_entryPanel.X + 8, _entryPanel.Y + 8 + visibleIndex * _rowHeight, Math.Max(1, width), _rowHeight);
        }

        Rectangle BarColumn()
        {
            return new Rectangle(_entryPanel.Right - BarWidth, _entryPanel.Y, BarWidth, _entryPanel.Height);
        }

        Rectangle UpArrow()
        {
            Rectangle column = BarColumn();
            return new Rectangle(column.X, column.Y, column.Width, Arrow);
        }

        Rectangle DownArrow()
        {
            Rectangle column = BarColumn();
            return new Rectangle(column.X, column.Bottom - Arrow, column.Width, Arrow);
        }

        Rectangle Track()
        {
            Rectangle up = UpArrow();
            Rectangle down = DownArrow();
            int height = down.Y - up.Bottom;
            if (height < 1)
                height = 1;
            return new Rectangle(up.X, up.Bottom, up.Width, height);
        }

        int ThumbHeight(int trackHeight)
        {
            int count = CurrentRows().Count;
            if (trackHeight < 1)
                return 1;
            if (count < 1)
                return trackHeight;
            int height = (int)MathF.Round(trackHeight * (_visibleRows / (float)count));
            if (height < Arrow)
                height = Arrow;
            if (height > trackHeight)
                height = trackHeight;
            return height;
        }

        Rectangle Thumb()
        {
            Rectangle track = Track();
            int max = CurrentRows().Count - _visibleRows;
            if (max < 0)
                max = 0;
            int thumbH = ThumbHeight(track.Height);
            int travel = track.Height - thumbH;
            int y = track.Y;
            if (max > 0 && travel > 0)
                y += (int)MathF.Round(travel * (_scroll / (float)max));
            return new Rectangle(track.X, y, track.Width, thumbH);
        }

        bool IsPressed(KeyboardState current, Keys key)
        {
            return current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);
        }

        void ClaimKeys()
        {
            _keysOwn = true;
            _hoverZone = -1;
            _hoverIndex = -1;
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            if (_fromMainMenu)
                _game.Stars.Draw(spriteBatch);
            Layout();
            spriteBatch.DrawString(_fonts[0], "DATASPHERE", new Vector2(36, 28), Color.White);
            spriteBatch.DrawString(_fonts[1], "Category", new Vector2(_categoryPanel.X, _categoryPanel.Y - 28), Color.LightGray);
            spriteBatch.DrawString(_fonts[1], "Discovered", new Vector2(_entryPanel.X, _entryPanel.Y - 28), Color.LightGray);

            Fill(spriteBatch, _categoryPanel, new Color(8, 10, 16));
            Fill(spriteBatch, _entryPanel, new Color(8, 10, 16));
            Fill(spriteBatch, _detail, new Color(8, 10, 16));
            DrawRect(spriteBatch, _categoryPanel, new Color(96, 108, 124));
            DrawRect(spriteBatch, _entryPanel, new Color(96, 108, 124));
            DrawRect(spriteBatch, _detail, new Color(96, 108, 124));

            for (int i = 0; i < _categoryNames.Length; i++)
            {
                Rectangle row = CategoryRow(i);
                bool selected = i == _category;
                bool hot = _hoverZone == 0 && _hoverIndex == i;
                DrawCategoryRow(spriteBatch, row, i, selected, hot);
            }

            var rows = CurrentRows();
            if (rows.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "Nothing discovered.", new Vector2(_entryPanel.X + 12, _entryPanel.Y + 12), Color.DarkGray);
            }
            else
            {
                int shown = Math.Min(_visibleRows, rows.Count - _scroll);
                for (int i = 0; i < shown; i++)
                {
                    int index = _scroll + i;
                    Rectangle row = EntryRow(i);
                    bool selected = index == _entry;
                    bool hot = _hoverZone == 1 && _hoverIndex == i;
                    bool focused = _keysOwn && _focus == Zone.Entry;
                    string prefix = selected && focused ? "> " : selected ? "* " : "  ";
                    Color color = hot || (selected && focused) ? Color.Yellow : selected ? Color.White : Color.Gray;
                    string text = Fit(prefix + rows[index].Label, row.Width - 4);
                    spriteBatch.DrawString(_fonts[1], text, new Vector2(row.X, row.Y), color);
                }
                if (rows.Count > _visibleRows)
                    DrawScrollbar(spriteBatch);
            }

            DrawDetail(spriteBatch);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Back", _back, _hoverZone == 2, _keysOwn && _focus == Zone.Back);
        }

        void DrawCategoryRow(SpriteBatch spriteBatch, Rectangle row, int index, bool selected, bool hot)
        {
            bool focused = _keysOwn && _focus == Zone.Category;
            string prefix = selected && focused ? "> " : selected ? "* " : "  ";
            Color color = hot || (selected && focused) ? Color.Yellow : selected ? Color.White : Color.Gray;
            int percent = _snap.Percent != null && index < _snap.Percent.Length ? _snap.Percent[index] : 0;
            string pct = percent + "%";
            float pctW = _fonts[1].MeasureString(pct).X;
            float nameMax = row.Width - pctW - 12f;
            if (nameMax < 24f)
                nameMax = 24f;
            string name = Fit(prefix + _categoryNames[index], nameMax);
            spriteBatch.DrawString(_fonts[1], name, new Vector2(row.X, row.Y), color);
            spriteBatch.DrawString(_fonts[1], pct, new Vector2(row.Right - pctW, row.Y), color);
        }

        void DrawDetail(SpriteBatch spriteBatch)
        {
            var rows = CurrentRows();
            if (_entry < 0 || _entry >= rows.Count)
            {
                spriteBatch.DrawString(_fonts[1], "Nothing discovered.", new Vector2(_detail.X + 16, _detail.Y + 16), Color.DarkGray);
                return;
            }
            DatasphereRow row = rows[_entry];
            if (_category == (int)DatasphereCategory.Weapons)
            {
                ShipWeapon weapon = null;
                if (ShipWeapon.AllWeapons != null)
                    ShipWeapon.AllWeapons.TryGetValue(row.Key, out weapon);
                if (weapon == null)
                    spriteBatch.DrawString(_fonts[1], "Nothing discovered.", new Vector2(_detail.X + 16, _detail.Y + 16), Color.DarkGray);
                else
                    _schematic.DrawExpandedStats(spriteBatch, _detail, weapon, null);
                return;
            }
            if (_category == (int)DatasphereCategory.Modules)
            {
                ShipModule module = null;
                if (ShipModule.AllShipModules != null)
                    ShipModule.AllShipModules.TryGetValue(row.Key, out module);
                if (module == null)
                    spriteBatch.DrawString(_fonts[1], "Nothing discovered.", new Vector2(_detail.X + 16, _detail.Y + 16), Color.DarkGray);
                else
                    _schematic.DrawExpandedStats(spriteBatch, _detail, null, module);
                return;
            }

            string title = row.Label;
            if (!string.Equals(row.Label, row.Key, StringComparison.Ordinal))
                title = row.Label + " (" + row.Key + ")";
            spriteBatch.DrawString(_fonts[1], title, new Vector2(_detail.X + 16, _detail.Y + 12), Color.White);
            if (_preview == null)
            {
                spriteBatch.DrawString(_fonts[1], "Schematic unavailable.", new Vector2(_detail.X + 16, _detail.Y + 12 + _rowHeight), Color.DarkGray);
                return;
            }
            int titleH = _rowHeight + 8;
            int left = _detail.X + 8;
            int top = _detail.Y + titleH;
            int width = _detail.Width - 16;
            int height = _detail.Height - titleH - 8;
            if (width < 40)
                width = 40;
            if (height < 40)
                height = 40;
            _schematic.DrawHangar(spriteBatch, _preview, left, top, left + width + 28, top + height + 44);
            _schematic.DrawTips(spriteBatch, _game.GraphicsDevice.Viewport);
        }

        void DrawScrollbar(SpriteBatch spriteBatch)
        {
            Rectangle up = UpArrow();
            Rectangle down = DownArrow();
            Rectangle track = Track();
            Rectangle thumb = Thumb();
            Point mouse = Mouse.GetState().Position;
            Fill(spriteBatch, track, new Color(20, 24, 32));
            Fill(spriteBatch, thumb, thumb.Contains(mouse) || _dragging ? Color.White : new Color(168, 176, 188));
            DrawArrow(spriteBatch, up, true, up.Contains(mouse) ? Color.Yellow : new Color(200, 206, 214));
            DrawArrow(spriteBatch, down, false, down.Contains(mouse) ? Color.Yellow : new Color(200, 206, 214));
        }

        void DrawArrow(SpriteBatch spriteBatch, Rectangle rect, bool up, Color color)
        {
            int top = rect.Y + 3;
            int bottom = rect.Bottom - 4;
            if (bottom <= top || _pixel == null)
                return;
            int cx = rect.X + rect.Width / 2;
            int span = bottom - top;
            for (int y = top; y <= bottom; y++)
            {
                float t = (y - top) / (float)span;
                float widthT = up ? t : 1f - t;
                int half = (int)MathF.Round(widthT * (rect.Width * 0.5f - 2f));
                if (half < 0)
                    half = 0;
                spriteBatch.Draw(_pixel, new Rectangle(cx - half, y, half * 2 + 1, 1), color);
            }
        }

        string Fit(string text, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || _fonts[1].MeasureString(text).X <= maxWidth)
                return text ?? "";
            const string ellipsis = "...";
            while (text.Length > 0 && _fonts[1].MeasureString(text + ellipsis).X > maxWidth)
                text = text.Substring(0, text.Length - 1);
            return text + ellipsis;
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
