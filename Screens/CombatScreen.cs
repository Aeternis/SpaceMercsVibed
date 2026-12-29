using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    public class CombatScreen : IScreen
    {
        const float DragThreshold = 6f;
        const float FormationSpacing = 40f;

        readonly SpaceMercsGame _game;
        readonly SpriteFont[] _fonts;
        readonly List<Combatant> _units = new();
        readonly List<Combatant> _selected = new();

        KeyboardState _prevKeyboard;
        MouseState _prevMouse;
        bool _paused;
        bool _deployed;
        bool _dragArmed;
        bool _dragging;
        Point _dragStart;

        Texture2D _pixel;
        Texture2D _chevron;
        Texture2D _ring;

        public CombatScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            _dragArmed = false;
            _dragging = false;
            EnsureTextures();

            if (_deployed)
                return;

            CombatEncounter encounter = _game.Company.ActiveEncounter;
            if (encounter == null)
                return;

            Deploy(encounter);
            _deployed = true;
        }

        public void Unload()
        {
            _pixel?.Dispose();
            _chevron?.Dispose();
            _ring?.Dispose();
            _pixel = null;
            _chevron = null;
            _ring = null;
        }

        public void Update(GameTime gameTime)
        {
            if (!_deployed)
            {
                _game.ChangeScreen(new OperationsScreen(_game, _fonts));
                return;
            }

            KeyboardState keyboard = Keyboard.GetState();
            MouseState mouse = Mouse.GetState();
            Rectangle menu = MenuBounds();

            if (IsPressed(keyboard, Keys.Space))
                _paused = !_paused;
            if (!_game.IsActive)
                _paused = true;

            bool menuClicked = mouse.LeftButton == ButtonState.Pressed
                && _prevMouse.LeftButton == ButtonState.Released
                && menu.Contains(mouse.Position);
            if (menuClicked || IsPressed(keyboard, Keys.M) || IsPressed(keyboard, Keys.Escape))
            {
                OpenMenu();
                return;
            }

            UpdateSelection(mouse, menu);
            UpdateOrders(mouse, menu);

            if (!_paused)
            {
                float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
                Viewport viewport = _game.GraphicsDevice.Viewport;
                Rectangle view = new Rectangle(0, 0, viewport.Width, viewport.Height);

                for (int i = 0; i < _units.Count; i++)
                    _units[i].Think(dt, _units);
                for (int i = 0; i < _units.Count; i++)
                    _units[i].Advance(dt, view);

                if (FightOver())
                {
                    EndCombat();
                    return;
                }
            }

            _prevKeyboard = keyboard;
            _prevMouse = mouse;
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            if (_pixel == null || _chevron == null || _ring == null)
                return;

            Viewport viewport = _game.GraphicsDevice.Viewport;
            Rectangle view = new Rectangle(0, 0, viewport.Width, viewport.Height);

            for (int i = 0; i < _units.Count; i++)
                DrawShip(spriteBatch, _units[i]);

            for (int i = 0; i < _selected.Count; i++)
            {
                Combatant unit = _selected[i];
                if (!unit.InFight)
                    continue;
                DrawRect(spriteBatch, unit.Hitbox, Color.Yellow);
                DrawLabel(spriteBatch, unit);
            }

            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (!unit.InFight || view.Contains(unit.Position))
                    continue;
                DrawOffscreenMarker(spriteBatch, unit, view);
            }

            if (_dragging)
            {
                Rectangle box = FromPoints(_dragStart, Mouse.GetState().Position);
                spriteBatch.Draw(_pixel, box, Color.White * 0.12f);
                DrawRect(spriteBatch, box, Color.White);
            }

            spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25),
                MenuBounds().Contains(Mouse.GetState().Position) ? Color.Yellow : Color.Gray);

            string title = "COMBAT";
            Vector2 titleSize = _fonts[0].MeasureString(title);
            spriteBatch.DrawString(_fonts[0], title,
                new Vector2((viewport.Width - titleSize.X) / 2f, 24), Color.White);

            if (_paused)
            {
                string paused = "PAUSED";
                Vector2 pausedSize = _fonts[0].MeasureString(paused);
                spriteBatch.DrawString(_fonts[0], paused,
                    new Vector2((viewport.Width - pausedSize.X) / 2f, 64), Color.Orange);
            }

            spriteBatch.DrawString(_fonts[1],
                "Left-click select   |   Drag box-selects your squadron   |   Right-click move   |   Right-click enemy to intercept   |   Space pause",
                new Vector2(40, viewport.Height - 28), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
        }

        void Deploy(CombatEncounter encounter)
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            Vector2 center = new Vector2(viewport.Width * 0.5f, viewport.Height * 0.5f);

            List<NpcUnit> enemies = new();
            List<NpcUnit> allies = new();
            List<NpcUnit> neutrals = new();
            for (int i = 0; i < encounter.AllNpcs.Count; i++)
            {
                NpcUnit npc = encounter.AllNpcs[i];
                int allegiance = npc.Pilot != null ? npc.Pilot.Allegiance : NpcPilot.ALLEGIANCE_HOSTILE;
                if (allegiance == NpcPilot.ALLEGIANCE_ALLIED)
                    allies.Add(npc);
                else if (allegiance == NpcPilot.ALLEGIANCE_NEUTRAL)
                    neutrals.Add(npc);
                else
                    enemies.Add(npc);
            }

            PlaceOpposition(enemies, viewport, center);
            PlaceLine(neutrals, new Vector2(420, 100), new Vector2(viewport.Width - 220, 100), center);

            int playerCount = encounter.squadron.Count;
            for (int i = 0; i < playerCount; i++)
            {
                int column = i % 3;
                int row = i / 3;
                Vector2 position = new Vector2(88 + column * 48, 120 + row * 48);
                _units.Add(Combatant.FromPlayer(encounter.squadron[i], position, HeadingToward(position, center)));
            }

            float allyY = 120 + ((playerCount + 2) / 3) * 48 + 36;
            PlaceLine(allies, new Vector2(88, allyY), new Vector2(88, allyY + Math.Max(0, allies.Count - 1) * 48), center);
        }

        void PlaceOpposition(List<NpcUnit> enemies, Viewport viewport, Vector2 center)
        {
            int count = enemies.Count;
            if (count == 0)
                return;

            int onRight = (count + 1) / 2;
            int onBottom = count - onRight;
            float top = 110f;
            float bottom = viewport.Height - 110f;
            float right = viewport.Width - 110f;

            for (int i = 0; i < onRight; i++)
            {
                float t = onRight == 1 ? 0.5f : i / (float)(onRight - 1);
                float y = MathHelper.Lerp(top, onBottom > 0 ? bottom - 70f : bottom, t);
                Vector2 position = new Vector2(right, y);
                _units.Add(Combatant.FromNpc(enemies[i], position, HeadingToward(position, center)));
            }
            for (int i = 0; i < onBottom; i++)
            {
                float t = onBottom == 1 ? 0.5f : i / (float)(onBottom - 1);
                float x = MathHelper.Lerp(right - 70f, 360f, t);
                Vector2 position = new Vector2(x, bottom);
                _units.Add(Combatant.FromNpc(enemies[onRight + i], position, HeadingToward(position, center)));
            }
        }

        void PlaceLine(List<NpcUnit> units, Vector2 from, Vector2 to, Vector2 center)
        {
            for (int i = 0; i < units.Count; i++)
            {
                float t = units.Count == 1 ? 0.5f : i / (float)(units.Count - 1);
                Vector2 position = Vector2.Lerp(from, to, t);
                _units.Add(Combatant.FromNpc(units[i], position, HeadingToward(position, center)));
            }
        }

        void UpdateSelection(MouseState mouse, Rectangle menu)
        {
            bool leftDown = mouse.LeftButton == ButtonState.Pressed;
            bool leftPressed = leftDown && _prevMouse.LeftButton == ButtonState.Released;
            bool leftReleased = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;

            if (leftPressed && !menu.Contains(mouse.Position))
            {
                _dragStart = mouse.Position;
                _dragArmed = true;
                _dragging = false;
            }

            if (_dragArmed && leftDown)
            {
                Vector2 start = _dragStart.ToVector2();
                Vector2 now = mouse.Position.ToVector2();
                if (Vector2.DistanceSquared(start, now) > DragThreshold * DragThreshold)
                    _dragging = true;
            }

            if (!leftReleased || !_dragArmed)
                return;

            if (_dragging)
                BoxSelect(FromPoints(_dragStart, mouse.Position));
            else if (!menu.Contains(mouse.Position))
                ClickSelect(mouse.Position);

            _dragArmed = false;
            _dragging = false;
        }

        void ClickSelect(Point cursor)
        {
            _selected.Clear();
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                Combatant unit = _units[i];
                if (!unit.InFight || !unit.Hitbox.Contains(cursor))
                    continue;
                _selected.Add(unit);
                return;
            }
        }

        void BoxSelect(Rectangle box)
        {
            _selected.Clear();
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit.IsPlayer && unit.InFight && unit.Hitbox.Intersects(box))
                    _selected.Add(unit);
            }
        }

        void UpdateOrders(MouseState mouse, Rectangle menu)
        {
            bool rightPressed = mouse.RightButton == ButtonState.Pressed
                && _prevMouse.RightButton == ButtonState.Released;
            if (!rightPressed || menu.Contains(mouse.Position))
                return;

            List<Combatant> squadron = new();
            for (int i = 0; i < _selected.Count; i++)
            {
                Combatant unit = _selected[i];
                if (unit.IsPlayer && unit.InFight)
                    squadron.Add(unit);
            }
            if (squadron.Count == 0)
                return;

            Combatant hostile = HitHostile(mouse.Position);
            if (hostile != null)
            {
                for (int i = 0; i < squadron.Count; i++)
                    squadron[i].IssueAttack(hostile);
                return;
            }

            Vector2 destination = mouse.Position.ToVector2();
            for (int i = 0; i < squadron.Count; i++)
                squadron[i].IssueMove(destination + FormationOffset(i, squadron.Count));
        }

        Combatant HitHostile(Point cursor)
        {
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                Combatant unit = _units[i];
                if (!unit.InFight || unit.Allegiance != NpcPilot.ALLEGIANCE_HOSTILE)
                    continue;
                if (unit.Hitbox.Contains(cursor))
                    return unit;
            }
            return null;
        }

        bool FightOver()
        {
            bool anyPlayer = false;
            bool anyEnemy = false;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (!unit.InFight)
                    continue;
                if (unit.IsPlayer)
                    anyPlayer = true;
                else if (unit.Allegiance == NpcPilot.ALLEGIANCE_HOSTILE)
                    anyEnemy = true;
            }
            return !anyPlayer || !anyEnemy;
        }

        void OpenMenu()
        {
            _paused = true;
            _dragArmed = false;
            _dragging = false;
            _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
        }

        void EndCombat()
        {
            _game.Company.ActiveEncounter = null;
            _game.ChangeScreen(new OperationsScreen(_game, _fonts));
        }

        void DrawShip(SpriteBatch spriteBatch, Combatant unit)
        {
            if (!unit.InFight)
                return;
            spriteBatch.Draw(_chevron, unit.Position, null, ColorFor(unit), unit.Heading,
                new Vector2(16, 16), 1f, SpriteEffects.None, 0f);
        }

        void DrawLabel(SpriteBatch spriteBatch, Combatant unit)
        {
            string label = unit.Callsign + "  " + unit.Vessel.Identifier;
            Vector2 size = _fonts[1].MeasureString(label);
            Vector2 position = new Vector2(unit.Position.X - size.X * 0.5f, unit.Position.Y - 16f - size.Y - 2f);
            spriteBatch.DrawString(_fonts[1], label, position, ColorFor(unit));
        }

        void DrawOffscreenMarker(SpriteBatch spriteBatch, Combatant unit, Rectangle view)
        {
            Vector2 point = EdgePoint(unit.Position, view, 20f);
            Color color = ColorFor(unit);
            spriteBatch.Draw(_ring, point, null, color, 0f, new Vector2(_ring.Width * 0.5f, _ring.Height * 0.5f),
                1f, SpriteEffects.None, 0f);

            Vector2 markSize = _fonts[1].MeasureString("!");
            spriteBatch.DrawString(_fonts[1], "!", point - markSize * 0.5f, color);
        }

        void DrawRect(SpriteBatch spriteBatch, Rectangle rect, Color color)
        {
            if (rect.Width < 1 || rect.Height < 1)
                return;
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), color);
        }

        Rectangle MenuBounds()
        {
            Vector2 size = _fonts[1].MeasureString("Game Menu (M)");
            return new Rectangle(40, 25, (int)Math.Ceiling(size.X), (int)Math.Ceiling(size.Y));
        }

        static Color ColorFor(Combatant unit)
        {
            if (unit.IsPlayer)
                return Color.White;
            if (unit.Allegiance == NpcPilot.ALLEGIANCE_ALLIED)
                return Color.LimeGreen;
            if (unit.Allegiance == NpcPilot.ALLEGIANCE_NEUTRAL)
                return Color.CornflowerBlue;
            return Color.Red;
        }

        static Vector2 FormationOffset(int index, int count)
        {
            if (count <= 1)
                return Vector2.Zero;
            int columns = (int)MathF.Ceiling(MathF.Sqrt(count));
            float column = index % columns;
            float row = index / columns;
            return new Vector2((column - (columns - 1) * 0.5f) * FormationSpacing,
                (row - ((count - 1) / columns) * 0.5f) * FormationSpacing);
        }

        static float HeadingToward(Vector2 from, Vector2 to)
        {
            return MathF.Atan2(to.Y - from.Y, to.X - from.X);
        }

        static Rectangle FromPoints(Point a, Point b)
        {
            int x = Math.Min(a.X, b.X);
            int y = Math.Min(a.Y, b.Y);
            return new Rectangle(x, y, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        }

        static Vector2 EdgePoint(Vector2 position, Rectangle view, float inset)
        {
            float left = inset;
            float right = view.Width - inset;
            float top = inset;
            float bottom = view.Height - inset;
            float cx = view.Width * 0.5f;
            float cy = view.Height * 0.5f;
            float dx = position.X - cx;
            float dy = position.Y - cy;
            float scaleX = dx == 0f
                ? float.PositiveInfinity
                : (dx > 0f ? (right - cx) / dx : (left - cx) / dx);
            float scaleY = dy == 0f
                ? float.PositiveInfinity
                : (dy > 0f ? (bottom - cy) / dy : (top - cy) / dy);
            float scale = MathF.Min(scaleX, scaleY);
            return new Vector2(cx + dx * scale, cy + dy * scale);
        }

        void EnsureTextures()
        {
            if (_pixel != null)
                return;
            GraphicsDevice device = _game.GraphicsDevice;
            _pixel = new Texture2D(device, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _chevron = MakeChevron(device);
            _ring = MakeRing(device, 28, 2);
        }

        static Texture2D MakeChevron(GraphicsDevice device)
        {
            const int size = 32;
            Color[] pixels = new Color[size * size];
            Vector2 tip = new Vector2(29, 15.5f);
            Vector2 top = new Vector2(3, 3);
            Vector2 notch = new Vector2(12, 15.5f);
            Vector2 bottom = new Vector2(3, 28);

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

        static Texture2D MakeRing(GraphicsDevice device, int size, int thickness)
        {
            Color[] pixels = new Color[size * size];
            float center = (size - 1) * 0.5f;
            float outer = size * 0.5f - 1f;
            float inner = outer - thickness;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    pixels[y * size + x] = distance <= outer && distance >= inner
                        ? Color.White
                        : Color.Transparent;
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

        bool IsPressed(KeyboardState current, Keys key)
        {
            return current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);
        }
    }
}
