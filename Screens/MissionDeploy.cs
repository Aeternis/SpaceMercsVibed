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
        const int SlotStartY = 130;
        const int SlotX = 60;
        const int SlotStride = 180;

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
        private Texture2D _pixel;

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
            if ((up || down || left || right) && _openShipSlot >= 0)
                _openShipSlot = -1;

            // Arrows are reversed from the old screen: left/right move between slots,
            // up/down cycle the ship or pilot in the focused slot. No dropdown for keys.
            if (left)
                _focus = Math.Max(0, _focus - 1);
            if (right)
                _focus = Math.Min(FocusCancel, _focus + 1);
            if (up)
            {
                if (_focus < SlotCount) ChangeShip(_focus, -1);
                else if (_focus < FocusConfirm) ChangePilot(_focus - SlotCount, -1);
            }
            if (down)
            {
                if (_focus < SlotCount) ChangeShip(_focus, 1);
                else if (_focus < FocusConfirm) ChangePilot(_focus - SlotCount, 1);
            }

            LayoutButtons();
            int dropdownRow = DropdownRowAt(mouse.Position);
            _dropdownHover = dropdownRow;
            bool onDropdown = _openShipSlot >= 0 && _dropdownBounds.Contains(mouse.Position);

            int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
            _hasHover = hit >= 0 && !onDropdown;
            if (_hasHover)
                _hover = _buttons[hit];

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
            else if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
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
                string ship = ShipMarkedLabel(i);
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MeasureStable(_fonts[0], "[ " + ship + " ]", "  " + ship + "  ", SlotX + i * SlotStride, SlotStartY, SlotScale),
                    Kind = HitKind.Ship,
                    Index = i
                });

                string pilot = PilotLabel(i);
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MeasureStable(_fonts[0], "[ " + pilot + " ]", "  " + pilot + "  ", SlotX + i * SlotStride, SlotStartY + 190, SlotScale),
                    Kind = HitKind.Pilot,
                    Index = i
                });
            }

            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[0], "> Confirm <", "  Confirm  ", 200, 480),
                Kind = HitKind.Confirm
            });
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[0], "> Cancel <", "  Cancel  ", 420, 480),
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

            float textWidth = _fonts[0].MeasureString("NONE").X;
            for (int i = 0; i < _dropdownItems.Count; i++)
            {
                float width = _fonts[0].MeasureString(DropdownText(_dropdownItems[i])).X;
                if (width > textWidth)
                    textWidth = width;
            }

            int panelWidth = (int)Math.Ceiling(textWidth * SlotScale) + 20;
            if (panelWidth < 150)
                panelWidth = 150;
            float line = _fonts[0].MeasureString("Ay").Y * SlotScale;
            int rowHeight = (int)Math.Ceiling(line) + 4;
            int panelHeight = _dropdownItems.Count * rowHeight + 8;
            var viewport = _game.GraphicsDevice.Viewport;
            int panelX = SlotX + _openShipSlot * SlotStride;
            int panelY = SlotStartY + (int)Math.Ceiling(line) + 6;
            if (panelX + panelWidth > viewport.Width - 12)
                panelX = viewport.Width - 12 - panelWidth;
            if (panelX < 8)
                panelX = 8;
            _dropdownBounds = new Rectangle(panelX, panelY, panelWidth, panelHeight);
            for (int i = 0; i < _dropdownItems.Count; i++)
            {
                _dropdownRows.Add(new Rectangle(panelX + 4, panelY + 4 + i * rowHeight, panelWidth - 8, rowHeight));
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
            if (!string.IsNullOrEmpty(ship.Name))
                return ship.Name;
            return ship.Identifier;
        }

        private string ShipMarkedLabel(int slot)
        {
            Ship ship = SelectedShip(slot);
            if (ship == null)
                return "NONE";
            if (!ship.IsFlightCapable() || ship.HasWearDamage())
                return "[!] " + ShipListName(ship);
            return ShipListName(ship);
        }

        private string DropdownText(int selection)
        {
            if (selection <= 0 || selection > _availableShips.Count)
                return "NONE";
            Ship ship = _availableShips[selection - 1];
            if (!ship.IsFlightCapable() || ship.HasWearDamage())
                return "[!] " + ShipListName(ship);
            return ShipListName(ship);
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

        public void Draw(SpriteBatch spriteBatch)
        {
            LayoutButtons();
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;

            spriteBatch.DrawString(_fonts[0], "DEPLOY FORCES", new Vector2(width / 2 - 90, 30), Color.White);
            spriteBatch.DrawString(_fonts[0], _mission.Name, new Vector2(width / 2 - 100, 70), Color.CornflowerBlue);

            spriteBatch.DrawString(_fonts[0], "Ships", new Vector2(80, SlotStartY - 30), Color.LightBlue);
            spriteBatch.DrawString(_fonts[0], "Pilots", new Vector2(80, SlotStartY + 160), Color.LightBlue);

            for (int i = 0; i < SlotCount; i++)
                DrawShipSlot(spriteBatch, i);

            for (int i = 0; i < SlotCount; i++)
            {
                bool focused = _focus == (i + SlotCount);
                bool lit = focused || (_hasHover && _hover.Kind == HitKind.Pilot && _hover.Index == i);
                string label = PilotLabel(i);
                Color c = lit ? Color.Yellow : Color.LightGray;
                string text = focused ? "[ " + label + " ]" : "  " + label + "  ";
                spriteBatch.DrawString(_fonts[0], text, new Vector2(SlotX + i * SlotStride, SlotStartY + 190), c, 0f, Vector2.Zero, SlotScale, SpriteEffects.None, 0f);
            }

            bool canConfirm = CanConfirm();
            bool confirmFocused = _focus == FocusConfirm;
            bool confirmLit = confirmFocused || (_hasHover && _hover.Kind == HitKind.Confirm);
            bool cancelFocused = _focus == FocusCancel;
            bool cancelLit = cancelFocused || (_hasHover && _hover.Kind == HitKind.Cancel);

            Color confirmColor = !canConfirm ? Color.DarkGray : (confirmLit ? Color.Yellow : Color.LightGreen);
            string confirmText = confirmFocused ? "> Confirm <" : "  Confirm  ";
            spriteBatch.DrawString(_fonts[0], confirmText, new Vector2(200, 480), confirmColor);

            Color cancelColor = cancelLit ? Color.Yellow : Color.LightGray;
            string cancelText = cancelFocused ? "> Cancel <" : "  Cancel  ";
            spriteBatch.DrawString(_fonts[0], cancelText, new Vector2(420, 480), cancelColor);

            DrawShipDropdown(spriteBatch);

            spriteBatch.DrawString(_fonts[0], "L/R Switch slot   |   U/D Cycle ship or pilot   |   Click a ship slot to list it   |   Enter Confirm   |   Esc Back",
                new Vector2(60, 540), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);

            if (HasUnreadyShip())
            {
                spriteBatch.DrawString(_fonts[0], "A slotted ship is not ready for flight", new Vector2(60, 570), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }
            else if (!canConfirm)
            {
                spriteBatch.DrawString(_fonts[0], "At least one ship + matching pilot required", new Vector2(60, 570), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }
        }

        private void DrawShipSlot(SpriteBatch spriteBatch, int slot)
        {
            bool focused = _focus == slot;
            bool lit = focused || (_hasHover && _hover.Kind == HitKind.Ship && _hover.Index == slot);
            float x = SlotX + slot * SlotStride;
            float y = SlotStartY;
            Color color = lit ? Color.Yellow : Color.LightGray;
            x = DrawScaled(spriteBatch, focused ? "[ " : "  ", x, y, color);
            x = DrawShipName(spriteBatch, SelectedShip(slot), x, y, color);
            DrawScaled(spriteBatch, focused ? " ]" : "  ", x, y, color);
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
                DrawShipName(spriteBatch, ship, row.X + 4, row.Y + 1, name);
            }
        }

        // Unflyable craft get a red mark and a grey name. Worn craft get a yellow mark.
        private float DrawShipName(SpriteBatch spriteBatch, Ship ship, float x, float y, Color nameColor)
        {
            if (ship == null)
                return DrawScaled(spriteBatch, "NONE", x, y, nameColor);
            if (!ship.IsFlightCapable())
            {
                x = DrawScaled(spriteBatch, "[!] ", x, y, Color.Red);
                return DrawScaled(spriteBatch, ShipListName(ship), x, y, Color.Gray);
            }
            if (ship.HasWearDamage())
            {
                x = DrawScaled(spriteBatch, "[!] ", x, y, Color.Yellow);
                return DrawScaled(spriteBatch, ShipListName(ship), x, y, nameColor);
            }
            return DrawScaled(spriteBatch, ShipListName(ship), x, y, nameColor);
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
