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
        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;
        private readonly Mission _mission;

        // 0-5 = ships, 6-11 = pilots, 12 = Confirm, 13 = Cancel
        private int _focus = 0;
        private int[] _shipSelection = new int[6];   // index into available ships + 1 (0 = NONE)
        private int[] _pilotSelection = new int[6];  // index into available pilots + 1 (0 = NONE)

        private List<Ship> _availableShips;
        private List<Pilot> _availablePilots;

        private KeyboardState _prevKeyboard;

        public MissionDeployScreen(SpaceMercsGame game, SpriteFont[] fonts, Mission mission)
        {
            _game = game;
            _fonts = fonts;
            _mission = mission;

            // Initialize all to NONE
            for (int i = 0; i < 6; i++)
            {
                _shipSelection[i] = 0;
                _pilotSelection[i] = 0;
            }
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();

            // Ships not currently deployed
            _availableShips = _game.Company.Ships
                .Where(s => !_game.Company.DeployedShips.Contains(s))
                .ToList();

            _availablePilots = _game.Company.Pilots
                .Where(p => !_game.Company.DeployedPilots.Contains(p))
                .ToList();
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();

            // Navigation
            if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                _focus = Math.Max(0, _focus - 1);
            if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                _focus = Math.Min(13, _focus + 1);

            if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A))
            {
                if (_focus < 6) ChangeShip(_focus, -1);
                else if (_focus < 12) ChangePilot(_focus - 6, -1);
            }
            if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D))
            {
                if (_focus < 6) ChangeShip(_focus, 1);
                else if (_focus < 12) ChangePilot(_focus - 6, 1);
            }

            if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
            {
                if (_focus == 12 && CanConfirm())
                {
                    ConfirmDeployment();
                }
                else if (_focus == 13)
                {
                    _game.ChangeScreen(new MissionsScreen(_game, _fonts));
                }
            }

            if (IsPressed(kb, Keys.Escape))
                _game.ChangeScreen(new MissionsScreen(_game, _fonts));

            _prevKeyboard = kb;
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
                // Stop if we looped all the way around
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
            // selectionIndex is 1-based into _availableShips
            for (int i = 0; i < 6; i++)
            {
                if (i == currentSlot) continue;
                if (_shipSelection[i] == selectionIndex)
                    return true;
            }
            return false;
        }

        private bool IsPilotAlreadySelected(int selectionIndex, int currentSlot)
        {
            for (int i = 0; i < 6; i++)
            {
                if (i == currentSlot) continue;
                if (_pilotSelection[i] == selectionIndex)
                    return true;
            }
            return false;
        }

        private bool CanConfirm()
        {
            bool anyShip = false;
            for (int i = 0; i < 6; i++)
            {
                if (_shipSelection[i] > 0)
                {
                    anyShip = true;
                    if (_pilotSelection[i] == 0) return false; // ship without pilot
                }
            }
            return anyShip;
        }

        private void ConfirmDeployment()
        {
            _game.Company.DeployedShips.Clear();
            _game.Company.DeployedPilots.Clear();

            for (int i = 0; i < 6; i++)
            {
                if (_shipSelection[i] > 0)
                {
                    var ship = _availableShips[_shipSelection[i] - 1];
                    var pilot = _availablePilots[_pilotSelection[i] - 1];

                    _game.Company.DeployedShips.Add(ship);
                    _game.Company.DeployedPilots.Add(pilot);
                }
            }

            _game.Company.ActiveMission = _mission;
            _game.Company.ActiveMissionCard = 0;          // ← important
            // Go to Overview (Operations is now available)
            _game.ChangeScreen(new OverviewScreen(_game, _fonts));
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;

            // Darken background slightly by drawing a title
            spriteBatch.DrawString(_fonts[0], "DEPLOY FORCES", new Vector2(width / 2 - 90, 30), Color.White);
            spriteBatch.DrawString(_fonts[0], _mission.Name, new Vector2(width / 2 - 100, 70), Color.CornflowerBlue);

            int startY = 130;
            int colWidth = 180;

            // Headers
            spriteBatch.DrawString(_fonts[0], "Ships", new Vector2(80, startY - 30), Color.LightBlue);
            spriteBatch.DrawString(_fonts[0], "Pilots", new Vector2(80, startY + 160), Color.LightBlue);

            // Ship dropdowns (top row)
            for (int i = 0; i < 6; i++)
            {
                bool focused = _focus == i;
                string label = _shipSelection[i] == 0
                    ? "NONE"
                    : _availableShips[_shipSelection[i] - 1].Name;

                if (string.IsNullOrEmpty(label)) label = _availableShips[_shipSelection[i] - 1].Identifier;

                Color c = focused ? Color.Yellow : Color.LightGray;
                string text = focused ? $"[ {label} ]" : $"  {label}  ";
                spriteBatch.DrawString(_fonts[0], text, new Vector2(60 + i * colWidth, startY), c, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
            }

            // Pilot dropdowns (bottom row)
            for (int i = 0; i < 6; i++)
            {
                bool focused = _focus == (i + 6);
                string label = _pilotSelection[i] == 0
                    ? "NONE"
                    : _availablePilots[_pilotSelection[i] - 1].PilotCallsign;

                Color c = focused ? Color.Yellow : Color.LightGray;
                string text = focused ? $"[ {label} ]" : $"  {label}  ";
                spriteBatch.DrawString(_fonts[0], text, new Vector2(60 + i * colWidth, startY + 190), c, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
            }

            // Confirm / Cancel
            bool canConfirm = CanConfirm();
            bool confirmFocused = _focus == 12;
            bool cancelFocused = _focus == 13;

            Color confirmColor = !canConfirm ? Color.DarkGray : (confirmFocused ? Color.Yellow : Color.LightGreen);
            string confirmText = confirmFocused ? "> Confirm <" : "  Confirm  ";
            spriteBatch.DrawString(_fonts[0], confirmText, new Vector2(200, 480), confirmColor);

            Color cancelColor = cancelFocused ? Color.Yellow : Color.LightGray;
            string cancelText = cancelFocused ? "> Cancel <" : "  Cancel  ";
            spriteBatch.DrawString(_fonts[0], cancelText, new Vector2(420, 480), cancelColor);

            // Hint
            spriteBatch.DrawString(_fonts[0], "L/R Change selection   |   U/D Move   |   Enter = Confirm/Cancel   |   Esc = Back",
                new Vector2(60, 540), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);

            if (!canConfirm)
            {
                spriteBatch.DrawString(_fonts[0], "At least one ship + matching pilot required", new Vector2(60, 570), Color.OrangeRed, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }
        }
    }
}