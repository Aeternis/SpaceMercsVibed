using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceMercsVibed
{
    public class MissionDeployScreen : IScreen
    {
        const int SlotCount = 6;
        const int FocusConfirm = 12;
        const int FocusCancel = 13;
        const float SlotScale = 0.85f;
        const float PilotScale = (24f * SlotScale - 4f) / 24f;
        const int SlotStartY = 170;
        const int ColumnPad = 12;
        const int ConfirmY = 520;
        const int HintY = 580;
        const int WarnY = 610;

        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;
        private readonly Mission _mission;

        private enum HitKind { Ship, Pilot, Confirm, Cancel }

        private struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        // 0-5 = ships, 6-11 = pilots, 12 = Confirm, 13 = Cancel
        private int _focus = 0;
        private bool _hasHover;
        private HitButton _hover;
        private int[] _shipSelection = new int[SlotCount];   // index into available ships + 1 (0 = NONE)
        private int[] _pilotSelection = new int[SlotCount];  // index into available pilots + 1 (0 = NONE)
        private int _openShipSlot = -1;
        private int _dropdownHover = -1;

        private readonly List<HitButton> _buttons = new();
        private readonly List<int> _dropdownItems = new();
        private readonly List<Rectangle> _dropdownRows = new();
        private Rectangle _dropdownBounds;
        private List<Ship> _availableShips = new();
        private List<Pilot> _availablePilots = new();

        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;
        private bool _keysOwn = true;
        private Texture2D _pixel;
        private Texture2D _missions;
        private readonly ShipSchematicView _schematic = new();

        public MissionDeployScreen(SpaceMercsGame game, SpriteFont[] fonts, Mission mission)
        {
            _game = game;
            _fonts = fonts;
            _mission = mission;

            for (int i = 0; i < SlotCount; i++)
            {
                _shipSelection[i] = 0;
                _pilotSelection[i] = 0;
            }
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _schematic.Attach(_pixel, _fonts[1], _game.Content);
            _schematic.Hide();
            try
            {
                _missions = _game.Content.Load<Texture2D>("Missions");
            }
            catch (Exception)
            {
                _missions = null;
            }

            // Ships not currently deployed or sitting in the hangar for repair
            Ship repairing = _game.Company.ActiveRepair != null ? _game.Company.ActiveRepair.Ship : null;
            _availableShips = _game.Company.Ships
                .Where(s => !_game.Company.DeployedShips.Contains(s) && !ReferenceEquals(s, repairing))
                .ToList();

            _availablePilots = _game.Company.Pilots
                .Where(p => !_game.Company.DeployedPilots.Contains(p))
                .ToList();

            RestoreLastSquadron();
        }

        public void Unload()
        {
            _pixel?.Dispose();
            _pixel = null;
        }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();

            bool up = IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W);
            bool down = IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S);
            bool left = IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A);
            bool right = IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D);

            LayoutButtons();
            bool moved = UiInput.Moved(mouse, _prevMouse);
            bool onDropdown = false;
            int dropdownRow = _dropdownHover;
            if (moved)
            {
                dropdownRow = DropdownRowAt(mouse.Position);
                _dropdownHover = dropdownRow;
                onDropdown = _openShipSlot >= 0 && _dropdownBounds.Contains(mouse.Position);
                int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
                _hasHover = hit >= 0 && !onDropdown;
                if (_hasHover)
                    _hover = _buttons[hit];
                if (_hasHover || (_dropdownHover >= 0 && onDropdown))
                    _keysOwn = false;
            }
            else
            {
                onDropdown = _openShipSlot >= 0 && _dropdownBounds.Contains(mouse.Position);
            }

            bool allow = UiInput.AllowArrows(mouse, _prevMouse, _hasHover || _dropdownHover >= 0);
            bool steered = false;
            if (allow && (up || down || left || right))
            {
                if (_openShipSlot >= 0)
                    _openShipSlot = -1;
                steered = true;
            }

            // Left/right move between slots. Up/down cycle the ship or pilot in the focused slot.
            if (allow && left)
                _focus = Math.Max(0, _focus - 1);
            if (allow && right)
                _focus = Math.Min(FocusCancel, _focus + 1);
            if (allow && up)
            {
                if (_focus < SlotCount) ChangeShip(_focus, -1);
                else if (_focus < FocusConfirm) ChangePilot(_focus - SlotCount, -1);
            }
            if (allow && down)
            {
                if (_focus < SlotCount) ChangeShip(_focus, 1);
                else if (_focus < FocusConfirm) ChangePilot(_focus - SlotCount, 1);
            }
            if (steered)
                ClaimKeys();

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse);

            if (IsPressed(kb, Keys.Escape) || (clicked && _hasHover && _hover.Kind == HitKind.Cancel && !onDropdown))
            {
                if (clicked && _hasHover && _hover.Kind == HitKind.Cancel)
                    _focus = FocusCancel;
                if (_openShipSlot >= 0 && IsPressed(kb, Keys.Escape))
                    _openShipSlot = -1;
                else
                    _game.ChangeScreen(new MissionsScreen(_game, _fonts));
            }
            else if (_keysOwn && (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)))
            {
                if (_openShipSlot >= 0)
                    _openShipSlot = -1;
                else if (_focus == FocusConfirm && CanConfirm())
                    ConfirmDeployment();
                else if (_focus == FocusCancel)
                    _game.ChangeScreen(new MissionsScreen(_game, _fonts));
            }
            else if (clicked && onDropdown && dropdownRow >= 0)
            {
                _shipSelection[_openShipSlot] = _dropdownItems[dropdownRow];
                _openShipSlot = -1;
            }
            else if (clicked && onDropdown)
            {
                // The pointer is on the list's padding. Leave it open.
            }
            else if (clicked && _hasHover && _hover.Kind == HitKind.Confirm)
            {
                _focus = FocusConfirm;
                _openShipSlot = -1;
                if (CanConfirm())
                    ConfirmDeployment();
            }
            else if (clicked && _hasHover && _hover.Kind == HitKind.Ship)
            {
                _focus = _hover.Index;
                _openShipSlot = _openShipSlot == _hover.Index ? -1 : _hover.Index;
            }
            else if (clicked && _hasHover && _hover.Kind == HitKind.Pilot)
            {
                _focus = _hover.Index + SlotCount;
                _openShipSlot = -1;
                ChangePilot(_hover.Index, 1);
            }
            else if (clicked && _openShipSlot >= 0)
                _openShipSlot = -1;

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            _dropdownItems.Clear();
            _dropdownRows.Clear();
            _dropdownBounds = Rectangle.Empty;

            for (int i = 0; i < SlotCount; i++)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(InnerX(i), SlotStartY, InnerW(i), ShipHitHeight(i)),
                    Kind = HitKind.Ship,
                    Index = i
                });
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(InnerX(i), SlotStartY + 190, InnerW(i), PilotHitHeight(i)),
                    Kind = HitKind.Pilot,
                    Index = i
                });
            }

            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[0], "Confirm", 200, ConfirmY),
                Kind = HitKind.Confirm
            });
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[0], "Cancel", 420, ConfirmY),
                Kind = HitKind.Cancel
            });

            if (_openShipSlot < 0 || _openShipSlot >= SlotCount)
                return;

            _dropdownItems.Add(0);
            for (int i = 0; i < _availableShips.Count; i++)
            {
                int selection = i + 1;
                if (selection == _shipSelection[_openShipSlot] || !IsShipAlreadySelected(selection, _openShipSlot))
                    _dropdownItems.Add(selection);
            }

            var viewport = _game.GraphicsDevice.Viewport;
            int needed = PlateW(_openShipSlot);
            for (int i = 0; i < _dropdownItems.Count; i++)
            {
                int entry = (int)Math.Ceiling(DropdownEntryWidth(_dropdownItems[i]) + 16f);
                if (entry > needed)
                    needed = entry;
            }
            int panelW = needed;
            int panelX = PlateX(_openShipSlot);
            if (panelX + panelW > viewport.Width)
                panelX = viewport.Width - panelW;
            if (panelX < 0)
            {
                panelX = 0;
                if (panelW > viewport.Width)
                    panelW = viewport.Width;
            }
            float textMax = panelW - 16f;
            if (textMax < 20f)
                textMax = 20f;
            float line = LineHeight();
            var rowHeights = new List<int>();
            int panelHeight = 8;
            for (int i = 0; i < _dropdownItems.Count; i++)
            {
                int lines = DropdownLineCount(_dropdownItems[i], textMax);
                int rowHeight = lines * (int)Math.Ceiling(line) + 4;
                rowHeights.Add(rowHeight);
                panelHeight += rowHeight;
            }
            int panelY = SlotStartY + ShipHitHeight(_openShipSlot) + 6;
            if (panelY + panelHeight > viewport.Height - 8)
                panelY = Math.Max(8, viewport.Height - 8 - panelHeight);
            _dropdownBounds = new Rectangle(panelX, panelY, panelW, panelHeight);
            int rowY = panelY + 4;
            for (int i = 0; i < _dropdownItems.Count; i++)
            {
                _dropdownRows.Add(new Rectangle(panelX + 4, rowY, panelW - 8, rowHeights[i]));
                rowY += rowHeights[i];
            }
        }

        private int DropdownRowAt(Point cursor)
        {
            if (_openShipSlot < 0)
                return -1;
            for (int i = 0; i < _dropdownRows.Count; i++)
            {
                if (_dropdownRows[i].Contains(cursor))
                    return i;
            }
            return -1;
        }

        private string ShipListName(Ship ship)
        {
            if (ship == null)
                return "NONE";
            return ship.DisplayName();
        }

        private string ShipSlotName(Ship ship)
        {
            if (ship == null)
                return "NONE";
            if (!string.IsNullOrEmpty(ship.Identifier))
                return ship.Identifier;
            if (!string.IsNullOrEmpty(ship.Name))
                return ship.Name;
            return "NONE";
        }

        private string PilotLabel(int slot)
        {
            Pilot pilot = SelectedPilot(slot);
            if (pilot == null)
                return "NONE";
            return pilot.PilotCallsign;
        }

        private Ship SelectedShip(int slot)
        {
            if (slot < 0 || slot >= SlotCount)
                return null;
            int index = _shipSelection[slot] - 1;
            if (index < 0 || index >= _availableShips.Count)
                return null;
            return _availableShips[index];
        }

        private Pilot SelectedPilot(int slot)
        {
            if (slot < 0 || slot >= SlotCount)
                return null;
            int index = _pilotSelection[slot] - 1;
            if (index < 0 || index >= _availablePilots.Count)
                return null;
            return _availablePilots[index];
        }

        private void ChangeShip(int slot, int delta)
        {
            int max = _availableShips.Count; // 0 = NONE, 1..N = ships
            if (max == 0) return;

            int current = _shipSelection[slot];
            int attempts = 0;

            do
            {
                current += delta;
                if (current < 0) current = max;
                if (current > max) current = 0;

                attempts++;
                if (attempts > max + 1) break;

            } while (current != 0 && IsShipAlreadySelected(current, slot));

            _shipSelection[slot] = current;
        }

        private void ChangePilot(int slot, int delta)
        {
            int max = _availablePilots.Count;
            if (max == 0) return;

            int current = _pilotSelection[slot];
            int attempts = 0;

            do
            {
                current += delta;
                if (current < 0) current = max;
                if (current > max) current = 0;

                attempts++;
                if (attempts > max + 1) break;

            } while (current != 0 && IsPilotAlreadySelected(current, slot));

            _pilotSelection[slot] = current;
        }

        private bool IsShipAlreadySelected(int selectionIndex, int currentSlot)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (i == currentSlot) continue;
                if (_shipSelection[i] == selectionIndex)
                    return true;
            }
            return false;
        }

        private bool IsPilotAlreadySelected(int selectionIndex, int currentSlot)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (i == currentSlot) continue;
                if (_pilotSelection[i] == selectionIndex)
                    return true;
            }
            return false;
        }

        private bool HasUnreadyShip()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                Ship ship = SelectedShip(i);
                if (ship != null && !ship.IsFlightCapable())
                    return true;
            }
            return false;
        }

        private bool CanConfirm()
        {
            bool anyShip = false;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_shipSelection[i] > 0)
                {
                    anyShip = true;
                    if (_pilotSelection[i] == 0)
                        return false;
                    Ship ship = SelectedShip(i);
                    if (ship != null && !ship.IsFlightCapable())
                        return false;
                }
            }
            return anyShip;
        }

        private void RestoreLastSquadron()
        {
            CompanyRecord company = _game.Company;
            Ship[] ships = company.LastSquadronShips;
            Pilot[] pilots = company.LastSquadronPilots;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (ships != null && slot < ships.Length && ships[slot] != null)
                {
                    int index = _availableShips.IndexOf(ships[slot]);
                    if (index >= 0 && !IsShipAlreadySelected(index + 1, slot))
                        _shipSelection[slot] = index + 1;
                }
                if (pilots != null && slot < pilots.Length && pilots[slot] != null)
                {
                    int index = _availablePilots.IndexOf(pilots[slot]);
                    if (index >= 0 && !IsPilotAlreadySelected(index + 1, slot))
                        _pilotSelection[slot] = index + 1;
                }
            }
        }

        private void ConfirmDeployment()
        {
            CompanyRecord company = _game.Company;
            company.DeployedShips.Clear();
            company.DeployedPilots.Clear();
            if (company.LastSquadronShips == null || company.LastSquadronShips.Length != SlotCount)
                company.LastSquadronShips = new Ship[SlotCount];
            if (company.LastSquadronPilots == null || company.LastSquadronPilots.Length != SlotCount)
                company.LastSquadronPilots = new Pilot[SlotCount];

            for (int i = 0; i < SlotCount; i++)
            {
                Ship ship = SelectedShip(i);
                Pilot pilot = SelectedPilot(i);
                company.LastSquadronShips[i] = ship;
                company.LastSquadronPilots[i] = pilot;
                if (ship != null && pilot != null)
                {
                    company.DeployedShips.Add(ship);
                    company.DeployedPilots.Add(pilot);
                }
            }

            company.ActiveMission = _mission;
            company.ActiveMissionCard = _mission.FirstUnresolvedIndex();
            if (company.ActiveMissionCard < (_mission.CardDeck == null ? 0 : _mission.CardDeck.Count))
                EffectRegistry.ClearRegistry();
            _game.ChangeScreen(new OperationsScreen(_game, _fonts));
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        private void ClaimKeys()
        {
            _keysOwn = true;
            _hasHover = false;
            _dropdownHover = -1;
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;
            DrawMissionsBackdrop(spriteBatch, width, height);
            DrawPairPlates(spriteBatch);

            string title = "Select Squadron.";
            Vector2 titleSize = _fonts[0].MeasureString(title);
            spriteBatch.DrawString(_fonts[0], title, new Vector2((width - titleSize.X) / 2f, 30), Color.White);
            spriteBatch.DrawString(_fonts[0], _mission.Name, new Vector2(width / 2 - 100, 70), Color.CornflowerBlue);

            for (int i = 0; i < SlotCount; i++)
                DrawShipSlot(spriteBatch, i);

            for (int i = 0; i < SlotCount; i++)
                DrawPilotSlot(spriteBatch, i);

            bool canConfirm = CanConfirm();
            Rectangle confirmArea = UiChrome.Measure(_fonts[0], "Confirm", 200, ConfirmY);
            Rectangle cancelArea = UiChrome.Measure(_fonts[0], "Cancel", 420, ConfirmY);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[0], "Confirm", confirmArea,
                _hasHover && _hover.Kind == HitKind.Confirm, _keysOwn && _focus == FocusConfirm, canConfirm);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[0], "Cancel", cancelArea,
                _hasHover && _hover.Kind == HitKind.Cancel, _keysOwn && _focus == FocusCancel);

            spriteBatch.DrawString(_fonts[0], "L/R Switch slot   |   U/D Cycle ship or pilot   |   Click a ship slot to list it   |   Enter Confirm   |   Esc Back",
                new Vector2(60, HintY), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);

            if (HasUnreadyShip())
            {
                spriteBatch.DrawString(_fonts[0], "A slotted ship is not ready for flight", new Vector2(60, WarnY), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }
            else if (!canConfirm)
            {
                spriteBatch.DrawString(_fonts[0], "At least one ship + matching pilot required", new Vector2(60, WarnY), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }

            DrawShipDropdown(spriteBatch);
            DrawHoverPopup(spriteBatch, viewport);
        }

        private void DrawMissionsBackdrop(SpriteBatch spriteBatch, int width, int height)
        {
            if (_missions == null || _missions.Width < 1 || _missions.Height < 1)
                return;
            var panel = new Rectangle(0, 0, width, height);
            float scale = Math.Max(panel.Width / (float)_missions.Width, panel.Height / (float)_missions.Height);
            float destW = _missions.Width * scale;
            float destH = _missions.Height * scale;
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
            if (srcX + srcW > _missions.Width)
                srcW = _missions.Width - srcX;
            if (srcY + srcH > _missions.Height)
                srcH = _missions.Height - srcY;
            if (srcW < 1f || srcH < 1f)
                return;
            var source = new Rectangle(
                (int)Math.Round(srcX),
                (int)Math.Round(srcY),
                Math.Max(1, (int)Math.Round(srcW)),
                Math.Max(1, (int)Math.Round(srcH)));
            if (source.Right > _missions.Width)
                source.Width = _missions.Width - source.X;
            if (source.Bottom > _missions.Height)
                source.Height = _missions.Height - source.Y;
            if (source.Width < 1 || source.Height < 1)
                return;
            spriteBatch.Draw(_missions, panel, source, Color.White);
        }

        private int ScreenWidth => _game.GraphicsDevice.Viewport.Width;

        private int ColumnX(int index)
        {
            return index * ScreenWidth / SlotCount;
        }

        private int ColumnW(int index)
        {
            return (index + 1) * ScreenWidth / SlotCount - ColumnX(index);
        }

        private int PlateX(int index)
        {
            return ColumnX(index) + 2;
        }

        private int PlateW(int index)
        {
            int width = ColumnW(index) - 4;
            return width < 1 ? 1 : width;
        }

        private float InnerX(int slot)
        {
            return PlateX(slot) + ColumnPad;
        }

        private float InnerW(int slot)
        {
            float width = PlateW(slot) - ColumnPad * 2f;
            return width < 40f ? 40f : width;
        }

        private float LineHeight()
        {
            return _fonts[0].MeasureString("Ay").Y * SlotScale;
        }

        private float ScaledWidth(string text)
        {
            return _fonts[0].MeasureString(string.IsNullOrEmpty(text) ? " " : text).X * SlotScale;
        }

        private void DrawPairPlates(SpriteBatch spriteBatch)
        {
            if (_pixel == null || _fonts == null || _fonts[0] == null)
                return;
            const int pad = 8;
            for (int i = 0; i < SlotCount; i++)
            {
                int w = PlateW(i);
                if (w < 1)
                    continue;
                int shipBottom = SlotStartY + ShipHitHeight(i);
                int pilotBottom = SlotStartY + 190 + PilotHitHeight(i);
                int top = SlotStartY - pad;
                int bottom = Math.Max(shipBottom, pilotBottom) + pad;
                if (bottom <= top)
                    continue;
                var rect = new Rectangle(PlateX(i), top, w, bottom - top);
                spriteBatch.Draw(_pixel, rect, Color.Black * 0.75f);
                DrawRect(spriteBatch, rect, new Color(64, 68, 76));
            }
        }

        private int ShipHitHeight(int slot)
        {
            Ship ship = SelectedShip(slot);
            bool warn = ship != null && (!ship.IsFlightCapable() || ship.HasWearDamage());
            float budget = NameBudget(slot, ship != null, warn);
            int lines = WrapLine(_fonts[0], ShipSlotName(ship), budget, SlotScale).Count;
            float height = lines * LineHeight();
            if (ship != null && ShipSprites.IconSize > height)
                height = ShipSprites.IconSize;
            return (int)Math.Ceiling(height);
        }

        private int PilotHitHeight(int slot)
        {
            float budget = InnerW(slot) - PilotScaledWidth("[ ") * 2f;
            if (budget < 20f)
                budget = 20f;
            int lines = WrapLine(_fonts[0], PilotLabel(slot), budget, PilotScale).Count;
            return Math.Max(1, (int)Math.Ceiling(lines * PilotLineHeight()));
        }

        private float NameBudget(int slot, bool icon, bool warn)
        {
            float budget = InnerW(slot) - ScaledWidth("[ ") * 2f;
            if (icon)
                budget -= ShipSprites.IconSize + 4f;
            if (warn)
                budget -= ScaledWidth("[!] ");
            return budget < 20f ? 20f : budget;
        }

        private void DrawShipSlot(SpriteBatch spriteBatch, int slot)
        {
            bool focused = _keysOwn && _focus == slot;
            bool lit = focused || (_hasHover && _hover.Kind == HitKind.Ship && _hover.Index == slot);
            float y = SlotStartY;
            Color color = lit ? Color.Yellow : Color.LightGray;
            Ship ship = SelectedShip(slot);
            bool warn = ship != null && (!ship.IsFlightCapable() || ship.HasWearDamage());
            Color warnColor = ship != null && !ship.IsFlightCapable() ? Color.Red : Color.Yellow;
            Color nameColor = ship != null && !ship.IsFlightCapable() ? Color.Gray : color;
            string label = ShipSlotName(ship);
            float x = InnerX(slot);
            x = DrawScaled(spriteBatch, focused ? "[ " : "  ", x, y, color);
            if (ship != null)
            {
                float iconY = y + (LineHeight() - ShipSprites.IconSize) * 0.5f;
                ShipSprites.DrawIcon(spriteBatch, _game.Content, ship.Sprite, new Vector2(x, iconY));
                x += ShipSprites.IconSize + 4f;
            }
            if (warn)
                x = DrawScaled(spriteBatch, "[!] ", x, y, warnColor);
            float budget = NameBudget(slot, ship != null, warn);
            List<string> lines = WrapLine(_fonts[0], label, budget, SlotScale);
            DrawWrapped(spriteBatch, lines, x, y, nameColor);
            if (lines.Count > 0)
                DrawScaled(spriteBatch, focused ? " ]" : "  ", x + ScaledWidth(lines[0]), y, color);
        }

        private void DrawPilotSlot(SpriteBatch spriteBatch, int slot)
        {
            bool focused = _keysOwn && _focus == (slot + SlotCount);
            bool lit = focused || (_hasHover && _hover.Kind == HitKind.Pilot && _hover.Index == slot);
            Color color = lit ? Color.Yellow : Color.LightGray;
            float budget = InnerW(slot) - PilotScaledWidth("[ ") * 2f;
            if (budget < 20f)
                budget = 20f;
            float x = InnerX(slot);
            float y = SlotStartY + 190;
            x = DrawPilotScaled(spriteBatch, focused ? "[ " : "  ", x, y, color);
            List<string> lines = WrapLine(_fonts[0], PilotLabel(slot), budget, PilotScale);
            DrawPilotWrapped(spriteBatch, lines, x, y, color);
            if (lines.Count > 0)
                DrawPilotScaled(spriteBatch, focused ? " ]" : "  ", x + PilotScaledWidth(lines[0]), y, color);
        }

        private void DrawWrapped(SpriteBatch spriteBatch, List<string> lines, float x, float y, Color color)
        {
            float lineH = LineHeight();
            for (int i = 0; i < lines.Count; i++)
                DrawScaled(spriteBatch, lines[i], x, y + i * lineH, color);
        }

        private void DrawShipDropdown(SpriteBatch spriteBatch)
        {
            if (_openShipSlot < 0 || _pixel == null || _dropdownBounds.Width <= 0)
                return;

            spriteBatch.Draw(_pixel, _dropdownBounds, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, _dropdownBounds, Color.LightGray);
            for (int i = 0; i < _dropdownItems.Count && i < _dropdownRows.Count; i++)
            {
                Rectangle row = _dropdownRows[i];
                if (i == _dropdownHover)
                    spriteBatch.Draw(_pixel, row, Color.Yellow * 0.16f);
                Ship ship = null;
                int selection = _dropdownItems[i];
                if (selection > 0 && selection <= _availableShips.Count)
                    ship = _availableShips[selection - 1];
                Color name = i == _dropdownHover ? Color.Yellow : Color.LightGray;
                bool warn = ship != null && (!ship.IsFlightCapable() || ship.HasWearDamage());
                Color warnColor = ship != null && !ship.IsFlightCapable() ? Color.Red : Color.Yellow;
                Color nameColor = ship != null && !ship.IsFlightCapable() ? Color.Gray : name;
                float x = row.X + 4;
                float y = row.Y + 2;
                if (warn)
                    x = DrawScaled(spriteBatch, "[!] ", x, y, warnColor);
                float budget = row.Width - 8f - (warn ? ScaledWidth("[!] ") : 0f);
                if (budget < 20f)
                    budget = 20f;
                string label = ship == null ? "NONE" : ShipListName(ship);
                DrawWrapped(spriteBatch, WrapLine(_fonts[0], label, budget, SlotScale), x, y, nameColor);
            }
        }

        private float DropdownEntryWidth(int selection)
        {
            Ship ship = selection > 0 && selection <= _availableShips.Count ? _availableShips[selection - 1] : null;
            bool warn = ship != null && (!ship.IsFlightCapable() || ship.HasWearDamage());
            string label = ship == null ? "NONE" : ShipListName(ship);
            float width = ScaledWidth(label);
            if (warn)
                width += ScaledWidth("[!] ");
            return width;
        }

        private int DropdownLineCount(int selection, float rowInnerWidth)
        {
            Ship ship = selection > 0 && selection <= _availableShips.Count ? _availableShips[selection - 1] : null;
            bool warn = ship != null && (!ship.IsFlightCapable() || ship.HasWearDamage());
            float budget = rowInnerWidth - (warn ? ScaledWidth("[!] ") : 0f);
            if (budget < 20f)
                budget = 20f;
            string label = ship == null ? "NONE" : ShipListName(ship);
            return WrapLine(_fonts[0], label, budget, SlotScale).Count;
        }

        private void DrawHoverPopup(SpriteBatch spriteBatch, Viewport viewport)
        {
            if (_pixel == null || _openShipSlot >= 0 || !_hasHover)
            {
                _schematic.Hide();
                return;
            }

            if (_hover.Kind == HitKind.Ship)
            {
                Ship ship = SelectedShip(_hover.Index);
                if (ship == null || ship.components == null || ship.components.Count < 4 || ship.components.Count > 6)
                {
                    _schematic.Hide();
                    return;
                }
                DrawShipPopup(spriteBatch, viewport, ship, ButtonBounds(HitKind.Ship, _hover.Index));
                return;
            }

            _schematic.Hide();
            if (_hover.Kind == HitKind.Pilot)
            {
                Pilot pilot = SelectedPilot(_hover.Index);
                if (pilot != null)
                    DrawPilotPopup(spriteBatch, viewport, pilot, ButtonBounds(HitKind.Pilot, _hover.Index));
            }
        }

        private Rectangle ButtonBounds(HitKind kind, int index)
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_buttons[i].Kind == kind && _buttons[i].Index == index)
                    return _buttons[i].Area;
            }
            return Rectangle.Empty;
        }

        private void DrawShipPopup(SpriteBatch spriteBatch, Viewport viewport, Ship ship, Rectangle anchor)
        {
            if (_fonts == null || _fonts.Length < 2 || _fonts[1] == null)
                return;

            int side = ShipSchematicView.HangarChevronSide(viewport.Width, viewport.Height) / 2;
            if (side < 140)
                side = 140;

            float textW = 0f;
            for (int i = 0; i < ship.components.Count; i++)
            {
                ShipComponent part = ship.components[i];
                if (part == null || string.IsNullOrEmpty(part.Name))
                    continue;
                float width = _fonts[1].MeasureString(ShipSchematicView.CompactComponentName(part.Name)).X;
                if (width > textW)
                    textW = width;
            }

            int panelW = (int)Math.Ceiling(MathF.Max(side + 48f, textW + 28f));
            int panelH = side + 32;
            Rectangle panel = PlacePopup(viewport, anchor, panelW, panelH);
            spriteBatch.Draw(_pixel, panel, new Color(8, 10, 16) * 0.92f);
            DrawRect(spriteBatch, panel, new Color(96, 108, 124));
            float centerX = panel.X + panel.Width * 0.5f;
            float centerY = panel.Y + panel.Height * 0.5f;
            _schematic.Draw(spriteBatch, ship, centerX, centerY, side, true);
        }

        private void DrawPilotPopup(SpriteBatch spriteBatch, Viewport viewport, Pilot pilot, Rectangle anchor)
        {
            if (_fonts == null || _fonts.Length < 2 || _fonts[1] == null || pilot == null)
                return;

            pilot.Behaviors.Sort();
            string callsign = string.IsNullOrWhiteSpace(pilot.PilotCallsign) ? "Unknown" : pilot.PilotCallsign;
            string personal = pilot.PersonalName();
            const float nameScale = 0.8f;
            var lines = new List<(string Text, Color Color)>();
            lines.Add(("Experience: " + pilot.Experience.ToString("N0"), Color.White));
            for (int i = 0; i < pilot.Behaviors.Count; i++)
            {
                int behavior = pilot.Behaviors[i];
                bool isDefault = behavior == pilot.DefaultBehavior;
                string line = NpcPilot.BehaviorName(behavior);
                if (isDefault)
                    line += "   (default)";
                lines.Add((line, isDefault ? Color.Yellow : Color.LightGray));
            }

            float textW = _fonts[1].MeasureString(callsign).X;
            float lineH = _fonts[1].MeasureString("Ay").Y;
            if (personal.Length > 0)
            {
                float nameW = _fonts[1].MeasureString(personal).X * nameScale;
                if (nameW > textW)
                    textW = nameW;
            }
            for (int i = 0; i < lines.Count; i++)
            {
                float width = _fonts[1].MeasureString(lines[i].Text).X;
                if (width > textW)
                    textW = width;
            }

            int panelW = (int)Math.Ceiling(textW) + 28;
            if (panelW < 160)
                panelW = 160;
            int step = (int)Math.Ceiling(lineH) + 6;
            int header = (int)Math.Ceiling(lineH);
            if (personal.Length > 0)
                header += 2 + (int)Math.Ceiling(lineH * nameScale);
            int panelH = 16 + header + 6 + lines.Count * step;
            Rectangle panel = PlacePopup(viewport, anchor, panelW, panelH);
            spriteBatch.Draw(_pixel, panel, new Color(8, 10, 16) * 0.92f);
            DrawRect(spriteBatch, panel, new Color(96, 108, 124));
            float y = panel.Y + 8;
            spriteBatch.DrawString(_fonts[1], callsign, new Vector2(panel.X + 14, y), Color.White);
            y += lineH;
            if (personal.Length > 0)
            {
                y += 2f;
                spriteBatch.DrawString(_fonts[1], personal, new Vector2(panel.X + 14, y), Color.Gray,
                    0f, Vector2.Zero, nameScale, SpriteEffects.None, 0f);
                y += lineH * nameScale;
            }
            y += 6f;
            for (int i = 0; i < lines.Count; i++)
            {
                spriteBatch.DrawString(_fonts[1], lines[i].Text, new Vector2(panel.X + 14, y), lines[i].Color);
                y += step;
            }
        }

        // Keep the popup off the hovered slot. Covering that slot would dismiss it.
        private static Rectangle PlacePopup(Viewport viewport, Rectangle anchor, int panelW, int panelH)
        {
            const int gap = 8;
            int y = anchor.IsEmpty ? gap : anchor.Y;
            if (y + panelH > viewport.Height - gap)
                y = viewport.Height - gap - panelH;
            if (y < gap)
                y = gap;

            if (!anchor.IsEmpty)
            {
                int rightX = anchor.Right + gap;
                if (rightX + panelW <= viewport.Width - gap)
                {
                    Rectangle right = new Rectangle(rightX, y, panelW, panelH);
                    if (!right.Intersects(anchor))
                        return right;
                }

                int leftX = anchor.X - gap - panelW;
                if (leftX >= gap)
                {
                    Rectangle left = new Rectangle(leftX, y, panelW, panelH);
                    if (!left.Intersects(anchor))
                        return left;
                }
            }

            int x = anchor.IsEmpty ? gap : anchor.X;
            if (x + panelW > viewport.Width - gap)
                x = viewport.Width - gap - panelW;
            if (x < gap)
                x = gap;

            if (!anchor.IsEmpty)
            {
                int belowY = anchor.Bottom + gap;
                if (belowY + panelH <= viewport.Height - gap)
                {
                    Rectangle below = new Rectangle(x, belowY, panelW, panelH);
                    if (!below.Intersects(anchor))
                        return below;
                }

                int aboveY = anchor.Y - gap - panelH;
                if (aboveY >= gap)
                {
                    Rectangle above = new Rectangle(x, aboveY, panelW, panelH);
                    if (!above.Intersects(anchor))
                        return above;
                }
            }

            return new Rectangle(x, y, panelW, panelH);
        }

        private static List<string> WrapLine(SpriteFont font, string text, float maxWidth, float scale)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text) || font == null)
            {
                lines.Add("");
                return lines;
            }
            if (maxWidth < 20f)
                maxWidth = 20f;
            if (font.MeasureString(text).X * scale <= maxWidth)
            {
                lines.Add(text);
                return lines;
            }

            int start = 0;
            while (start < text.Length)
            {
                if (lines.Count > 0)
                {
                    while (start < text.Length && text[start] == ' ')
                        start++;
                }
                if (start >= text.Length)
                    break;

                int best = start + 1;
                int lastSpace = -1;
                for (int end = start + 1; end <= text.Length; end++)
                {
                    string slice = text.Substring(start, end - start);
                    if (font.MeasureString(slice).X * scale > maxWidth)
                        break;
                    best = end;
                    if (text[end - 1] == ' ')
                        lastSpace = end;
                }

                int cut = best;
                if (best < text.Length && lastSpace > start)
                    cut = lastSpace;
                if (cut <= start)
                    cut = start + 1;
                string line = text.Substring(start, cut - start).TrimEnd();
                if (line.Length > 0)
                    lines.Add(line);
                start = cut;
            }

            if (lines.Count == 0)
                lines.Add(text);
            return lines;
        }

        private float PilotLineHeight()
        {
            return _fonts[0].MeasureString("Ay").Y * PilotScale;
        }

        private float PilotScaledWidth(string text)
        {
            return _fonts[0].MeasureString(string.IsNullOrEmpty(text) ? " " : text).X * PilotScale;
        }

        private float DrawPilotScaled(SpriteBatch spriteBatch, string text, float x, float y, Color color)
        {
            spriteBatch.DrawString(_fonts[0], text, new Vector2(x, y), color, 0f, Vector2.Zero, PilotScale, SpriteEffects.None, 0f);
            return x + _fonts[0].MeasureString(text).X * PilotScale;
        }

        private void DrawPilotWrapped(SpriteBatch spriteBatch, List<string> lines, float x, float y, Color color)
        {
            float lineH = PilotLineHeight();
            for (int i = 0; i < lines.Count; i++)
                DrawPilotScaled(spriteBatch, lines[i], x, y + i * lineH, color);
        }

        private float DrawScaled(SpriteBatch spriteBatch, string text, float x, float y, Color color)
        {
            spriteBatch.DrawString(_fonts[0], text, new Vector2(x, y), color, 0f, Vector2.Zero, SlotScale, SpriteEffects.None, 0f);
            return x + _fonts[0].MeasureString(text).X * SlotScale;
        }

        private void DrawRect(SpriteBatch spriteBatch, Rectangle rect, Color color)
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
