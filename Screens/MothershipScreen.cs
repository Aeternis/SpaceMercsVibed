using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class MothershipScreen : IScreen
    {
        enum HitKind { Menu, Row, Toggle, Work, Back, Cancel, Confirm, Dismiss }

        const int FocusList = 0;
        const int FocusWork = 1;
        const int FocusBack = 2;
        const int FocusCancel = 3;
        const int BarWidth = 16;
        const int Arrow = 16;
        const int ToggleSize = 16;

        struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        struct FlatRow
        {
            public MothershipInstallation Item;
            public int Depth;
        }

        struct DetailLine
        {
            public string Text;
            public Color Color;
            public int Indent;
        }

        readonly SpaceMercsGame _game;
        readonly SpriteFont[] _fonts;
        readonly List<HitButton> _buttons = new();
        readonly List<FlatRow> _rows = new();
        readonly List<DetailLine> _lines = new();
        readonly HashSet<MothershipInstallation> _expanded = new();

        MothershipInstallation _selected;
        int _scroll;
        int _capacity = 1;
        int _rowHeight = 24;
        int _focus = FocusList;
        bool _keysOwn = true;
        bool _hasHover;
        bool _showWork;
        bool _showCancel;
        bool _confirmCancel;
        bool _confirmKeys = true;
        int _confirmFocus = 1;
        bool _repairKeys = true;
        string _notice;
        bool _dragging;
        int _dragGrab;
        HitButton _hover;
        KeyboardState _previousKeyboard;
        MouseState _previousMouse;
        Texture2D _pixel;
        Texture2D _workshop;

        Rectangle _list;
        Rectangle _detail;
        Rectangle _work;
        Rectangle _cancel;

        public MothershipScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            try
            {
                _workshop = _game.Content.Load<Texture2D>("Workshop");
            }
            catch (Exception)
            {
                _workshop = null;
            }
            _previousKeyboard = Keyboard.GetState();
            _previousMouse = Mouse.GetState();
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _expanded.Clear();
            ExpandAll(_game.Company.Installations);
            _selected = null;
            _scroll = 0;
            _focus = FocusList;
            _dragging = false;
        }

        public void Unload()
        {
            _pixel?.Dispose();
            _pixel = null;
        }

        public void Update(GameTime gameTime)
        {
            KeyboardState kb = Keyboard.GetState();
            MouseState mouse = Mouse.GetState();
            if (_game.Company.FinishedRepair != null)
            {
                UpdateRepairPopup(kb, mouse);
                _previousKeyboard = kb;
                _previousMouse = mouse;
                return;
            }
            if (_confirmCancel)
            {
                UpdateCancelDialog(kb, mouse);
                _previousKeyboard = kb;
                _previousMouse = mouse;
                return;
            }
            Layout();
            if (_focus == FocusWork && !_showWork)
                _focus = FocusList;
            if (_focus == FocusCancel && !_showCancel)
                _focus = FocusList;

            if (UiInput.Moved(mouse, _previousMouse))
            {
                int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
                _hasHover = hit >= 0;
                if (_hasHover)
                {
                    _hover = _buttons[hit];
                    _keysOwn = false;
                }
            }

            if (IsPressed(kb, Keys.Tab))
            {
                List<int> cycle = FocusCycle();
                int pos = cycle.IndexOf(_focus);
                if (pos < 0)
                    pos = 0;
                _focus = cycle[(pos + 1) % cycle.Count];
                ClaimKeys();
            }

            if (UiInput.AllowArrows(mouse, _previousMouse, _hasHover))
            {
                bool steered = false;
                if (_focus == FocusList && _rows.Count > 0)
                {
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    {
                        MoveSelection(-1);
                        steered = true;
                    }
                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    {
                        MoveSelection(1);
                        steered = true;
                    }
                    MothershipInstallation item = _selected;
                    if (item != null && IsPressed(kb, Keys.Left) || (item != null && IsPressed(kb, Keys.A)))
                    {
                        if (_expanded.Contains(item))
                        {
                            _expanded.Remove(item);
                            steered = true;
                        }
                    }
                    if (item != null && (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D)))
                    {
                        if (HasChildren(item) && _expanded.Add(item))
                            steered = true;
                    }
                }
                else
                {
                    List<int> cycle = FocusCycle();
                    int pos = cycle.IndexOf(_focus);
                    if (pos < 0)
                        pos = 0;
                    if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    {
                        _focus = cycle[Math.Max(0, pos - 1)];
                        steered = true;
                    }
                    if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    {
                        _focus = cycle[Math.Min(cycle.Count - 1, pos + 1)];
                        steered = true;
                    }
                }
                if (steered)
                    ClaimKeys();
            }

            bool clicked = UiPointer.LeftPressed(mouse, _previousMouse);
            bool overflow = _rows.Count > _capacity;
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

            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.M) || (clicked && _hasHover && _hover.Kind == HitKind.Menu))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
            else if ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _keysOwn)
                ActivateFocused();
            else if (clicked && !_dragging && _hasHover)
            {
                if (_hover.Kind == HitKind.Row || _hover.Kind == HitKind.Toggle)
                {
                    _focus = FocusList;
                    if (_hover.Index >= 0 && _hover.Index < _rows.Count)
                    {
                        _selected = _rows[_hover.Index].Item;
                        _notice = null;
                    }
                    if (_hover.Kind == HitKind.Toggle)
                        Toggle(_selected);
                }
                else if (_hover.Kind == HitKind.Work)
                {
                    _focus = FocusWork;
                    StartWork();
                }
                else if (_hover.Kind == HitKind.Cancel)
                {
                    _focus = FocusCancel;
                    OpenCancel();
                }
                else if (_hover.Kind == HitKind.Back)
                {
                    _focus = FocusBack;
                    _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                }
            }

            _previousKeyboard = kb;
            _previousMouse = mouse;
        }

        void ActivateFocused()
        {
            if (_focus == FocusWork)
                StartWork();
            else if (_focus == FocusCancel)
                OpenCancel();
            else if (_focus == FocusBack)
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
        }

        void StartWork()
        {
            MothershipInstallation item = _selected;
            if (!CanStart(item))
                return;
            if (!item.SetState(_game.Company, MothershipCondition.WorkInProgress))
            {
                _notice = "Not enough credits.";
                return;
            }
            _notice = null;
            _focus = FocusList;
        }

        void OpenCancel()
        {
            MothershipInstallation work = MothershipInstallation.FindWork(_game.Company.Installations);
            if (work == null)
                return;
            _confirmCancel = true;
            _confirmKeys = true;
            _confirmFocus = 0;
            _hasHover = false;
        }

        void UpdateCancelDialog(KeyboardState kb, MouseState mouse)
        {
            MothershipInstallation work = MothershipInstallation.FindWork(_game.Company.Installations);
            if (work == null)
            {
                _confirmCancel = false;
                return;
            }
            LayoutCancelDialog(work);
            if (UiInput.Moved(mouse, _previousMouse))
            {
                _hasHover = false;
                if (_buttons.Count > 0 && _buttons[0].Area.Contains(mouse.Position))
                {
                    _hasHover = true;
                    _hover = _buttons[0];
                    _confirmKeys = false;
                    _confirmFocus = 0;
                }
                else if (_buttons.Count > 1 && _buttons[1].Area.Contains(mouse.Position))
                {
                    _hasHover = true;
                    _hover = _buttons[1];
                    _confirmKeys = false;
                    _confirmFocus = 1;
                }
            }
            if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D)
                || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
            {
                _confirmFocus = 1 - _confirmFocus;
                _confirmKeys = true;
                _hasHover = false;
            }
            bool clicked = UiPointer.LeftPressed(mouse, _previousMouse) && _hasHover;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back) || (clicked && _hover.Kind == HitKind.Dismiss)
                || ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _confirmKeys && _confirmFocus == 1))
            {
                _confirmCancel = false;
                return;
            }
            if ((clicked && _hover.Kind == HitKind.Confirm)
                || ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _confirmKeys && _confirmFocus == 0))
            {
                work.CancelWork(_game.Company);
                _confirmCancel = false;
                _notice = null;
                _focus = FocusList;
            }
        }

        void Toggle(MothershipInstallation item)
        {
            if (!HasChildren(item))
                return;
            if (!_expanded.Add(item))
                _expanded.Remove(item);
        }

        void MoveSelection(int delta)
        {
            if (_rows.Count == 0)
                return;
            int index = IndexOf(_selected);
            if (index < 0)
                index = 0;
            else
                index += delta;
            _notice = null;
            if (index < 0)
                index = 0;
            if (index >= _rows.Count)
                index = _rows.Count - 1;
            _selected = _rows[index].Item;
            if (index < _scroll)
                _scroll = index;
            if (index >= _scroll + _capacity)
                _scroll = index - _capacity + 1;
            ClampScroll();
        }

        void ScrollBy(int delta)
        {
            _scroll += delta;
            ClampScroll();
        }

        void ClampScroll()
        {
            int max = _rows.Count - _capacity;
            if (max < 0)
                max = 0;
            if (_scroll < 0)
                _scroll = 0;
            if (_scroll > max)
                _scroll = max;
        }

        void DragThumb(int thumbTop)
        {
            int max = _rows.Count - _capacity;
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

        List<int> FocusCycle()
        {
            var cycle = new List<int> { FocusList };
            if (_showWork)
                cycle.Add(FocusWork);
            if (_showCancel)
                cycle.Add(FocusCancel);
            cycle.Add(FocusBack);
            return cycle;
        }

        bool CanStart(MothershipInstallation item)
        {
            if (item == null)
                return false;
            if (item.Condition != MothershipCondition.Broken && item.Condition != MothershipCondition.NotInstalled)
                return false;
            MothershipInstallation work = MothershipInstallation.FindWork(_game.Company.Installations);
            return work == null;
        }

        void ClaimKeys()
        {
            _keysOwn = true;
            _hasHover = false;
        }

        bool IsPressed(KeyboardState current, Keys key)
        {
            return current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);
        }

        void Layout()
        {
            _buttons.Clear();
            _rows.Clear();
            _lines.Clear();
            Viewport view = _game.GraphicsDevice.Viewport;
            int width = view.Width;
            int height = view.Height;
            int shift = DividedLayout.LeftShift(_fonts[0]);
            int split = DividedLayout.Split(width);
            _rowHeight = _fonts[1].LineSpacing + 6;
            if (_rowHeight < ToggleSize + 6)
                _rowHeight = ToggleSize + 6;

            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Menu", 40, DividedLayout.TitleY),
                Kind = HitKind.Menu
            });

            Collect(_game.Company.Installations, 0);
            RepairNotice notice = _game.Company.FinishedRepair;
            if (notice != null && notice.Item != null)
                _selected = notice.Item;
            if (IndexOf(_selected) < 0)
                _selected = _rows.Count > 0 ? _rows[0].Item : null;

            int listTop = 90 + shift;
            int listLeft = 50;
            int listRight = split - 8;
            int listWidth = listRight - listLeft;
            if (listWidth < 80)
                listWidth = 80;
            int backY = height - 78;
            int available = backY - 16 - listTop;
            if (available < _rowHeight)
                available = _rowHeight;
            _capacity = Math.Max(1, available / _rowHeight);
            if (notice != null && notice.Item != null)
            {
                int index = IndexOf(notice.Item);
                if (index >= 0)
                {
                    if (index < _scroll)
                        _scroll = index;
                    if (index >= _scroll + _capacity)
                        _scroll = index - _capacity + 1;
                }
            }
            ClampScroll();
            bool overflow = _rows.Count > _capacity;
            int slots = overflow ? _capacity : Math.Max(1, _rows.Count);
            _list = new Rectangle(listLeft, listTop, listWidth, slots * _rowHeight);

            int shown = Math.Min(_capacity, Math.Max(0, _rows.Count - _scroll));
            for (int i = 0; i < shown; i++)
            {
                int index = _scroll + i;
                Rectangle row = RowRect(i, overflow);
                _buttons.Add(new HitButton
                {
                    Area = row,
                    Kind = HitKind.Row,
                    Index = index
                });
                if (HasChildren(_rows[index].Item))
                {
                    _buttons.Add(new HitButton
                    {
                        Area = ToggleRect(row, _rows[index].Depth),
                        Kind = HitKind.Toggle,
                        Index = index
                    });
                }
            }

            int boxX = split + 12;
            int boxY = listTop - 35;
            if (boxY < 8)
                boxY = 8;
            int boxW = width - boxX - 16;
            if (boxW < 40)
                boxW = 40;
            int maxH = height - boxY - 16;
            if (maxH < 40)
                maxH = 40;
            _detail = new Rectangle(boxX, boxY, boxW, maxH);

            BuildLines();
            _showWork = CanStart(_selected);
            _showCancel = MothershipInstallation.FindWork(_game.Company.Installations) != null;
            int step = _fonts[1].LineSpacing + 4;
            int cursor = _detail.Y + 16 + _lines.Count * step;
            if (_showWork || _showCancel)
                cursor += 8;
            if (_showWork)
            {
                string label = _selected.Condition == MothershipCondition.NotInstalled ? "Install" : "Repair";
                _work = UiChrome.Measure(_fonts[1], label, _detail.X + 16, cursor);
                cursor = _work.Bottom;
            }
            if (_showCancel)
            {
                if (_showWork)
                    cursor += 8;
                _cancel = UiChrome.Measure(_fonts[1], "Cancel", _detail.X + 16, cursor);
                cursor = _cancel.Bottom;
            }
            int boxH = cursor - _detail.Y + 16;
            if (boxH < 40)
                boxH = 40;
            if (boxH > maxH)
                boxH = maxH;
            _detail.Height = boxH;
            if (_showWork)
            {
                if (_work.Bottom > _detail.Bottom - 12)
                    _work.Y = _detail.Bottom - 12 - _work.Height;
                _buttons.Add(new HitButton
                {
                    Area = _work,
                    Kind = HitKind.Work
                });
            }
            if (_showCancel)
            {
                if (_cancel.Bottom > _detail.Bottom - 12)
                    _cancel.Y = _detail.Bottom - 12 - _cancel.Height;
                _buttons.Add(new HitButton
                {
                    Area = _cancel,
                    Kind = HitKind.Cancel
                });
            }

            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Back", 50, backY),
                Kind = HitKind.Back
            });
        }

        void BuildLines()
        {
            CompanyRecord company = _game.Company;
            MothershipInstallation item = _selected;
            if (item == null)
            {
                AddLine("Select an installation.", Color.Gray, 0);
                return;
            }

            AddLine("Name: " + (item.Name ?? ""), Color.White, 0);
            AddLine("State: " + item.Label, RowColor(item), 0);
            AddWrapped(item.Description, Color.LightGray, 0);
            if (item.Condition == MothershipCondition.NotInstalled)
                AddLine("Install credits: " + item.JobCredits().ToString("N0"), Color.White, 0);
            else if (item.Condition == MothershipCondition.Broken)
                AddLine("Repair credits: " + item.JobCredits().ToString("N0"), Color.White, 0);
            AddLine("When broken:", Color.Gray, 0);
            AddEffects(item.BrokenEffects);
            if (HasNamedEffect(item.InstallEffects))
            {
                AddLine("When installed:", Color.Gray, 0);
                AddEffects(item.InstallEffects);
            }

            if (item.Condition != MothershipCondition.WorkingOrder)
            {
                int days = item.EstimatedDays(company.MaintenanceEfficiency);
                AddLine("Estimated days: " + (days < 0 ? "--" : RepairWork.DayLabel(days)), Color.White, 0);
                if (item.Condition == MothershipCondition.WorkInProgress && days >= 0)
                    AddLine("Completion: " + CompanyRecord.FormatDay(company.CurrentDay + days), Color.White, 0);
            }

            MothershipInstallation busy = MothershipInstallation.FindWork(company.Installations);
            if (busy != null && !ReferenceEquals(busy, item))
                AddLine(busy.Name + " is in progress.", Color.White, 0);
            if (!string.IsNullOrEmpty(_notice))
                AddLine(_notice, Color.Orange, 0);
        }

        static bool HasNamedEffect(List<string> effects)
        {
            if (effects == null)
                return false;
            for (int i = 0; i < effects.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(effects[i]))
                    return true;
            }
            return false;
        }

        void AddEffects(List<string> effects)
        {
            List<string> lines = MothershipInstallation.DisplayEffects(effects);
            if (lines.Count == 0)
            {
                AddLine("(none)", Color.Gray, 16);
                return;
            }
            for (int i = 0; i < lines.Count; i++)
                AddLine(lines[i], Color.White, 16);
        }

        void AddWrapped(string text, Color color, int indent)
        {
            if (string.IsNullOrWhiteSpace(text) || _fonts[1] == null)
                return;
            float max = _detail.Width - 32 - indent;
            if (max < 40f)
                max = 40f;
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] parts = normalized.Split('\n');
            for (int p = 0; p < parts.Length; p++)
            {
                string paragraph = parts[p].Trim();
                if (paragraph.Length == 0)
                    continue;
                int start = 0;
                while (start < paragraph.Length)
                {
                    while (start < paragraph.Length && paragraph[start] == ' ')
                        start++;
                    if (start >= paragraph.Length)
                        break;
                    int best = start + 1;
                    int lastSpace = -1;
                    for (int end = start + 1; end <= paragraph.Length; end++)
                    {
                        string slice = paragraph.Substring(start, end - start);
                        if (_fonts[1].MeasureString(slice).X > max)
                            break;
                        best = end;
                        if (paragraph[end - 1] == ' ')
                            lastSpace = end;
                    }
                    int cut = best;
                    if (best < paragraph.Length && lastSpace > start)
                        cut = lastSpace;
                    if (cut <= start)
                        cut = start + 1;
                    string line = paragraph.Substring(start, cut - start).Trim();
                    if (line.Length > 0)
                        AddLine(line, color, indent);
                    start = cut;
                }
            }
        }

        void AddLine(string text, Color color, int indent)
        {
            _lines.Add(new DetailLine
            {
                Text = text ?? "",
                Color = color,
                Indent = indent
            });
        }

        void Collect(List<MothershipInstallation> nodes, int depth)
        {
            if (nodes == null)
                return;
            int count = nodes.Count;
            var order = new int[count];
            for (int i = 0; i < count; i++)
                order[i] = i;
            Array.Sort(order, delegate (int a, int b)
            {
                int points = RestorationKey(nodes[a]).CompareTo(RestorationKey(nodes[b]));
                if (points != 0)
                    return points;
                return a.CompareTo(b);
            });
            for (int n = 0; n < count; n++)
            {
                MothershipInstallation item = nodes[order[n]];
                if (item == null)
                    continue;
                _rows.Add(new FlatRow { Item = item, Depth = depth });
                if (HasChildren(item) && _expanded.Contains(item))
                    Collect(item.Children, depth + 1);
            }
        }

        static int RestorationKey(MothershipInstallation item)
        {
            if (item == null)
                return 0;
            return item.InstalledRestorationPoints();
        }

        void ExpandAll(List<MothershipInstallation> nodes)
        {
            if (nodes == null)
                return;
            for (int i = 0; i < nodes.Count; i++)
            {
                MothershipInstallation item = nodes[i];
                if (item == null)
                    continue;
                if (HasChildren(item))
                    _expanded.Add(item);
                ExpandAll(item.Children);
            }
        }

        int IndexOf(MothershipInstallation item)
        {
            if (item == null)
                return -1;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (ReferenceEquals(_rows[i].Item, item))
                    return i;
            }
            return -1;
        }

        static bool HasChildren(MothershipInstallation item)
        {
            return item != null && item.Children != null && item.Children.Count > 0;
        }

        static Color RowColor(MothershipInstallation item)
        {
            if (item == null)
                return Color.White;
            if (item.Condition == MothershipCondition.WorkInProgress)
                return Color.DeepSkyBlue;
            if (item.Condition == MothershipCondition.Broken)
                return Color.Orange;
            if (item.Condition == MothershipCondition.NotInstalled)
                return Color.Gray;
            if (item.HasDirectBrokenChild())
                return Color.Yellow;
            return Color.White;
        }

        Rectangle RowRect(int visibleIndex, bool overflow)
        {
            int width = _list.Width;
            if (overflow)
                width -= BarWidth + 6;
            return new Rectangle(_list.X, _list.Y + visibleIndex * _rowHeight, Math.Max(1, width), _rowHeight);
        }

        Rectangle ToggleRect(Rectangle row, int depth)
        {
            float prefixW = _fonts[1].MeasureString("> ").X;
            int x = row.X + (int)Math.Ceiling(prefixW) + depth * ToggleSize;
            int y = row.Y + (row.Height - ToggleSize) / 2;
            return new Rectangle(x, y, ToggleSize, ToggleSize);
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
            if (_rows.Count < 1)
                return trackHeight;
            int height = (int)MathF.Round(trackHeight * (_capacity / (float)_rows.Count));
            if (height < Arrow)
                height = Arrow;
            if (height > trackHeight)
                height = trackHeight;
            return height;
        }

        Rectangle Thumb(Rectangle panel)
        {
            Rectangle track = Track(panel);
            int max = _rows.Count - _capacity;
            if (max < 0)
                max = 0;
            int thumbH = ThumbHeight(track.Height);
            int travel = track.Height - thumbH;
            int y = track.Y;
            if (max > 0 && travel > 0)
                y += (int)MathF.Round(travel * (_scroll / (float)max));
            return new Rectangle(track.X, y, track.Width, thumbH);
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            Layout();
            Viewport view = _game.GraphicsDevice.Viewport;
            int width = view.Width;
            int height = view.Height;
            int shift = DividedLayout.LeftShift(_fonts[0]);
            DrawWorkshop(spriteBatch, width, height);
            DividedLayout.DrawTitle(spriteBatch, _fonts[0], "MOTHERSHIP", width, 18 + shift);

            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            Rectangle menu = UiChrome.Measure(_fonts[1], "Menu", 40, DividedLayout.TitleY);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Menu", menu, menuHot, false);

            bool overflow = _rows.Count > _capacity;
            int shown = Math.Min(_capacity, Math.Max(0, _rows.Count - _scroll));
            if (_rows.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(No installations)", new Vector2(_list.X, _list.Y), Color.Gray);
            }
            else
            {
                for (int i = 0; i < shown; i++)
                {
                    int index = _scroll + i;
                    DrawRow(spriteBatch, index, RowRect(i, overflow));
                }
                if (overflow)
                    DrawScrollbar(spriteBatch);
            }

            DrawDetail(spriteBatch);
            if (_confirmCancel && _game.Company.FinishedRepair == null)
                DrawCancelDialog(spriteBatch);

            bool backHot = _hasHover && _hover.Kind == HitKind.Back;
            Rectangle back = UiChrome.Measure(_fonts[1], "Back", 50, height - 78);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Back", back, backHot, _keysOwn && _focus == FocusBack);
            if (_game.Company.FinishedRepair != null)
                DrawRepairPopup(spriteBatch);
        }

        void DrawWorkshop(SpriteBatch spriteBatch, int width, int height)
        {
            if (_workshop == null || _workshop.Width < 1 || _workshop.Height < 1)
                return;
            int split = DividedLayout.Split(width);
            var panel = new Rectangle(split, 0, width - split, height);
            float scale = Math.Max(panel.Width / (float)_workshop.Width, panel.Height / (float)_workshop.Height);
            float destW = _workshop.Width * scale;
            float destH = _workshop.Height * scale;
            float destX = panel.X + (panel.Width - destW) * 0.5f;
            float destY = panel.Y + (panel.Height - destH) * 0.5f;
            float srcX = (panel.X - destX) / scale;
            float srcY = (panel.Y - destY) / scale;
            float srcW = panel.Width / scale;
            float srcH = panel.Height / scale;
            if (srcX < 0f)
            {
                srcW += srcX;
                srcX = 0f;
            }
            if (srcY < 0f)
            {
                srcH += srcY;
                srcY = 0f;
            }
            if (srcX + srcW > _workshop.Width)
                srcW = _workshop.Width - srcX;
            if (srcY + srcH > _workshop.Height)
                srcH = _workshop.Height - srcY;
            if (srcW < 1f || srcH < 1f)
                return;
            var source = new Rectangle(
                (int)Math.Round(srcX),
                (int)Math.Round(srcY),
                Math.Max(1, (int)Math.Round(srcW)),
                Math.Max(1, (int)Math.Round(srcH)));
            if (source.Right > _workshop.Width)
                source.Width = _workshop.Width - source.X;
            if (source.Bottom > _workshop.Height)
                source.Height = _workshop.Height - source.Y;
            if (source.Width < 1 || source.Height < 1)
                return;
            spriteBatch.Draw(_workshop, panel, source, Color.White);
        }

        void DrawRow(SpriteBatch spriteBatch, int index, Rectangle row)
        {
            FlatRow flat = _rows[index];
            MothershipInstallation item = flat.Item;
            bool selected = ReferenceEquals(item, _selected);
            bool keyed = _keysOwn && _focus == FocusList && selected;
            bool rowHot = _hasHover && (_hover.Kind == HitKind.Row || _hover.Kind == HitKind.Toggle) && _hover.Index == index;
            Color state = RowColor(item);
            string prefix = keyed ? "> " : selected ? "* " : "  ";
            float textH = _fonts[1].MeasureString("Ay").Y;
            float textY = row.Y + (row.Height - textH) * 0.5f;
            spriteBatch.DrawString(_fonts[1], prefix, new Vector2(row.X, textY), (keyed || rowHot) ? Color.Yellow : state);

            if (HasChildren(item))
            {
                Rectangle toggle = ToggleRect(row, flat.Depth);
                bool toggleHot = _hasHover && _hover.Kind == HitKind.Toggle && _hover.Index == index;
                DrawToggle(spriteBatch, toggle, _expanded.Contains(item), toggleHot);
            }

            float prefixW = _fonts[1].MeasureString("> ").X;
            float nameX = row.X + prefixW + flat.Depth * ToggleSize + ToggleSize + 6;
            string name = item.Name ?? "";
            float maxW = row.Right - nameX - 4f;
            float scale = 1f;
            float nameW = _fonts[1].MeasureString(string.IsNullOrEmpty(name) ? " " : name).X;
            if (maxW > 8f && nameW > maxW)
                scale = maxW / nameW;
            spriteBatch.DrawString(_fonts[1], name, new Vector2(nameX, textY), state, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        void DrawToggle(SpriteBatch spriteBatch, Rectangle rect, bool open, bool hot)
        {
            Color mark = hot ? Color.Yellow : Color.White;
            DrawRect(spriteBatch, rect, hot ? Color.Yellow : Color.Gray);
            int cx = rect.X + rect.Width / 2;
            int cy = rect.Y + rect.Height / 2;
            int arm = 3;
            spriteBatch.Draw(_pixel, new Rectangle(cx - arm, cy, arm * 2 + 1, 1), mark);
            if (!open)
                spriteBatch.Draw(_pixel, new Rectangle(cx, cy - arm, 1, arm * 2 + 1), mark);
        }

        void DrawDetail(SpriteBatch spriteBatch)
        {
            if (_pixel == null || _detail.Width < 1 || _detail.Height < 1)
                return;
            spriteBatch.Draw(_pixel, _detail, Color.Black * 0.75f);
            DrawRect(spriteBatch, _detail, Color.Gray);

            int step = _fonts[1].LineSpacing + 4;
            int x = _detail.X + 16;
            int y = _detail.Y + 16;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (y > _detail.Bottom - step)
                    break;
                DetailLine line = _lines[i];
                if (!string.IsNullOrEmpty(line.Text))
                    spriteBatch.DrawString(_fonts[1], line.Text, new Vector2(x + line.Indent, y), line.Color);
                y += step;
            }

            if (_showWork)
            {
                string label = _selected != null && _selected.Condition == MothershipCondition.NotInstalled ? "Install" : "Repair";
                bool hot = _hasHover && _hover.Kind == HitKind.Work;
                UiChrome.Draw(spriteBatch, _pixel, _fonts[1], label, _work, hot, _keysOwn && _focus == FocusWork);
            }
            if (_showCancel)
            {
                bool hot = _hasHover && _hover.Kind == HitKind.Cancel;
                UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Cancel", _cancel, hot, _keysOwn && _focus == FocusCancel);
            }
        }

        void UpdateRepairPopup(KeyboardState kb, MouseState mouse)
        {
            if (_game.Company.FinishedRepair == null)
                return;
            LayoutRepairPopup();
            if (UiInput.Moved(mouse, _previousMouse))
            {
                _hasHover = false;
                if (_buttons.Count > 0 && _buttons[0].Area.Contains(mouse.Position))
                {
                    _hasHover = true;
                    _hover = _buttons[0];
                    _repairKeys = false;
                }
            }
            bool clicked = UiPointer.LeftPressed(mouse, _previousMouse) && _hasHover && _hover.Kind == HitKind.Dismiss;
            if (clicked
                || IsPressed(kb, Keys.Enter)
                || IsPressed(kb, Keys.Space)
                || IsPressed(kb, Keys.Escape)
                || IsPressed(kb, Keys.Back))
                DismissRepair();
        }

        void DismissRepair()
        {
            RepairNotice notice = _game.Company.FinishedRepair;
            _game.Company.FinishedRepair = null;
            _repairKeys = true;
            _hasHover = false;
            _focus = FocusList;
            if (notice != null && notice.ThenOffice && _game.Company.BillsDue)
            {
                _game.ChangeScreen(new OfficeScreen(_game, _fonts));
                return;
            }
            if (notice != null && notice.ThenBridge && _game.Company.HasActiveEvent)
                _game.ChangeScreen(new BridgeScreen(_game, _fonts));
        }

        void LayoutRepairPopup()
        {
            _buttons.Clear();
            RepairNotice notice = _game.Company.FinishedRepair;
            if (notice == null)
                return;
            Rectangle panel = RepairPanel(notice);
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "OK", panel.X + 28, panel.Bottom - 56),
                Kind = HitKind.Dismiss
            });
        }

        Rectangle RepairPanel(RepairNotice notice)
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            int effects = notice == null || notice.Effects == null ? 0 : MothershipInstallation.DisplayEffects(notice.Effects).Count;
            int lineH = _fonts[1].LineSpacing + 4;
            int w = 640;
            if (w > viewport.Width - 48)
                w = Math.Max(420, viewport.Width - 48);
            int h = 28 + (1 + effects) * lineH + 24 + 56;
            int maxH = viewport.Height - 48;
            if (maxH < 180)
                maxH = 180;
            if (h > maxH)
                h = maxH;
            return new Rectangle((viewport.Width - w) / 2, (viewport.Height - h) / 2, w, h);
        }

        void DrawRepairPopup(SpriteBatch spriteBatch)
        {
            RepairNotice notice = _game.Company.FinishedRepair;
            if (notice == null || _pixel == null || _fonts[1] == null)
                return;
            Viewport viewport = _game.GraphicsDevice.Viewport;
            Rectangle panel = RepairPanel(notice);
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.55f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);
            string name = notice.Item != null ? (notice.Item.Name ?? "") : "";
            string title = name.Length == 0 ? "Repairs are complete." : name + " repairs are complete.";
            List<string> effects = MothershipInstallation.DisplayEffects(notice.Effects);
            int lineH = _fonts[1].LineSpacing + 4;
            int x = panel.X + 28;
            int y = panel.Y + 28;
            spriteBatch.DrawString(_fonts[1], title, new Vector2(x, y), Color.White);
            y += lineH;
            int limit = panel.Bottom - 64;
            for (int i = 0; i < effects.Count; i++)
            {
                if (y > limit)
                    break;
                spriteBatch.DrawString(_fonts[1], effects[i], new Vector2(x, y), Color.LightGray);
                y += lineH;
            }
            LayoutRepairPopup();
            bool hot = _hasHover && _hover.Kind == HitKind.Dismiss;
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "OK", _buttons[0].Area, hot, _repairKeys);
        }

        void LayoutCancelDialog(MothershipInstallation work)
        {
            _buttons.Clear();
            Rectangle panel = CancelPanel();
            int y = panel.Bottom - 56;
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Confirm", panel.X + 28, y),
                Kind = HitKind.Confirm
            });
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Cancel", panel.X + 220, y),
                Kind = HitKind.Dismiss
            });
        }

        Rectangle CancelPanel()
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            int w = 640;
            if (w > viewport.Width - 48)
                w = Math.Max(420, viewport.Width - 48);
            int h = 220;
            return new Rectangle((viewport.Width - w) / 2, (viewport.Height - h) / 2, w, h);
        }

        void DrawCancelDialog(SpriteBatch spriteBatch)
        {
            MothershipInstallation work = MothershipInstallation.FindWork(_game.Company.Installations);
            if (work == null || _pixel == null)
                return;
            Viewport viewport = _game.GraphicsDevice.Viewport;
            Rectangle panel = CancelPanel();
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.55f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);
            string name = string.IsNullOrEmpty(work.Name) ? "this task" : work.Name;
            int refund = work.CancelRefund();
            int x = panel.X + 28;
            int y = panel.Y + 28;
            spriteBatch.DrawString(_fonts[1], "All progress on " + name + " will be lost.", new Vector2(x, y), Color.LightGray);
            y += 32;
            spriteBatch.DrawString(_fonts[1], "Refund: " + refund.ToString("N0") + " credits.", new Vector2(x, y), Color.White);
            LayoutCancelDialog(work);
            bool confirmHot = _hasHover && _hover.Kind == HitKind.Confirm;
            bool dismissHot = _hasHover && _hover.Kind == HitKind.Dismiss;
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Confirm", _buttons[0].Area, confirmHot, _confirmKeys && _confirmFocus == 0);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Cancel", _buttons[1].Area, dismissHot, _confirmKeys && _confirmFocus == 1);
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
