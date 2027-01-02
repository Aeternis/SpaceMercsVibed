using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class RefitScreen : IScreen
    {
        enum HitKind { Menu, Repair, Stock, Reset, Cancel, Start, QuoteAccept, QuoteCancel, Discard, Keep, ResetYes }
        enum Popup { None, Cancel, Reset, Work }

        const int FocusRepair = 0;
        const int FocusStock = 1;
        const int FocusReset = 2;
        const int FocusCancel = 3;
        const int FocusStart = 4;

        struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
        }

        struct InvRow
        {
            public Rectangle Area;
            public string Text;
            public Color Color;
            public ShipWeapon Weapon;
            public ShipModule Module;
        }

        readonly SpaceMercsGame _game;
        readonly SpriteFont[] _fonts;
        readonly Ship _ship;
        readonly ShipSchematicView _schematic = new();
        readonly List<HitButton> _buttons = new();
        readonly List<HitButton> _popupButtons = new();
        readonly List<InvRow> _rows = new();
        readonly List<string> _notes = new();

        RefitSession _session;
        Texture2D _pixel;
        KeyboardState _prevKeyboard;
        MouseState _prevMouse;
        int _focus = FocusRepair;
        Popup _popup;
        RepairOrder _quote;
        int _popupFocus;
        bool _keysOwn = true;
        bool _popupKeys = true;
        int _buttonHover = -1;
        int _popupHover = -1;
        int _rowHover = -1;
        int _tabHover = -1;
        bool _notesWarn = true;
        float _noteAge;
        Rectangle _notePanel;
        const float NoteHold = 5f;
        const float NoteFade = 3f;
        const float NoteBlink = 0.3f;
        const int NotesTop = 400;
        int _leftDrop;
        int _scroll;
        int _contentHeight;
        Rectangle _inventoryPanel;
        Rectangle _listView;
        Vector2 _schematicCenter;
        int _schematicSide;
        bool _dragArmed;
        bool _dragLifted;
        RefitDrag _drag;
        MouseCursor _dragCursor;
        ShipWeapon _pressWeapon;
        ShipModule _pressModule;
        Point _pressAt;
        int _invTab;
        readonly Rectangle[] _tabRects = new Rectangle[3];
        static readonly string[] TabNames = { "Weapons", "Modules", "Removed" };

        public RefitScreen(SpaceMercsGame game, SpriteFont[] fonts, Ship ship)
        {
            _game = game;
            _fonts = fonts;
            _ship = ship;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _schematic.Attach(_pixel, _fonts[1], _game.Content);
            _schematic.ClearTip();
            if (_ship != null)
                _session = RefitSession.Open(_game.Company, _ship);
        }

        public void Unload()
        {
            RestoreCursor();
            _pixel?.Dispose();
            _pixel = null;
        }

        public void Update(GameTime gameTime)
        {
            KeyboardState kb = Keyboard.GetState();
            MouseState mouse = Mouse.GetState();
            Layout();
            TickNotes(gameTime, mouse);

            if (_popup != Popup.None)
            {
                _schematic.ClearTip();
                UpdatePopup(kb, mouse);
                _prevKeyboard = kb;
                _prevMouse = mouse;
                return;
            }

            if (_inventoryPanel.Contains(mouse.Position))
            {
                int wheel = mouse.ScrollWheelValue - _prevMouse.ScrollWheelValue;
                if (wheel != 0)
                {
                    _scroll -= wheel / 120 * 28;
                    Layout();
                }
            }

            bool released = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;
            if (released && (_dragArmed || _dragLifted))
                FinishDrag(mouse);

            bool scrolled = false;
            int wheelDelta = mouse.ScrollWheelValue - _prevMouse.ScrollWheelValue;
            if (_inventoryPanel.Contains(mouse.Position) && wheelDelta != 0)
                scrolled = true;
            if (UiInput.Moved(mouse, _prevMouse) || scrolled)
            {
                int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
                _buttonHover = hit;
                _tabHover = TabAt(mouse.Position);
                _rowHover = RowAt(mouse.Position);
                if (_buttonHover >= 0 || _tabHover >= 0 || _rowHover >= 0)
                    _keysOwn = false;
            }

            bool pressed = UiPointer.LeftPressed(mouse, _prevMouse);
            int tab = _tabHover;
            if (!_dragArmed && pressed && _buttonHover >= 0
                && (_buttons[_buttonHover].Kind == HitKind.Menu || _session != null))
                Activate(_buttons[_buttonHover].Kind);
            else if (_session != null && !_dragArmed && pressed && tab >= 0)
            {
                if (_invTab != tab)
                {
                    _invTab = tab;
                    _scroll = 0;
                }
            }
            else if (_session != null && !_dragArmed && pressed)
                ArmDrag(mouse.Position);
            else if (_dragArmed && !_dragLifted && mouse.LeftButton == ButtonState.Pressed)
                TryBeginDrag(mouse.Position);

            if (!_dragArmed)
            {
                bool allow = UiInput.AllowArrows(mouse, _prevMouse, _buttonHover >= 0 || _rowHover >= 0 || _tabHover >= 0);
                if (IsPressed(kb, Keys.M))
                    Activate(HitKind.Menu);
                else if (IsPressed(kb, Keys.Escape))
                    BeginPopup(Popup.Cancel, 1);
                else if (IsPressed(kb, Keys.Tab))
                {
                    _focus = Math.Min(FocusStart, _focus + 1);
                    ClaimKeys();
                }
                else if (allow && (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W) || IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A)))
                {
                    _focus = Math.Max(0, _focus - 1);
                    ClaimKeys();
                }
                else if (allow && (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S) || IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D)))
                {
                    _focus = Math.Min(FocusStart, _focus + 1);
                    ClaimKeys();
                }
                else if (_keysOwn && (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)))
                    Activate(KindOf(_focus));
            }

            if (_dragLifted || _popup != Popup.None)
                _schematic.ClearTip();
            else
                _schematic.UpdateTip(gameTime, mouse, true);

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        void UpdatePopup(KeyboardState kb, MouseState mouse)
        {
            LayoutPopup();
            if (UiInput.Moved(mouse, _prevMouse))
            {
                _popupHover = UiPointer.HitTest(_popupButtons, button => button.Area, mouse.Position);
                if (_popupHover >= 0)
                    _popupKeys = false;
            }

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _popupHover >= 0;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
            {
                ClosePopup();
                return;
            }
            bool allow = UiInput.AllowArrows(mouse, _prevMouse, _popupHover >= 0);
            if (allow && (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W)))
            {
                _popupFocus = 0;
                ClaimPopup();
            }
            else if (IsPressed(kb, Keys.Tab) || (allow && (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))))
            {
                _popupFocus = 1;
                ClaimPopup();
            }
            else if (_popupKeys && (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)))
            {
                if (_popupFocus == 0)
                    ConfirmPopup();
                else
                    ClosePopup();
            }
            else if (clicked)
            {
                HitKind kind = _popupButtons[_popupHover].Kind;
                if (kind == HitKind.QuoteAccept || kind == HitKind.Discard || kind == HitKind.ResetYes)
                    ConfirmPopup();
                else
                    ClosePopup();
            }
        }

        void ConfirmPopup()
        {
            if (_popup == Popup.Cancel)
            {
                _game.ChangeScreen(new HangarScreen(_game, _fonts));
                return;
            }
            if (_popup == Popup.Reset)
            {
                if (_ship != null)
                    _session = RefitSession.Open(_game.Company, _ship);
                _scroll = 0;
                _schematic.ClearTip();
                ClosePopup();
                SetNotes(new List<string> { "Changes discarded. The ship matches the hangar." }, false);
                return;
            }
            if (_quote != null && CanAccept(out _) && _quote.TryAccept(_game.Company))
                _game.ChangeScreen(new HangarScreen(_game, _fonts));
        }

        void ClosePopup()
        {
            _popup = Popup.None;
            _quote = null;
            _popupHover = -1;
        }

        void BeginPopup(Popup popup, int focus)
        {
            _popup = popup;
            _popupFocus = focus;
            _popupKeys = true;
            _popupHover = -1;
        }

        void ClaimKeys()
        {
            _keysOwn = true;
            _buttonHover = -1;
            _rowHover = -1;
            _tabHover = -1;
        }

        void ClaimPopup()
        {
            _popupKeys = true;
            _popupHover = -1;
        }

        int RowAt(Point point)
        {
            if (!_listView.Contains(point))
                return -1;
            for (int i = 0; i < _rows.Count; i++)
            {
                InvRow row = _rows[i];
                if (row.Weapon == null && row.Module == null)
                    continue;
                if (row.Area.Contains(point))
                    return i;
            }
            return -1;
        }

        void Activate(HitKind kind)
        {
            if (kind == HitKind.Menu)
            {
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
                return;
            }
            if (_session == null)
                return;
            if (kind == HitKind.Repair)
            {
                if (!_game.Company.CanRepairShip)
                {
                    SetNotes(new List<string> { "The repair systems need to be fixed first." }, true);
                    return;
                }
                _session.RepairWorking();
                SetNotes(new List<string> { "Hull, armor, structure, and critical hits repaired. Destroyed systems were left in place." }, false);
            }
            else if (kind == HitKind.Stock)
            {
                if (!_game.Company.CanRefitShip)
                {
                    SetNotes(new List<string> { "The workshop cannot refit ships until it is fixed." }, true);
                    return;
                }
                List<string> warnings = new();
                _session.StockWorking(warnings);
                if (warnings.Count == 0)
                    SetNotes(new List<string> { "Class loadout restored." }, false);
                else
                    SetNotes(warnings, true);
            }
            else if (kind == HitKind.Reset)
                BeginPopup(Popup.Reset, 1);
            else if (kind == HitKind.Cancel)
                BeginPopup(Popup.Cancel, 1);
            else if (kind == HitKind.Start)
            {
                if (!_game.Company.CanRefitShip)
                {
                    SetNotes(new List<string> { "The workshop cannot refit ships until it is fixed." }, true);
                    return;
                }
                _quote = _session.Quote(_game.Company);
                if (_quote == null)
                {
                    SetNotes(new List<string> { "No changes to commit." }, false);
                    return;
                }
                BeginPopup(Popup.Work, CanAccept(out _) ? 0 : 1);
            }
        }

        void ArmDrag(Point point)
        {
            _pressWeapon = null;
            _pressModule = null;
            if (_schematic.TryPick(point, out _, out ShipWeapon weapon, out ShipModule module) && (weapon != null || module != null))
            {
                _pressWeapon = weapon;
                _pressModule = module;
                _pressAt = point;
                _dragArmed = true;
                return;
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                InvRow row = _rows[i];
                if ((row.Weapon == null && row.Module == null) || !row.Area.Contains(point) || !_listView.Contains(point))
                    continue;
                _pressWeapon = row.Weapon;
                _pressModule = row.Module;
                _pressAt = point;
                _dragArmed = true;
                return;
            }
        }

        void TryBeginDrag(Point point)
        {
            int dx = point.X - _pressAt.X;
            int dy = point.Y - _pressAt.Y;
            if (dx * dx + dy * dy < 36)
                return;
            string error = null;
            bool ok = false;
            RefitDrag drag = default;
            if (_pressWeapon != null)
                ok = _session.TryLiftWeapon(_pressWeapon, out drag, out error);
            else if (_pressModule != null)
                ok = _session.TryLiftModule(_pressModule, out drag, out error);
            if (!ok)
            {
                _dragArmed = false;
                if (!string.IsNullOrEmpty(error))
                    SetNotes(new List<string> { error }, true);
                return;
            }
            _drag = drag;
            _dragLifted = true;
            ShowDragCursor();
        }

        void FinishDrag(MouseState mouse)
        {
            if (!_dragLifted)
            {
                ClearDrag();
                return;
            }
            string error;
            if (_schematic.TryPick(mouse.Position, out ShipComponent part, out _, out _) && part != null)
                error = _drag.Module != null ? _session.DropModule(_drag, part) : _session.DropWeapon(_drag, part);
            else if (_inventoryPanel.Contains(mouse.Position) || _drag.From != null)
                error = _session.DropToInventory(_drag);
            else
            {
                _session.Restore(_drag);
                error = null;
            }
            ClearDrag();
            if (string.IsNullOrEmpty(error))
                _notes.Clear();
            else
                SetNotes(new List<string> { error }, true);
        }

        void ClearDrag()
        {
            _dragArmed = false;
            _dragLifted = false;
            _drag = default;
            _pressWeapon = null;
            _pressModule = null;
            RestoreCursor();
        }

        void ShowDragCursor()
        {
            ShipSchematicView.SystemColors(_drag.Weapon, _drag.Module, out Color fill, out Color light, out Color dark);
            Texture2D texture = MakeDragCursor(_game.GraphicsDevice, fill, light, dark);
            MouseCursor next = MouseCursor.FromTexture2D(texture, 0, 0);
            texture.Dispose();
            Mouse.SetCursor(next);
            _dragCursor?.Dispose();
            _dragCursor = next;
        }

        void RestoreCursor()
        {
            if (_dragCursor == null)
                return;
            _game.UseDefaultCursor();
            _dragCursor.Dispose();
            _dragCursor = null;
        }

        static Texture2D MakeDragCursor(GraphicsDevice device, Color fill, Color light, Color dark)
        {
            const int size = 32;
            const int chamfer = 7;
            const int lip = 2;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (!CursorInside(x, y, size, chamfer))
                    {
                        pixels[y * size + x] = Color.Transparent;
                        continue;
                    }
                    bool onTop = y < lip || !CursorInside(x, y - lip, size, chamfer);
                    bool onLeft = x < lip || !CursorInside(x - lip, y, size, chamfer);
                    bool onBottom = y >= size - lip || !CursorInside(x, y + lip, size, chamfer);
                    bool onRight = x >= size - lip || !CursorInside(x + lip, y, size, chamfer);
                    Color color = fill;
                    if (onTop || onLeft)
                        color = light;
                    if (onBottom || onRight)
                        color = dark;
                    pixels[y * size + x] = color;
                }
            }
            Texture2D texture = new Texture2D(device, size, size);
            texture.SetData(pixels);
            return texture;
        }

        static bool CursorInside(int x, int y, int size, int chamfer)
        {
            if (x < 0 || y < 0 || x >= size || y >= size)
                return false;
            int max = size - 1;
            if (x + y < chamfer)
                return false;
            if ((max - x) + y < chamfer)
                return false;
            if (x + (max - y) < chamfer)
                return false;
            if ((max - x) + (max - y) < chamfer)
                return false;
            return true;
        }

        int TabAt(Point point)
        {
            for (int i = 0; i < _tabRects.Length; i++)
            {
                if (_tabRects[i].Contains(point))
                    return i;
            }
            return -1;
        }

        bool CanAccept(out string reason)
        {
            reason = null;
            if (_quote == null || _quote.Tasks.Count == 0)
            {
                reason = "No work can be started.";
                return false;
            }
            if (_game.Company.ActiveRepair != null)
            {
                reason = "The hangar is already repairing a ship.";
                return false;
            }
            if (_session != null && _game.Company.DeployedShips != null && _game.Company.DeployedShips.Contains(_session.Real))
            {
                reason = "Deployed ships cannot be refit.";
                return false;
            }
            return true;
        }

        void SetNotes(List<string> lines, bool warn)
        {
            _notes.Clear();
            _notesWarn = warn;
            _noteAge = 0f;
            _notePanel = Rectangle.Empty;
            if (lines == null)
                return;
            for (int i = 0; i < lines.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(lines[i]))
                    _notes.Add(lines[i]);
            }
        }

        void Layout()
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            _buttons.Clear();
            Rectangle menu = UiChrome.Measure(_fonts[1], "Menu", 40, DividedLayout.TitleY);
            _buttons.Add(new HitButton { Area = menu, Kind = HitKind.Menu });
            _leftDrop = menu.Bottom + 8 - DividedLayout.TitleY;
            int x = 40;
            int y = 200 + _leftDrop;
            y = AddButton("Repair", HitKind.Repair, x, y);
            y = AddButton("Stock Config", HitKind.Stock, x, y);
            y = AddButton("Reset", HitKind.Reset, x, y);
            y = AddButton("Cancel Refit", HitKind.Cancel, x, y);
            AddButton("Start Work", HitKind.Start, x, y);

            int panelW = 340;
            int panelX = viewport.Width - panelW - 20;
            int panelY = 96;
            int panelH = viewport.Height - panelY - 48;
            if (panelH < 200)
                panelH = 200;
            _inventoryPanel = new Rectangle(panelX, panelY, panelW, panelH);
            int tabY = panelY + 10;
            int tabH = 32;
            int tabGap = 6;
            int tabW = (panelW - 24 - tabGap * 2) / 3;
            for (int i = 0; i < _tabRects.Length; i++)
                _tabRects[i] = new Rectangle(panelX + 12 + i * (tabW + tabGap), tabY, tabW, tabH);
            int listTop = tabY + tabH + 8;
            _listView = new Rectangle(panelX + 12, listTop, panelW - 24, panelY + panelH - listTop - 12);

            int centerLeft = 300;
            int centerRight = panelX - 16;
            int top = 84;
            int bottom = viewport.Height - 44;
            int availW = centerRight - centerLeft;
            int availH = bottom - top;
            if (availW < 160)
                availW = 160;
            if (availH < 160)
                availH = 160;
            _schematicSide = availW < availH ? availW : availH;
            _schematicCenter = new Vector2(centerLeft + (centerRight - centerLeft) / 2f, top + (bottom - top) / 2f);
            LayoutInventory();
        }

        int AddButton(string label, HitKind kind, int x, int y)
        {
            Rectangle area = UiChrome.Measure(_fonts[1], label, x, y);
            _buttons.Add(new HitButton
            {
                Area = area,
                Kind = kind
            });
            return area.Bottom + 8;
        }

        void LayoutInventory()
        {
            _rows.Clear();
            if (_session == null)
                return;
            int y = 0;
            if (_invTab == 0)
                y = LayoutWeaponInventory(y);
            else if (_invTab == 1)
                y = LayoutModuleInventory(y);
            else
            {
                bool any = false;
                for (int i = 0; i < _session.RemovedWeapons.Count; i++)
                {
                    ShipWeapon weapon = _session.RemovedWeapons[i];
                    if (weapon == null)
                        continue;
                    any = true;
                    y = AddRow(weapon.DisplayName(), Color.White, weapon, null, y);
                }
                for (int i = 0; i < _session.RemovedModules.Count; i++)
                {
                    ShipModule module = _session.RemovedModules[i];
                    if (module == null)
                        continue;
                    any = true;
                    y = AddRow(ModuleRow(module), Color.White, null, module, y);
                }
                if (!any)
                    y = AddRow("(none)", Color.DarkGray, null, null, y);
            }
            _contentHeight = y;
            int maxScroll = _contentHeight - _listView.Height;
            if (maxScroll < 0)
                maxScroll = 0;
            if (_scroll < 0)
                _scroll = 0;
            if (_scroll > maxScroll)
                _scroll = maxScroll;

            for (int i = 0; i < _rows.Count; i++)
            {
                InvRow row = _rows[i];
                row.Area.Y += _listView.Y - _scroll;
                row.Area.X = _listView.X;
                _rows[i] = row;
            }
        }

        static string ModuleRow(ShipModule module)
        {
            string text = module.DisplayName();
            if (!module.Optional)
                text += "  [" + RefitSession.EssentialLabel(module.EssentialType) + "]";
            return text;
        }

        int LayoutWeaponInventory(int y)
        {
            var items = new List<ShipWeapon>();
            for (int i = 0; i < _session.Weapons.Count; i++)
            {
                ShipWeapon weapon = _session.Weapons[i];
                if (weapon != null)
                    items.Add(weapon);
            }
            if (items.Count == 0)
                return AddRow("(none)", Color.DarkGray, null, null, y);
            items.Sort(CompareInventoryWeapons);
            int index = 0;
            int shownSize = int.MinValue;
            while (index < items.Count)
            {
                ShipWeapon weapon = items[index];
                if (weapon.SizeClass != shownSize)
                {
                    shownSize = weapon.SizeClass;
                    y = AddRow("Size " + shownSize, Color.CornflowerBlue, null, null, y);
                }
                string label = weapon.DisplayName();
                int count = 1;
                while (index + count < items.Count && SameInventoryWeapon(items[index + count], weapon))
                    count++;
                y = AddRow(InventoryStack(count, label), Color.White, weapon, null, y);
                index += count;
            }
            return y;
        }

        int LayoutModuleInventory(int y)
        {
            var items = new List<ShipModule>();
            for (int i = 0; i < _session.Modules.Count; i++)
            {
                ShipModule module = _session.Modules[i];
                if (module != null)
                    items.Add(module);
            }
            if (items.Count == 0)
                return AddRow("(none)", Color.DarkGray, null, null, y);
            items.Sort(CompareInventoryModules);
            int index = 0;
            while (index < items.Count)
            {
                ShipModule module = items[index];
                string label = ModuleRow(module);
                int count = 1;
                while (index + count < items.Count && SameInventoryModule(items[index + count], module))
                    count++;
                y = AddRow(InventoryStack(count, label), Color.White, null, module, y);
                index += count;
            }
            return y;
        }

        static int CompareInventoryWeapons(ShipWeapon a, ShipWeapon b)
        {
            int size = a.SizeClass.CompareTo(b.SizeClass);
            if (size != 0)
                return size;
            int name = string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.OrdinalIgnoreCase);
            if (name != 0)
                return name;
            return string.Compare(a.DisplayName() ?? "", b.DisplayName() ?? "", StringComparison.OrdinalIgnoreCase);
        }

        static bool SameInventoryWeapon(ShipWeapon a, ShipWeapon b)
        {
            return a.SizeClass == b.SizeClass
                && string.Equals(a.DisplayName() ?? "", b.DisplayName() ?? "", StringComparison.Ordinal);
        }

        static int CompareInventoryModules(ShipModule a, ShipModule b)
        {
            int name = string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.OrdinalIgnoreCase);
            if (name != 0)
                return name;
            return string.Compare(ModuleRow(a), ModuleRow(b), StringComparison.OrdinalIgnoreCase);
        }

        static bool SameInventoryModule(ShipModule a, ShipModule b)
        {
            return string.Equals(ModuleRow(a), ModuleRow(b), StringComparison.Ordinal);
        }

        static string InventoryStack(int count, string name)
        {
            if (count <= 1)
                return name ?? "";
            return "[" + count + "] " + (name ?? "");
        }

        int AddRow(string text, Color color, ShipWeapon weapon, ShipModule module, int y)
        {
            _rows.Add(new InvRow
            {
                Area = new Rectangle(0, y, _listView.Width, 24),
                Text = text,
                Color = color,
                Weapon = weapon,
                Module = module
            });
            return y + 26;
        }

        void LayoutPopup()
        {
            _popupButtons.Clear();
            if (_popup == Popup.None)
                return;
            Rectangle panel = _popup == Popup.Work ? WorkPanel() : ConfirmPanel();
            int y = panel.Bottom - 52;
            if (_popup == Popup.Work)
            {
                _popupButtons.Add(new HitButton
                {
                    Area = UiChrome.Measure(_fonts[1], "Accept Work Order", panel.X + 36, y),
                    Kind = HitKind.QuoteAccept
                });
                _popupButtons.Add(new HitButton
                {
                    Area = UiChrome.Measure(_fonts[1], "Cancel", panel.X + 420, y),
                    Kind = HitKind.QuoteCancel
                });
                return;
            }
            if (_popup == Popup.Reset)
            {
                _popupButtons.Add(new HitButton
                {
                    Area = UiChrome.Measure(_fonts[1], "Reset", panel.X + 36, y),
                    Kind = HitKind.ResetYes
                });
                _popupButtons.Add(new HitButton
                {
                    Area = UiChrome.Measure(_fonts[1], "Keep Editing", panel.X + 280, y),
                    Kind = HitKind.Keep
                });
                return;
            }
            _popupButtons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Discard", panel.X + 36, y),
                Kind = HitKind.Discard
            });
            _popupButtons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Keep Editing", panel.X + 280, y),
                Kind = HitKind.Keep
            });
        }

        Rectangle WorkPanel()
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            int w = 860;
            int h = Math.Min(860, viewport.Height - 80);
            if (h < 320)
                h = 320;
            return new Rectangle((viewport.Width - w) / 2, (viewport.Height - h) / 2, w, h);
        }

        Rectangle ConfirmPanel()
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            int w = 640;
            int h = 240;
            return new Rectangle((viewport.Width - w) / 2, (viewport.Height - h) / 2, w, h);
        }

        static int FocusOf(HitKind kind)
        {
            if (kind == HitKind.Stock)
                return FocusStock;
            if (kind == HitKind.Reset || kind == HitKind.ResetYes)
                return FocusReset;
            if (kind == HitKind.Cancel)
                return FocusCancel;
            if (kind == HitKind.Start)
                return FocusStart;
            return FocusRepair;
        }

        static HitKind KindOf(int focus)
        {
            if (focus == FocusStock)
                return HitKind.Stock;
            if (focus == FocusReset)
                return HitKind.Reset;
            if (focus == FocusCancel)
                return HitKind.Cancel;
            if (focus == FocusStart)
                return HitKind.Start;
            return HitKind.Repair;
        }

        static int PopupFocusOf(HitKind kind)
        {
            if (kind == HitKind.QuoteCancel || kind == HitKind.Keep)
                return 1;
            return 0;
        }

        void DrawPopupButton(SpriteBatch spriteBatch, HitKind kind, string label, bool enabled = true)
        {
            for (int i = 0; i < _popupButtons.Count; i++)
            {
                if (_popupButtons[i].Kind != kind)
                    continue;
                bool selected = _popupKeys && PopupFocusOf(kind) == _popupFocus;
                bool hovered = i == _popupHover;
                UiChrome.Draw(spriteBatch, _pixel, _fonts[1], label, _popupButtons[i].Area, hovered, selected, enabled);
                return;
            }
        }

        bool IsPressed(KeyboardState current, Keys key)
        {
            return current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            Layout();
            HangarDeck.Draw(spriteBatch, _game.Content, viewport.Bounds, _schematicCenter);
            DrawControlsPlate(spriteBatch);

            Ship ship = _session != null ? _session.Working : _ship;
            string identifier = ship != null ? ship.Identifier : "";
            string title = string.IsNullOrEmpty(identifier) ? "Refit" : "Refit " + identifier;
            spriteBatch.DrawString(_fonts[0], title, new Vector2(40, DividedLayout.TitleY + _leftDrop), MainMenuScreen.RoguesColor,
                0f, Vector2.Zero, DividedLayout.TitleScale, SpriteEffects.None, 0f);
            if (ship != null)
            {
                string name = ship.DisplayName();
                float scale = 1f;
                float width = _fonts[1].MeasureString(name).X;
                if (width > 250f && width > 1f)
                    scale = 250f / width;
                spriteBatch.DrawString(_fonts[1], name, new Vector2(40, 96 + _leftDrop), Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                string pools = "WEP " + ship.WeaponPower + "/" + ship.MaxWeaponPower
                    + "   ENG " + ship.EnginePower + "/" + ship.MaxEnginePower
                    + "   CPU " + ship.ComputerPower + "/" + ship.MaxComputerPower;
                spriteBatch.DrawString(_fonts[1], pools, new Vector2(40, 124 + _leftDrop), Color.LightGray, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
                spriteBatch.DrawString(_fonts[1], OptionalLine(ship), new Vector2(40, 148 + _leftDrop), Color.LightGray, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
                spriteBatch.DrawString(_fonts[1], "Maximum weapon size: " + ship.WeaponSize, new Vector2(40, 172 + _leftDrop), Color.LightGray, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
            }

            Point mouse = Mouse.GetState().Position;
            for (int i = 0; i < _buttons.Count; i++)
            {
                HitButton button = _buttons[i];
                bool selected = button.Kind != HitKind.Menu && _keysOwn && FocusOf(button.Kind) == _focus;
                bool hovered = _popup == Popup.None && i == _buttonHover;
                UiChrome.Draw(spriteBatch, _pixel, _fonts[1], LabelOf(button.Kind), button.Area, hovered, selected);
            }
            DrawNotes(spriteBatch);

            if (_session != null)
                _schematic.DrawRefit(spriteBatch, _session.Working, _schematicCenter.X, _schematicCenter.Y, _schematicSide);

            DrawInventory(spriteBatch, mouse);
            spriteBatch.DrawString(_fonts[1], "Drag systems   |   Arrows move   |   Enter activates   |   Esc cancels   |   M = Menu",
                new Vector2(40, viewport.Height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);

            if (_popup == Popup.None && !_dragLifted)
                _schematic.DrawTips(spriteBatch, viewport);
            else if (_popup == Popup.Work && _quote != null)
                DrawWork(spriteBatch, viewport);
            else if (_popup == Popup.Cancel || _popup == Popup.Reset)
                DrawConfirm(spriteBatch, viewport);
        }

        void TickNotes(GameTime gameTime, MouseState mouse)
        {
            if (_notes.Count == 0)
                return;
            float dt = gameTime == null ? 0f : (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (dt < 0f)
                dt = 0f;
            else if (dt > 0.1f)
                dt = 0.1f;
            _noteAge += dt;
            if (_notePanel.Width > 0 && _notePanel.Contains(mouse.Position) && mouse.Position != _prevMouse.Position)
                _noteAge = 0f;
            if (_noteAge >= NoteHold + NoteFade)
            {
                _notes.Clear();
                _notePanel = Rectangle.Empty;
            }
        }

        float NoteAlpha()
        {
            if (_noteAge <= NoteHold)
                return 1f;
            float t = (_noteAge - NoteHold) / NoteFade;
            if (t < 0f)
                t = 0f;
            if (t > 1f)
                t = 1f;
            return 1f - t;
        }

        // Three on/off flashes across the first 0.3 seconds, then the mark stays up.
        bool WarningMarkVisible()
        {
            if (_noteAge >= NoteBlink)
                return true;
            int step = (int)(_noteAge / NoteBlink * 6f);
            if (step < 0)
                step = 0;
            if (step > 5)
                step = 5;
            return step % 2 == 0;
        }

        void DrawNotes(SpriteBatch spriteBatch)
        {
            if (_notes.Count == 0 || _fonts[1] == null)
            {
                _notePanel = Rectangle.Empty;
                return;
            }
            const int pad = 10;
            const int textWidth = 230;
            const int markW = 42;
            const int markH = 36;
            const int gap = 8;
            var lines = new List<string>();
            float widest = 0f;
            for (int i = 0; i < _notes.Count; i++)
                WrapNote(_notes[i], textWidth, lines, ref widest);
            if (lines.Count == 0)
            {
                _notePanel = Rectangle.Empty;
                return;
            }

            int inner = (int)Math.Ceiling(widest);
            if (inner < markW)
                inner = markW;
            int textBlock = lines.Count * 22;
            int panelW = inner + pad * 2;
            int panelH = pad + markH + gap + textBlock + pad;
            var panel = new Rectangle(40, NotesTop + _leftDrop, panelW, panelH);
            _notePanel = panel;

            float alpha = NoteAlpha();
            Color ink = (_notesWarn ? Color.Orange : Color.LightGray) * alpha;
            Color fill = (_notesWarn ? Color.Black : new Color(42, 44, 48)) * alpha;
            if (_pixel != null)
            {
                spriteBatch.Draw(_pixel, panel, fill);
                DrawRect(spriteBatch, panel, ink);
            }

            if (_notesWarn)
            {
                if (WarningMarkVisible())
                {
                    float cx = panel.X + panel.Width * 0.5f;
                    float top = panel.Y + pad;
                    var apex = new Vector2(cx, top);
                    var left = new Vector2(cx - markW * 0.5f, top + markH);
                    var right = new Vector2(cx + markW * 0.5f, top + markH);
                    DrawLine(spriteBatch, apex, left, ink);
                    DrawLine(spriteBatch, left, right, ink);
                    DrawLine(spriteBatch, right, apex, ink);
                    Vector2 glyph = _fonts[1].MeasureString("!");
                    Vector2 mid = (apex + left + right) / 3f;
                    spriteBatch.DrawString(_fonts[1], "!", new Vector2(mid.X - glyph.X * 0.5f, mid.Y - glyph.Y * 0.5f), ink);
                }
            }
            else
            {
                DrawCheckMark(spriteBatch, panel, pad, markH, Color.LimeGreen * alpha);
            }

            int textX = panel.X + pad;
            int textY = panel.Y + pad + markH + gap;
            for (int i = 0; i < lines.Count; i++)
            {
                spriteBatch.DrawString(_fonts[1], lines[i], new Vector2(textX, textY), ink);
                textY += 22;
            }
        }

        void DrawCheckMark(SpriteBatch spriteBatch, Rectangle panel, int pad, int markH, Color color)
        {
            float cx = panel.X + panel.Width * 0.5f;
            float cy = panel.Y + pad + markH * 0.5f;
            const float radius = 14f;
            DrawCircle(spriteBatch, new Vector2(cx, cy), radius, color);
            var start = new Vector2(cx - 7f, cy + 1f);
            var mid = new Vector2(cx - 2f, cy + 6f);
            var end = new Vector2(cx + 8f, cy - 6f);
            DrawLine(spriteBatch, start, mid, color);
            DrawLine(spriteBatch, mid, end, color);
        }

        void DrawCircle(SpriteBatch spriteBatch, Vector2 center, float radius, Color color)
        {
            if (_pixel == null || radius < 1f)
                return;
            int steps = (int)MathF.Ceiling(radius * MathF.PI * 2f);
            if (steps < 16)
                steps = 16;
            for (int i = 0; i < steps; i++)
            {
                float angle = i * MathF.PI * 2f / steps;
                int x = (int)MathF.Round(center.X + MathF.Cos(angle) * radius);
                int y = (int)MathF.Round(center.Y + MathF.Sin(angle) * radius);
                spriteBatch.Draw(_pixel, new Rectangle(x, y, 2, 2), color);
            }
        }

        void WrapNote(string text, int maxWidth, List<string> lines, ref float widest)
        {
            if (string.IsNullOrWhiteSpace(text) || _fonts[1] == null)
                return;
            string[] words = text.Split(' ');
            string line = "";
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (word.Length == 0)
                    continue;
                string trial = line.Length == 0 ? word : line + " " + word;
                if (line.Length == 0 || _fonts[1].MeasureString(trial).X <= maxWidth)
                    line = trial;
                else
                {
                    lines.Add(line);
                    float width = _fonts[1].MeasureString(line).X;
                    if (width > widest)
                        widest = width;
                    line = word;
                }
            }
            if (line.Length > 0)
            {
                lines.Add(line);
                float width = _fonts[1].MeasureString(line).X;
                if (width > widest)
                    widest = width;
            }
        }

        void DrawLine(SpriteBatch spriteBatch, Vector2 from, Vector2 to, Color color)
        {
            if (_pixel == null)
                return;
            float dx = to.X - from.X;
            float dy = to.Y - from.Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 0.5f)
                return;
            int steps = (int)MathF.Ceiling(len);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)MathF.Round(from.X + dx * t);
                int y = (int)MathF.Round(from.Y + dy * t);
                spriteBatch.Draw(_pixel, new Rectangle(x, y, 2, 2), color);
            }
        }

        // Left column only. NotesTop is reserved for the error panel, and the schematic starts at x = 300.
        void DrawControlsPlate(SpriteBatch spriteBatch)
        {
            if (_pixel == null || _fonts[0] == null || _fonts[1] == null)
                return;
            const int columnRight = 292;
            Ship ship = _session != null ? _session.Working : _ship;
            string identifier = ship != null ? ship.Identifier : "";
            string title = string.IsNullOrEmpty(identifier) ? "Refit" : "Refit " + identifier;
            Vector2 titleSize = _fonts[0].MeasureString(title) * DividedLayout.TitleScale;
            Rectangle bounds = new Rectangle(
                40,
                DividedLayout.TitleY + _leftDrop,
                Math.Max(1, (int)Math.Ceiling(titleSize.X)),
                Math.Max(1, (int)Math.Ceiling(titleSize.Y)));
            bool any = true;
            if (ship != null)
            {
                string name = ship.DisplayName();
                float scale = 1f;
                float nameWidth = _fonts[1].MeasureString(name).X;
                if (nameWidth > 250f && nameWidth > 1f)
                    scale = 250f / nameWidth;
                bounds = Rectangle.Union(bounds, TextRect(40, 96 + _leftDrop, name, scale));
                string pools = "WEP " + ship.WeaponPower + "/" + ship.MaxWeaponPower
                    + "   ENG " + ship.EnginePower + "/" + ship.MaxEnginePower
                    + "   CPU " + ship.ComputerPower + "/" + ship.MaxComputerPower;
                bounds = Rectangle.Union(bounds, TextRect(40, 124 + _leftDrop, pools, 0.85f));
                bounds = Rectangle.Union(bounds, TextRect(40, 148 + _leftDrop, OptionalLine(ship), 0.85f));
                bounds = Rectangle.Union(bounds, TextRect(40, 172 + _leftDrop, "Maximum weapon size: " + ship.WeaponSize, 0.85f));
            }
            for (int i = 0; i < _buttons.Count; i++)
            {
                bounds = any ? Rectangle.Union(bounds, _buttons[i].Area) : _buttons[i].Area;
                any = true;
            }
            if (!any)
                return;
            bounds.Inflate(14, 12);
            if (bounds.X < 8)
            {
                bounds.Width -= 8 - bounds.X;
                bounds.X = 8;
            }
            if (bounds.Right > columnRight)
                bounds.Width = columnRight - bounds.X;
            int notesTop = NotesTop + _leftDrop;
            if (bounds.Bottom > notesTop)
                bounds.Height = notesTop - bounds.Y;
            if (bounds.Width < 1 || bounds.Height < 1)
                return;
            spriteBatch.Draw(_pixel, bounds, Color.Black * 0.75f);
            DrawRect(spriteBatch, bounds, new Color(64, 68, 76));
        }

        Rectangle TextRect(float x, float y, string text, float scale)
        {
            Vector2 size = _fonts[1].MeasureString(string.IsNullOrEmpty(text) ? " " : text) * scale;
            return new Rectangle(
                (int)Math.Floor(x),
                (int)Math.Floor(y),
                Math.Max(1, (int)Math.Ceiling(size.X)),
                Math.Max(1, (int)Math.Ceiling(size.Y)));
        }

        void DrawInventory(SpriteBatch spriteBatch, Point mouse)
        {
            if (_pixel == null)
                return;
            spriteBatch.Draw(_pixel, _inventoryPanel, new Color(12, 16, 28) * 0.94f);
            DrawRect(spriteBatch, _inventoryPanel, new Color(96, 108, 124));
            DrawTabs(spriteBatch, mouse);
            for (int i = 0; i < _rows.Count; i++)
            {
                InvRow row = _rows[i];
                if (row.Area.Bottom < _listView.Y || row.Area.Y > _listView.Bottom)
                    continue;
                bool hot = i == _rowHover;
                Color color = hot ? Color.Yellow : row.Color;
                spriteBatch.DrawString(_fonts[1], row.Text, new Vector2(row.Area.X, row.Area.Y), color);
            }
        }

        void DrawTabs(SpriteBatch spriteBatch, Point mouse)
        {
            for (int i = 0; i < _tabRects.Length; i++)
            {
                Rectangle tab = _tabRects[i];
                bool selected = i == _invTab;
                bool hot = i == _tabHover;
                spriteBatch.Draw(_pixel, tab, selected ? new Color(36, 48, 72) : new Color(18, 22, 32));
                DrawRect(spriteBatch, tab, selected ? Color.CornflowerBlue : new Color(72, 80, 96));
                string label = TabNames[i];
                Vector2 size = _fonts[1].MeasureString(label);
                float x = tab.X + (tab.Width - size.X) / 2f;
                float y = tab.Y + (tab.Height - size.Y) / 2f;
                Color color = selected || hot ? Color.Yellow : Color.LightGray;
                spriteBatch.DrawString(_fonts[1], label, new Vector2(x, y), color);
            }
        }

        void DrawWork(SpriteBatch spriteBatch, Viewport viewport)
        {
            Rectangle panel = WorkPanel();
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.55f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);

            int x = panel.X + 28;
            int y = panel.Y + 24;
            spriteBatch.DrawString(_fonts[0], "REFIT ORDER", new Vector2(x, y), Color.White);
            y += 40;
            string shipName = _quote.Ship != null ? _quote.Ship.DisplayName() : "Ship";
            spriteBatch.DrawString(_fonts[1], shipName, new Vector2(x, y), Color.CornflowerBlue);
            y += 34;

            int daysX = panel.X + 520;
            int creditsX = panel.X + 660;
            spriteBatch.DrawString(_fonts[1], "Work", new Vector2(x, y), Color.Gray);
            spriteBatch.DrawString(_fonts[1], "Days", new Vector2(daysX, y), Color.Gray);
            spriteBatch.DrawString(_fonts[1], "Credits", new Vector2(creditsX, y), Color.Gray);
            y += 28;

            int listBottom = panel.Bottom - 168;
            for (int i = 0; i < _quote.Tasks.Count && y <= listBottom; i++)
            {
                RepairTask task = _quote.Tasks[i];
                spriteBatch.DrawString(_fonts[1], task.Label, new Vector2(x, y), Color.White);
                spriteBatch.DrawString(_fonts[1], RepairWork.DayLabel(task.Days), new Vector2(daysX, y), Color.LightGray);
                spriteBatch.DrawString(_fonts[1], task.Credits + " cr", new Vector2(creditsX, y), Color.LightGray);
                y += 24;
            }

            int footerY = panel.Bottom - 132;
            bool canAccept = CanAccept(out string reason);
            int charge = _quote.TotalCredits < 0 ? 0 : _quote.TotalCredits;
            bool inDebt = canAccept && _game.Company.Credits - charge < 0;
            string total = "Total: " + RepairWork.DayLabel(_quote.TotalDays) + ", " + _quote.TotalCredits + " credits";
            spriteBatch.DrawString(_fonts[1], total, new Vector2(x, footerY), Color.White);
            Color creditColor = _quote.TotalCredits <= _game.Company.Credits ? Color.LightGreen : Color.Orange;
            spriteBatch.DrawString(_fonts[1], "Credits on hand: " + _game.Company.Credits, new Vector2(x, footerY + 26), creditColor);
            string aside = !string.IsNullOrEmpty(reason)
                ? reason
                : (inDebt ? "The company credit balance will be negative." : null);
            if (!string.IsNullOrEmpty(aside))
                spriteBatch.DrawString(_fonts[1], aside, new Vector2(x + 280, footerY + 26), Color.Orange);

            LayoutPopup();
            DrawPopupButton(spriteBatch, HitKind.QuoteAccept, "Accept Work Order", canAccept);
            DrawPopupButton(spriteBatch, HitKind.QuoteCancel, "Cancel");
        }

        void DrawConfirm(SpriteBatch spriteBatch, Viewport viewport)
        {
            Rectangle panel = ConfirmPanel();
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.55f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);
            bool reset = _popup == Popup.Reset;
            int x = panel.X + 28;
            spriteBatch.DrawString(_fonts[0], reset ? "RESET REFIT" : "CANCEL REFIT", new Vector2(x, panel.Y + 24), Color.White);
            spriteBatch.DrawString(_fonts[1], reset
                ? "Discard these changes and restore the ship?"
                : "Discard these changes and return to the hangar?", new Vector2(x, panel.Y + 84), Color.White);
            spriteBatch.DrawString(_fonts[1], reset
                ? "The refit screen stays open."
                : "The ship in the hangar stays as it is.", new Vector2(x, panel.Y + 112), Color.LightGray);
            LayoutPopup();
            DrawPopupButton(spriteBatch, reset ? HitKind.ResetYes : HitKind.Discard, reset ? "Reset" : "Discard");
            DrawPopupButton(spriteBatch, HitKind.Keep, "Keep Editing");
        }

        static string OptionalLine(Ship ship)
        {
            int shipTier = ship.Tier < 1 ? 1 : ship.Tier;
            if (shipTier <= 1)
                return "Optional modules " + ship.OptionalTierCount(1, null) + "/" + ship.OptionalTierCap(1);
            string text = "Optional modules";
            for (int tier = 1; tier <= shipTier; tier++)
                text += "  T" + tier + " " + ship.OptionalTierCount(tier, null) + "/" + ship.OptionalTierCap(tier);
            return text;
        }

        static string LabelOf(HitKind kind)
        {
            if (kind == HitKind.Menu)
                return "Menu";
            if (kind == HitKind.Stock)
                return "Stock Config";
            if (kind == HitKind.Reset)
                return "Reset";
            if (kind == HitKind.Cancel)
                return "Cancel Refit";
            if (kind == HitKind.Start)
                return "Start Work";
            return "Repair";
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
