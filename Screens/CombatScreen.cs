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
        readonly List<ExplosionBurst> _bursts = new();
        readonly List<SalvageRow> _salvage = new();
        float _statusWave;
        bool _dragArmed;
        bool _dragging;
        Point _dragStart;

        Texture2D _pixel;
        Texture2D _chevron;
        Texture2D _ring;
        Texture2D _shieldOutline;
        readonly ShipSchematicView _schematic = new();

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
            _schematic.DisposeChevron();
            _pixel?.Dispose();
            _chevron?.Dispose();
            _ring?.Dispose();
            _shieldOutline?.Dispose();
            _pixel = null;
            _chevron = null;
            _ring = null;
            _shieldOutline = null;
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
                Rectangle panel = ResultsPanel(_game.GraphicsDevice.Viewport);
                BuildSalvage(panel);
                bool clicked = mouse.LeftButton == ButtonState.Pressed
                    && _prevMouse.LeftButton == ButtonState.Released;
                if (clicked)
                {
                    for (int i = 0; i < _salvage.Count; i++)
                    {
                        if (_salvage[i].Affordable && _salvage[i].Bounds.Contains(mouse.Position))
                            _salvageIndex = i;
                    }
                }
                if (IsPressed(keyboard, Keys.Up) || IsPressed(keyboard, Keys.W))
                    StepSalvage(-1);
                if (IsPressed(keyboard, Keys.Down) || IsPressed(keyboard, Keys.S))
                    StepSalvage(1);
                bool continueClick = clicked && ContinueBounds().Contains(mouse.Position);
                if (continueClick || IsPressed(keyboard, Keys.Enter) || IsPressed(keyboard, Keys.Escape))
                {
                    CommitSalvage();
                    EndCombat();
                    return;
                }

                _prevKeyboard = keyboard;
                _prevMouse = mouse;
                return;
            }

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

            Viewport combatView = _game.GraphicsDevice.Viewport;
            bool schematicShown = TryCompactLayout(combatView, null, out Rectangle schematicPanel, out _, out _, out _);
            bool overSchematic = schematicShown && schematicPanel.Contains(mouse.Position);
            UpdateSelection(mouse, menu, overSchematic);
            UpdateOrders(mouse, menu, overSchematic);
            if (schematicShown)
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
                for (int i = 0; i < _units.Count; i++)
                    _units[i].Think(dt, _units);
                for (int i = 0; i < _units.Count; i++)
                    _units[i].Advance(dt, view);

                Random random = _game.Company.Generator?.seed;
                if (random != null)
                {
                    for (int i = 0; i < _units.Count; i++)
                        _units[i].UpdateWeapons(dt, random);
                }
                ApplyPilotDeaths();
                TickExplosions(dt);

                if (!_resultsPending && FightOver())
                {
                    if (PlayerSquadronWiped())
                        _game.Company.ActiveMission?.Fail();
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
            if (_pixel == null || _chevron == null || _ring == null || _shieldOutline == null)
                return;

            Viewport viewport = _game.GraphicsDevice.Viewport;
            Rectangle view = new Rectangle(0, 0, viewport.Width, viewport.Height);

            for (int i = 0; i < _units.Count; i++)
                DrawShip(spriteBatch, _units[i]);

            for (int i = 0; i < _units.Count; i++)
            {
                List<WeaponTrace> traces = _units[i].Traces;
                for (int t = 0; t < traces.Count; t++)
                    DrawLine(spriteBatch, traces[t].From, traces[t].To, Color.Yellow);
            }

            DrawDamageFloats(spriteBatch);
            DrawBehaviorCaptions(spriteBatch);
            DrawBursts(spriteBatch);

            for (int i = 0; i < _selected.Count; i++)
            {
                Combatant unit = _selected[i];
                if (!unit.InFight && !unit.IsPlayer)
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

            spriteBatch.DrawString(_fonts[1], "Game Menu (M)", new Vector2(40, 25),
                MenuBounds().Contains(Mouse.GetState().Position) ? Color.Yellow : Color.Gray);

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
                Pilot pilot = encounter.squadron[i].Pilot;
                if (pilot != null)
                    _squadPilots.Add(pilot);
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
                if ((!unit.InFight && !unit.IsPlayer) || !unit.Hitbox.Contains(cursor))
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

        void DrawShip(SpriteBatch spriteBatch, Combatant unit)
        {
            Color body = unit.HitFlash > 0f ? Color.Yellow : ColorFor(unit);
            if (unit.CurrentShielding() > 0)
                DrawShieldOutline(spriteBatch, unit.Position, unit.Heading);
            spriteBatch.Draw(_chevron, unit.Position, null, body, unit.Heading,
                new Vector2(16, 16), 1f, SpriteEffects.None, 0f);
            if (unit.IonStackCount() > 0)
                DrawIonOutline(spriteBatch, unit.Position);
            if (unit.MarkRemaining > 0f)
                DrawCrosshair(spriteBatch, unit.Position);
        }

        void DrawShieldOutline(SpriteBatch spriteBatch, Vector2 position, float heading)
        {
            spriteBatch.Draw(_shieldOutline, position, null, Color.White, heading,
                new Vector2(19f, 19f), 1f, SpriteEffects.None, 0f);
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
            }
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].AttackTarget == unit)
                    _units[i].AttackTarget = null;
            }
            _selected.Remove(unit);
            _units.Remove(unit);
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
                float scale = 1.4f + t * 5f;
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
                bool selected = i == _salvageIndex;
                Color color = !row.Affordable ? Color.DarkGray : selected ? Color.Yellow : Color.White;
                string prefix = selected ? "> " : "  ";
                spriteBatch.DrawString(_fonts[1], prefix + row.Text, new Vector2(row.Bounds.X, row.Bounds.Y), color);
            }

            Rectangle button = ContinueBounds();
            Color buttonColor = button.Contains(Mouse.GetState().Position) ? Color.Yellow : Color.White;
            spriteBatch.DrawString(_fonts[0], "CONTINUE", new Vector2(button.X, button.Y), buttonColor);
            Vector2 hintSize = _fonts[1].MeasureString("Enter or Escape");
            spriteBatch.DrawString(_fonts[1], "Enter or Escape",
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
            Vector2 size = _fonts[1].MeasureString("> " + text);
            _salvage.Add(new SalvageRow
            {
                Unit = unit,
                Text = text,
                Cost = cost,
                Affordable = affordable,
                Bounds = new Rectangle((int)x, (int)y, (int)Math.Ceiling(size.X), (int)Math.Ceiling(size.Y))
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
            return (int)Math.Ceiling(_fonts[1].MeasureString("NONE").Y) + 8;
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
            Vector2 size = _fonts[0].MeasureString("CONTINUE");
            float x = panel.X + (panel.Width - size.X) * 0.5f;
            float y = panel.Bottom - 56f - size.Y;
            return UiPointer.Measure(_fonts[0], "CONTINUE", x, y);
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

        void DrawLine(SpriteBatch spriteBatch, Vector2 from, Vector2 to, Color color)
        {
            Vector2 delta = to - from;
            float length = delta.Length();
            if (length < 1f)
                return;
            float angle = MathF.Atan2(delta.Y, delta.X);
            spriteBatch.Draw(_pixel, from, null, color, angle, new Vector2(0f, 0.5f),
                new Vector2(length, 2f), SpriteEffects.None, 0f);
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
            lines?.Clear();
            if (!_paused || _resultsReady || _selected.Count != 1 || _fonts == null || _fonts.Length < 2 || _fonts[1] == null)
                return false;
            unit = _selected[0];
            if (unit?.Vessel == null)
                return false;

            side = ShipSchematicView.HangarChevronSide(viewport.Width, viewport.Height) / 2;
            if (side < 140)
                side = 140;

            var built = new List<(string Text, Color Color)>();
            string callsign = string.IsNullOrEmpty(unit.Callsign) ? "Unknown" : unit.Callsign;
            string fate = unit.PilotFateLabel();
            if (!string.IsNullOrEmpty(fate))
                callsign += "  " + fate;
            built.Add((callsign, Color.White));
            string ident = unit.Vessel.Identifier ?? "";
            if (ident.Length > 0)
                built.Add((ident, Color.LightGray));
            if (unit.IsPlayer && unit.InFight)
            {
                built.Add(("Shield " + unit.CurrentShielding() + "    Evasion " + unit.CurrentEvasion(), Color.LightGray));
                built.Add(("Stealth " + unit.Vessel.PermanentStealthBonus + "    Sensors " + unit.Vessel.PermanentSensorBonus, Color.LightGray));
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

            float textW = 0f;
            for (int i = 0; i < built.Count; i++)
            {
                float width = _fonts[1].MeasureString(built[i].Text).X;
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
                    float width = _fonts[1].MeasureString(part.Name).X;
                    if (width > textW)
                        textW = width;
                }
            }

            int panelW = (int)Math.Ceiling(MathF.Max(side + 48f, textW + 28f));
            const int lineH = 22;
            int header = 8 + built.Count * lineH;
            int panelH = header + side + 8;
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
            if (lines != null)
            {
                for (int i = 0; i < built.Count; i++)
                    lines.Add(built[i]);
            }
            return true;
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
            spriteBatch.Draw(_pixel, panel, new Color(8, 10, 16) * 0.92f);
            DrawRect(spriteBatch, panel, new Color(96, 108, 124));
            int y = panel.Y + 8;
            for (int i = 0; i < lines.Count; i++)
            {
                spriteBatch.DrawString(_fonts[1], lines[i].Text, new Vector2(panel.X + 14, y), lines[i].Color);
                y += 22;
            }
            float centerX = panel.X + panel.Width * 0.5f;
            float centerY = schematicTop + side * 0.5f;
            _schematic.Draw(spriteBatch, unit.Vessel, centerX, centerY, side, true);
            _schematic.DrawTips(spriteBatch, viewport);
        }

        void EnsureTextures()
        {
            if (_pixel != null)
                return;
            GraphicsDevice device = _game.GraphicsDevice;
            _pixel = new Texture2D(device, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _schematic.Attach(_pixel, _fonts[1]);
            _schematic.EnsureChevron(device);
            _chevron = MakeChevron(device);
            _shieldOutline = MakeShieldOutline(device);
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

        // Same two-pixel halo as the offset copies, moved out so one clear pixel sits against the hull.
        static Texture2D MakeShieldOutline(GraphicsDevice device)
        {
            const int size = 32;
            const int pad = 3;
            int outSize = size + pad * 2;
            bool[] solid = new bool[outSize * outSize];
            Vector2 tip = new Vector2(29 + pad, 15.5f + pad);
            Vector2 top = new Vector2(3 + pad, 3 + pad);
            Vector2 notch = new Vector2(12 + pad, 15.5f + pad);
            Vector2 bottom = new Vector2(3 + pad, 28 + pad);

            for (int y = 0; y < outSize; y++)
            {
                for (int x = 0; x < outSize; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    solid[y * outSize + x] = PointInTriangle(px, py, tip, top, notch)
                        || PointInTriangle(px, py, tip, notch, bottom);
                }
            }

            Color[] pixels = new Color[outSize * outSize];
            for (int y = 0; y < outSize; y++)
            {
                for (int x = 0; x < outSize; x++)
                {
                    if (solid[y * outSize + x])
                        continue;
                    int nearest = 4;
                    int y0 = y - 3;
                    int y1 = y + 3;
                    int x0 = x - 3;
                    int x1 = x + 3;
                    if (y0 < 0)
                        y0 = 0;
                    if (x0 < 0)
                        x0 = 0;
                    if (y1 >= outSize)
                        y1 = outSize - 1;
                    if (x1 >= outSize)
                        x1 = outSize - 1;
                    for (int sy = y0; sy <= y1; sy++)
                    {
                        for (int sx = x0; sx <= x1; sx++)
                        {
                            if (!solid[sy * outSize + sx])
                                continue;
                            int dx = sx - x;
                            if (dx < 0)
                                dx = -dx;
                            int dy = sy - y;
                            if (dy < 0)
                                dy = -dy;
                            int dist = dx > dy ? dx : dy;
                            if (dist < nearest)
                                nearest = dist;
                        }
                    }
                    if (nearest >= 2 && nearest <= 3)
                        pixels[y * outSize + x] = Color.White;
                }
            }

            Texture2D texture = new Texture2D(device, outSize, outSize);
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

        sealed class ExplosionBurst
        {
            public const float Lifetime = 0.4f;
            public Vector2 Position;
            public float Remaining;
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
