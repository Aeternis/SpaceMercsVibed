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
            public ShipComponent Component;
            public ShipWeapon Weapon;
            public ShipModule Module;
            public int SystemBox;
        }

        struct ComponentZone
        {
            public Rectangle Area;
            public ShipComponent Component;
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
        readonly List<ComponentZone> _zones = new();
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
            _zones.Clear();
        }

        public void ClearTip()
        {
            _tipWeapon = null;
            _tipModule = null;
            _tipSeconds = 0f;
        }

        // Short labels for the half-size schematic. Full-size hangar, Datasphere, and refit keep the stored name.
        public static string CompactComponentName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "Component";
            if (name.Equals("Port Wing", StringComparison.OrdinalIgnoreCase))
                return "P WING";
            if (name.Equals("Starboard Wing", StringComparison.OrdinalIgnoreCase))
                return "S WING";
            if (name.Equals("Forward Hull", StringComparison.OrdinalIgnoreCase) || name.Equals("Front Hull", StringComparison.OrdinalIgnoreCase))
                return "F HULL";
            if (name.Equals("Center Hull", StringComparison.OrdinalIgnoreCase))
                return "C HULL";
            if (name.Equals("Aft Hull", StringComparison.OrdinalIgnoreCase))
                return "A HULL";
            if (name.Equals("Port Bow", StringComparison.OrdinalIgnoreCase))
                return "P BOW";
            if (name.Equals("Starboard Bow", StringComparison.OrdinalIgnoreCase))
                return "S BOW";
            return name;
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
            Draw(spriteBatch, ship, centerX, centerY, side, false, false);
        }

        public void DrawRefit(SpriteBatch spriteBatch, Ship ship, float centerX, float centerY, int side)
        {
            Draw(spriteBatch, ship, centerX, centerY, side, false, true);
        }

        public bool TryPick(Point point, out ShipComponent component, out ShipWeapon weapon, out ShipModule module)
        {
            component = null;
            weapon = null;
            module = null;
            for (int i = 0; i < _slotHits.Count; i++)
            {
                SlotHit slot = _slotHits[i];
                if (!slot.Area.Contains(point))
                    continue;
                component = slot.Component;
                weapon = slot.Weapon;
                module = slot.Module;
                return component != null || weapon != null || module != null;
            }
            for (int i = 0; i < _zones.Count; i++)
            {
                if (!_zones[i].Area.Contains(point))
                    continue;
                component = _zones[i].Component;
                return component != null;
            }
            return false;
        }

        public void Draw(SpriteBatch spriteBatch, Ship ship, float centerX, float centerY, int side, bool keepLabelSize, bool verticalSlots = false)
        {
            _slotHits.Clear();
            _barHits.Clear();
            _zones.Clear();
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
            ShipComponent[] placed = new ShipComponent[names.Length];
            float[] placeX = new float[names.Length];
            float[] placeY = new float[names.Length];
            bool[] centerColumn = new bool[names.Length];
            int placedCount = 0;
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
                placed[placedCount] = part;
                placeX[placedCount] = hullLeft + xs[s] * side;
                placeY[placedCount] = hullTop + ys[s] * side;
                centerColumn[placedCount] = Math.Abs(xs[s] - 0.50f) < 0.02f;
                placedCount++;
            }
            if (verticalSlots)
                SpreadCenterColumn(placed, placeY, centerColumn, placedCount, side);
            for (int i = 0; i < placedCount; i++)
                DrawSlotCluster(spriteBatch, placed[i], new Vector2(placeX[i], placeY[i]), side, keepLabelSize, verticalSlots);
        }

        // Refit bars are tall, so the hulls stacked on x = 0.5 need extra room for the title and pips.
        void SpreadCenterColumn(ShipComponent[] placed, float[] placeY, bool[] centerColumn, int count, int hullSide)
        {
            int[] column = new int[count];
            int columnCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (centerColumn[i])
                    column[columnCount++] = i;
            }
            if (columnCount < 2)
                return;
            for (int a = 0; a < columnCount; a++)
            {
                for (int b = a + 1; b < columnCount; b++)
                {
                    if (placeY[column[b]] < placeY[column[a]])
                    {
                        int swap = column[a];
                        column[a] = column[b];
                        column[b] = swap;
                    }
                }
            }

            int pin = 0;
            float best = float.MaxValue;
            bool foundWing = false;
            for (int c = 0; c < columnCount; c++)
            {
                for (int i = 0; i < count; i++)
                {
                    if (centerColumn[i])
                        continue;
                    foundWing = true;
                    float distance = Math.Abs(placeY[column[c]] - placeY[i]);
                    if (distance < best)
                    {
                        best = distance;
                        pin = c;
                    }
                }
            }
            if (!foundWing)
                pin = columnCount / 2;

            const float pad = 20f;
            for (int c = pin - 1; c >= 0; c--)
            {
                int upper = column[c];
                int lower = column[c + 1];
                float gap = HalfStack(placed[upper], hullSide) + HeaderAbove(placed[lower], hullSide) + HalfStack(placed[lower], hullSide) + pad;
                float limit = placeY[lower] - gap;
                if (placeY[upper] > limit)
                    placeY[upper] = limit;
            }
            for (int c = pin + 1; c < columnCount; c++)
            {
                int upper = column[c - 1];
                int lower = column[c];
                float gap = HalfStack(placed[upper], hullSide) + HeaderAbove(placed[lower], hullSide) + HalfStack(placed[lower], hullSide) + pad;
                float limit = placeY[upper] + gap;
                if (placeY[lower] < limit)
                    placeY[lower] = limit;
            }
        }

        float HalfStack(ShipComponent part, int hullSide)
        {
            VerticalSlotSize(VerticalCellCount(part), hullSide, out _, out int stackH);
            return stackH / 2f;
        }

        float HeaderAbove(ShipComponent part, int hullSide)
        {
            string name = part == null || string.IsNullOrEmpty(part.Name) ? "Component" : part.Name;
            float nameH = 22f;
            if (_font != null)
            {
                Vector2 measured = _font.MeasureString(name);
                float scale = 1f;
                float maxLabel = hullSide * 0.32f;
                if (measured.X > maxLabel && measured.X > 1f)
                    scale = maxLabel / measured.X;
                nameH = measured.Y * scale;
            }
            float above = 3f + nameH;
            WeaponSlotMetrics(part, hullSide, out _, out _, out float slotsBlock);
            above += slotsBlock;
            const float pip = 6f;
            if (part != null && part.MaxStructure > 0)
                above += 2f + pip;
            if (part != null && part.MaxArmor > 0)
                above += 2f + pip;
            return above;
        }

        const float WeaponSlotScale = 0.75f;

        static string WeaponSlotLabel(ShipComponent part)
        {
            if (part == null || part.WeaponHardpoints < 1)
                return null;
            int installed = 0;
            if (part.Weapons != null)
            {
                for (int i = 0; i < part.Weapons.Count; i++)
                {
                    if (part.Weapons[i] != null)
                        installed++;
                }
            }
            return "Weapon Slots: " + installed + "/" + part.WeaponHardpoints;
        }

        void WeaponSlotMetrics(ShipComponent part, int hullSide, out string label, out float scale, out float block)
        {
            label = WeaponSlotLabel(part);
            scale = WeaponSlotScale;
            block = 0f;
            if (label == null || _font == null)
                return;
            Vector2 measured = _font.MeasureString(label);
            float maxLabel = hullSide * 0.46f;
            if (measured.X * scale > maxLabel && measured.X > 1f)
                scale = maxLabel / measured.X;
            block = measured.Y * scale + 2f;
        }

        static int VerticalCellCount(ShipComponent part)
        {
            if (part == null)
                return 0;
            int n = 0;
            if (part.Weapons != null)
            {
                for (int i = 0; i < part.Weapons.Count; i++)
                    n += ShipComponent.CritSlotsOf(part.Weapons[i]);
            }
            if (part.Modules != null)
            {
                for (int i = 0; i < part.Modules.Count; i++)
                    n += ShipComponent.CritSlotsOf(part.Modules[i]);
            }
            int capacity = part.Slots < 0 ? 0 : part.Slots;
            if (n < capacity)
                n = capacity;
            return n;
        }

        static void VerticalSlotSize(int cellCount, int hullSide, out int slotH, out int stackH)
        {
            int slots = cellCount < 1 ? 1 : cellCount;
            int maxStack = (int)(hullSide * 0.30f);
            if (maxStack < 48)
                maxStack = 48;
            slotH = maxStack / slots;
            if (slotH > 22)
                slotH = 22;
            if (slotH < 8)
                slotH = 8;
            stackH = cellCount * slotH;
        }

        public void UpdateTip(GameTime gameTime, MouseState mouse, bool expandedNow = false)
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
                _tipSeconds = expandedNow ? TipExpandSeconds : 0f;
                return;
            }
            if (expandedNow)
            {
                _tipSeconds = TipExpandSeconds;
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

        void DrawSlotCluster(SpriteBatch spriteBatch, ShipComponent part, Vector2 anchor, int hullSide, bool keepLabelSize, bool vertical)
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

            if (vertical)
            {
                DrawVerticalStack(spriteBatch, part, cells, anchor, hullSide);
                return;
            }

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
                gridW = cols * box + (cols - 1) * gap;
            }
            int rows = count < 1 ? 0 : (count + cols - 1) / cols;
            int gridH = rows < 1 ? 0 : rows * box + (rows - 1) * gap;
            float gridTop = anchor.Y - gridH / 2f;

            string name = keepLabelSize
                ? CompactComponentName(part.Name)
                : (string.IsNullOrEmpty(part.Name) ? "Component" : part.Name);
            bool wrecked = part.Destroyed || (part.MaxStructure > 0 && part.Structure <= 0);
            Color nameColor = wrecked ? Color.OrangeRed : Color.White;
            float nameTop = gridTop - 3f;
            Rectangle plate = Rectangle.Empty;
            bool hasPlate = false;
            if (gridH > 0)
                UnionInto(ref plate, ref hasPlate, new Rectangle((int)(anchor.X - gridW / 2f), (int)gridTop, gridW, gridH));
            if (_font != null)
            {
                Vector2 measured = _font.MeasureString(name);
                float labelScale = 1f;
                float maxLabel = hullSide * 0.32f;
                if (!keepLabelSize && measured.X > maxLabel && measured.X > 1f)
                    labelScale = maxLabel / measured.X;
                nameTop = gridTop - 3f - measured.Y * labelScale;
                UnionInto(ref plate, ref hasPlate, CenteredTextRect(anchor.X, gridTop - 3f, measured, labelScale));
                if (TryHullBarBounds(part, anchor.X, nameTop, hullSide, keepLabelSize, out Rectangle bars))
                    UnionInto(ref plate, ref hasPlate, bars);
                DrawComponentPlate(spriteBatch, plate, hasPlate);
                DrawHullBars(spriteBatch, part, anchor.X, nameTop, hullSide, keepLabelSize);
                spriteBatch.DrawString(_font, name, new Vector2(anchor.X, gridTop - 3f), nameColor,
                    0f, new Vector2(measured.X / 2f, measured.Y), labelScale, SpriteEffects.None, 0f);
            }
            else
                DrawComponentPlate(spriteBatch, plate, hasPlate);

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

        void DrawComponentPlate(SpriteBatch spriteBatch, Rectangle area, bool draw)
        {
            if (!draw || _pixel == null || area.Width < 1 || area.Height < 1)
                return;
            area.Inflate(4, 4);
            spriteBatch.Draw(_pixel, area, new Color(46, 48, 54));
        }

        static void UnionInto(ref Rectangle box, ref bool any, Rectangle next)
        {
            if (next.Width < 1 || next.Height < 1)
                return;
            if (!any)
            {
                box = next;
                any = true;
                return;
            }
            box = Rectangle.Union(box, next);
        }

        static Rectangle CenteredTextRect(float centerX, float bottom, Vector2 measured, float scale)
        {
            int width = Math.Max(1, (int)Math.Ceiling(measured.X * scale));
            int height = Math.Max(1, (int)Math.Ceiling(measured.Y * scale));
            return new Rectangle(
                (int)Math.Floor(centerX - width / 2f),
                (int)Math.Floor(bottom - height),
                width,
                height);
        }

        bool TryHullBarBounds(ShipComponent part, float centerX, float nameTop, int hullSide, bool keepLabelSize, out Rectangle area)
        {
            area = Rectangle.Empty;
            if (part == null)
                return false;
            int armorMax = part.MaxArmor < 0 ? 0 : part.MaxArmor;
            int structureMax = part.MaxStructure < 0 ? 0 : part.MaxStructure;
            int longest = armorMax > structureMax ? armorMax : structureMax;
            if (longest < 1 || (armorMax <= 0 && structureMax <= 0))
                return false;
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
                width = longest * pip + (longest - 1) * gap;
            }
            float below = nameTop - 2f;
            float top = below;
            float bottom = below;
            bool any = false;
            if (structureMax > 0)
            {
                below -= pip;
                top = below;
                bottom = below + pip;
                any = true;
                below -= 2f;
            }
            if (armorMax > 0)
            {
                below -= pip;
                top = below;
                if (!any)
                    bottom = below + pip;
            }
            int x = (int)Math.Round(centerX - width / 2f);
            int y = (int)Math.Round(top);
            int height = Math.Max(1, (int)Math.Round(bottom) - y);
            area = new Rectangle(x, y, Math.Max(1, width), height);
            return true;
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
                structureArea = DrawPipRow(spriteBatch, centerX, below, structureMax, structure, pip, gap, StructurePip);
                below -= 2f;
            }
            if (armorMax > 0)
            {
                below -= pip;
                armorArea = DrawPipRow(spriteBatch, centerX, below, armorMax, armor, pip, gap, ArmorPip);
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

        // The codex draws the same lines as an expanded hover, inside its own panel.
        public void DrawExpandedStats(SpriteBatch spriteBatch, Rectangle area, ShipWeapon weapon, ShipModule module)
        {
            if (spriteBatch == null || _font == null || (weapon == null && module == null))
                return;
            float wrap = area.Width - 28f;
            if (wrap < 80f)
                wrap = 80f;
            var hit = new SlotHit { Weapon = weapon, Module = module };
            BuildTip(hit, true, wrap);
            const int lineH = 22;
            int x = area.X + 14;
            int y = area.Y + 14;
            int limit = area.Bottom - 8;
            for (int i = 0; i < _tipLines.Count; i++)
            {
                if (y + lineH > limit)
                    break;
                spriteBatch.DrawString(_font, _tipLines[i].Text, new Vector2(x, y), _tipLines[i].Color);
                y += lineH;
            }
        }

        void BuildTip(SlotHit hit, bool expanded, float wrap = 420f)
        {
            _tipLines.Clear();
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

        public static readonly Color ArmorPip = new Color(141, 141, 125);
        public static readonly Color StructurePip = new Color(230, 138, 32);

        public static void SystemColors(ShipWeapon weapon, ShipModule module, out Color fill, out Color light, out Color dark)
        {
            if (module != null && weapon == null)
            {
                ModuleSlotColors(module, out fill, out light, out dark);
                return;
            }
            fill = new Color(214, 176, 42);
            light = new Color(255, 236, 150);
            dark = new Color(110, 78, 8);
        }

        void DrawBarName(SpriteBatch spriteBatch, Rectangle rect, string name, Color fill)
        {
            if (_font == null || string.IsNullOrEmpty(name) || rect.Width < 8 || rect.Height < 4)
                return;
            const int padX = 4;
            int availW = rect.Width - padX * 2;
            int availH = rect.Height - 2;
            if (availW < 6 || availH < 3)
                return;
            Vector2 measured = _font.MeasureString(name);
            if (measured.Y < 1f)
                return;
            // Paragraph font is 14pt. Two points smaller keeps the name off the bevel.
            float scale = 12f / 14f;
            if (measured.Y * scale > availH)
                scale = availH / measured.Y;
            float maxWidth = availW / scale;
            string shown = Ellipsize(name, maxWidth);
            if (shown.Length == 0)
                return;
            Vector2 shownSize = _font.MeasureString(shown);
            float y = rect.Y + (rect.Height - shownSize.Y * scale) / 2f;
            int lum = fill.R * 3 + fill.G * 6 + fill.B;
            Color text = lum > 1200 ? new Color(16, 18, 22) : Color.White;
            spriteBatch.DrawString(_font, shown, new Vector2(rect.X + padX, y), text,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        string Ellipsize(string name, float maxWidth)
        {
            if (_font.MeasureString(name).X <= maxWidth)
                return name;
            const string dots = "...";
            if (_font.MeasureString(dots).X > maxWidth)
                return "";
            int lo = 0;
            int hi = name.Length;
            int best = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                string trial = mid == 0 ? dots : name.Substring(0, mid) + dots;
                if (_font.MeasureString(trial).X <= maxWidth)
                {
                    best = mid;
                    lo = mid + 1;
                }
                else
                    hi = mid - 1;
            }
            if (best <= 0)
                return dots;
            return name.Substring(0, best) + dots;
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

        void DrawVerticalStack(SpriteBatch spriteBatch, ShipComponent part, List<SlotHit> cells, Vector2 anchor, int hullSide)
        {
            VerticalSlotSize(cells.Count, hullSide, out int slotH, out int stackH);
            int barW = (int)(hullSide * 0.22f);
            if (barW < 88)
                barW = 88;
            if (barW > 210)
                barW = 210;
            int left = (int)(anchor.X - barW / 2f);
            int top = (int)(anchor.Y - stackH / 2f);

            string name = part == null || string.IsNullOrEmpty(part.Name) ? "Component" : part.Name;
            bool wrecked = part != null && (part.Destroyed || (part.MaxStructure > 0 && part.Structure <= 0));
            Color nameColor = wrecked ? Color.OrangeRed : Color.White;
            Rectangle plate = new Rectangle(left, top, barW, Math.Max(0, stackH));
            bool hasPlate = stackH > 0;
            if (_font != null && part != null)
            {
                Vector2 measured = _font.MeasureString(name);
                float labelScale = 1f;
                float maxLabel = hullSide * 0.32f;
                if (measured.X > maxLabel && measured.X > 1f)
                    labelScale = maxLabel / measured.X;
                WeaponSlotMetrics(part, hullSide, out string slotsLabel, out float slotsScale, out float slotsBlock);
                float nameTop = top - 3f - slotsBlock - measured.Y * labelScale;
                UnionInto(ref plate, ref hasPlate, CenteredTextRect(anchor.X, top - 3f - slotsBlock, measured, labelScale));
                if (slotsLabel != null)
                {
                    Vector2 slotsSize = _font.MeasureString(slotsLabel);
                    UnionInto(ref plate, ref hasPlate, CenteredTextRect(anchor.X, top - 3f, slotsSize, slotsScale));
                }
                if (TryHullBarBounds(part, anchor.X, nameTop, hullSide, false, out Rectangle bars))
                    UnionInto(ref plate, ref hasPlate, bars);
                DrawComponentPlate(spriteBatch, plate, hasPlate);
                DrawHullBars(spriteBatch, part, anchor.X, nameTop, hullSide, false);
                spriteBatch.DrawString(_font, name, new Vector2(anchor.X, top - 3f - slotsBlock), nameColor,
                    0f, new Vector2(measured.X / 2f, measured.Y), labelScale, SpriteEffects.None, 0f);
                if (slotsLabel != null)
                {
                    Vector2 slotsSize = _font.MeasureString(slotsLabel);
                    spriteBatch.DrawString(_font, slotsLabel, new Vector2(anchor.X, top - 3f), Color.LightGray,
                        0f, new Vector2(slotsSize.X / 2f, slotsSize.Y), slotsScale, SpriteEffects.None, 0f);
                }
            }
            else
                DrawComponentPlate(spriteBatch, plate, hasPlate);

            if (_pixel == null || cells.Count < 1)
                return;
            Rectangle union = Rectangle.Empty;
            bool any = false;
            int y = top;
            int i = 0;
            while (i < cells.Count)
            {
                SlotHit cell = cells[i];
                int span = 1;
                if (cell.Weapon != null || cell.Module != null)
                {
                    while (i + span < cells.Count && SameSystem(cells[i + span], cell))
                        span++;
                }
                Rectangle rect = new Rectangle(left, y, barW, slotH * span);
                y += rect.Height;
                i += span;
                if (!any)
                {
                    union = rect;
                    any = true;
                }
                else
                    union = Rectangle.Union(union, rect);

                if (cell.Weapon != null)
                {
                    SystemColors(cell.Weapon, null, out Color fill, out Color light, out Color dark);
                    DrawBeveledBox(spriteBatch, rect, fill, light, dark);
                    DrawWearMarks(spriteBatch, rect, cell.Weapon.Destroyed, 0, cell.Weapon.CriticalHits, span);
                    DrawBarName(spriteBatch, rect, cell.Weapon.Name, fill);
                    cell.Area = rect;
                    cell.Component = part;
                    _slotHits.Add(cell);
                }
                else if (cell.Module != null)
                {
                    SystemColors(null, cell.Module, out Color fill, out Color light, out Color dark);
                    DrawBeveledBox(spriteBatch, rect, fill, light, dark);
                    DrawWearMarks(spriteBatch, rect, cell.Module.Broken, 0, cell.Module.CriticalHits, span);
                    DrawBarName(spriteBatch, rect, cell.Module.Name, fill);
                    cell.Area = rect;
                    cell.Component = part;
                    _slotHits.Add(cell);
                }
                else
                {
                    spriteBatch.Draw(_pixel, rect, Color.Black);
                    DrawRect(spriteBatch, rect, Color.White);
                }
            }
            if (!any)
                return;
            if (wrecked)
                DrawHashMarks(spriteBatch, union, new Color(220, 40, 32), 2);
            Rectangle zone = union;
            zone.Inflate(4, 4);
            _zones.Add(new ComponentZone { Area = zone, Component = part });
        }

        static bool SameSystem(SlotHit a, SlotHit b)
        {
            if (a.Weapon != null || b.Weapon != null)
                return ReferenceEquals(a.Weapon, b.Weapon);
            if (a.Module != null || b.Module != null)
                return ReferenceEquals(a.Module, b.Module);
            return false;
        }

        void DrawWearMarks(SpriteBatch spriteBatch, Rectangle rect, bool destroyed, int boxIndex, int criticalHits, int span = 1)
        {
            if (destroyed)
            {
                DrawHashMarks(spriteBatch, rect, Color.Black, 2);
                return;
            }
            if (criticalHits <= 0)
                return;
            if (span > 1)
            {
                if (criticalHits > span)
                    criticalHits = span;
                int hashed = rect.Height * criticalHits / span;
                if (hashed < 3)
                    hashed = 3;
                if (hashed > rect.Height)
                    hashed = rect.Height;
                DrawHashMarks(spriteBatch, new Rectangle(rect.X, rect.Y, rect.Width, hashed), new Color(255, 36, 28), 1);
                return;
            }
            if (boxIndex < criticalHits)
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
