using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class LoadGameScreen : IScreen
    {
        const int VisibleRows = 10;
        const int BarWidth = 16;
        const int Arrow = 16;

        readonly SpaceMercsGame _game;
        readonly SpriteFont[] _fonts;
        readonly IScreen _returnTo;
        readonly bool _confirmLoss;
        readonly bool _fromMainMenu;

        List<SaveEntry> _files = new();
        int _selected = -1;
        int _scroll;
        int _buttonFocus;
        bool _confirm;
        int _confirmFocus;
        bool _dragging;
        int _dragGrab;
        string _error = "";
        Texture2D _pixel;
        KeyboardState _previousKeyboard;
        MouseState _previousMouse;

        Rectangle _panel;
        Rectangle _list;
        Rectangle _load;
        Rectangle _cancel;
        Rectangle _continue;
        Rectangle _confirmCancel;
        int _rowHeight = 22;

        public LoadGameScreen(SpaceMercsGame game, SpriteFont[] fonts, IScreen returnTo = null, bool confirmLoss = false)
        {
            _game = game;
            _fonts = fonts;
            _fromMainMenu = returnTo == null;
            _returnTo = returnTo ?? new MainMenuScreen(game, fonts);
            _confirmLoss = confirmLoss;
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
            _files = SaveLibrary.List();
            _selected = _files.Count > 0 ? 0 : -1;
            _scroll = 0;
            _buttonFocus = 0;
            _confirm = false;
            _dragging = false;
            _error = "";
        }

        public void Unload()
        {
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

            if (_confirm)
            {
                UpdateConfirm(kb, mouse);
                _previousKeyboard = kb;
                _previousMouse = mouse;
                return;
            }

            if (IsPressed(kb, Keys.Escape))
            {
                Close();
                return;
            }

            if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                MoveSelection(-1);
            else if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                MoveSelection(1);
            else if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Tab))
                _buttonFocus = _buttonFocus == 0 ? 1 : 0;
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
            {
                if (_buttonFocus == 1)
                    Close();
                else
                    AskLoad();
                _previousKeyboard = kb;
                _previousMouse = mouse;
                return;
            }

            bool clicked = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
            bool overflow = _files.Count > VisibleRows;
            if (_list.Contains(mouse.Position))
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
                Rectangle up = UpArrow(_list);
                Rectangle down = DownArrow(_list);
                Rectangle thumb = Thumb(_list);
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
                int row = RowAt(mouse.Position);
                if (row >= 0)
                    _selected = _scroll + row;
                else if (_load.Contains(mouse.Position))
                {
                    _buttonFocus = 0;
                    AskLoad();
                }
                else if (_cancel.Contains(mouse.Position))
                {
                    _buttonFocus = 1;
                    Close();
                }
            }

            _previousKeyboard = kb;
            _previousMouse = mouse;
        }

        void UpdateConfirm(KeyboardState kb, MouseState mouse)
        {
            if (IsPressed(kb, Keys.Escape))
            {
                _confirm = false;
                return;
            }
            if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Tab))
                _confirmFocus = _confirmFocus == 0 ? 1 : 0;
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
            {
                if (_confirmFocus == 0)
                    LoadSelected();
                else
                    _confirm = false;
                return;
            }

            bool clicked = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
            if (!clicked)
                return;
            if (_continue.Contains(mouse.Position))
            {
                _confirmFocus = 0;
                LoadSelected();
            }
            else if (_confirmCancel.Contains(mouse.Position))
            {
                _confirmFocus = 1;
                _confirm = false;
            }
        }

        void MoveSelection(int delta)
        {
            if (_files.Count == 0)
                return;
            int next = _selected + delta;
            if (next < 0)
                next = 0;
            if (next >= _files.Count)
                next = _files.Count - 1;
            _selected = next;
            if (_selected < _scroll)
                _scroll = _selected;
            if (_selected >= _scroll + VisibleRows)
                _scroll = _selected - VisibleRows + 1;
            ScrollBy(0);
        }

        void AskLoad()
        {
            if (!CanLoad())
                return;
            if (_confirmLoss)
            {
                _confirm = true;
                _confirmFocus = 0;
                _dragging = false;
                return;
            }
            LoadSelected();
        }

        void LoadSelected()
        {
            if (!CanLoad())
                return;
            SaveEntry entry = _files[_selected];
            try
            {
                CompanyRecord company = SaveLibrary.Read(entry.Path);
                _game.Company = company;
                _game.ChangeScreen(Destination(company));
            }
            catch (Exception)
            {
                _confirm = false;
                _error = "Could not load that save.";
            }
        }

        bool CanLoad()
        {
            return _selected >= 0 && _selected < _files.Count && _files[_selected].Readable;
        }

        IScreen Destination(CompanyRecord company)
        {
            if (company != null && company.BillsDue)
                return new OfficeScreen(_game, _fonts);
            if (company != null && company.ActiveEvent != null)
                return new BridgeScreen(_game, _fonts);
            if (company != null && company.IsOnMission)
                return new OperationsScreen(_game, _fonts);
            return new OverviewScreen(_game, _fonts);
        }

        void Close()
        {
            _game.ChangeScreen(_returnTo);
        }

        void ScrollBy(int delta)
        {
            int max = _files.Count - VisibleRows;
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
            int max = _files.Count - VisibleRows;
            if (max < 1)
            {
                _scroll = 0;
                return;
            }
            Rectangle track = Track(_list);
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

        int RowAt(Point pos)
        {
            int shown = Math.Min(VisibleRows, _files.Count);
            for (int i = 0; i < shown; i++)
            {
                if (RowRect(i).Contains(pos))
                    return i;
            }
            return -1;
        }

        void Layout()
        {
            Viewport view = _game.GraphicsDevice.Viewport;
            _rowHeight = _fonts[1].LineSpacing;
            if (_rowHeight < 18)
                _rowHeight = 18;
            int rows = _files.Count > VisibleRows ? VisibleRows : Math.Max(1, _files.Count);
            int listW = 460;
            int listH = rows * _rowHeight;
            int detailH = (_fonts[1].LineSpacing + 10) * 4;
            int detailsW = 380;
            int pad = 28;
            int panelW = pad + listW + 36 + detailsW + pad;
            int panelH = 92 + Math.Max(listH, detailH) + 88;
            int x = (view.Width - panelW) / 2;
            int y = (view.Height - panelH) / 2;
            if (x < 20)
                x = 20;
            if (y < 20)
                y = 20;
            _panel = new Rectangle(x, y, panelW, panelH);
            _list = new Rectangle(x + pad, y + 72, listW, listH);
            int buttonY = _panel.Bottom - 56;
            _load = new Rectangle(x + pad, buttonY, 160, 32);
            _cancel = new Rectangle(x + pad + 188, buttonY, 160, 32);

            int confirmW = 560;
            int confirmH = 180;
            int cx = (view.Width - confirmW) / 2;
            int cy = (view.Height - confirmH) / 2;
            _continue = new Rectangle(cx + 36, cy + confirmH - 56, 180, 32);
            _confirmCancel = new Rectangle(cx + 240, cy + confirmH - 56, 160, 32);
        }

        Rectangle RowRect(int visibleIndex)
        {
            int width = _list.Width;
            if (_files.Count > VisibleRows)
                width -= BarWidth + 6;
            return new Rectangle(_list.X, _list.Y + visibleIndex * _rowHeight, Math.Max(1, width), _rowHeight);
        }

        Rectangle BarColumn(Rectangle panel)
        {
            return new Rectangle(panel.Right - BarWidth, panel.Y, BarWidth, panel.Height);
        }

        Rectangle UpArrow(Rectangle panel)
        {
            Rectangle column = BarColumn(panel);
            return new Rectangle(column.X, column.Y, column.Width, Arrow);
        }

        Rectangle DownArrow(Rectangle panel)
        {
            Rectangle column = BarColumn(panel);
            return new Rectangle(column.X, column.Bottom - Arrow, column.Width, Arrow);
        }

        Rectangle Track(Rectangle panel)
        {
            Rectangle up = UpArrow(panel);
            Rectangle down = DownArrow(panel);
            int height = down.Y - up.Bottom;
            if (height < 1)
                height = 1;
            return new Rectangle(up.X, up.Bottom, up.Width, height);
        }

        int ThumbHeight(int trackHeight)
        {
            if (trackHeight < 1)
                return 1;
            if (_files.Count < 1)
                return trackHeight;
            int height = (int)MathF.Round(trackHeight * (VisibleRows / (float)_files.Count));
            if (height < Arrow)
                height = Arrow;
            if (height > trackHeight)
                height = trackHeight;
            return height;
        }

        Rectangle Thumb(Rectangle panel)
        {
            Rectangle track = Track(panel);
            int max = _files.Count - VisibleRows;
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

        public void Draw(SpriteBatch spriteBatch)
        {
            if (_fromMainMenu)
                _game.Stars.Draw(spriteBatch);
            Layout();
            Fill(spriteBatch, _panel, new Color(8, 10, 16));
            DrawRect(spriteBatch, _panel, new Color(96, 108, 124));
            spriteBatch.DrawString(_fonts[0], "LOAD GAME", new Vector2(_panel.X + 28, _panel.Y + 18), Color.White);

            Point mouse = Mouse.GetState().Position;
            int hoverRow = _confirm ? -1 : RowAt(mouse);
            if (_files.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "No saved games.", new Vector2(_list.X, _list.Y), Color.DarkGray);
            }
            else
            {
                int shown = Math.Min(VisibleRows, _files.Count - _scroll);
                for (int i = 0; i < shown; i++)
                {
                    int index = _scroll + i;
                    SaveEntry entry = _files[index];
                    bool selected = index == _selected;
                    bool lit = selected || hoverRow == i;
                    string text = (selected ? "> " : "  ") + entry.Name;
                    spriteBatch.DrawString(_fonts[1], text, new Vector2(_list.X, _list.Y + i * _rowHeight), lit ? Color.Yellow : Color.Gray);
                }
                if (_files.Count > VisibleRows)
                    DrawScrollbar(spriteBatch);
            }

            DrawDetails(spriteBatch);
            bool loadEnabled = CanLoad();
            bool loadChosen = loadEnabled && _buttonFocus == 0;
            bool cancelChosen = _buttonFocus == 1;
            bool loadLit = loadChosen || (loadEnabled && !_confirm && _load.Contains(mouse));
            bool cancelLit = cancelChosen || (!_confirm && _cancel.Contains(mouse));
            spriteBatch.DrawString(_fonts[1], loadChosen ? "> Load <" : "  Load", new Vector2(_load.X, _load.Y), loadEnabled ? (loadLit ? Color.Yellow : Color.LightGray) : Color.DarkGray);
            spriteBatch.DrawString(_fonts[1], cancelChosen ? "> Cancel <" : "  Cancel", new Vector2(_cancel.X, _cancel.Y), cancelLit ? Color.Yellow : Color.LightGray);
            if (!string.IsNullOrEmpty(_error))
                spriteBatch.DrawString(_fonts[1], _error, new Vector2(_panel.X + 28, _load.Y - 28), Color.Orange);

            if (_confirm)
                DrawConfirm(spriteBatch);
        }

        void DrawDetails(SpriteBatch spriteBatch)
        {
            int x = _list.Right + 36;
            int y = _list.Y;
            int step = _fonts[1].LineSpacing + 10;
            if (_selected < 0 || _selected >= _files.Count)
            {
                spriteBatch.DrawString(_fonts[1], "Saved:", new Vector2(x, y), Color.Gray);
                spriteBatch.DrawString(_fonts[1], "Commander:", new Vector2(x, y + step), Color.Gray);
                spriteBatch.DrawString(_fonts[1], "Mothership:", new Vector2(x, y + step * 2), Color.Gray);
                spriteBatch.DrawString(_fonts[1], "Date:", new Vector2(x, y + step * 3), Color.Gray);
                return;
            }

            SaveEntry entry = _files[_selected];
            string date = entry.Saved.ToString("yyyy-MM-dd HH:mm");
            string commander = entry.Readable && !string.IsNullOrWhiteSpace(entry.Company) ? entry.Company : "?";
            string mothership = entry.Readable && !string.IsNullOrWhiteSpace(entry.Mothership) ? entry.Mothership : "?";
            string day = entry.Readable ? CompanyRecord.FormatDay(entry.Day) : "?";
            spriteBatch.DrawString(_fonts[1], "Saved: " + date, new Vector2(x, y), Color.White);
            spriteBatch.DrawString(_fonts[1], "Commander: " + commander, new Vector2(x, y + step), Color.White);
            spriteBatch.DrawString(_fonts[1], "Mothership: " + mothership, new Vector2(x, y + step * 2), Color.White);
            spriteBatch.DrawString(_fonts[1], "Date: " + day, new Vector2(x, y + step * 3), Color.White);
        }

        void DrawConfirm(SpriteBatch spriteBatch)
        {
            Viewport view = _game.GraphicsDevice.Viewport;
            Fill(spriteBatch, new Rectangle(0, 0, view.Width, view.Height), new Color(0, 0, 0, 140));
            int w = 560;
            int h = 180;
            var panel = new Rectangle((view.Width - w) / 2, (view.Height - h) / 2, w, h);
            Fill(spriteBatch, panel, new Color(8, 10, 16));
            DrawRect(spriteBatch, panel, new Color(96, 108, 124));
            spriteBatch.DrawString(_fonts[1], "Everything in the current session will be lost.", new Vector2(panel.X + 28, panel.Y + 36), Color.White);
            Point mouse = Mouse.GetState().Position;
            bool goChosen = _confirmFocus == 0;
            bool stopChosen = _confirmFocus == 1;
            bool goLit = goChosen || _continue.Contains(mouse);
            bool stopLit = stopChosen || _confirmCancel.Contains(mouse);
            spriteBatch.DrawString(_fonts[1], goChosen ? "> Continue <" : "  Continue", new Vector2(_continue.X, _continue.Y), goLit ? Color.Yellow : Color.LightGray);
            spriteBatch.DrawString(_fonts[1], stopChosen ? "> Cancel <" : "  Cancel", new Vector2(_confirmCancel.X, _confirmCancel.Y), stopLit ? Color.Yellow : Color.LightGray);
        }

        void DrawScrollbar(SpriteBatch spriteBatch)
        {
            Rectangle up = UpArrow(_list);
            Rectangle down = DownArrow(_list);
            Rectangle track = Track(_list);
            Rectangle thumb = Thumb(_list);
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
