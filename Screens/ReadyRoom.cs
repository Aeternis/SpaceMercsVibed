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
        private Texture2D _pixel;
        private Texture2D _barracks;

        public ReadyRoomScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            try
            {
                _barracks = _game.Content.Load<Texture2D>("Barracks");
            }
            catch (Exception)
            {
                _barracks = null;
            }
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            if (_game.Company.Pilots.Count == 0)
                _selectedIndex = -1;
            else
                _selectedIndex = Math.Clamp(_selectedIndex, 0, _game.Company.Pilots.Count - 1);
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
            int shift = DividedLayout.LeftShift(_fonts[0]);
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], "[ Game Menu ]", "  Game Menu  ", 40, 25 + shift),
                Kind = HitKind.Menu
            });

            int leftX = 50;
            int listStartY = 90 + shift;
            int rightX = DividedLayout.RightContentX(viewport.Width, 40);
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
            DrawBarracks(spriteBatch, width, height);

            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            bool backHot = _hasHover && _hover.Kind == HitKind.Back;
            int shift = DividedLayout.LeftShift(_fonts[0]);
            DividedLayout.DrawTitle(spriteBatch, _fonts[0], "READY ROOM", width);
            DrawButton(spriteBatch, "Game Menu", 40, 25 + shift, menuHot);

            int leftX = 50;
            int listStartY = 90 + shift;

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
                    Color color = (hovered || selected) ? Color.Yellow : Color.LightGray;
                    string prefix = selected ? "> " : "  ";

                    spriteBatch.DrawString(_fonts[0], prefix + pilots[i].PilotCallsign,
                        new Vector2(leftX, listStartY + i * 32), color);
                }
            }

            int rightX = DividedLayout.RightContentX(width, 40);
            int detailY = 90;
            DrawPilotPlate(spriteBatch, width);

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

        private void DrawBarracks(SpriteBatch spriteBatch, int width, int height)
        {
            if (_barracks == null || _barracks.Width < 1 || _barracks.Height < 1)
                return;
            int split = DividedLayout.Split(width);
            var panel = new Rectangle(split, 0, width - split, height);
            float scale = Math.Max(panel.Width / (float)_barracks.Width, panel.Height / (float)_barracks.Height);
            float destW = _barracks.Width * scale;
            float destH = _barracks.Height * scale;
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
            if (srcX + srcW > _barracks.Width)
                srcW = _barracks.Width - srcX;
            if (srcY + srcH > _barracks.Height)
                srcH = _barracks.Height - srcY;
            if (srcW < 1f || srcH < 1f)
                return;
            var source = new Rectangle(
                (int)Math.Round(srcX),
                (int)Math.Round(srcY),
                Math.Max(1, (int)Math.Round(srcW)),
                Math.Max(1, (int)Math.Round(srcH)));
            if (source.Right > _barracks.Width)
                source.Width = _barracks.Width - source.X;
            if (source.Bottom > _barracks.Height)
                source.Height = _barracks.Height - source.Y;
            if (source.Width < 1 || source.Height < 1)
                return;
            spriteBatch.Draw(_barracks, panel, source, Color.White);
        }

        private void DrawPilotPlate(SpriteBatch spriteBatch, int width)
        {
            if (_pixel == null || _fonts[0] == null || _fonts[1] == null)
                return;
            int rightX = DividedLayout.RightContentX(width, 40);
            Rectangle bounds = MeasureText(_fonts[0], "Pilot Details", rightX, 55);
            var pilots = _game.Company.Pilots;
            if (pilots.Count > 0 && _selectedIndex >= 0 && _selectedIndex < pilots.Count)
            {
                Pilot pilot = pilots[_selectedIndex];
                bounds = Rectangle.Union(bounds, MeasureStat(rightX, 90, "Name:", pilot.PilotCallsign));
                bounds = Rectangle.Union(bounds, MeasureStat(rightX, 130, "Experience:", pilot.Experience.ToString("N0")));
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Behaviors:", rightX, 170));
                pilot.Behaviors.Sort();
                for (int i = 0; i < pilot.Behaviors.Count; i++)
                {
                    int behavior = pilot.Behaviors[i];
                    bool isDefault = behavior == pilot.DefaultBehavior;
                    string line = NpcPilot.BehaviorName(behavior) + (isDefault ? "   (default)" : "");
                    bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], line, rightX + 16, 198 + i * 28));
                }
            }
            else
            {
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Select a pilot to view details.", rightX, 90));
            }

            bounds.Inflate(14, 10);
            int minX = DividedLayout.Split(width) + 8;
            if (bounds.X < minX)
            {
                bounds.Width -= minX - bounds.X;
                bounds.X = minX;
            }
            int maxRight = width - 8;
            if (bounds.Right > maxRight)
                bounds.Width = maxRight - bounds.X;
            if (bounds.Y < 50)
            {
                bounds.Height -= 50 - bounds.Y;
                bounds.Y = 50;
            }
            if (bounds.Width < 1 || bounds.Height < 1)
                return;
            spriteBatch.Draw(_pixel, bounds, Color.Black * 0.75f);
            DrawRect(spriteBatch, bounds, new Color(64, 68, 76));
        }

        private Rectangle MeasureText(SpriteFont font, string text, int x, int y)
        {
            Vector2 size = font.MeasureString(string.IsNullOrEmpty(text) ? " " : text);
            return new Rectangle(x, y, Math.Max(1, (int)Math.Ceiling(size.X)), Math.Max(1, (int)Math.Ceiling(size.Y)));
        }

        private Rectangle MeasureStat(int x, int y, string label, string value)
        {
            return Rectangle.Union(MeasureText(_fonts[1], label, x, y), MeasureText(_fonts[1], value, x + 120, y));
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

        private void DrawButton(SpriteBatch sb, string text, float x, float y, bool hot)
        {
            sb.DrawString(_fonts[1], "  " + text + "  ", new Vector2(x, y), hot ? Color.Yellow : Color.White);
        }
    }
}
