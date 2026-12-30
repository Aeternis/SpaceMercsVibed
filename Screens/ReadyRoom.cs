using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class ReadyRoomScreen : IScreen
    {
        private enum HitKind { Menu, Pilot, Back, Behavior }

        private struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private readonly List<HitButton> _buttons = new();
        private int _selectedIndex = 0;
        private bool _hasHover;
        private HitButton _hover;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;

        public ReadyRoomScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            if (_game.Company.Pilots.Count == 0)
                _selectedIndex = -1;
            else
                _selectedIndex = Math.Clamp(_selectedIndex, 0, _game.Company.Pilots.Count - 1);
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var pilots = _game.Company.Pilots;
            Random random = _game.Company.Generator?.seed;
            if (random != null)
            {
                for (int i = 0; i < pilots.Count; i++)
                    pilots[i].TryUnlockAdvanced(random);
            }

            if (pilots.Count > 0)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _selectedIndex = Math.Max(0, _selectedIndex - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _selectedIndex = Math.Min(pilots.Count - 1, _selectedIndex + 1);

                if (_selectedIndex >= 0 && _selectedIndex < pilots.Count)
                {
                    Pilot pilot = pilots[_selectedIndex];
                    if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A))
                        pilot.DefaultBehavior = pilot.PreviousBehavior(pilot.DefaultBehavior);
                    if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D))
                        pilot.DefaultBehavior = pilot.NextBehavior(pilot.DefaultBehavior);
                }
            }

            LayoutButtons();
            int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
            _hasHover = hit >= 0;
            if (_hasHover)
                _hover = _buttons[hit];

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back) || (clicked && _hover.Kind == HitKind.Back))
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.M) || (clicked && _hover.Kind == HitKind.Menu))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
            else if (clicked && _hover.Kind == HitKind.Pilot)
                _selectedIndex = _hover.Index;
            else if (clicked && _hover.Kind == HitKind.Behavior
                && _selectedIndex >= 0 && _selectedIndex < pilots.Count)
                pilots[_selectedIndex].DefaultBehavior = _hover.Index;

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            var viewport = _game.GraphicsDevice.Viewport;
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], "[ Game Menu ]", "  Game Menu  ", 40, 25),
                Kind = HitKind.Menu
            });

            int leftX = 50;
            int listStartY = 90;
            int rightX = viewport.Width / 2 + 40;
            float rowWidth = Math.Max(40, rightX - leftX - 16);
            var pilots = _game.Company.Pilots;
            for (int i = 0; i < pilots.Count; i++)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(leftX, listStartY + i * 32, rowWidth, 32),
                    Kind = HitKind.Pilot,
                    Index = i
                });
            }

            if (_selectedIndex >= 0 && _selectedIndex < pilots.Count)
            {
                Pilot pilot = pilots[_selectedIndex];
                pilot.Behaviors.Sort();
                int behaviorTop = 90 + 40 + 40 + 28;
                for (int i = 0; i < pilot.Behaviors.Count; i++)
                {
                    _buttons.Add(new HitButton
                    {
                        Area = UiPointer.MakeRect(rightX, behaviorTop + i * 28, 420, 28),
                        Kind = HitKind.Behavior,
                        Index = pilot.Behaviors[i]
                    });
                }
            }

            float bottomY = viewport.Height - 60;
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], "[ Back ]", "  Back  ", 50, bottomY),
                Kind = HitKind.Back
            });
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;

            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            bool backHot = _hasHover && _hover.Kind == HitKind.Back;
            DrawButton(spriteBatch, "Game Menu", 40, 25, menuHot);
            spriteBatch.DrawString(_fonts[0], "READY ROOM", new Vector2(width / 2 - 80, 25), Color.White);

            int leftX = 50;
            int listStartY = 90;

            spriteBatch.DrawString(_fonts[0], "Pilots", new Vector2(leftX, listStartY - 35), Color.CornflowerBlue);

            var pilots = _game.Company.Pilots;

            if (pilots.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(No pilots assigned)", new Vector2(leftX, listStartY), Color.Gray);
            }
            else
            {
                for (int i = 0; i < pilots.Count; i++)
                {
                    bool selected = i == _selectedIndex;
                    bool hovered = _hasHover && _hover.Kind == HitKind.Pilot && _hover.Index == i;
                    Color color = hovered ? Color.Yellow : selected ? Color.White : Color.LightGray;
                    string prefix = selected ? "> " : "  ";

                    spriteBatch.DrawString(_fonts[0], prefix + pilots[i].PilotCallsign,
                        new Vector2(leftX, listStartY + i * 32), color);
                }
            }

            int rightX = width / 2 + 40;
            int detailY = 90;

            spriteBatch.DrawString(_fonts[0], "Pilot Details", new Vector2(rightX, detailY - 35), Color.CornflowerBlue);

            if (pilots.Count > 0 && _selectedIndex >= 0 && _selectedIndex < pilots.Count)
            {
                var pilot = pilots[_selectedIndex];

                spriteBatch.DrawString(_fonts[1], "Name:", new Vector2(rightX, detailY), Color.Gray);
                spriteBatch.DrawString(_fonts[1], pilot.PilotCallsign, new Vector2(rightX + 120, detailY), Color.White);

                detailY += 40;
                spriteBatch.DrawString(_fonts[1], "Experience:", new Vector2(rightX, detailY), Color.Gray);
                spriteBatch.DrawString(_fonts[1], pilot.Experience.ToString("N0"), new Vector2(rightX + 120, detailY), Color.White);

                detailY += 40;
                spriteBatch.DrawString(_fonts[1], "Behaviors:", new Vector2(rightX, detailY), Color.Gray);
                pilot.Behaviors.Sort();
                for (int i = 0; i < pilot.Behaviors.Count; i++)
                {
                    int behavior = pilot.Behaviors[i];
                    bool isDefault = behavior == pilot.DefaultBehavior;
                    bool hot = _hasHover && _hover.Kind == HitKind.Behavior && _hover.Index == behavior;
                    Color color = isDefault || hot ? Color.Yellow : Color.LightGray;
                    string line = NpcPilot.BehaviorName(behavior) + (isDefault ? "   (default)" : "");
                    spriteBatch.DrawString(_fonts[1], line, new Vector2(rightX + 16, detailY + 28 + i * 28), color);
                }
            }
            else
            {
                spriteBatch.DrawString(_fonts[1], "Select a pilot to view details.", new Vector2(rightX, detailY), Color.Gray);
            }

            float bottomY = height - 60;
            DrawButton(spriteBatch, "Back", 50, bottomY, backHot);

            spriteBatch.DrawString(_fonts[1], "U/D Select Pilot   |   L/R or click sets default behavior   |   Esc / Back = Overview   |   M = Game Menu",
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
        }

        private void DrawButton(SpriteBatch sb, string text, float x, float y, bool focused)
        {
            string display = focused ? $"[ {text} ]" : $"  {text}  ";
            sb.DrawString(_fonts[1], display, new Vector2(x, y), focused ? Color.Yellow : Color.White);
        }
    }
}
