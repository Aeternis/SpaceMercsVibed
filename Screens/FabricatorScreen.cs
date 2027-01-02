using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class FabricatorScreen : IScreen
    {
        enum HitKind { Menu, Row, Toggle, Work, Back }

        const int FocusList = 0;
        const int FocusWork = 1;
        const int FocusBack = 2;
        const int BarWidth = 16;
        const int Arrow = 16;
        const int ToggleSize = 16;

        struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        struct FabRow
        {
            public string Key;
            public string Text;
            public int Depth;
            public bool Category;
            public bool Enabled;
            public bool Weapon;
            public string Component;
        }

        struct DetailLine
        {
            public string Text;
            public Color Color;
        }

        readonly SpaceMercsGame _game;
        readonly SpriteFont[] _fonts;
        readonly List<HitButton> _buttons = new();
        readonly List<FabRow> _rows = new();
        readonly List<DetailLine> _statLines = new();
        readonly List<DetailLine> _timeLines = new();
        readonly HashSet<string> _expanded = new();

        string _selectedKey = "";
        int _scroll;
        int _capacity = 1;
        int _rowHeight = 24;
        int _focus = FocusList;
        bool _keysOwn = true;
        bool _hasHover;
        bool _showWork;
        bool _dragging;
        int _dragGrab;
        int _detailWidth = 420;
        HitButton _hover;
        KeyboardState _previousKeyboard;
        MouseState _previousMouse;
        Texture2D _pixel;
        Texture2D _fabricator;

        Rectangle _list;
        Rectangle _stats;
        Rectangle _time;
        Rectangle _work;

        public FabricatorScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            try
            {
                _fabricator = _game.Content.Load<Texture2D>("Fabricator");
            }
            catch (Exception)
            {
                _fabricator = null;
            }
            _previousKeyboard = Keyboard.GetState();
            _previousMouse = Mouse.GetState();
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _expanded.Clear();
            _expanded.Add(CategoryKey("Basic Essential Modules"));
            _expanded.Add(CategoryKey("Basic Weapons"));
            _selectedKey = "";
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
            if (!_game.Company.CanFabricate)
            {
                UpdateOffline(kb, mouse);
                _previousKeyboard = kb;
                _previousMouse = mouse;
                return;
            }

            Layout();
            if (_focus == FocusWork && !_showWork)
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
                    FabRow item = Selected();
                    if (!string.IsNullOrEmpty(item.Key) && (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A)))
                    {
                        if (item.Category && _expanded.Remove(item.Key))
                            steered = true;
                    }
                    if (!string.IsNullOrEmpty(item.Key) && (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D)))
                    {
                        if (item.Category && item.Enabled && _expanded.Add(item.Key))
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
                        _selectedKey = _rows[_hover.Index].Key;
                    if (_hover.Kind == HitKind.Toggle)
                        ToggleSelected();
                    EnsureVisible();
                }
                else if (_hover.Kind == HitKind.Work)
                {
                    _focus = FocusWork;
                    StartSelected();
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

        public void Draw(SpriteBatch spriteBatch)
        {
            if (!_game.Company.CanFabricate)
            {
                DrawOffline(spriteBatch);
                return;
            }

            Layout();
            Viewport view = _game.GraphicsDevice.Viewport;
            int width = view.Width;
            int height = view.Height;
            DrawFabricator(spriteBatch, width, height);
            int shift = DividedLayout.LeftShift(_fonts[0]);
            DividedLayout.DrawTitle(spriteBatch, _fonts[0], "FABRICATOR", width, 18 + shift);

            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            Rectangle menu = UiChrome.Measure(_fonts[1], "Menu", 40, DividedLayout.TitleY);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Menu", menu, menuHot, false);

            bool overflow = _rows.Count > _capacity;
            int shown = Math.Min(_capacity, Math.Max(0, _rows.Count - _scroll));
            for (int i = 0; i < shown; i++)
                DrawRow(spriteBatch, _scroll + i, RowRect(i, overflow));
            if (overflow)
                DrawScrollbar(spriteBatch);

            DrawPanel(spriteBatch, _stats, _statLines);
            DrawPanel(spriteBatch, _time, _timeLines);
            if (_showWork)
            {
                bool hot = _hasHover && _hover.Kind == HitKind.Work;
                UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Start Fabrication", _work, hot, _keysOwn && _focus == FocusWork);
            }

            bool backHot = _hasHover && _hover.Kind == HitKind.Back;
            Rectangle back = UiChrome.Measure(_fonts[1], "Back", 50, height - 78);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Back", back, backHot, _keysOwn && _focus == FocusBack);
        }

        void DrawFabricator(SpriteBatch spriteBatch, int width, int height)
        {
            if (_fabricator == null || _fabricator.Width < 1 || _fabricator.Height < 1)
                return;
            int split = DividedLayout.Split(width);
            var panel = new Rectangle(split, 0, width - split, height);
            float scale = Math.Max(panel.Width / (float)_fabricator.Width, panel.Height / (float)_fabricator.Height);
            float destW = _fabricator.Width * scale;
            float destH = _fabricator.Height * scale;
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
            if (srcX + srcW > _fabricator.Width)
                srcW = _fabricator.Width - srcX;
            if (srcY + srcH > _fabricator.Height)
                srcH = _fabricator.Height - srcY;
            if (srcW < 1f || srcH < 1f)
                return;
            var source = new Rectangle(
                (int)Math.Round(srcX),
                (int)Math.Round(srcY),
                Math.Max(1, (int)Math.Round(srcW)),
                Math.Max(1, (int)Math.Round(srcH)));
            if (source.Right > _fabricator.Width)
                source.Width = _fabricator.Width - source.X;
            if (source.Bottom > _fabricator.Height)
                source.Height = _fabricator.Height - source.Y;
            if (source.Width < 1 || source.Height < 1)
                return;
            spriteBatch.Draw(_fabricator, panel, source, Color.White);
        }

        void UpdateOffline(KeyboardState kb, MouseState mouse)
        {
            LayoutOffline();
            if (UiInput.Moved(mouse, _previousMouse))
            {
                int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
                _hasHover = hit >= 0;
                if (_hasHover)
                    _hover = _buttons[hit];
            }
            bool clicked = UiPointer.LeftPressed(mouse, _previousMouse) && _hasHover && _hover.Kind == HitKind.Back;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back) || IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space) || clicked)
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.M))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
        }

        void DrawOffline(SpriteBatch spriteBatch)
        {
            LayoutOffline();
            Viewport viewport = _game.GraphicsDevice.Viewport;
            if (_pixel == null || _fonts[0] == null || _fonts[1] == null || _buttons.Count == 0)
                return;
            List<string> names = _game.Company.BlockingInstallationNames(CompanyRecord.RemoveFabricationEffect);
            string body = "The fabricator cannot be used until the following breakages are restored:";
            Rectangle panel = OfflinePanel(viewport, body, names.Count);
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.55f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);

            int x = panel.X + 28;
            int y = panel.Y + 24;
            spriteBatch.DrawString(_fonts[0], "Fabricator Offline.", new Vector2(x, y), Color.White);
            y += 48;
            List<string> lines = Wrap(_fonts[1], body, panel.Width - 56);
            float lineH = _fonts[1].MeasureString("Ay").Y;
            for (int i = 0; i < lines.Count; i++)
            {
                spriteBatch.DrawString(_fonts[1], lines[i], new Vector2(x, y), Color.LightGray);
                y += (int)Math.Ceiling(lineH);
            }
            y += 16;
            int limit = panel.Bottom - 72;
            for (int i = 0; i < names.Count && y <= limit; i++)
            {
                spriteBatch.DrawString(_fonts[1], names[i], new Vector2(x, y), Color.White);
                y += 28;
            }

            bool hot = _hasHover && _hover.Kind == HitKind.Back;
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Back", _buttons[0].Area, hot, !hot);
        }

        void LayoutOffline()
        {
            _buttons.Clear();
            Viewport viewport = _game.GraphicsDevice.Viewport;
            List<string> names = _game.Company.BlockingInstallationNames(CompanyRecord.RemoveFabricationEffect);
            Rectangle panel = OfflinePanel(viewport, "The fabricator cannot be used until the following breakages are restored:", names != null ? names.Count : 0);
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Back", panel.X + 28, panel.Bottom - 56),
                Kind = HitKind.Back
            });
        }

        Rectangle OfflinePanel(Viewport viewport, string body, int nameCount)
        {
            int w = 860;
            if (w > viewport.Width - 48)
                w = Math.Max(420, viewport.Width - 48);
            int bodyLines = 1;
            if (_fonts[1] != null)
            {
                List<string> wrapped = Wrap(_fonts[1], body, w - 56);
                bodyLines = wrapped.Count;
            }
            if (bodyLines < 1)
                bodyLines = 1;
            float lineH = _fonts[1] != null ? _fonts[1].MeasureString("Ay").Y : 22f;
            int h = 92 + (int)Math.Ceiling(bodyLines * lineH) + 24 + nameCount * 28 + 72;
            int maxH = viewport.Height - 48;
            if (h > maxH)
                h = Math.Max(180, maxH);
            if (h < 200)
                h = 200;
            return new Rectangle((viewport.Width - w) / 2, (viewport.Height - h) / 2, w, h);
        }

        void Layout()
        {
            _buttons.Clear();
            _rows.Clear();
            _statLines.Clear();
            _timeLines.Clear();
            _showWork = false;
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

            BuildTree();
            int selected = IndexOfKey(_selectedKey);
            if (selected < 0)
                selected = ParentIndex(_selectedKey);
            if (selected < 0 && _rows.Count > 0)
                selected = 0;
            _selectedKey = selected >= 0 ? _rows[selected].Key : "";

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
                if (_rows[index].Category)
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
            _detailWidth = boxW - 32;
            BuildDetail();
            int maxBottom = height - 16;
            int room = maxBottom - boxY;
            if (room < 80)
                room = 80;
            int step = _fonts[1].LineSpacing + 4;
            int gap = 14;
            FabRow leaf = Selected();
            bool leafSelected = !leaf.Category && !string.IsNullOrEmpty(leaf.Component);
            if (!leafSelected)
            {
                _stats = new Rectangle(boxX, boxY, boxW, Math.Min(room, 16 + step + 16));
                _time = Rectangle.Empty;
                _buttons.Add(new HitButton
                {
                    Area = UiChrome.Measure(_fonts[1], "Back", 50, backY),
                    Kind = HitKind.Back
                });
                return;
            }

            int statsNeed = 32 + Math.Max(1, _statLines.Count) * step;
            int timeNeed = 32 + Math.Max(1, _timeLines.Count) * step;
            if (_showWork)
            {
                _work = UiChrome.Measure(_fonts[1], "Start Fabrication", boxX + 16, 0);
                timeNeed += 8 + _work.Height + 8;
            }
            if (statsNeed + gap + timeNeed > room)
            {
                int spare = room - gap - timeNeed;
                if (spare < step + 32)
                {
                    timeNeed = Math.Max(step + 48, room / 2);
                    spare = room - gap - timeNeed;
                }
                if (statsNeed > spare)
                    statsNeed = Math.Max(step + 32, spare);
            }
            _stats = new Rectangle(boxX, boxY, boxW, statsNeed);
            _time = new Rectangle(boxX, _stats.Bottom + gap, boxW, timeNeed);
            if (_time.Bottom > maxBottom)
                _time.Height = Math.Max(step + 32, maxBottom - _time.Y);
            if (_showWork)
            {
                int buttonY = _time.Y + 16 + _timeLines.Count * step + 8;
                _work = UiChrome.Measure(_fonts[1], "Start Fabrication", _time.X + 16, buttonY);
                if (_work.Bottom > _time.Bottom - 12)
                    _work.Y = _time.Bottom - 12 - _work.Height;
                _buttons.Add(new HitButton
                {
                    Area = _work,
                    Kind = HitKind.Work
                });
            }

            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Back", 50, backY),
                Kind = HitKind.Back
            });
        }

        void BuildTree()
        {
            CompanyRecord company = _game.Company;
            var standard = new List<string>();
            var advanced = new List<string>();
            var modules = new List<string>();
            CollectStock(company, standard, advanced, modules);

            AddCategory("Basic Essential Modules", true, EssentialModules());
            AddCategory("Basic Weapons", true, BasicWeapons());
            AddCategory("Standard Weapons", company.CanFabricateStandardWeapons, WeaponLeaves(standard));
            AddCategory("Advanced Weapons", company.CanFabricateAdvancedWeapons, WeaponLeaves(advanced));
            for (int tier = 1; tier <= 6; tier++)
                AddCategory("Tier " + tier + " Modules", company.CanFabricateModuleTier(tier), TierModules(modules, tier));
        }

        void AddCategory(string title, bool enabled, List<FabRow> leaves)
        {
            string key = CategoryKey(title);
            if (!enabled)
                _expanded.Remove(key);
            _rows.Add(new FabRow
            {
                Key = key,
                Text = title,
                Depth = 0,
                Category = true,
                Enabled = enabled
            });
            if (!enabled || !_expanded.Contains(key) || leaves == null)
                return;
            for (int i = 0; i < leaves.Count; i++)
            {
                FabRow leaf = leaves[i];
                leaf.Depth = 1;
                leaf.Key = "L|" + title + "|" + leaf.Component + "|" + (leaf.Weapon ? "W" : "M");
                if (_game.Company.IsFabricating(leaf.Component, leaf.Weapon))
                    leaf.Text = leaf.Component + " [FABRICATING]";
                else
                    leaf.Text = leaf.Component;
                _rows.Add(leaf);
            }
        }

        static List<FabRow> EssentialModules()
        {
            var leaves = new List<FabRow>();
            string cockpit = FindModule("Basic Cockpit") != null ? "Basic Cockpit" : "Small Cockpit";
            AddModule(leaves, cockpit);
            AddModule(leaves, "Basic Communication Array");
            AddModule(leaves, "Basic Sensors");
            AddModule(leaves, "Compact Gravitic Drive");
            return leaves;
        }

        static List<FabRow> BasicWeapons()
        {
            var leaves = new List<FabRow>();
            AddWeapon(leaves, "Mining Laser");
            AddWeapon(leaves, "Target Painter");
            AddWeapon(leaves, "Gatling");
            return leaves;
        }

        static List<FabRow> WeaponLeaves(List<string> names)
        {
            var leaves = new List<FabRow>();
            if (names == null)
                return leaves;
            for (int i = 0; i < names.Count; i++)
                AddWeapon(leaves, names[i]);
            return leaves;
        }

        static List<FabRow> TierModules(List<string> names, int tier)
        {
            var leaves = new List<FabRow>();
            if (names == null)
                return leaves;
            for (int i = 0; i < names.Count; i++)
            {
                ShipModule module = FindModule(names[i]);
                if (module != null && module.Tier == tier)
                    AddModule(leaves, module.Name);
            }
            return leaves;
        }

        static void AddWeapon(List<FabRow> leaves, string name)
        {
            ShipWeapon weapon = FindWeapon(name);
            if (weapon == null)
                return;
            leaves.Add(new FabRow
            {
                Component = weapon.Name,
                Weapon = true,
                Enabled = true
            });
        }

        static void AddModule(List<FabRow> leaves, string name)
        {
            ShipModule module = FindModule(name);
            if (module == null)
                return;
            leaves.Add(new FabRow
            {
                Component = module.Name,
                Weapon = false,
                Enabled = true
            });
        }

        static void CollectStock(CompanyRecord company, List<string> standard, List<string> advanced, List<string> modules)
        {
            if (company == null || company.Ships == null)
                return;
            for (int s = 0; s < company.Ships.Count; s++)
            {
                Ship ship = company.Ships[s];
                if (ship == null)
                    continue;
                ShipType type = ship.Archetype;
                if (type == null && !string.IsNullOrEmpty(ship.Identifier)
                    && ShipType.AllShipTypes != null
                    && ShipType.AllShipTypes.TryGetValue(ship.Identifier, out ShipType found))
                    type = found;
                if (type == null)
                    continue;
                TakeWeapons(type.DefaultWeapons, standard, advanced);
                TakeModules(type.DefaultModules, modules);
            }
        }

        static void TakeWeapons(List<string> source, List<string> standard, List<string> advanced)
        {
            if (source == null)
                return;
            for (int i = 0; i < source.Count; i++)
            {
                string name = StockName(source[i]);
                ShipWeapon weapon = FindWeapon(name);
                if (weapon == null)
                    continue;
                if (weapon.Advanced)
                    AddUnique(advanced, weapon.Name);
                else
                    AddUnique(standard, weapon.Name);
            }
        }

        static void TakeModules(List<string> source, List<string> modules)
        {
            if (source == null)
                return;
            for (int i = 0; i < source.Count; i++)
            {
                string name = StockName(source[i]);
                ShipModule module = FindModule(name);
                if (module != null)
                    AddUnique(modules, module.Name);
            }
        }

        static void AddUnique(List<string> names, string name)
        {
            if (string.IsNullOrEmpty(name) || names.Contains(name))
                return;
            names.Add(name);
        }

        static string StockName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return null;
            int bar = raw.IndexOf('|');
            string name = (bar >= 0 ? raw.Substring(0, bar) : raw).Trim();
            return name.Length == 0 ? null : name;
        }

        static ShipWeapon FindWeapon(string name)
        {
            if (string.IsNullOrEmpty(name) || ShipWeapon.AllWeapons == null)
                return null;
            ShipWeapon.AllWeapons.TryGetValue(name, out ShipWeapon weapon);
            return weapon;
        }

        static ShipModule FindModule(string name)
        {
            if (string.IsNullOrEmpty(name) || ShipModule.AllShipModules == null)
                return null;
            ShipModule.AllShipModules.TryGetValue(name, out ShipModule module);
            return module;
        }

        void BuildDetail()
        {
            FabRow row = Selected();
            if (row.Category || string.IsNullOrEmpty(row.Component))
            {
                _statLines.Add(new DetailLine { Text = "Select a component.", Color = Color.Gray });
                return;
            }

            CompanyRecord company = _game.Company;
            int days;
            if (row.Weapon)
            {
                ShipWeapon weapon = FindWeapon(row.Component);
                if (weapon == null)
                    return;
                AddStat(weapon.Name, Color.White);
                AddStat("Damage: " + weapon.Damage, Color.LightGray);
                AddStat("Range: " + weapon.Range, Color.LightGray);
                AddStat("Cooldown: " + FormatSeconds(weapon.Cooldown), Color.LightGray);
                AddStat("Power: WEP " + weapon.WepPowerCost(), Color.LightGray);
                string type = !string.IsNullOrEmpty(weapon.TypeStr) ? weapon.TypeStr : (weapon.WeaponType != null ? weapon.WeaponType.Name : "");
                if (!string.IsNullOrEmpty(type))
                    AddStat("Type: " + type, Color.LightGray);
                if (weapon.Ammunition >= 0)
                    AddStat("Ammunition: " + weapon.Ammunition, Color.LightGray);
                if (weapon.Advanced)
                    AddStat("Advanced", Color.LightGray);
                AddStat("Tags: " + JoinCounted(weapon.Tags), Color.LightGray);
                AddStat("Effects: " + JoinCounted(weapon.EffectStrings), Color.LightGray);
                AddWrapped(weapon.Description, Color.Gray, _statLines);
                days = company.FabricationDays(weapon);
            }
            else
            {
                ShipModule module = FindModule(row.Component);
                if (module == null)
                    return;
                AddStat(module.Name, Color.White);
                if (!module.Optional)
                    AddStat("ESSENTIAL MODULE", Color.Yellow);
                int slots = module.CritPips < 0 ? 0 : module.CritPips;
                AddStat("Tier: " + module.Tier, Color.LightGray);
                AddStat("Critical slots: " + slots, Color.LightGray);
                AddStat("Power: CPU " + ShipModule.PowerCost(module.CpuCost)
                    + "  ENG " + ShipModule.PowerCost(module.EngCost)
                    + "  WEP " + ShipModule.PowerCost(module.WepCost), Color.LightGray);
                AddStat("Tags: " + JoinCounted(module.Tags), Color.LightGray);
                AddStat("Install: " + JoinCounted(module.OnInstall), Color.LightGray);
                AddWrapped(module.Description, Color.Gray, _statLines);
                days = company.FabricationDays(module);
            }

            FabricationJob job = company.ActiveFabrication;
            bool thisJob = company.IsFabricating(row.Component, row.Weapon);
            if (thisJob && job != null)
                days = job.DaysRemaining;
            if (days < 0)
                days = 0;
            AddTime("Time: " + RepairWork.DayLabel(days), Color.White);
            AddTime("Completion: " + CompanyRecord.FormatDay(company.CurrentDay + days), Color.White);
            if (thisJob)
                AddTime("Fabrication in progress.", Color.White);
            else if (job != null && !string.IsNullOrEmpty(job.Name))
                AddTime(job.Name + " is being fabricated.", Color.White);
            else
                _showWork = true;
        }

        void AddStat(string text, Color color)
        {
            _statLines.Add(new DetailLine { Text = text ?? "", Color = color });
        }

        void AddTime(string text, Color color)
        {
            _timeLines.Add(new DetailLine { Text = text ?? "", Color = color });
        }

        void AddWrapped(string text, Color color, List<DetailLine> lines)
        {
            if (string.IsNullOrWhiteSpace(text) || _fonts[1] == null)
                return;
            List<string> wrapped = Wrap(_fonts[1], text, _detailWidth);
            for (int i = 0; i < wrapped.Count; i++)
                lines.Add(new DetailLine { Text = wrapped[i], Color = color });
        }

        static List<string> Wrap(SpriteFont font, string text, int maxWidth)
        {
            var lines = new List<string>();
            if (font == null || string.IsNullOrWhiteSpace(text))
                return lines;
            if (maxWidth < 40)
                maxWidth = 40;
            string[] words = text.Split(' ');
            string line = "";
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (word.Length == 0)
                    continue;
                string trial = line.Length == 0 ? word : line + " " + word;
                if (line.Length == 0 || font.MeasureString(trial).X <= maxWidth)
                    line = trial;
                else
                {
                    lines.Add(line);
                    line = word;
                }
            }
            if (line.Length > 0)
                lines.Add(line);
            return lines;
        }

        static string FormatSeconds(float seconds)
        {
            if (seconds < 0f)
                seconds = 0f;
            float rounded = MathF.Round(seconds);
            if (MathF.Abs(seconds - rounded) < 0.05f)
                return ((int)rounded).ToString();
            return seconds.ToString("0.0");
        }

        static string JoinCounted(List<string> names)
        {
            if (names == null || names.Count == 0)
                return "none";
            var order = new List<string>();
            var counts = new Dictionary<string, int>();
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i];
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                if (!counts.ContainsKey(name))
                {
                    counts[name] = 0;
                    order.Add(name);
                }
                counts[name]++;
            }
            if (order.Count == 0)
                return "none";
            string joined = "";
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0)
                    joined += ", ";
                joined += order[i];
                if (counts[order[i]] > 1)
                    joined += " x" + counts[order[i]];
            }
            return joined;
        }

        void ActivateFocused()
        {
            if (_focus == FocusWork)
                StartSelected();
            else if (_focus == FocusBack)
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (_focus == FocusList)
            {
                FabRow row = Selected();
                if (row.Category)
                    ToggleSelected();
                else
                    StartSelected();
            }
        }

        void StartSelected()
        {
            FabRow row = Selected();
            if (row.Category || string.IsNullOrEmpty(row.Component))
                return;
            if (_game.Company.StartFabrication(row.Component, row.Weapon))
                _focus = FocusList;
        }

        void ToggleSelected()
        {
            FabRow row = Selected();
            if (!row.Category || !row.Enabled)
                return;
            if (!_expanded.Add(row.Key))
                _expanded.Remove(row.Key);
        }

        void MoveSelection(int delta)
        {
            if (_rows.Count == 0)
                return;
            int index = IndexOfKey(_selectedKey);
            if (index < 0)
                index = 0;
            else
                index += delta;
            if (index < 0)
                index = 0;
            if (index >= _rows.Count)
                index = _rows.Count - 1;
            _selectedKey = _rows[index].Key;
            EnsureVisible();
        }

        void EnsureVisible()
        {
            int index = IndexOfKey(_selectedKey);
            if (index < 0)
                return;
            if (index < _scroll)
                _scroll = index;
            if (index >= _scroll + _capacity)
                _scroll = index - _capacity + 1;
            ClampScroll();
        }

        FabRow Selected()
        {
            int index = IndexOfKey(_selectedKey);
            if (index < 0)
                return new FabRow();
            return _rows[index];
        }

        int IndexOfKey(string key)
        {
            if (string.IsNullOrEmpty(key))
                return -1;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Key == key)
                    return i;
            }
            return -1;
        }

        int ParentIndex(string key)
        {
            if (string.IsNullOrEmpty(key) || !key.StartsWith("L|", StringComparison.Ordinal))
                return -1;
            string rest = key.Substring(2);
            int cut = rest.IndexOf('|');
            if (cut < 0)
                return -1;
            return IndexOfKey(CategoryKey(rest.Substring(0, cut)));
        }

        static string CategoryKey(string title)
        {
            return "C|" + (title ?? "");
        }

        List<int> FocusCycle()
        {
            var cycle = new List<int> { FocusList };
            if (_showWork)
                cycle.Add(FocusWork);
            cycle.Add(FocusBack);
            return cycle;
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

        void DrawRow(SpriteBatch spriteBatch, int index, Rectangle row)
        {
            FabRow item = _rows[index];
            bool selected = item.Key == _selectedKey;
            bool keyed = _keysOwn && _focus == FocusList && selected;
            bool rowHot = _hasHover && (_hover.Kind == HitKind.Row || _hover.Kind == HitKind.Toggle) && _hover.Index == index;
            Color state = RowColor(item);
            string prefix = keyed ? "> " : selected ? "* " : "  ";
            float textH = _fonts[1].MeasureString("Ay").Y;
            float textY = row.Y + (row.Height - textH) * 0.5f;
            spriteBatch.DrawString(_fonts[1], prefix, new Vector2(row.X, textY), (keyed || rowHot) ? Color.Yellow : state);

            if (item.Category)
            {
                Rectangle toggle = ToggleRect(row, item.Depth);
                bool toggleHot = _hasHover && _hover.Kind == HitKind.Toggle && _hover.Index == index;
                DrawToggle(spriteBatch, toggle, _expanded.Contains(item.Key), toggleHot, item.Enabled);
            }

            float prefixW = _fonts[1].MeasureString("> ").X;
            float nameX = row.X + prefixW + item.Depth * ToggleSize + ToggleSize + 6;
            string name = item.Text ?? "";
            float maxW = row.Right - nameX - 4f;
            float scale = 1f;
            float nameW = _fonts[1].MeasureString(string.IsNullOrEmpty(name) ? " " : name).X;
            if (maxW > 8f && nameW > maxW)
                scale = maxW / nameW;
            spriteBatch.DrawString(_fonts[1], name, new Vector2(nameX, textY), state, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        static Color RowColor(FabRow item)
        {
            if (!string.IsNullOrEmpty(item.Text) && item.Text.Contains("[FABRICATING]"))
                return Color.DeepSkyBlue;
            if (item.Category && !item.Enabled)
                return Color.Gray;
            if (item.Category)
                return Color.White;
            return Color.LightGray;
        }

        void DrawToggle(SpriteBatch spriteBatch, Rectangle rect, bool open, bool hot, bool enabled)
        {
            Color mark = !enabled ? Color.DimGray : hot ? Color.Yellow : Color.White;
            DrawRect(spriteBatch, rect, !enabled ? Color.DimGray : hot ? Color.Yellow : Color.Gray);
            int cx = rect.X + rect.Width / 2;
            int cy = rect.Y + rect.Height / 2;
            int arm = 3;
            spriteBatch.Draw(_pixel, new Rectangle(cx - arm, cy, arm * 2 + 1, 1), mark);
            if (!open)
                spriteBatch.Draw(_pixel, new Rectangle(cx, cy - arm, 1, arm * 2 + 1), mark);
        }

        void DrawPanel(SpriteBatch spriteBatch, Rectangle box, List<DetailLine> lines)
        {
            if (_pixel == null || box.Width < 1 || box.Height < 1)
                return;
            spriteBatch.Draw(_pixel, box, Color.Black * 0.75f);
            DrawRect(spriteBatch, box, Color.Gray);
            int step = _fonts[1].LineSpacing + 4;
            int x = box.X + 16;
            int y = box.Y + 16;
            for (int i = 0; i < lines.Count; i++)
            {
                if (y > box.Bottom - step)
                    break;
                if (!string.IsNullOrEmpty(lines[i].Text))
                    spriteBatch.DrawString(_fonts[1], lines[i].Text, new Vector2(x, y), lines[i].Color);
                y += step;
            }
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
