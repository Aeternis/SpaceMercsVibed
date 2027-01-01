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
        const float ResultsDelay = 3f;
        const float ContrailLife = 1.5f;
        const float CompactNameScale = 0.8f;
        const int LogPad = 8;
        const int LogBarWidth = 16;
        const int LogArrow = 16;
        const int LogExtraWidth = 150;

        readonly SpaceMercsGame _game;
        readonly SpriteFont[] _fonts;
        readonly List<Combatant> _units = new();
        readonly List<Combatant> _selected = new();

        KeyboardState _prevKeyboard;
        MouseState _prevMouse;
        bool _paused;
        bool _deployed;
        bool _resultsPending;
        bool _resultsReady;
        float _resultsTimer;
        int _explodedPlayers;
        int _explodedHostiles;
        int _explodedHostileTiers;
        readonly List<Pilot> _squadPilots = new();
        int _salvageIndex;
        bool _keysOwn = true;
        int _hudFocus = 1;
        bool _menuHot;
        bool _logHot;
        bool _resultKeys = true;
        bool _salvageFocus = true;
        int _salvageHover = -1;
        bool _continueHot;
        readonly List<ExplosionBurst> _bursts = new();
        readonly List<ContrailBit> _contrails = new();
        readonly Dictionary<Combatant, Point> _trailTip = new();
        readonly List<SalvageRow> _salvage = new();
        float _statusWave;
        bool _dragArmed;
        bool _dragging;
        Point _dragStart;

        Texture2D _pixel;
        Texture2D _ring;
        Texture2D _shieldOval;
        readonly ShipSchematicView _schematic = new();
        readonly CombatLog _log = new();
        readonly List<LogVisual> _wrapped = new();
        bool _logOpen;
        int _logScroll;
        int _logSeenRevision = -1;
        bool _logDragging;
        int _logDragGrab;
        int _wrapRevision = -1;
        int _wrapWidth = -1;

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
            _game.Stars.Load(_game.GraphicsDevice);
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
            _ring?.Dispose();
            _shieldOval?.Dispose();
            _pixel = null;
            _ring = null;
            _shieldOval = null;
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
            float frameDt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
            for (int i = 0; i < _units.Count; i++)
                _units[i].TickBehaviorCaption(frameDt);

            if (_resultsReady)
            {
                if (!_paused)
                    _game.Stars.Update(gameTime);
                Viewport resultsView = _game.GraphicsDevice.Viewport;
                Rectangle panel = ResultsPanel(resultsView);
                BuildSalvage(panel);
                SampleHud(mouse, resultsView, true);
                UpdateActionLog(mouse, resultsView);
                bool onLog = ActionLogBlocks(mouse.Position, resultsView);
                bool resultsClick = mouse.LeftButton == ButtonState.Pressed
                    && _prevMouse.LeftButton == ButtonState.Released;
                if (resultsClick && !onLog)
                {
                    for (int i = 0; i < _salvage.Count; i++)
                    {
                        if (_salvage[i].Affordable && _salvage[i].Bounds.Contains(mouse.Position))
                        {
                            _salvageIndex = i;
                            _salvageFocus = true;
                            ClaimResultKeys();
                        }
                    }
                }
                bool allow = UiInput.AllowArrows(mouse, _prevMouse, _salvageHover >= 0 || _continueHot || _logHot);
                bool up = IsPressed(keyboard, Keys.Up) || IsPressed(keyboard, Keys.W);
                bool down = IsPressed(keyboard, Keys.Down) || IsPressed(keyboard, Keys.S);
                if (allow && (up || down))
                {
                    if (_salvageFocus)
                    {
                        if (up)
                            StepSalvage(-1);
                        if (down)
                            StepSalvage(1);
                    }
                    ClaimResultKeys();
                }
                bool tab = IsPressed(keyboard, Keys.Tab);
                bool enter = IsPressed(keyboard, Keys.Enter);
                bool leaveList = tab || (enter && _salvageFocus);
                if (leaveList)
                {
                    _salvageFocus = tab && !_salvageFocus;
                    ClaimResultKeys();
                }
                bool continueClick = resultsClick && !onLog && _continueHot;
                if (!leaveList && (continueClick || (enter && _resultKeys) || IsPressed(keyboard, Keys.Escape)))
                {
                    CommitSalvage();
                    EndCombat();
                    return;
                }

                _prevKeyboard = keyboard;
                _prevMouse = mouse;
                return;
            }

            if (IsPressed(keyboard, Keys.Space))
                _paused = !_paused;
            if (!_game.IsActive)
                _paused = true;
            if (!_paused)
                _game.Stars.Update(gameTime);

            Viewport combatView = _game.GraphicsDevice.Viewport;
            bool clicked = mouse.LeftButton == ButtonState.Pressed
                && _prevMouse.LeftButton == ButtonState.Released;
            SampleHud(mouse, combatView, false);
            bool hudHover = _menuHot || _logHot;
            if (UiInput.AllowArrows(mouse, _prevMouse, hudHover)
                && (IsPressed(keyboard, Keys.Up) || IsPressed(keyboard, Keys.W)
                    || IsPressed(keyboard, Keys.Down) || IsPressed(keyboard, Keys.S)))
            {
                _hudFocus = 1;
                _keysOwn = true;
                _menuHot = false;
                _logHot = false;
            }
            if (_keysOwn && IsPressed(keyboard, Keys.Enter))
                _logOpen = !_logOpen;

            if ((clicked && _menuHot) || IsPressed(keyboard, Keys.M) || IsPressed(keyboard, Keys.Escape))
            {
                OpenMenu();
                return;
            }

            Rectangle menu = MenuBounds();
            UpdateActionLog(mouse, combatView);
            bool schematicShown = TryCompactLayout(combatView, null, out Rectangle schematicPanel, out Combatant schematicUnit, out _, out _);
            bool overSchematic = schematicShown && schematicPanel.Contains(mouse.Position);
            bool overLog = ActionLogBlocks(mouse.Position, combatView);
            UpdateSelection(mouse, menu, overSchematic || overLog);
            UpdateOrders(mouse, menu, overSchematic || overLog);
            if (schematicShown && schematicUnit != null && schematicUnit.IsPlayer)
                _schematic.UpdateTip(gameTime, mouse);
            else
                _schematic.Hide();
            if (IsPressed(keyboard, Keys.B))
                CycleSelectedBehavior();

            if (!_paused)
            {
                float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
                Viewport viewport = _game.GraphicsDevice.Viewport;
                Rectangle view = new Rectangle(0, 0, viewport.Width, viewport.Height);

                _statusWave += dt;
                Random random = _game.Company.Generator?.seed;
                if (FightOver())
                    NoteSurrenders();
                for (int i = 0; i < _units.Count; i++)
                    _units[i].Think(dt, _units);
                for (int i = 0; i < _units.Count; i++)
                    _units[i].Advance(dt, view, random);
                SpawnContrails(view);
                AgeContrails(dt);

                if (random != null)
                {
                    for (int i = 0; i < _units.Count; i++)
                        _units[i].UpdateWeapons(dt, random);
                }
                ResolvePendingExplosions();
                ApplyPilotDeaths();
                TickExplosions(dt);
                if (FightOver())
                    NoteSurrenders();
                SettleWithdrawals();

                if (!_resultsPending && FightOver())
                {
                    if (PlayerSquadronWiped())
                        _game.Company.ActiveMission?.Fail();
                    else
                        RecruitCapturedPilots();
                    _resultsPending = true;
                    _resultsTimer = ResultsDelay;
                }
                if (_resultsPending)
                {
                    _resultsTimer -= dt;
                    if (_resultsTimer <= 0f)
                    {
                        _resultsReady = true;
                        _paused = true;
                    }
                }
            }

            _prevKeyboard = keyboard;
            _prevMouse = mouse;
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            _game.Stars.Draw(spriteBatch);
            if (_pixel == null || _ring == null || _shieldOval == null)
                return;

            Viewport viewport = _game.GraphicsDevice.Viewport;
            Rectangle view = new Rectangle(0, 0, viewport.Width, viewport.Height);

            DrawContrails(spriteBatch);
            for (int i = 0; i < _units.Count; i++)
                DrawShip(spriteBatch, _units[i]);

            for (int i = 0; i < _units.Count; i++)
            {
                List<WeaponTrace> traces = _units[i].Traces;
                for (int t = 0; t < traces.Count; t++)
                    DrawWeaponTrace(spriteBatch, traces[t]);
            }

            DrawDamageFloats(spriteBatch);
            DrawBehaviorCaptions(spriteBatch);
            DrawSurrenders(spriteBatch, view);
            DrawBursts(spriteBatch);

            for (int i = 0; i < _selected.Count; i++)
            {
                Combatant unit = _selected[i];
                if (!unit.InFight && !unit.Withdrawing && !unit.IsPlayer)
                    continue;
                DrawRect(spriteBatch, unit.Hitbox, Color.Yellow);
                DrawLabel(spriteBatch, unit);
            }

            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (view.Contains(unit.Position))
                    continue;
                DrawOffscreenMarker(spriteBatch, unit, view);
            }

            if (_dragging)
            {
                Rectangle box = FromPoints(_dragStart, Mouse.GetState().Position);
                spriteBatch.Draw(_pixel, box, Color.White * 0.12f);
                DrawRect(spriteBatch, box, Color.White);
            }

            Rectangle menuArea = MenuBounds();
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Game Menu", menuArea, _menuHot, false);

            string title = "COMBAT";
            Vector2 titleSize = _fonts[0].MeasureString(title);
            spriteBatch.DrawString(_fonts[0], title,
                new Vector2((viewport.Width - titleSize.X) / 2f, 24), Color.White);

            if (_paused && !_resultsReady)
            {
                string paused = "PAUSED";
                Vector2 pausedSize = _fonts[0].MeasureString(paused);
                spriteBatch.DrawString(_fonts[0], paused,
                    new Vector2((viewport.Width - pausedSize.X) / 2f, 64), Color.Orange);
            }

            spriteBatch.DrawString(_fonts[1],
                "Left-click select   |   Drag box-selects your squadron   |   Right-click move or intercept   |   B behavior   |   Space pause",
                new Vector2(40, viewport.Height - 28), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);

            DrawCompactSchematic(spriteBatch, viewport);

            if (_resultsReady)
                DrawResults(spriteBatch, viewport);

            DrawActionLog(spriteBatch, viewport);
            if (_resultsReady)
                DrawSalvageSchematic(spriteBatch, viewport);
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

            PlaceLine(neutrals, new Vector2(420, 100), new Vector2(viewport.Width - 220, 100), center);

            if (encounter.Deployment == CombatEncounter.DEPLOY_DEFEND)
                PlaceDefend(enemies, encounter.squadron, viewport, center);
            else if (encounter.Deployment == CombatEncounter.DEPLOY_INTERCEPT)
                PlaceIntercept(enemies, encounter.squadron, viewport);
            else
            {
                PlaceOpposition(enemies, viewport, center);
                PlacePlayerGrid(encounter.squadron, center);
            }

            int playerCount = encounter.squadron.Count;
            float allyY = 120 + ((playerCount + 2) / 3) * 48 + 36;
            PlaceLine(allies, new Vector2(88, allyY), new Vector2(88, allyY + Math.Max(0, allies.Count - 1) * 48), center);
        }

        void PlacePlayerGrid(List<PlayerUnit> squadron, Vector2 center)
        {
            if (squadron == null)
                return;
            for (int i = 0; i < squadron.Count; i++)
            {
                int column = i % 3;
                int row = i / 3;
                Vector2 position = new Vector2(88 + column * 48, 120 + row * 48);
                AddPlayer(squadron[i], position, HeadingToward(position, center));
            }
        }

        void PlaceDefend(List<NpcUnit> enemies, List<PlayerUnit> squadron, Viewport viewport, Vector2 center)
        {
            Random random = CompanyRandom();
            float radius = viewport.Height / 6f;
            if (squadron != null)
            {
                for (int i = 0; i < squadron.Count; i++)
                {
                    Vector2 position = RandomInCircle(random, center, radius);
                    float heading = UnitRandom(random) * MathF.PI * 2f;
                    AddPlayer(squadron[i], position, heading);
                }
            }
            for (int i = 0; i < enemies.Count; i++)
            {
                Vector2 position = RandomInMargin(random, viewport, 150f, 32f);
                AddUnit(Combatant.FromNpc(enemies[i], position, HeadingToward(position, center)));
            }
        }

        void PlaceIntercept(List<NpcUnit> enemies, List<PlayerUnit> squadron, Viewport viewport)
        {
            Random random = CompanyRandom();
            float radius = viewport.Height / 10f;
            Vector2 enemyCenter = RandomEdgeAnchor(random, viewport, radius);
            Vector2 playerCenter = PlayerEdgeAnchor(random, viewport, radius, enemyCenter);
            float enemyHeading = UnitRandom(random) * MathF.PI * 2f;
            for (int i = 0; i < enemies.Count; i++)
            {
                Vector2 position = RandomInCircle(random, enemyCenter, radius);
                AddUnit(Combatant.FromNpc(enemies[i], position, enemyHeading));
            }
            if (squadron == null)
                return;
            for (int i = 0; i < squadron.Count; i++)
            {
                Vector2 position = RandomInCircle(random, playerCenter, radius);
                AddPlayer(squadron[i], position, HeadingToward(position, enemyCenter));
            }
        }

        void AddPlayer(PlayerUnit unit, Vector2 position, float heading)
        {
            if (unit?.Pilot != null)
                _squadPilots.Add(unit.Pilot);
            AddUnit(Combatant.FromPlayer(unit, position, heading));
        }

        Random CompanyRandom()
        {
            if (_game.Company == null || _game.Company.Generator == null)
                return null;
            return _game.Company.Generator.seed;
        }

        static float UnitRandom(Random random)
        {
            return random != null ? (float)random.NextDouble() : 0.5f;
        }

        static Vector2 RandomInCircle(Random random, Vector2 center, float radius)
        {
            float angle = UnitRandom(random) * MathF.PI * 2f;
            float dist = radius * MathF.Sqrt(UnitRandom(random));
            return center + new Vector2(MathF.Cos(angle) * dist, MathF.Sin(angle) * dist);
        }

        static Vector2 RandomInMargin(Random random, Viewport viewport, float band, float inset)
        {
            float width = viewport.Width;
            float height = viewport.Height;
            float minX = inset;
            float maxX = MathF.Max(inset, width - inset);
            float minY = inset;
            float maxY = MathF.Max(inset, height - inset);
            for (int n = 0; n < 48; n++)
            {
                float x = minX + UnitRandom(random) * (maxX - minX);
                float y = minY + UnitRandom(random) * (maxY - minY);
                float fromEdge = MathF.Min(MathF.Min(x, width - x), MathF.Min(y, height - y));
                if (fromEdge <= band)
                    return new Vector2(x, y);
            }
            return new Vector2(maxX, height * 0.5f);
        }

        static float EdgeAnchorMargin(Viewport viewport, float radius)
        {
            float margin = radius + 32f;
            float limit = MathF.Min(viewport.Width, viewport.Height) * 0.5f;
            if (margin > limit)
                margin = limit;
            return margin;
        }

        static Vector2 RandomEdgeAnchor(Random random, Viewport viewport, float radius)
        {
            float margin = EdgeAnchorMargin(viewport, radius);
            float width = viewport.Width;
            float height = viewport.Height;
            int edge = random != null ? random.Next() % 4 : 0;
            float alongX = margin + UnitRandom(random) * MathF.Max(0f, width - margin * 2f);
            float alongY = margin + UnitRandom(random) * MathF.Max(0f, height - margin * 2f);
            switch (edge)
            {
                case 0: return new Vector2(alongX, margin);
                case 1: return new Vector2(alongX, height - margin);
                case 2: return new Vector2(margin, alongY);
                default: return new Vector2(width - margin, alongY);
            }
        }

        static Vector2 PlayerEdgeAnchor(Random random, Viewport viewport, float radius, Vector2 enemyCenter)
        {
            float minDist = viewport.Width / 3f;
            for (int n = 0; n < 32; n++)
            {
                Vector2 player = RandomEdgeAnchor(random, viewport, radius);
                if (Vector2.Distance(player, enemyCenter) >= minDist)
                    return player;
            }
            return OppositeEdgeAnchor(enemyCenter, viewport, radius);
        }

        static Vector2 OppositeEdgeAnchor(Vector2 enemy, Viewport viewport, float radius)
        {
            float margin = EdgeAnchorMargin(viewport, radius);
            float left = enemy.X;
            float right = viewport.Width - enemy.X;
            float top = enemy.Y;
            float bottom = viewport.Height - enemy.Y;
            if (top <= left && top <= right && top <= bottom)
                return new Vector2(Math.Clamp(enemy.X, margin, viewport.Width - margin), viewport.Height - margin);
            if (bottom <= left && bottom <= right)
                return new Vector2(Math.Clamp(enemy.X, margin, viewport.Width - margin), margin);
            if (left <= right)
                return new Vector2(viewport.Width - margin, Math.Clamp(enemy.Y, margin, viewport.Height - margin));
            return new Vector2(margin, Math.Clamp(enemy.Y, margin, viewport.Height - margin));
        }

        void PlaceOpposition(List<NpcUnit> enemies, Viewport viewport, Vector2 center)
        {
            if (enemies.Count == 0)
                return;

            // The triangle runs from the right-edge midpoint to the bottom-edge midpoint
            // to the bottom-left corner. The vertices sit one ship-length in so a chevron
            // on the boundary stays on screen. Each ship faces the center.
            const float margin = 32f;
            Vector2 right = new Vector2(viewport.Width - margin, viewport.Height * 0.5f);
            Vector2 bottom = new Vector2(viewport.Width * 0.5f, viewport.Height - margin);
            Vector2 corner = new Vector2(margin, viewport.Height - margin);
            Random random = _game.Company.Generator != null ? _game.Company.Generator.seed : null;

            for (int i = 0; i < enemies.Count; i++)
            {
                Vector2 position = RandomInTriangle(random, right, bottom, corner);
                AddUnit(Combatant.FromNpc(enemies[i], position, HeadingToward(position, center)));
            }
        }

        static Vector2 RandomInTriangle(Random random, Vector2 a, Vector2 b, Vector2 c)
        {
            float u = random != null ? (float)random.NextDouble() : 0.33f;
            float v = random != null ? (float)random.NextDouble() : 0.33f;
            if (u + v > 1f)
            {
                u = 1f - u;
                v = 1f - v;
            }
            return a + (b - a) * u + (c - a) * v;
        }

        void PlaceLine(List<NpcUnit> units, Vector2 from, Vector2 to, Vector2 center)
        {
            for (int i = 0; i < units.Count; i++)
            {
                float t = units.Count == 1 ? 0.5f : i / (float)(units.Count - 1);
                Vector2 position = Vector2.Lerp(from, to, t);
                AddUnit(Combatant.FromNpc(units[i], position, HeadingToward(position, center)));
            }
        }

        void UpdateSelection(MouseState mouse, Rectangle menu, bool blocked)
        {
            bool leftDown = mouse.LeftButton == ButtonState.Pressed;
            bool leftPressed = leftDown && _prevMouse.LeftButton == ButtonState.Released;
            bool leftReleased = mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;

            if (leftPressed && !menu.Contains(mouse.Position) && !blocked)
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
            else if (!menu.Contains(mouse.Position) && !blocked)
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
                if ((!unit.CanBeShot && !unit.IsPlayer) || !unit.Hitbox.Contains(cursor))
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
                if (unit.IsPlayer && unit.Hitbox.Intersects(box))
                    _selected.Add(unit);
            }
        }

        void CycleSelectedBehavior()
        {
            if (_selected.Count != 1)
                return;
            Combatant unit = _selected[0];
            if (!unit.IsPlayer || unit.Pilot == null)
                return;
            unit.Behavior = unit.Pilot.NextBehavior(unit.Behavior);
            unit.ShowBehaviorCaption();
        }

        void DrawBehaviorCaptions(SpriteBatch spriteBatch)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit.BehaviorCaptionTimer <= 0f || string.IsNullOrEmpty(unit.BehaviorCaption))
                    continue;
                float alpha = unit.BehaviorCaptionTimer / 0.4f;
                if (alpha > 1f)
                    alpha = 1f;
                if (alpha < 0f)
                    alpha = 0f;
                Vector2 size = _fonts[0].MeasureString(unit.BehaviorCaption);
                Vector2 position = new Vector2(unit.Position.X - size.X * 0.5f, unit.Position.Y - 72f);
                spriteBatch.DrawString(_fonts[0], unit.BehaviorCaption, position, Color.Gold * alpha);
            }
        }

        void UpdateOrders(MouseState mouse, Rectangle menu, bool blocked)
        {
            bool rightPressed = mouse.RightButton == ButtonState.Pressed
                && _prevMouse.RightButton == ButtonState.Released;
            if (!rightPressed || menu.Contains(mouse.Position) || blocked)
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
                    squadron[i].IssueAttack(hostile, true);
                return;
            }

            Vector2 destination = mouse.Position.ToVector2();
            for (int i = 0; i < squadron.Count; i++)
                squadron[i].IssueMove(destination + FormationOffset(i, squadron.Count), true);
        }

        void AddUnit(Combatant unit)
        {
            unit.AttachLog(_log);
            _units.Add(unit);
        }

        Combatant HitHostile(Point cursor)
        {
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                Combatant unit = _units[i];
                if (!unit.CanBeShot || unit.Allegiance != NpcPilot.ALLEGIANCE_HOSTILE)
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

        bool PlayerSquadronWiped()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit.IsPlayer && unit.InFight)
                    return false;
            }
            return true;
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
            AwardCombatExperience();
            _log.Clear();
            _game.Company.ActiveEncounter = null;
            _game.ChangeScreen(new OperationsScreen(_game, _fonts));
        }

        // 20 XP per tier of hostiles put out of the fight, for each pilot from this battle who lived.
        void AwardCombatExperience()
        {
            CompanyRecord company = _game.Company;
            if (company?.Pilots == null)
                return;

            int tiers = _explodedHostileTiers;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit.Allegiance != NpcPilot.ALLEGIANCE_HOSTILE || unit.InFight)
                    continue;
                tiers += ShipTier(unit);
            }

            int xp = 20 * tiers;
            Random random = company.Generator?.seed;
            for (int i = 0; i < _squadPilots.Count; i++)
            {
                Pilot pilot = _squadPilots[i];
                if (pilot == null || !company.Pilots.Contains(pilot))
                    continue;
                if (xp > 0)
                    pilot.Experience += xp;
                if (pilot.TryUnlockAdvanced(random))
                    ShowUnlockedBehavior(pilot);
            }
        }

        void ShowUnlockedBehavior(Pilot pilot)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit.Pilot != pilot)
                    continue;
                unit.Behavior = pilot.DefaultBehavior;
                unit.ShowBehaviorCaption();
                return;
            }
        }

        static int ShipTier(Combatant unit)
        {
            if (unit?.Vessel == null || unit.Vessel.Tier < 0)
                return 0;
            return unit.Vessel.Tier;
        }

        void AgeContrails(float dt)
        {
            if (dt < 0f)
                dt = 0f;
            for (int i = _contrails.Count - 1; i >= 0; i--)
            {
                ContrailBit bit = _contrails[i];
                bit.Age += dt;
                if (bit.Age >= ContrailLife)
                    _contrails.RemoveAt(i);
                else
                    _contrails[i] = bit;
            }
        }

        void SpawnContrails(Rectangle view)
        {
            if (_trailTip.Count > 0)
            {
                List<Combatant> stale = null;
                foreach (Combatant ship in _trailTip.Keys)
                {
                    if (!_units.Contains(ship))
                    {
                        stale ??= new List<Combatant>();
                        stale.Add(ship);
                    }
                }
                if (stale != null)
                {
                    for (int i = 0; i < stale.Count; i++)
                        _trailTip.Remove(stale[i]);
                }
            }

            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                bool emit = unit.Speed > 0f && view.Contains(unit.Position);
                if (!emit)
                {
                    _trailTip.Remove(unit);
                    continue;
                }

                Point origin = ContrailOrigin(unit.Position);
                if (!_trailTip.TryGetValue(unit, out Point tip))
                {
                    AddContrail(origin, AllegianceColor(unit));
                    _trailTip[unit] = origin;
                    continue;
                }

                Color color = AllegianceColor(unit);
                while (TryContrailStep(tip, origin, out Point next))
                {
                    tip = next;
                    AddContrail(tip, color);
                }
                _trailTip[unit] = tip;
            }
        }

        static bool TryContrailStep(Point from, Point target, out Point next)
        {
            int dx = target.X - from.X;
            int dy = target.Y - from.Y;
            int sx = Math.Sign(dx);
            int sy = Math.Sign(dy);
            int adx = Math.Abs(dx);
            int ady = Math.Abs(dy);
            int stepX = 0;
            int stepY = 0;
            if (adx >= ady)
            {
                if (adx >= 1 && ady >= 1)
                {
                    stepX = sx;
                    stepY = sy;
                }
                else if (adx >= 2)
                    stepX = 2 * sx;
                else
                {
                    next = from;
                    return false;
                }
            }
            else if (adx >= 1 && ady >= 1)
            {
                stepX = sx;
                stepY = sy;
            }
            else if (ady >= 2)
                stepY = 2 * sy;
            else
            {
                next = from;
                return false;
            }

            next = new Point(from.X + stepX, from.Y + stepY);
            return true;
        }

        static Point ContrailOrigin(Vector2 position)
        {
            return new Point((int)MathF.Round(position.X) - 1, (int)MathF.Round(position.Y) - 1);
        }

        void AddContrail(Point origin, Color color)
        {
            _contrails.Add(new ContrailBit { X = origin.X, Y = origin.Y, Color = color, Age = 0f });
        }

        void DrawContrails(SpriteBatch spriteBatch)
        {
            for (int i = 0; i < _contrails.Count; i++)
            {
                ContrailBit bit = _contrails[i];
                float alpha = 0.6f * (1f - bit.Age / ContrailLife);
                if (alpha <= 0f)
                    continue;
                spriteBatch.Draw(_pixel, new Rectangle(bit.X, bit.Y, 2, 2), bit.Color * alpha);
            }
        }

        static Color AllegianceColor(Combatant unit)
        {
            if (unit.IsPlayer)
                return Color.White;
            if (unit.Allegiance == NpcPilot.ALLEGIANCE_ALLIED)
                return Color.LimeGreen;
            if (unit.Allegiance == NpcPilot.ALLEGIANCE_NEUTRAL)
                return Color.CornflowerBlue;
            return Color.Red;
        }

        void DrawShip(SpriteBatch spriteBatch, Combatant unit)
        {
            Color body = unit.HitFlash > 0f ? Color.Yellow : ColorFor(unit);
            float rotation = unit.Heading + MathHelper.PiOver2;
            string sprite = unit.Vessel == null ? "" : unit.Vessel.Sprite;
            ShipSprites.DrawRotated(spriteBatch, _game.Content, sprite, unit.Position, rotation, ShipSprites.IconSize, body);
            if (unit.CurrentShielding() > 0)
                DrawShieldOval(spriteBatch, unit.Position, rotation);
            if (unit.IonStackCount() > 0)
                DrawIonOutline(spriteBatch, unit.Position);
            if (unit.MarkRemaining > 0f)
                DrawCrosshair(spriteBatch, unit.Position);
        }

        void DrawShieldOval(SpriteBatch spriteBatch, Vector2 position, float rotation)
        {
            spriteBatch.Draw(_shieldOval, position, null, new Color(186, 220, 255, 26), rotation,
                new Vector2(_shieldOval.Width * 0.5f, _shieldOval.Height * 0.5f), 1f, SpriteEffects.None, 0f);
        }

        void DrawCrosshair(SpriteBatch spriteBatch, Vector2 position)
        {
            spriteBatch.Draw(_ring, position, null, Color.Red, 0f,
                new Vector2(_ring.Width * 0.5f, _ring.Height * 0.5f), 1.15f, SpriteEffects.None, 0f);
            DrawLine(spriteBatch, position + new Vector2(-16f, 0f), position + new Vector2(16f, 0f), Color.Red);
            DrawLine(spriteBatch, position + new Vector2(0f, -16f), position + new Vector2(0f, 16f), Color.Red);
        }

        void DrawIonOutline(SpriteBatch spriteBatch, Vector2 position)
        {
            const int steps = 28;
            const float radius = 22f;
            const float amplitude = 3.5f;
            for (int i = 0; i < steps; i++)
            {
                float a0 = i * MathF.PI * 2f / steps;
                float a1 = (i + 1) * MathF.PI * 2f / steps;
                float r0 = radius + MathF.Sin(a0 * 4f + _statusWave * 5f) * amplitude;
                float r1 = radius + MathF.Sin(a1 * 4f + _statusWave * 5f) * amplitude;
                Vector2 from = position + new Vector2(MathF.Cos(a0) * r0, MathF.Sin(a0) * r0);
                Vector2 to = position + new Vector2(MathF.Cos(a1) * r1, MathF.Sin(a1) * r1);
                DrawLine(spriteBatch, from, to, Color.DeepSkyBlue);
            }
        }

        void DrawDamageFloats(SpriteBatch spriteBatch)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                List<DamageFloat> floats = _units[i].DamageFloats;
                for (int n = 0; n < floats.Count; n++)
                {
                    DamageFloat floater = floats[n];
                    float alpha = floater.Remaining / DamageFloat.Lifetime;
                    if (alpha < 0f)
                        alpha = 0f;
                    else if (alpha > 1f)
                        alpha = 1f;
                    Vector2 size = _fonts[1].MeasureString(floater.Text);
                    Vector2 origin = new Vector2(floater.Position.X - size.X * 0.5f, floater.Position.Y - size.Y);
                    spriteBatch.DrawString(_fonts[1], floater.Text, origin, Color.Yellow * alpha);
                }
            }
        }

        void ResolvePendingExplosions()
        {
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                Combatant unit = _units[i];
                Combatant.ExplosionRequest request = unit.PendingExplosion;
                if (request == Combatant.ExplosionRequest.None)
                    continue;
                unit.PendingExplosion = Combatant.ExplosionRequest.None;
                if (request == Combatant.ExplosionRequest.Ship)
                {
                    Explode(unit);
                    continue;
                }
                _bursts.Add(new ExplosionBurst
                {
                    Position = unit.Position,
                    Remaining = ExplosionBurst.Lifetime,
                    Scale = ExplosionBurst.ComponentScale
                });
            }
        }

        void ApplyPilotDeaths()
        {
            CompanyRecord company = _game.Company;
            if (company == null)
                return;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (!unit.ConsumePilotKilled())
                    continue;
                // Off the mission for every later fight. The hull stays in the hangar.
                RemoveDeployedShip(company, unit.Vessel);
                if (unit.Pilot == null)
                    continue;
                company.Pilots?.Remove(unit.Pilot);
                company.DeployedPilots?.Remove(unit.Pilot);
            }
        }

        void TickExplosions(float dt)
        {
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                _bursts[i].Remaining -= dt;
                if (_bursts[i].Remaining <= 0f)
                    _bursts.RemoveAt(i);
            }
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                Combatant unit = _units[i];
                if (!unit.TickEngineExplosion(dt))
                    continue;
                Explode(unit);
            }
        }

        void Explode(Combatant unit)
        {
            _bursts.Add(new ExplosionBurst
            {
                Position = unit.Position,
                Remaining = ExplosionBurst.Lifetime
            });
            if (unit.IsPlayer)
            {
                _explodedPlayers++;
                DestroyPlayerShip(unit);
            }
            else if (unit.Allegiance == NpcPilot.ALLEGIANCE_HOSTILE)
            {
                _explodedHostiles++;
                _explodedHostileTiers += ShipTier(unit);
                ResolveHostileExplosionPilot(unit);
            }
            CancelAttacksOn(unit, true);
            _selected.Remove(unit);
            _units.Remove(unit);
        }

        void NoteSurrenders()
        {
            NoteSide(0);
            NoteSide(1);
            NoteSide(2);
            NoteSide(3);
        }

        bool OnSide(Combatant unit, int side)
        {
            if (unit == null)
                return false;
            if (side == 0)
                return unit.IsPlayer;
            if (side == 1)
                return !unit.IsPlayer && unit.Allegiance == NpcPilot.ALLEGIANCE_HOSTILE;
            if (side == 2)
                return !unit.IsPlayer && unit.Allegiance == NpcPilot.ALLEGIANCE_ALLIED;
            return !unit.IsPlayer && unit.Allegiance == NpcPilot.ALLEGIANCE_NEUTRAL;
        }

        // Runners surrender when nobody on their side is still fighting. Coasting wrecks stay wrecks.
        void NoteSide(int side)
        {
            int runners = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (!OnSide(unit, side))
                    continue;
                if (unit.InFight)
                    return;
                if (unit.Withdrawing || unit.Surrendered)
                    runners++;
            }
            if (runners == 0)
                return;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (!OnSide(unit, side) || !unit.Withdrawing || !unit.Surrender())
                    continue;
                CancelAttacksOn(unit);
                if (unit.IsPlayer)
                    LoseSurrenderedPlayer(unit);
                else if (unit.Allegiance == NpcPilot.ALLEGIANCE_HOSTILE)
                    unit.MarkCaptured();
            }
        }

        // Same 50% as a player hull loss. EJECT saves the pilot. A dead pilot is not a recruit.
        void ResolveHostileExplosionPilot(Combatant unit)
        {
            if (unit == null)
                return;
            if (unit.Vessel != null && unit.Vessel.HasEffectTag("EJECT"))
                return;
            CompanyRecord company = _game.Company;
            Random random = company?.Generator?.seed;
            int roll = random == null ? 1 : (random.Next() % 100) + 1;
            if (roll <= 50)
                unit.PilotDied = true;
        }

        void RecruitCapturedPilots()
        {
            CompanyRecord company = _game.Company;
            Mission mission = company?.ActiveMission;
            if (mission?.Reward == null)
                return;
            Random random = company.Generator?.seed;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit == null || !unit.Captured || unit.PilotDied)
                    continue;
                if (unit.Allegiance != NpcPilot.ALLEGIANCE_HOSTILE)
                    continue;
                int roll = random == null ? 1 : (random.Next() % 100) + 1;
                if (roll > 50)
                    continue;
                string first = unit.Npc != null ? unit.Npc.FirstName : "";
                string last = unit.Npc != null ? unit.Npc.LastName : "";
                mission.Reward.Add(Pilot.FromCapturedEnemy(unit.Callsign, first, last, unit.Behavior));
            }
        }

        void LoseSurrenderedPlayer(Combatant unit)
        {
            CompanyRecord company = _game.Company;
            if (company == null || unit == null)
                return;
            Ship ship = unit.Vessel;
            RemoveDeployedShip(company, ship);
            if (ship != null && company.Ships != null)
                company.Ships.Remove(ship);
            Pilot pilot = unit.Pilot;
            if (pilot == null || unit.PilotDied)
                return;
            unit.MarkCaptured();
            company.Pilots?.Remove(pilot);
            company.DeployedPilots?.Remove(pilot);
        }

        void DestroyPlayerShip(Combatant unit)
        {
            CompanyRecord company = _game.Company;
            Ship ship = unit.Vessel;
            Pilot pilot = unit.Pilot;
            if (company == null)
                return;
            RemoveDeployedShip(company, ship);
            if (ship != null && company.Ships != null)
                company.Ships.Remove(ship);
            if (pilot == null)
                return;
            bool eject = ship != null && ship.HasEffectTag("EJECT");
            if (eject)
                return;
            Random random = company.Generator?.seed;
            int roll = random == null ? 1 : (random.Next() % 100) + 1;
            if (roll <= 50)
                company.Pilots?.Remove(pilot);
        }

        void SettleWithdrawals()
        {
            CompanyRecord company = _game.Company;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (!unit.ConsumeWithdrawStart())
                    continue;
                CancelAttacksOn(unit);
                if (unit.IsPlayer)
                    RemoveDeployedShip(company, unit.Vessel);
            }
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                Combatant unit = _units[i];
                if (!unit.WithdrawEscaped)
                    continue;
                if (unit.IsPlayer)
                    _explodedPlayers++;
                else if (unit.Allegiance == NpcPilot.ALLEGIANCE_HOSTILE)
                {
                    _explodedHostiles++;
                    _explodedHostileTiers += ShipTier(unit);
                }
                CancelAttacksOn(unit);
                _selected.Remove(unit);
                _units.RemoveAt(i);
            }
        }

        void CancelAttacksOn(Combatant target, bool movePlayersToLastActive = false)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit.AttackTarget != target)
                    continue;
                bool attacking = unit.Order == Combatant.OrderKind.Attack;
                unit.AttackTarget = null;
                if (attacking && movePlayersToLastActive && unit.IsPlayer)
                    unit.IssueMove(target.LastActivePosition);
                else if (attacking)
                {
                    unit.Order = Combatant.OrderKind.None;
                    unit.Orbiting = false;
                }
            }
        }

        static void RemoveDeployedShip(CompanyRecord company, Ship ship)
        {
            if (company?.DeployedShips == null || ship == null)
                return;
            int index = company.DeployedShips.IndexOf(ship);
            if (index < 0)
                return;
            company.DeployedShips.RemoveAt(index);
            if (company.DeployedPilots != null && index < company.DeployedPilots.Count)
                company.DeployedPilots.RemoveAt(index);
        }

        void DrawBursts(SpriteBatch spriteBatch)
        {
            Vector2 origin = new Vector2(_ring.Width * 0.5f, _ring.Height * 0.5f);
            for (int i = 0; i < _bursts.Count; i++)
            {
                ExplosionBurst burst = _bursts[i];
                float t = 1f - burst.Remaining / ExplosionBurst.Lifetime;
                if (t < 0f)
                    t = 0f;
                else if (t > 1f)
                    t = 1f;
                float alpha = 1f - t;
                float burstScale = burst.Scale > 0f ? burst.Scale : 1f;
                float scale = (1.4f + t * 5f) * burstScale;
                spriteBatch.Draw(_ring, burst.Position, null, Color.Yellow * alpha, 0f, origin, scale, SpriteEffects.None, 0f);
                spriteBatch.Draw(_ring, burst.Position, null, Color.White * alpha, 0f, origin, scale * 0.45f, SpriteEffects.None, 0f);
            }
        }

        void DrawResults(SpriteBatch spriteBatch, Viewport viewport)
        {
            Rectangle panel = ResultsPanel(viewport);
            BuildSalvage(panel);
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.45f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.94f);
            DrawRect(spriteBatch, panel, Color.LightGray);

            int playerDisabled = _explodedPlayers;
            int enemyDisabled = _explodedHostiles;
            bool victory = false;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit.IsPlayer)
                {
                    if (unit.InFight)
                        victory = true;
                    else
                        playerDisabled++;
                }
                else if (unit.Allegiance == NpcPilot.ALLEGIANCE_HOSTILE && !unit.InFight)
                {
                    enemyDisabled++;
                }
            }

            string verdict = victory ? "VICTORY" : "DEFEAT";
            Color verdictColor = victory ? Color.LimeGreen : Color.OrangeRed;
            float y = panel.Y + 28f;
            y = DrawCentered(spriteBatch, _fonts[0], "BATTLE RESULTS", y, Color.White);
            y += 12f;
            y = DrawCentered(spriteBatch, _fonts[0], verdict, y, verdictColor);
            y += 20f;
            y = DrawCentered(spriteBatch, _fonts[1], "Your ships disabled: " + playerDisabled, y, Color.White);
            y += 6f;
            y = DrawCentered(spriteBatch, _fonts[1], "Enemy ships disabled: " + enemyDisabled, y, Color.White);
            y += 22f;
            spriteBatch.DrawString(_fonts[1], "Salvage one wreck", new Vector2(panel.X + 40f, y), Color.CornflowerBlue);

            for (int i = 0; i < _salvage.Count; i++)
            {
                SalvageRow row = _salvage[i];
                bool selected = i == _salvageIndex && row.Affordable;
                bool keyed = _salvageFocus && _resultKeys && selected;
                bool hot = i == _salvageHover && row.Affordable;
                Color color = !row.Affordable ? Color.DarkGray : (selected || hot) ? Color.Yellow : Color.White;
                string prefix = keyed ? "> " : "  ";
                float textH = _fonts[1].MeasureString("Ay").Y;
                float textY = row.Bounds.Y + (row.Bounds.Height - textH) * 0.5f;
                if (row.Unit?.Vessel == null)
                {
                    spriteBatch.DrawString(_fonts[1], prefix + row.Text, new Vector2(row.Bounds.X, textY), color);
                }
                else
                {
                    Vector2 prefixSize = _fonts[1].MeasureString(prefix);
                    spriteBatch.DrawString(_fonts[1], prefix, new Vector2(row.Bounds.X, textY), color);
                    float iconX = row.Bounds.X + prefixSize.X;
                    ShipSprites.DrawIcon(spriteBatch, _game.Content, row.Unit.Vessel.Sprite, new Vector2(iconX, row.Bounds.Y));
                    spriteBatch.DrawString(_fonts[1], row.Text, new Vector2(iconX + ShipSprites.IconSize + 6f, textY), color);
                }
            }

            Rectangle button = ContinueBounds();
            UiChrome.Draw(spriteBatch, _pixel, _fonts[0], "CONTINUE", button, _continueHot,
                !_salvageFocus && _resultKeys);
            const string hint = "Tab or Enter selects Continue | Enter confirms | Esc commits";
            Vector2 hintSize = _fonts[1].MeasureString(hint);
            spriteBatch.DrawString(_fonts[1], hint,
                new Vector2(panel.X + (panel.Width - hintSize.X) * 0.5f, button.Bottom + 6f), Color.Gray);
        }

        void BuildSalvage(Rectangle panel)
        {
            _salvage.Clear();
            int credits = _game.Company != null ? _game.Company.Credits : 0;
            float y = SalvageTop(panel);
            int pitch = SalvagePitch();
            AddSalvageRow(null, "NONE", 0, true, panel, y);
            y += pitch;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit.Allegiance != NpcPilot.ALLEGIANCE_HOSTILE || unit.Vessel == null)
                    continue;
                Ship ship = unit.Vessel;
                int tier = ship.Tier < 0 ? 0 : ship.Tier;
                int cost = 2000 * tier * tier;
                string name = string.IsNullOrEmpty(ship.Name) ? ship.Identifier : ship.Name;
                if (!string.IsNullOrEmpty(ship.Identifier))
                    name += "  " + ship.Identifier;
                string text = name + "   " + cost + " cr";
                bool affordable = credits >= cost;
                if (!affordable)
                    text += "  (short)";
                AddSalvageRow(unit, text, cost, affordable, panel, y);
                y += pitch;
            }
            if (_salvageIndex < 0 || _salvageIndex >= _salvage.Count || !_salvage[_salvageIndex].Affordable)
                _salvageIndex = 0;
        }

        void AddSalvageRow(Combatant unit, string text, int cost, bool affordable, Rectangle panel, float y)
        {
            float x = panel.X + 40f;
            int icon = unit?.Vessel != null ? ShipSprites.IconSize + 6 : 0;
            Vector2 size = _fonts[1].MeasureString("> " + text);
            int height = (int)Math.Ceiling(size.Y);
            if (icon > 0 && height < ShipSprites.IconSize)
                height = ShipSprites.IconSize;
            _salvage.Add(new SalvageRow
            {
                Unit = unit,
                Text = text,
                Cost = cost,
                Affordable = affordable,
                Bounds = new Rectangle((int)x, (int)y, (int)Math.Ceiling(size.X) + icon, height)
            });
        }

        void StepSalvage(int direction)
        {
            if (_salvage.Count == 0)
                return;
            int index = _salvageIndex;
            for (int n = 0; n < _salvage.Count; n++)
            {
                index += direction;
                if (index < 0)
                    index = _salvage.Count - 1;
                else if (index >= _salvage.Count)
                    index = 0;
                if (_salvage[index].Affordable)
                {
                    _salvageIndex = index;
                    return;
                }
            }
        }

        void CommitSalvage()
        {
            if (_salvageIndex <= 0 || _salvageIndex >= _salvage.Count)
                return;
            SalvageRow row = _salvage[_salvageIndex];
            if (!row.Affordable || row.Unit?.Vessel == null)
                return;
            CompanyRecord company = _game.Company;
            if (company == null || company.Credits < row.Cost)
                return;
            company.Credits -= row.Cost;
            if (company.Ships == null)
                company.Ships = new List<Ship>();
            company.Ships.Add(row.Unit.Vessel);
            DatasphereLibrary.Observe(row.Unit.Vessel);
        }

        float SalvageTop(Rectangle panel)
        {
            float y = panel.Y + 28f;
            y += _fonts[0].MeasureString("BATTLE RESULTS").Y + 12f;
            y += _fonts[0].MeasureString("VICTORY").Y + 20f;
            y += _fonts[1].MeasureString("Your ships disabled: 0").Y + 6f;
            y += _fonts[1].MeasureString("Enemy ships disabled: 0").Y + 22f;
            y += _fonts[1].MeasureString("Salvage one wreck").Y + 8f;
            return y;
        }

        int SalvagePitch()
        {
            int text = (int)Math.Ceiling(_fonts[1].MeasureString("NONE").Y) + 8;
            return text < 40 ? 40 : text;
        }

        int SalvageRowCount()
        {
            int rows = 1;
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].Allegiance == NpcPilot.ALLEGIANCE_HOSTILE && _units[i].Vessel != null)
                    rows++;
            }
            return rows;
        }

        static float DrawCentered(SpriteBatch spriteBatch, SpriteFont font, string text, float y, Color color)
        {
            Vector2 size = font.MeasureString(text);
            Viewport viewport = spriteBatch.GraphicsDevice.Viewport;
            spriteBatch.DrawString(font, text, new Vector2((viewport.Width - size.X) * 0.5f, y), color);
            return y + size.Y;
        }

        Rectangle ResultsPanel(Viewport viewport)
        {
            const int width = 680;
            int height = (int)(SalvageTop(new Rectangle(0, 0, width, 0)) + SalvagePitch() * SalvageRowCount() + 150f);
            if (height < 460)
                height = 460;
            if (height > viewport.Height - 48)
                height = viewport.Height - 48;
            return new Rectangle(
                (viewport.Width - width) / 2,
                (viewport.Height - height) / 2,
                width,
                height);
        }

        Rectangle ContinueBounds()
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            Rectangle panel = ResultsPanel(viewport);
            Rectangle box = UiChrome.Measure(_fonts[0], "CONTINUE", 0, 0);
            int x = panel.X + (panel.Width - box.Width) / 2;
            int y = panel.Bottom - 16 - box.Height;
            return new Rectangle(x, y, box.Width, box.Height);
        }

        void DrawSurrenders(SpriteBatch spriteBatch, Rectangle view)
        {
            if (_fonts == null || _fonts.Length < 1 || _fonts[0] == null)
                return;
            for (int i = 0; i < _units.Count; i++)
            {
                Combatant unit = _units[i];
                if (unit == null || !unit.Surrendered || !view.Contains(unit.Position))
                    continue;
                string text = "Surrendered!";
                Vector2 size = _fonts[0].MeasureString(text);
                Vector2 position = new Vector2(unit.Position.X - size.X * 0.5f, unit.Position.Y - 72f);
                spriteBatch.DrawString(_fonts[0], text, position, Color.Yellow);
            }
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

        void DrawWeaponTrace(SpriteBatch spriteBatch, WeaponTrace trace)
        {
            ShipWeapon weapon = trace.Weapon;
            string kind = WeaponKind(weapon);
            int damage = weapon != null && weapon.Damage > 0 ? weapon.Damage : 0;
            if (string.Equals(kind, "Beam", StringComparison.OrdinalIgnoreCase))
                DrawLine(spriteBatch, trace.From, trace.To, LaserColor(damage));
            else if (string.Equals(kind, "Kinetic", StringComparison.OrdinalIgnoreCase))
                DrawDashedLine(spriteBatch, trace.From, trace.To, Color.White, Math.Max(2f, damage * 2f), 4f);
            else if (string.Equals(kind, "Plasma", StringComparison.OrdinalIgnoreCase))
                DrawPlasmaBolt(spriteBatch, trace.From, trace.To, damage);
            else
                DrawLine(spriteBatch, trace.From, trace.To, Color.Yellow);
        }

        static string WeaponKind(ShipWeapon weapon)
        {
            if (weapon == null)
                return "";
            if (weapon.WeaponType != null && !string.IsNullOrEmpty(weapon.WeaponType.Name))
                return weapon.WeaponType.Name;
            return weapon.TypeStr ?? "";
        }

        static Color LaserColor(int damage)
        {
            if (damage <= 2)
                return Color.Red;
            if (damage <= 5)
                return Color.Lime;
            return Color.Blue;
        }

        void DrawDashedLine(SpriteBatch spriteBatch, Vector2 from, Vector2 to, Color color, float dash, float gap)
        {
            Vector2 delta = to - from;
            float length = delta.Length();
            if (length < 1f || dash < 1f)
                return;
            Vector2 forward = delta / length;
            float period = dash + (gap > 0f ? gap : 0f);
            float distance = 0f;
            while (distance < length)
            {
                float end = distance + dash;
                if (end > length)
                    end = length;
                DrawLine(spriteBatch, from + forward * distance, from + forward * end, color);
                distance += period;
            }
        }

        void DrawPlasmaBolt(SpriteBatch spriteBatch, Vector2 from, Vector2 to, int damage)
        {
            Vector2 delta = to - from;
            float length = delta.Length();
            if (length < 1f)
                return;
            Vector2 forward = delta / length;
            // Screen Y points down, so this perpendicular is the shooter's left.
            Vector2 left = new Vector2(forward.Y, -forward.X);
            float amplitude = damage * 2f;
            const float halfWave = 10f;
            float distance = 0f;
            float zig = PlasmaZig(0f, amplitude, halfWave);
            while (distance < length)
            {
                float next = NextPlasmaSample(distance, length, halfWave);
                float nextZig = PlasmaZig(next, amplitude, halfWave);
                Vector2 start = from + forward * distance;
                Vector2 end = from + forward * next;
                DrawLine(spriteBatch, start + left * (1f + zig), end + left * (1f + nextZig), Color.Cyan, 1f);
                DrawLine(spriteBatch, start + left * (-1f + zig), end + left * (-1f + nextZig), new Color(210, 70, 255), 1f);
                distance = next;
                zig = nextZig;
            }
        }

        static float PlasmaZig(float distance, float amplitude, float halfWave)
        {
            float wave = halfWave * 2f;
            float phase = distance % wave;
            if (phase < 0f)
                phase += wave;
            if (phase < halfWave)
                return amplitude * (1f - 2f * phase / halfWave);
            return amplitude * (-1f + 2f * (phase - halfWave) / halfWave);
        }

        static float NextPlasmaSample(float distance, float length, float halfWave)
        {
            float wave = halfWave * 2f;
            float phase = distance % wave;
            if (phase < 0f)
                phase += wave;
            float remain = phase < halfWave - 0.01f ? halfWave - phase : wave - phase;
            if (remain < 0.5f)
                remain = halfWave;
            float next = distance + remain;
            if (next > length || next <= distance)
                next = length;
            return next;
        }

        void DrawLine(SpriteBatch spriteBatch, Vector2 from, Vector2 to, Color color, float thickness = 2f)
        {
            Vector2 delta = to - from;
            float length = delta.Length();
            if (length < 1f || thickness < 1f)
                return;
            float angle = MathF.Atan2(delta.Y, delta.X);
            spriteBatch.Draw(_pixel, from, null, color, angle, new Vector2(0f, 0.5f),
                new Vector2(length, thickness), SpriteEffects.None, 0f);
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
            return UiChrome.Measure(_fonts[1], "Game Menu", 40, 25);
        }

        void SampleHud(MouseState mouse, Viewport viewport, bool results)
        {
            if (!UiInput.Moved(mouse, _prevMouse))
                return;
            _menuHot = !results && MenuBounds().Contains(mouse.Position);
            _logHot = LogFontReady() && ActionLogButtonBounds(viewport).Contains(mouse.Position);
            if (!results)
            {
                if (_menuHot || _logHot)
                    _keysOwn = false;
                return;
            }

            _continueHot = ContinueBounds().Contains(mouse.Position);
            _salvageHover = -1;
            if (!_continueHot)
            {
                for (int i = 0; i < _salvage.Count; i++)
                {
                    if (_salvage[i].Bounds.Contains(mouse.Position))
                    {
                        _salvageHover = i;
                        break;
                    }
                }
            }
            if (_continueHot || _salvageHover >= 0 || _logHot)
                _resultKeys = false;
        }

        void ClaimResultKeys()
        {
            _resultKeys = true;
            _salvageHover = -1;
            _continueHot = false;
            _logHot = false;
        }

        static string FiringArcLabel(int steps)
        {
            int percent = steps * 10;
            if (percent > 0)
                return "+" + percent + "%";
            return percent + "%";
        }

        static Color ColorFor(Combatant unit)
        {
            if (unit.Withdrawing)
            {
                bool blue = ((int)(unit.WithdrawBlink / 0.25f)) % 2 == 1;
                return blue ? Color.CornflowerBlue : Color.Gray;
            }
            if (!unit.InFight)
                return Color.Gray;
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

        bool TryCompactLayout(Viewport viewport, List<(string Text, Color Color)> lines, out Rectangle panel, out Combatant unit, out int side, out int schematicTop)
        {
            panel = Rectangle.Empty;
            unit = null;
            side = 0;
            schematicTop = 0;
            if (!_paused || _resultsReady || _selected.Count != 1)
            {
                lines?.Clear();
                return false;
            }
            unit = _selected[0];
            if (!MeasureCompactPanel(unit, viewport, lines, out int panelW, out int panelH, out side, out int header))
            {
                unit = null;
                side = 0;
                return false;
            }
            int y = viewport.Height - 40 - panelH;
            if (y < 8)
                y = 8;
            Rectangle right = new Rectangle(viewport.Width - 12 - panelW, y, panelW, panelH);
            Rectangle left = new Rectangle(12, y, panelW, panelH);
            panel = right;
            if (CoversUnit(unit, right))
            {
                if (!CoversUnit(unit, left))
                    panel = left;
                else
                {
                    float rightDist = MathF.Abs(unit.Position.X - (right.X + right.Width * 0.5f));
                    float leftDist = MathF.Abs(unit.Position.X - (left.X + left.Width * 0.5f));
                    panel = leftDist > rightDist ? left : right;
                }
            }
            schematicTop = panel.Y + header;
            return true;
        }

        bool MeasureCompactPanel(Combatant unit, Viewport viewport, List<(string Text, Color Color)> lines, out int panelW, out int panelH, out int side, out int header)
        {
            panelW = 0;
            panelH = 0;
            side = 0;
            header = 0;
            lines?.Clear();
            if (unit?.Vessel == null || _fonts == null || _fonts.Length < 2 || _fonts[1] == null)
                return false;

            side = ShipSchematicView.HangarChevronSide(viewport.Width, viewport.Height) / 2;
            if (side < 140)
                side = 140;

            var built = new List<(string Text, Color Color)>();
            AppendCompactHeader(unit, built);

            float textW = 0f;
            for (int i = 0; i < built.Count; i++)
            {
                float width = _fonts[1].MeasureString(built[i].Text).X;
                if (built[i].Color == Color.Gray)
                    width *= CompactNameScale;
                if (width > textW)
                    textW = width;
            }
            if (unit.Vessel.components != null)
            {
                for (int i = 0; i < unit.Vessel.components.Count; i++)
                {
                    ShipComponent part = unit.Vessel.components[i];
                    if (part == null || string.IsNullOrEmpty(part.Name))
                        continue;
                    float width = _fonts[1].MeasureString(ShipSchematicView.CompactComponentName(part.Name)).X;
                    if (width > textW)
                        textW = width;
                }
            }

            panelW = (int)Math.Ceiling(MathF.Max(side + 48f, textW + 28f));
            const int lineH = 22;
            header = 8 + built.Count * lineH;
            panelH = header + side + 8;
            if (lines != null)
            {
                for (int i = 0; i < built.Count; i++)
                    lines.Add(built[i]);
            }
            return true;
        }

        static string CompactPersonalName(Combatant unit)
        {
            if (unit == null)
                return "";
            if (unit.Pilot != null)
                return unit.Pilot.PersonalName();
            if (unit.Npc == null)
                return "";
            string first = unit.Npc.FirstName == null ? "" : unit.Npc.FirstName.Trim();
            string last = unit.Npc.LastName == null ? "" : unit.Npc.LastName.Trim();
            if (first.Length > 0 && last.Length > 0)
                return first + " " + last;
            return first.Length > 0 ? first : last;
        }

        static void AppendCompactHeader(Combatant unit, List<(string Text, Color Color)> built)
        {
            string callsign = string.IsNullOrEmpty(unit.Callsign) ? "Unknown" : unit.Callsign;
            string fate = unit.PilotFateLabel();
            if (!string.IsNullOrEmpty(fate))
                callsign += "  " + fate;
            built.Add((callsign, Color.White));
            string personal = CompactPersonalName(unit);
            if (personal.Length > 0)
                built.Add((personal, Color.Gray));
            string ident = unit.Vessel.Identifier ?? "";
            if (ident.Length > 0)
                built.Add((ident, Color.LightGray));
            if (unit.IsPlayer && unit.InFight)
            {
                built.Add(("Shield " + unit.CurrentShielding() + "    Evasion " + unit.CurrentEvasion(), Color.LightGray));
                built.Add(("Stealth " + unit.Vessel.PermanentStealthBonus + "    Sensors " + unit.Vessel.PermanentSensorBonus, Color.LightGray));
                built.Add(("Firing arc " + FiringArcLabel(unit.Vessel.PermanentFiringArcBonus), Color.LightGray));
                Pilot pilot = unit.Pilot;
                if (pilot != null)
                {
                    pilot.Behaviors.Sort();
                    for (int i = 0; i < pilot.Behaviors.Count; i++)
                    {
                        int behavior = pilot.Behaviors[i];
                        bool current = behavior == unit.Behavior;
                        string prefix = current ? "> " : "  ";
                        built.Add((prefix + NpcPilot.BehaviorName(behavior), current ? Color.Yellow : Color.LightGray));
                    }
                }
            }
        }

        // Keep the popup off the hovered row. Covering that row would dismiss the popup as soon as the pointer entered it.
        static Rectangle PlaceSalvageSchematic(Viewport viewport, Rectangle row, int panelW, int panelH)
        {
            const int gap = 8;
            int panelY = row.IsEmpty
                ? (viewport.Height - panelH) / 2
                : row.Y + row.Height / 2 - panelH / 2;
            if (panelY + panelH > viewport.Height - gap)
                panelY = viewport.Height - gap - panelH;
            if (panelY < gap)
                panelY = gap;

            int rightX = viewport.Width - gap - panelW;
            if (rightX < gap)
                rightX = gap;
            Rectangle popup = new Rectangle(rightX, panelY, panelW, panelH);
            if (row.IsEmpty || !popup.Intersects(row))
                return popup;

            int leftX = row.X - gap - panelW;
            if (leftX < gap)
                leftX = gap;
            Rectangle left = new Rectangle(leftX, panelY, panelW, panelH);
            if (!left.Intersects(row))
                return left;

            int belowY = row.Bottom + gap;
            if (belowY + panelH > viewport.Height - gap)
                belowY = row.Y - gap - panelH;
            if (belowY < gap)
                belowY = gap;
            Rectangle shifted = new Rectangle(rightX, belowY, panelW, panelH);
            if (!shifted.Intersects(row))
                return shifted;
            return popup;
        }

        void DrawSalvageSchematic(SpriteBatch spriteBatch, Viewport viewport)
        {
            if (_pixel == null)
                return;
            Point mouse = Mouse.GetState().Position;
            if (ActionLogBlocks(mouse, viewport))
                return;
            Combatant unit = null;
            Rectangle row = Rectangle.Empty;
            for (int i = 0; i < _salvage.Count; i++)
            {
                SalvageRow salvage = _salvage[i];
                if (salvage.Unit?.Vessel == null || !salvage.Bounds.Contains(mouse))
                    continue;
                unit = salvage.Unit;
                row = salvage.Bounds;
                break;
            }
            if (unit == null)
                return;
            var lines = new List<(string Text, Color Color)>();
            if (!MeasureCompactPanel(unit, viewport, lines, out int panelW, out int panelH, out int side, out int header))
                return;
            Rectangle popup = PlaceSalvageSchematic(viewport, row, panelW, panelH);
            DrawCompactPanel(spriteBatch, popup, lines, unit.Vessel, side, popup.Y + header, false);
        }

        static bool CoversUnit(Combatant unit, Rectangle panel)
        {
            Rectangle body = unit.Hitbox;
            body.Y -= 28;
            body.Height += 28;
            return panel.Intersects(body);
        }

        void DrawCompactSchematic(SpriteBatch spriteBatch, Viewport viewport)
        {
            var lines = new List<(string Text, Color Color)>();
            if (!TryCompactLayout(viewport, lines, out Rectangle panel, out Combatant unit, out int side, out int schematicTop))
                return;
            DrawCompactPanel(spriteBatch, panel, lines, unit.Vessel, side, schematicTop, unit.IsPlayer);
        }

        void DrawCompactPanel(SpriteBatch spriteBatch, Rectangle panel, List<(string Text, Color Color)> lines, Ship ship, int side, int schematicTop, bool tips)
        {
            spriteBatch.Draw(_pixel, panel, new Color(8, 10, 16) * 0.92f);
            DrawRect(spriteBatch, panel, new Color(96, 108, 124));
            int y = panel.Y + 8;
            for (int i = 0; i < lines.Count; i++)
            {
                float scale = lines[i].Color == Color.Gray ? CompactNameScale : 1f;
                spriteBatch.DrawString(_fonts[1], lines[i].Text, new Vector2(panel.X + 14, y), lines[i].Color,
                    0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                y += 22;
            }
            float centerX = panel.X + panel.Width * 0.5f;
            float centerY = schematicTop + side * 0.5f;
            _schematic.Draw(spriteBatch, ship, centerX, centerY, side, true);
            if (tips)
                _schematic.DrawTips(spriteBatch, spriteBatch.GraphicsDevice.Viewport);
        }

        void EnsureTextures()
        {
            if (_pixel != null)
                return;
            GraphicsDevice device = _game.GraphicsDevice;
            _pixel = new Texture2D(device, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _schematic.Attach(_pixel, _fonts[1], _game.Content);
            _shieldOval = MakeShieldOval(device);
            _ring = MakeRing(device, 28, 2);
        }

        // Nose-up oval, about three quarters of the previous 44x52 bubble. The clear center
        // is most of the oval, so the ring stays only a few pixels thick.
        static Texture2D MakeShieldOval(GraphicsDevice device)
        {
            const int width = 33;
            const int height = 39;
            Color[] pixels = new Color[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;
            float rx = width * 0.5f;
            float ry = height * 0.5f;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f - cx) / rx;
                    float ny = (y + 0.5f - cy) / ry;
                    float distance = nx * nx + ny * ny;
                    pixels[y * width + x] = distance <= 1f && distance >= 0.72f ? Color.White : Color.Transparent;
                }
            }
            Texture2D texture = new Texture2D(device, width, height);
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

        bool IsPressed(KeyboardState current, Keys key)
        {
            return current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);
        }

        bool LogFontReady()
        {
            return _fonts != null && _fonts.Length > 1 && _fonts[1] != null;
        }

        bool LogInteractive()
        {
            return _paused || _resultsReady;
        }

        int LogSide(Viewport viewport)
        {
            int side = ShipSchematicView.HangarChevronSide(viewport.Width, viewport.Height) / 2;
            if (side < 140)
                side = 140;
            return side;
        }

        Rectangle ActionLogButtonBounds(Viewport viewport)
        {
            Rectangle box = UiChrome.Measure(_fonts[1], "Action Log", 0, 25);
            box.X = viewport.Width - 12 - box.Width;
            return box;
        }

        Rectangle ActionLogPanel(Viewport viewport)
        {
            int height = LogSide(viewport);
            int width = height + LogExtraWidth;
            int maxWidth = viewport.Width - 16;
            if (maxWidth < 40)
                maxWidth = 40;
            if (width > maxWidth)
                width = maxWidth;
            Rectangle button = ActionLogButtonBounds(viewport);
            int x = viewport.Width - 12 - width;
            int y = button.Bottom + 8;
            if (y + height > viewport.Height - 8)
                y = viewport.Height - 8 - height;
            if (y < 8)
                y = 8;
            if (x < 8)
                x = 8;
            return new Rectangle(x, y, width, height);
        }

        bool ActionLogBlocks(Point point, Viewport viewport)
        {
            if (!LogFontReady())
                return false;
            if (ActionLogButtonBounds(viewport).Contains(point))
                return true;
            if (!_logOpen || !LogInteractive())
                return false;
            if (_logDragging)
                return true;
            return ActionLogPanel(viewport).Contains(point);
        }

        void UpdateActionLog(MouseState mouse, Viewport viewport)
        {
            if (!LogFontReady())
                return;

            bool clicked = mouse.LeftButton == ButtonState.Pressed
                && _prevMouse.LeftButton == ButtonState.Released;
            if (clicked && _logHot)
                _logOpen = !_logOpen;

            Rectangle panel = ActionLogPanel(viewport);
            EnsureLogView(panel, out _, out int visible, out bool overflow);

            if (!_logOpen || !LogInteractive())
            {
                _logDragging = false;
                return;
            }

            int wheel = mouse.ScrollWheelValue - _prevMouse.ScrollWheelValue;
            if (panel.Contains(mouse.Position) && wheel != 0)
            {
                int notches = wheel / 120;
                if (notches != 0)
                    ScrollLogMessages(-notches, visible);
            }

            if (!overflow)
            {
                _logDragging = false;
                return;
            }

            Rectangle up = LogUpArrow(panel);
            Rectangle down = LogDownArrow(panel);
            Rectangle thumb = LogThumb(panel, visible);
            if (clicked && up.Contains(mouse.Position))
                ScrollLogLines(-3, visible);
            else if (clicked && down.Contains(mouse.Position))
                ScrollLogLines(3, visible);
            else if (clicked && thumb.Contains(mouse.Position))
            {
                _logDragging = true;
                _logDragGrab = mouse.Y - thumb.Y;
            }

            if (!_logDragging)
                return;
            if (mouse.LeftButton != ButtonState.Pressed)
            {
                _logDragging = false;
                return;
            }
            DragLogThumb(mouse.Y - _logDragGrab, panel, visible);
        }

        void DrawActionLog(SpriteBatch spriteBatch, Viewport viewport)
        {
            if (!LogFontReady())
                return;

            Rectangle button = ActionLogButtonBounds(viewport);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Action Log", button, _logHot,
                !_resultsReady && _keysOwn && _hudFocus == 1);
            if (!_logOpen || _pixel == null)
                return;

            Rectangle panel = ActionLogPanel(viewport);
            EnsureLogView(panel, out int lineH, out int visible, out bool overflow);
            bool interactive = LogInteractive();
            // Background only: 25% transparent while paused, 75% transparent while running.
            float fill = interactive ? 0.75f : 0.25f;
            float edge = fill;
            spriteBatch.Draw(_pixel, panel, new Color(8, 10, 16) * fill);
            DrawRect(spriteBatch, panel, new Color(96, 108, 124) * edge);

            float indent = LogIndent();
            int y = panel.Y + LogPad;
            int shown = 0;
            for (int i = _logScroll; i < _wrapped.Count && shown < visible; i++)
            {
                LogVisual visual = _wrapped[i];
                float x = panel.X + LogPad;
                if (visual.First)
                    spriteBatch.DrawString(_fonts[1], "- ", new Vector2(x, y), Color.Yellow);
                x += indent;
                List<LogRun> runs = visual.Runs;
                for (int r = 0; r < runs.Count; r++)
                {
                    LogRun run = runs[r];
                    if (run.Text.Length == 0)
                        continue;
                    spriteBatch.DrawString(_fonts[1], run.Text, new Vector2(x, y), run.Color);
                    x += _fonts[1].MeasureString(run.Text).X;
                }
                y += lineH;
                shown++;
            }

            if (overflow)
                DrawLogScrollbar(spriteBatch, panel, visible, interactive, fill);
        }

        void EnsureLogView(Rectangle panel, out int lineH, out int visible, out bool overflow)
        {
            lineH = LogLineHeight();
            int innerH = panel.Height - LogPad * 2;
            visible = innerH / lineH;
            if (visible < 1)
                visible = 1;

            int textWidth = panel.Width - LogPad * 2;
            if (textWidth < 8)
                textWidth = 8;
            RebuildWrap(textWidth);
            overflow = _wrapped.Count > visible;
            if (overflow)
            {
                textWidth -= LogBarWidth + 6;
                if (textWidth < 8)
                    textWidth = 8;
                RebuildWrap(textWidth);
            }

            int max = _wrapped.Count - visible;
            if (max < 0)
                max = 0;
            if (_log.Revision != _logSeenRevision)
            {
                _logSeenRevision = _log.Revision;
                _logScroll = max;
            }
            if (_logScroll < 0)
                _logScroll = 0;
            if (_logScroll > max)
                _logScroll = max;
        }

        int LogLineHeight()
        {
            int height = (int)Math.Ceiling(_fonts[1].MeasureString("Ag").Y);
            if (height < 1)
                height = 1;
            return height;
        }

        float LogIndent()
        {
            return _fonts[1].MeasureString("- ").X;
        }

        void RebuildWrap(int width)
        {
            if (_wrapRevision == _log.Revision && _wrapWidth == width)
                return;
            _wrapRevision = _log.Revision;
            _wrapWidth = width;
            _wrapped.Clear();
            float maxWidth = width < 8 ? 8f : width;
            for (int i = 0; i < _log.Lines.Count; i++)
                AppendWrapped(i, _log.Lines[i], maxWidth);
        }

        void AppendWrapped(int message, LogLine line, float maxWidth)
        {
            float bodyWidth = maxWidth - LogIndent();
            if (bodyWidth < 8f)
                bodyWidth = 8f;
            string text = line != null ? line.Text : "";
            List<string> parts = WrapParts(text, bodyWidth);
            if (parts.Count == 0)
                parts.Add("");
            int cursor = 0;
            for (int p = 0; p < parts.Count; p++)
            {
                string part = parts[p];
                _wrapped.Add(new LogVisual
                {
                    Message = message,
                    First = p == 0,
                    Runs = SliceRuns(line, cursor, part.Length)
                });
                cursor += part.Length;
                if (cursor < text.Length && text[cursor] == ' ')
                    cursor++;
            }
        }

        List<string> WrapParts(string text, float bodyWidth)
        {
            var parts = new List<string>();
            if (string.IsNullOrEmpty(text))
                return parts;

            string[] words = text.Split(' ');
            string current = "";
            for (int w = 0; w < words.Length; w++)
            {
                string word = words[w];
                string trial = current.Length == 0 ? word : current + " " + word;
                if (_fonts[1].MeasureString(trial).X <= bodyWidth)
                {
                    current = trial;
                    continue;
                }
                if (current.Length > 0)
                {
                    parts.Add(current);
                    current = "";
                }
                if (_fonts[1].MeasureString(word).X <= bodyWidth)
                {
                    current = word;
                    continue;
                }

                string chunk = "";
                for (int c = 0; c < word.Length; c++)
                {
                    string next = chunk + word[c];
                    if (chunk.Length > 0 && _fonts[1].MeasureString(next).X > bodyWidth)
                    {
                        parts.Add(chunk);
                        chunk = word[c].ToString();
                    }
                    else
                        chunk = next;
                }
                current = chunk;
            }

            if (current.Length > 0)
                parts.Add(current);
            return parts;
        }

        static List<LogRun> SliceRuns(LogLine line, int start, int length)
        {
            var runs = new List<LogRun>();
            if (line == null || line.Text == null || line.Colors == null || length <= 0)
                return runs;
            int end = start + length;
            if (start < 0)
                start = 0;
            if (end > line.Text.Length)
                end = line.Text.Length;
            int i = start;
            while (i < end)
            {
                if (i >= line.Colors.Length)
                    break;
                Color color = line.Colors[i];
                uint packed = color.PackedValue;
                int j = i + 1;
                while (j < end && j < line.Colors.Length && line.Colors[j].PackedValue == packed)
                    j++;
                runs.Add(new LogRun(line.Text.Substring(i, j - i), color));
                i = j;
            }
            return runs;
        }

        void ScrollLogLines(int delta, int visible)
        {
            int max = _wrapped.Count - visible;
            if (max < 0)
                max = 0;
            int next = _logScroll + delta;
            if (next < 0)
                next = 0;
            if (next > max)
                next = max;
            _logScroll = next;
        }

        void ScrollLogMessages(int steps, int visible)
        {
            if (steps == 0 || _wrapped.Count == 0)
                return;
            int direction = steps > 0 ? 1 : -1;
            int count = steps > 0 ? steps : -steps;
            for (int n = 0; n < count; n++)
            {
                int max = _wrapped.Count - visible;
                if (max < 0)
                    max = 0;
                if (_logScroll < 0)
                    _logScroll = 0;
                if (_logScroll > max)
                    _logScroll = max;
                if (_logScroll >= _wrapped.Count)
                    return;

                int message = _wrapped[_logScroll].Message;
                if (direction < 0)
                {
                    int start = MessageLine(message);
                    if (_logScroll > start)
                        _logScroll = start;
                    else if (message > 0)
                        _logScroll = MessageLine(message - 1);
                }
                else
                {
                    int nextMessage = message + 1;
                    if (nextMessage >= _log.Lines.Count)
                        _logScroll = max;
                    else
                        _logScroll = MessageLine(nextMessage);
                }
                if (_logScroll > max)
                    _logScroll = max;
                if (_logScroll < 0)
                    _logScroll = 0;
            }
        }

        int MessageLine(int message)
        {
            for (int i = 0; i < _wrapped.Count; i++)
            {
                if (_wrapped[i].Message == message)
                    return i;
            }
            return 0;
        }

        void DragLogThumb(int thumbTop, Rectangle panel, int visible)
        {
            int max = _wrapped.Count - visible;
            if (max < 0)
                max = 0;
            if (max == 0)
            {
                _logScroll = 0;
                return;
            }

            Rectangle track = LogTrack(panel);
            int thumbH = LogThumbHeight(track.Height, visible);
            int travel = track.Height - thumbH;
            if (travel < 1)
            {
                _logScroll = 0;
                return;
            }

            float t = (thumbTop - track.Y) / (float)travel;
            if (t < 0f)
                t = 0f;
            if (t > 1f)
                t = 1f;
            _logScroll = (int)MathF.Round(t * max);
        }

        Rectangle LogColumn(Rectangle panel)
        {
            return new Rectangle(panel.Right - LogPad - LogBarWidth, panel.Y + LogPad, LogBarWidth, panel.Height - LogPad * 2);
        }

        Rectangle LogUpArrow(Rectangle panel)
        {
            Rectangle column = LogColumn(panel);
            return new Rectangle(column.X, column.Y, column.Width, LogArrow);
        }

        Rectangle LogDownArrow(Rectangle panel)
        {
            Rectangle column = LogColumn(panel);
            return new Rectangle(column.X, column.Bottom - LogArrow, column.Width, LogArrow);
        }

        Rectangle LogTrack(Rectangle panel)
        {
            Rectangle up = LogUpArrow(panel);
            Rectangle down = LogDownArrow(panel);
            int height = down.Y - up.Bottom;
            if (height < 1)
                height = 1;
            return new Rectangle(up.X, up.Bottom, up.Width, height);
        }

        int LogThumbHeight(int trackHeight, int visible)
        {
            if (trackHeight < 1)
                return 1;
            if (_wrapped.Count < 1)
                return trackHeight;
            int height = (int)MathF.Round(trackHeight * (visible / (float)_wrapped.Count));
            if (height < LogArrow)
                height = LogArrow;
            if (height > trackHeight)
                height = trackHeight;
            return height;
        }

        Rectangle LogThumb(Rectangle panel, int visible)
        {
            Rectangle track = LogTrack(panel);
            int max = _wrapped.Count - visible;
            if (max < 0)
                max = 0;
            int thumbH = LogThumbHeight(track.Height, visible);
            int travel = track.Height - thumbH;
            int y = track.Y;
            if (max > 0 && travel > 0)
                y += (int)MathF.Round(travel * (_logScroll / (float)max));
            return new Rectangle(track.X, y, track.Width, thumbH);
        }

        void DrawLogScrollbar(SpriteBatch spriteBatch, Rectangle panel, int visible, bool interactive, float alpha)
        {
            Rectangle up = LogUpArrow(panel);
            Rectangle down = LogDownArrow(panel);
            Rectangle track = LogTrack(panel);
            Rectangle thumb = LogThumb(panel, visible);
            Point mouse = Mouse.GetState().Position;
            spriteBatch.Draw(_pixel, track, new Color(20, 24, 32) * alpha);
            Color thumbColor = interactive && thumb.Contains(mouse) ? Color.White : new Color(168, 176, 188);
            spriteBatch.Draw(_pixel, thumb, thumbColor * alpha);
            Color upColor = interactive && up.Contains(mouse) ? Color.Yellow : new Color(200, 206, 214);
            Color downColor = interactive && down.Contains(mouse) ? Color.Yellow : new Color(200, 206, 214);
            DrawArrow(spriteBatch, up, true, upColor * alpha);
            DrawArrow(spriteBatch, down, false, downColor * alpha);
        }

        void DrawArrow(SpriteBatch spriteBatch, Rectangle rect, bool up, Color color)
        {
            int top = rect.Y + 3;
            int bottom = rect.Bottom - 4;
            if (bottom <= top)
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

        sealed class LogVisual
        {
            public int Message;
            public bool First;
            public List<LogRun> Runs = new();
        }

        struct ContrailBit
        {
            public int X;
            public int Y;
            public Color Color;
            public float Age;
        }

        sealed class ExplosionBurst
        {
            public const float Lifetime = 0.4f;
            public const float ComponentScale = 0.4f;
            public Vector2 Position;
            public float Remaining;
            public float Scale = 1f;
        }

        sealed class SalvageRow
        {
            public Combatant Unit;
            public string Text;
            public int Cost;
            public bool Affordable;
            public Rectangle Bounds;
        }
    }
}
