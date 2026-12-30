using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    // Shared hangar schematic: chevron, slot boxes, armor and structure pips, and the hover tips.
    public sealed class ShipSchematicView
    {
        struct SlotHit
        {
            public Rectangle Area;
            public ShipWeapon Weapon;
            public ShipModule Module;
            public int SystemBox;
        }

        struct HullBarHit
        {
            public Rectangle Area;
            public string Armor;
            public string Structure;
        }

        struct TipLine
        {
            public string Text;
            public Color Color;
        }

        const float TipExpandSeconds = 1f;

        static readonly string[] Names4 = { "Forward Hull", "Aft Hull", "Port Wing", "Starboard Wing" };
        static readonly float[] X4 = { 0.50f, 0.50f, 0.20f, 0.80f };
        static readonly float[] Y4 = { 0.28f, 0.66f, 0.66f, 0.66f };
        static readonly string[] Names5 = { "Forward Hull", "Center Hull", "Aft Hull", "Port Wing", "Starboard Wing" };
        static readonly float[] X5 = { 0.50f, 0.50f, 0.50f, 0.18f, 0.82f };
        static readonly float[] Y5 = { 0.20f, 0.48f, 0.76f, 0.48f, 0.48f };
        static readonly string[] Names6 = { "Port Bow", "Starboard Bow", "Port Wing", "Center Hull", "Starboard Wing", "Aft Hull" };
        static readonly float[] X6 = { 0.28f, 0.72f, 0.16f, 0.50f, 0.84f, 0.50f };
        static readonly float[] Y6 = { 0.18f, 0.18f, 0.48f, 0.48f, 0.48f, 0.78f };

        readonly List<SlotHit> _slotHits = new();
        readonly List<HullBarHit> _barHits = new();
        readonly List<TipLine> _tipLines = new();
        Texture2D _pixel;
        Texture2D _chevron;
        SpriteFont _font;
        ShipWeapon _tipWeapon;
        ShipModule _tipModule;
        float _tipSeconds;

        public void Attach(Texture2D pixel, SpriteFont font)
        {
            _pixel = pixel;
            _font = font;
        }

        public void EnsureChevron(GraphicsDevice device)
        {
            if (_chevron != null || device == null)
                return;
            _chevron = MakeChevron(device);
        }

        public void DisposeChevron()
        {
            _chevron?.Dispose();
            _chevron = null;
        }

        public void Hide()
        {
            ClearTip();
            _slotHits.Clear();
            _barHits.Clear();
        }

        public void ClearTip()
        {
            _tipWeapon = null;
            _tipModule = null;
            _tipSeconds = 0f;
        }

        // Usual hangar chevron, after name, identifier, and the power pools line.
        public static int HangarChevronSide(int screenWidth, int screenHeight)
        {
            int left = screenWidth / 2 + 20;
            int top = 216;
            int panelW = screenWidth - 28 - left;
            int panelH = screenHeight - 44 - top;
            if (panelW < 40)
                panelW = 40;
            if (panelH < 40)
                panelH = 40;
            return panelW < panelH ? panelW : panelH;
        }

        public void DrawHangar(SpriteBatch spriteBatch, Ship ship, int left, int top, int screenWidth, int screenHeight)
        {
            int panelW = screenWidth - 28 - left;
            int panelH = screenHeight - 44 - top;
            if (panelW < 40)
                panelW = 40;
            if (panelH < 40)
                panelH = 40;
            int side = panelW < panelH ? panelW : panelH;
            float centerX = left + panelW / 2f;
            float centerY = top + panelH / 2f;
            Draw(spriteBatch, ship, centerX, centerY, side, false);
        }

        public void Draw(SpriteBatch spriteBatch, Ship ship, float centerX, float centerY, int side, bool keepLabelSize)
        {
            _slotHits.Clear();
            _barHits.Clear();
            if (spriteBatch == null || ship == null || ship.components == null || side < 8)
                return;
            int count = ship.components.Count;
            if (count < 4 || count > 6)
                return;

            if (_chevron != null)
            {
                Vector2 origin = new Vector2(_chevron.Width * 0.5f, _chevron.Height * 0.5f);
                float scale = side / (float)_chevron.Width;
                spriteBatch.Draw(_chevron, new Vector2(centerX, centerY), null, new Color(170, 206, 238),
                    -MathHelper.PiOver2, origin, scale, SpriteEffects.None, 0f);
            }

            float hullLeft = centerX - side / 2f;
            float hullTop = centerY - side / 2f;
            string[] names = count == 5 ? Names5 : count == 6 ? Names6 : Names4;
            float[] xs = count == 5 ? X5 : count == 6 ? X6 : X4;
            float[] ys = count == 5 ? Y5 : count == 6 ? Y6 : Y4;
            bool[] used = new bool[count];
            for (int s = 0; s < names.Length && s < count; s++)
            {
                ShipComponent part = null;
                for (int i = 0; i < count; i++)
                {
                    ShipComponent candidate = ship.components[i];
                    if (used[i] || candidate == null || candidate.Name == null)
                        continue;
                    if (!string.Equals(candidate.Name, names[s], StringComparison.OrdinalIgnoreCase))
                        continue;
                    part = candidate;
                    used[i] = true;
                    break;
                }
                if (part == null)
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (used[i] || ship.components[i] == null)
                            continue;
                        part = ship.components[i];
                        used[i] = true;
                        break;
                    }
                }
                if (part == null)
                    continue;
                Vector2 anchor = new Vector2(hullLeft + xs[s] * side, hullTop + ys[s] * side);
                DrawSlotCluster(spriteBatch, part, anchor, side, keepLabelSize);
            }
        }

        public void UpdateTip(GameTime gameTime, MouseState mouse)
        {
            if (!TrySlotUnderMouse(mouse.Position, out SlotHit hit))
            {
                ClearTip();
                return;
            }
            bool same = ReferenceEquals(hit.Weapon, _tipWeapon) && ReferenceEquals(hit.Module, _tipModule);
            if (!same)
            {
                _tipWeapon = hit.Weapon;
                _tipModule = hit.Module;
                _tipSeconds = 0f;
                return;
            }
            float dt = gameTime == null ? 0f : (float)gameTime.ElapsedGameTime.TotalSeconds;
            _tipSeconds += dt;
        }

        public bool DrawTips(SpriteBatch spriteBatch, Viewport viewport)
        {
            if (DrawHullBarTip(spriteBatch, viewport))
                return true;
            DrawSlotTip(spriteBatch, viewport);
            return false;
        }

        void DrawSlotCluster(SpriteBatch spriteBatch, ShipComponent part, Vector2 anchor, int hullSide, bool keepLabelSize)
        {
            List<SlotHit> cells = new List<SlotHit>();
            if (part.Weapons != null)
            {
                for (int i = 0; i < part.Weapons.Count; i++)
                {
                    ShipWeapon weapon = part.Weapons[i];
                    int n = ShipComponent.CritSlotsOf(weapon);
                    for (int s = 0; s < n; s++)
                        cells.Add(new SlotHit { Weapon = weapon, SystemBox = s });
                }
            }
            if (part.Modules != null)
            {
                for (int i = 0; i < part.Modules.Count; i++)
                {
                    ShipModule module = part.Modules[i];
                    int n = ShipComponent.CritSlotsOf(module);
                    for (int s = 0; s < n; s++)
                        cells.Add(new SlotHit { Module = module, SystemBox = s });
                }
            }
            int capacity = part.Slots < 0 ? 0 : part.Slots;
            while (cells.Count < capacity)
                cells.Add(new SlotHit());

            int count = cells.Count;
            int cols = count < 1 ? 1 : (count < 5 ? count : 5);
            int box = keepLabelSize ? 8 : 16;
            int gap = keepLabelSize ? 2 : 3;
            int maxGrid = (int)(hullSide * 0.30f);
            if (maxGrid < box)
                maxGrid = box;
            int gridW = cols * box + (cols - 1) * gap;
            if (gridW > maxGrid)
            {
                box = (maxGrid - (cols - 1) * gap) / cols;
                if (box < 4)
                    box = 4;
            }
            int rows = count < 1 ? 0 : (count + cols - 1) / cols;
            int gridH = rows < 1 ? 0 : rows * box + (rows - 1) * gap;
            float gridTop = anchor.Y - gridH / 2f;

            string name = string.IsNullOrEmpty(part.Name) ? "Component" : part.Name;
            bool wrecked = part.Destroyed || (part.MaxStructure > 0 && part.Structure <= 0);
            Color nameColor = wrecked ? Color.OrangeRed : Color.White;
            float nameTop = gridTop - 3f;
            if (_font != null)
            {
                Vector2 measured = _font.MeasureString(name);
                float labelScale = 1f;
                float maxLabel = hullSide * 0.32f;
                if (!keepLabelSize && measured.X > maxLabel && measured.X > 1f)
                    labelScale = maxLabel / measured.X;
                nameTop = gridTop - 3f - measured.Y * labelScale;
                DrawHullBars(spriteBatch, part, anchor.X, nameTop, hullSide, keepLabelSize);
                spriteBatch.DrawString(_font, name, new Vector2(anchor.X, gridTop - 3f), nameColor,
                    0f, new Vector2(measured.X / 2f, measured.Y), labelScale, SpriteEffects.None, 0f);
            }

            if (_pixel == null)
                return;
            for (int i = 0; i < count; i++)
            {
                int row = i / cols;
                int col = i % cols;
                int rowCount = count - row * cols;
                if (rowCount > cols)
                    rowCount = cols;
                int rowW = rowCount * box + (rowCount - 1) * gap;
                int x = (int)(anchor.X - rowW / 2f) + col * (box + gap);
                int y = (int)gridTop + row * (box + gap);
                Rectangle rect = new Rectangle(x, y, box, box);
                SlotHit cell = cells[i];
                cell.Area = rect;
                if (cell.Weapon != null)
                {
                    DrawBeveledBox(spriteBatch, rect, new Color(214, 176, 42), new Color(255, 236, 150), new Color(110, 78, 8));
                    DrawWearMarks(spriteBatch, rect, cell.Weapon.Destroyed, cell.SystemBox, cell.Weapon.CriticalHits);
                    _slotHits.Add(cell);
                }
                else if (cell.Module != null)
                {
                    ModuleSlotColors(cell.Module, out Color fill, out Color light, out Color dark);
                    DrawBeveledBox(spriteBatch, rect, fill, light, dark);
                    DrawWearMarks(spriteBatch, rect, cell.Module.Broken, cell.SystemBox, cell.Module.CriticalHits);
                    _slotHits.Add(cell);
                }
                else
                {
                    spriteBatch.Draw(_pixel, rect, Color.Black);
                    DrawRect(spriteBatch, rect, Color.White);
                }
            }
        }

        void DrawHullBars(SpriteBatch spriteBatch, ShipComponent part, float centerX, float nameTop, int hullSide, bool keepLabelSize)
        {
            if (_pixel == null || part == null)
                return;
            int armorMax = part.MaxArmor < 0 ? 0 : part.MaxArmor;
            int structureMax = part.MaxStructure < 0 ? 0 : part.MaxStructure;
            int armor = part.Armor < 0 ? 0 : part.Armor;
            int structure = part.Structure < 0 ? 0 : part.Structure;
            if (armor > armorMax)
                armor = armorMax;
            if (structure > structureMax)
                structure = structureMax;
            int longest = armorMax > structureMax ? armorMax : structureMax;
            if (longest < 1)
                return;

            int pip = keepLabelSize ? 3 : 6;
            int gap = keepLabelSize ? 1 : 2;
            int maxBar = (int)(hullSide * 0.34f);
            if (maxBar < pip)
                maxBar = pip;
            int width = longest * pip + (longest - 1) * gap;
            if (width > maxBar)
            {
                gap = 1;
                pip = (maxBar - (longest - 1)) / longest;
                if (pip < 2)
                    pip = 2;
            }

            float below = nameTop - 2f;
            Rectangle structureArea = Rectangle.Empty;
            Rectangle armorArea = Rectangle.Empty;
            if (structureMax > 0)
            {
                below -= pip;
                structureArea = DrawPipRow(spriteBatch, centerX, below, structureMax, structure, pip, gap, new Color(230, 138, 32));
                below -= 2f;
            }
            if (armorMax > 0)
            {
                below -= pip;
                armorArea = DrawPipRow(spriteBatch, centerX, below, armorMax, armor, pip, gap, new Color(90, 94, 100));
            }
            if (armorMax <= 0 && structureMax <= 0)
                return;
            Rectangle box = armorMax > 0 ? armorArea : structureArea;
            if (armorMax > 0 && structureMax > 0)
                box = Rectangle.Union(armorArea, structureArea);
            box.Inflate(10, 8);
            _barHits.Add(new HullBarHit
            {
                Area = box,
                Armor = "Armor: " + part.Armor + " / " + part.MaxArmor,
                Structure = "Structure: " + part.Structure + " / " + part.MaxStructure
            });
        }

        Rectangle DrawPipRow(SpriteBatch spriteBatch, float centerX, float top, int count, int filled, int pip, int gap, Color fill)
        {
            int width = count * pip + (count - 1) * gap;
            int x = (int)Math.Round(centerX - width / 2f);
            int y = (int)Math.Round(top);
            for (int i = 0; i < count; i++)
            {
                Rectangle pipRect = new Rectangle(x + i * (pip + gap), y, pip, pip);
                if (i < filled)
                    spriteBatch.Draw(_pixel, pipRect, fill);
                else
                {
                    spriteBatch.Draw(_pixel, pipRect, Color.Black);
                    DrawRect(spriteBatch, pipRect, new Color(64, 66, 70));
                }
            }
            return new Rectangle(x, y, width, pip);
        }

        bool DrawHullBarTip(SpriteBatch spriteBatch, Viewport viewport)
        {
            if (_pixel == null || _font == null)
                return false;
            Point mouse = Mouse.GetState().Position;
            HullBarHit hit = default;
            bool found = false;
            for (int i = 0; i < _barHits.Count; i++)
            {
                if (!_barHits[i].Area.Contains(mouse))
                    continue;
                hit = _barHits[i];
                found = true;
                break;
            }
            if (!found)
                return false;

            const int pad = 12;
            const int lineH = 22;
            float armorW = _font.MeasureString(hit.Armor).X;
            float structureW = _font.MeasureString(hit.Structure).X;
            int panelW = (int)Math.Ceiling(armorW > structureW ? armorW : structureW) + pad * 2;
            int panelH = lineH * 2 + pad * 2;
            PlaceTip(viewport, mouse, panelW, panelH, out int x, out int y);
            Rectangle panel = new Rectangle(x, y, panelW, panelH);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);
            spriteBatch.DrawString(_font, hit.Armor, new Vector2(panel.X + pad, panel.Y + pad), Color.White);
            spriteBatch.DrawString(_font, hit.Structure, new Vector2(panel.X + pad, panel.Y + pad + lineH), Color.White);
            return true;
        }

        void DrawSlotTip(SpriteBatch spriteBatch, Viewport viewport)
        {
            if (_pixel == null || _font == null)
                return;
            MouseState mouse = Mouse.GetState();
            if (!TrySlotUnderMouse(mouse.Position, out SlotHit hit))
                return;
            bool same = ReferenceEquals(hit.Weapon, _tipWeapon) && ReferenceEquals(hit.Module, _tipModule);
            BuildTip(hit, same && _tipSeconds >= TipExpandSeconds);
            if (_tipLines.Count == 0)
                return;

            const int pad = 12;
            const int lineH = 22;
            float textW = 0f;
            for (int i = 0; i < _tipLines.Count; i++)
            {
                float width = _font.MeasureString(_tipLines[i].Text).X;
                if (width > textW)
                    textW = width;
            }
            int panelW = (int)Math.Ceiling(textW) + pad * 2;
            int panelH = _tipLines.Count * lineH + pad * 2;
            if (panelW < 1)
                panelW = 1;
            if (panelH < 1)
                panelH = 1;
            PlaceTip(viewport, mouse.Position, panelW, panelH, out int x, out int y);
            Rectangle panel = new Rectangle(x, y, panelW, panelH);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);
            int textY = panel.Y + pad;
            for (int i = 0; i < _tipLines.Count; i++)
            {
                spriteBatch.DrawString(_font, _tipLines[i].Text, new Vector2(panel.X + pad, textY), _tipLines[i].Color);
                textY += lineH;
            }
        }

        static void PlaceTip(Viewport viewport, Point mouse, int panelW, int panelH, out int x, out int y)
        {
            x = mouse.X + 18;
            y = mouse.Y + 18;
            if (x + panelW > viewport.Width - 8)
                x = mouse.X - panelW - 12;
            if (y + panelH > viewport.Height - 8)
                y = mouse.Y - panelH - 12;
            if (x < 8)
                x = 8;
            if (y < 8)
                y = 8;
        }

        void BuildTip(SlotHit hit, bool expanded)
        {
            _tipLines.Clear();
            const float wrap = 420f;
            if (hit.Weapon != null)
            {
                ShipWeapon weapon = hit.Weapon;
                AddWrapped(weapon.DisplayName(), Color.White, wrap);
                if (!expanded)
                    return;
                AddWrapped("Damage: " + weapon.Damage, Color.LightGray, wrap);
                AddWrapped("Range: " + weapon.Range, Color.LightGray, wrap);
                AddWrapped("Cooldown: " + FormatSeconds(weapon.Cooldown), Color.LightGray, wrap);
                AddWrapped("Power: WEP " + weapon.WepPowerCost(), Color.LightGray, wrap);
                string type = !string.IsNullOrEmpty(weapon.TypeStr) ? weapon.TypeStr : (weapon.WeaponType != null ? weapon.WeaponType.Name : "");
                if (!string.IsNullOrEmpty(type))
                    AddWrapped("Type: " + type, Color.LightGray, wrap);
                if (weapon.Ammunition >= 0)
                    AddWrapped("Ammunition: " + weapon.Ammunition, Color.LightGray, wrap);
                AddWrapped("Tags: " + JoinCounted(weapon.Tags), Color.LightGray, wrap);
                AddWrapped("Effects: " + JoinCounted(weapon.EffectStrings), Color.LightGray, wrap);
                if (!string.IsNullOrWhiteSpace(weapon.Description))
                    AddWrapped(weapon.Description, Color.Gray, wrap);
                return;
            }
            if (hit.Module == null)
                return;
            ShipModule module = hit.Module;
            AddWrapped(module.DisplayName(), Color.White, wrap);
            if (!expanded)
                return;
            if (!module.Optional)
                _tipLines.Add(new TipLine { Text = "ESSENTIAL MODULE", Color = Color.Yellow });
            int slots = module.CritPips < 0 ? 0 : module.CritPips;
            AddWrapped("Tier: " + module.ModuleTier(), Color.LightGray, wrap);
            AddWrapped("Critical slots: " + slots, Color.LightGray, wrap);
            AddWrapped("Power: CPU " + ShipModule.PowerCost(module.CpuCost)
                + "  ENG " + ShipModule.PowerCost(module.EngCost)
                + "  WEP " + ShipModule.PowerCost(module.WepCost), Color.LightGray, wrap);
            AddWrapped("Tags: " + JoinCounted(module.Tags), Color.LightGray, wrap);
            AddWrapped("Install: " + JoinCounted(module.OnInstall), Color.LightGray, wrap);
            if (!string.IsNullOrWhiteSpace(module.Description))
                AddWrapped(module.Description, Color.Gray, wrap);
        }

        void AddWrapped(string text, Color color, float maxWidth)
        {
            if (string.IsNullOrWhiteSpace(text) || _font == null)
                return;
            string[] words = text.Split(' ');
            string line = "";
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (word.Length == 0)
                    continue;
                string trial = line.Length == 0 ? word : line + " " + word;
                if (line.Length == 0 || _font.MeasureString(trial).X <= maxWidth)
                    line = trial;
                else
                {
                    _tipLines.Add(new TipLine { Text = line, Color = color });
                    line = word;
                }
            }
            if (line.Length > 0)
                _tipLines.Add(new TipLine { Text = line, Color = color });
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
            List<string> order = new List<string>();
            Dictionary<string, int> counts = new Dictionary<string, int>();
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

        bool TrySlotUnderMouse(Point point, out SlotHit hit)
        {
            for (int i = 0; i < _slotHits.Count; i++)
            {
                if (_slotHits[i].Area.Contains(point))
                {
                    hit = _slotHits[i];
                    return true;
                }
            }
            if (_tipWeapon != null || _tipModule != null)
            {
                Rectangle bounds = Rectangle.Empty;
                bool any = false;
                for (int i = 0; i < _slotHits.Count; i++)
                {
                    SlotHit slot = _slotHits[i];
                    if (!ReferenceEquals(slot.Weapon, _tipWeapon) || !ReferenceEquals(slot.Module, _tipModule))
                        continue;
                    if (!any)
                    {
                        bounds = slot.Area;
                        any = true;
                    }
                    else
                        bounds = Rectangle.Union(bounds, slot.Area);
                }
                if (any)
                {
                    bounds.Inflate(4, 4);
                    if (bounds.Contains(point))
                    {
                        hit = new SlotHit { Weapon = _tipWeapon, Module = _tipModule, Area = bounds };
                        return true;
                    }
                }
            }
            hit = default;
            return false;
        }

        static void ModuleSlotColors(ShipModule module, out Color fill, out Color light, out Color dark)
        {
            int cpu = ShipModule.PowerCost(module.CpuCost);
            int eng = ShipModule.PowerCost(module.EngCost);
            int wep = ShipModule.PowerCost(module.WepCost);
            if (wep > 0 && eng == 0 && cpu == 0)
            {
                fill = new Color(146, 72, 72);
                light = new Color(198, 150, 150);
                dark = new Color(78, 34, 34);
                return;
            }
            if (eng > 0 && wep == 0 && cpu == 0)
            {
                fill = new Color(72, 122, 80);
                light = new Color(156, 196, 162);
                dark = new Color(32, 68, 38);
                return;
            }
            if (cpu > 0 && eng == 0 && wep == 0)
            {
                fill = new Color(72, 96, 148);
                light = new Color(156, 176, 206);
                dark = new Color(32, 46, 78);
                return;
            }
            fill = new Color(132, 136, 144);
            light = new Color(210, 214, 222);
            dark = new Color(58, 60, 66);
        }

        void DrawWearMarks(SpriteBatch spriteBatch, Rectangle rect, bool destroyed, int boxIndex, int criticalHits)
        {
            if (destroyed)
            {
                DrawHashMarks(spriteBatch, rect, Color.Black, 2);
                return;
            }
            if (criticalHits > 0 && boxIndex < criticalHits)
                DrawHashMarks(spriteBatch, rect, new Color(255, 36, 28), 1);
        }

        void DrawHashMarks(SpriteBatch spriteBatch, Rectangle rect, Color color, int thickness)
        {
            if (_pixel == null || rect.Width < 3 || rect.Height < 3)
                return;
            int inset = rect.Width <= 10 || rect.Height <= 10 ? 1 : 2;
            int left = rect.X + inset;
            int top = rect.Y + inset;
            int width = rect.Width - inset * 2;
            int height = rect.Height - inset * 2;
            if (width < 2 || height < 2)
                return;
            if (thickness < 1)
                thickness = 1;
            if (thickness > width)
                thickness = width;
            int period = width < 8 ? 3 : 4;
            if (thickness > 1 && period <= thickness)
                period = thickness + 2;
            for (int band = -height; band < width; band += period)
            {
                for (int t = 0; t < thickness; t++)
                    DrawDiagonal(spriteBatch, left, top, width, height, band + t, color);
            }
        }

        void DrawDiagonal(SpriteBatch spriteBatch, int left, int top, int width, int height, int offset, Color color)
        {
            int x = offset;
            int y = 0;
            if (x < 0)
            {
                y = -x;
                x = 0;
            }
            while (x < width && y < height)
            {
                spriteBatch.Draw(_pixel, new Rectangle(left + x, top + y, 1, 1), color);
                x++;
                y++;
            }
        }

        void DrawBeveledBox(SpriteBatch spriteBatch, Rectangle rect, Color fill, Color light, Color dark)
        {
            if (_pixel == null || rect.Width < 1 || rect.Height < 1)
                return;
            spriteBatch.Draw(_pixel, rect, fill);
            int lip = rect.Width < 6 || rect.Height < 6 ? 1 : 2;
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, rect.Width, lip), light);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, lip, rect.Height), light);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Bottom - lip, rect.Width, lip), dark);
            spriteBatch.Draw(_pixel, new Rectangle(rect.Right - lip, rect.Y, lip, rect.Height), dark);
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

        static Texture2D MakeChevron(GraphicsDevice device)
        {
            const int size = 384;
            Color[] pixels = new Color[size * size];
            float scale = size / 32f;
            Vector2 tip = new Vector2(29f * scale, 15.5f * scale);
            Vector2 top = new Vector2(3f * scale, 3f * scale);
            Vector2 notch = new Vector2(12f * scale, 15.5f * scale);
            Vector2 bottom = new Vector2(3f * scale, 28f * scale);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    bool inside = PointInTriangle(px, py, tip, top, notch)
                        || PointInTriangle(px, py, tip, notch, bottom);
                    pixels[y * size + x] = inside ? Color.White : Color.Transparent;
                }
            }

            Texture2D texture = new Texture2D(device, size, size);
            texture.SetData(pixels);
            return texture;
        }

        static bool PointInTriangle(float px, float py, Vector2 a, Vector2 b, Vector2 c)
        {
            float area = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (MathF.Abs(area) < 0.0001f)
                return false;
            float w1 = ((b.Y - c.Y) * (px - c.X) + (c.X - b.X) * (py - c.Y)) / area;
            float w2 = ((c.Y - a.Y) * (px - c.X) + (a.X - c.X) * (py - c.Y)) / area;
            float w3 = 1f - w1 - w2;
            return w1 >= 0f && w2 >= 0f && w3 >= 0f;
        }
    }
}
