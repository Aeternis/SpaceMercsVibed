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
        private bool _keysOwn = true;
        private int _panel;
        private int _leftCursor = 1;
        private int _behaviorCursor;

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
            {
                _selectedIndex = -1;
                _leftCursor = 1;
            }
            else
            {
                _selectedIndex = Math.Clamp(_selectedIndex, 0, _game.Company.Pilots.Count - 1);
                _leftCursor = _selectedIndex + 1;
            }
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

            LayoutButtons();
            if (UiInput.Moved(mouse, _prevMouse))
            {
                int hit = UiPointer.HitTest(_buttons, button => button.Area, mouse.Position);
                _hasHover = hit >= 0;
                if (_hasHover)
                {
                    _hover = _buttons[hit];
                    _keysOwn = false;
                }
            }

            bool hovering = _hasHover;
            bool allow = UiInput.AllowArrows(mouse, _prevMouse, hovering);
            bool steered = false;
            int behaviorCount = BehaviorCount();
            if (IsPressed(kb, Keys.Tab) && behaviorCount > 0)
            {
                _panel = _panel == 0 ? 1 : 0;
                if (_behaviorCursor >= behaviorCount)
                    _behaviorCursor = behaviorCount - 1;
                if (_behaviorCursor < 0)
                    _behaviorCursor = 0;
                steered = true;
            }

            bool up = IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W);
            bool down = IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S);
            bool left = IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A);
            bool right = IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D);
            if (allow && (up || down))
            {
                if (_panel == 0)
                    MoveLeftCursor(down ? 1 : -1);
                else if (behaviorCount > 0)
                    _behaviorCursor = Math.Clamp(_behaviorCursor + (down ? 1 : -1), 0, behaviorCount - 1);
                steered = true;
            }
            if (allow && _panel == 0 && IsPilotCursor(_leftCursor) && _selectedIndex >= 0 && _selectedIndex < pilots.Count)
            {
                Pilot pilot = pilots[_selectedIndex];
                if (left)
                {
                    pilot.DefaultBehavior = pilot.PreviousBehavior(pilot.DefaultBehavior);
                    steered = true;
                }
                if (right)
                {
                    pilot.DefaultBehavior = pilot.NextBehavior(pilot.DefaultBehavior);
                    steered = true;
                }
            }
            if (steered)
                ClaimKeys();

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back) || (clicked && _hover.Kind == HitKind.Back))
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.M) || (clicked && _hover.Kind == HitKind.Menu))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
            else if (!steered && _keysOwn && (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)))
                ActivateKeyed();
            else if (clicked && _hover.Kind == HitKind.Pilot)
            {
                _selectedIndex = _hover.Index;
                _panel = 0;
                _leftCursor = _hover.Index + 1;
            }
            else if (clicked && _hover.Kind == HitKind.Behavior
                && _selectedIndex >= 0 && _selectedIndex < pilots.Count)
            {
                pilots[_selectedIndex].DefaultBehavior = _hover.Index;
                _panel = 1;
                _behaviorCursor = BehaviorCursorFor(_hover.Index);
            }

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void ActivateKeyed()
        {
            if (_panel == 0)
            {
                if (!IsPilotCursor(_leftCursor) && _leftCursor > 0)
                    _game.ChangeScreen(new OverviewScreen(_game, _fonts));
                return;
            }

            var pilots = _game.Company.Pilots;
            if (_selectedIndex < 0 || _selectedIndex >= pilots.Count)
                return;
            Pilot pilot = pilots[_selectedIndex];
            pilot.Behaviors.Sort();
            if (_behaviorCursor < 0 || _behaviorCursor >= pilot.Behaviors.Count)
                return;
            pilot.DefaultBehavior = pilot.Behaviors[_behaviorCursor];
        }

        private void MoveLeftCursor(int direction)
        {
            int last = LeftLast();
            _leftCursor = Math.Clamp(_leftCursor + direction, 1, last);
            if (IsPilotCursor(_leftCursor))
                _selectedIndex = _leftCursor - 1;
        }

        private int LeftLast()
        {
            return _game.Company.Pilots.Count + 1;
        }

        private bool IsPilotCursor(int cursor)
        {
            return cursor >= 1 && cursor <= _game.Company.Pilots.Count;
        }

        private int BehaviorCount()
        {
            var pilots = _game.Company.Pilots;
            if (_selectedIndex < 0 || _selectedIndex >= pilots.Count)
                return 0;
            return pilots[_selectedIndex].Behaviors.Count;
        }

        private int BehaviorCursorFor(int behavior)
        {
            var pilots = _game.Company.Pilots;
            if (_selectedIndex < 0 || _selectedIndex >= pilots.Count)
                return 0;
            Pilot pilot = pilots[_selectedIndex];
            pilot.Behaviors.Sort();
            int index = pilot.Behaviors.IndexOf(behavior);
            return index < 0 ? 0 : index;
        }

        private void ClaimKeys()
        {
            _keysOwn = true;
            _hasHover = false;
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            var viewport = _game.GraphicsDevice.Viewport;
            int shift = DividedLayout.LeftShift(_fonts[0]);
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Game Menu", 40, 25 + shift),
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
                int behaviorTop = 90 + 40 * 4 + 28;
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

            float bottomY = viewport.Height - 78;
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Back", 50, bottomY),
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
            Rectangle menuArea = UiChrome.Measure(_fonts[1], "Game Menu", 40, 25 + shift);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Game Menu", menuArea, menuHot, false);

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
                    bool keyRow = _keysOwn && _panel == 0 && _leftCursor == i + 1;
                    bool hovered = _hasHover && _hover.Kind == HitKind.Pilot && _hover.Index == i;
                    Color color = (hovered || keyRow) ? Color.Yellow : Color.LightGray;
                    string prefix = keyRow ? "> " : "  ";

                    string call = prefix + pilots[i].PilotCallsign;
                    var callPos = new Vector2(leftX, listStartY + i * 32);
                    spriteBatch.DrawString(_fonts[0], call, callPos, color);
                    string personal = pilots[i].PersonalName();
                    if (personal.Length > 0 && _fonts[1] != null)
                    {
                        float callW = _fonts[0].MeasureString(call).X;
                        float nameScale = 1f;
                        float nameW = _fonts[1].MeasureString(personal).X;
                        float maxName = Math.Max(40, DividedLayout.RightContentX(width, 40) - leftX - 16) - callW - 16f;
                        if (nameW > maxName && nameW > 1f)
                            nameScale = maxName / nameW;
                        float callH = _fonts[0].MeasureString("Ay").Y;
                        float nameH = _fonts[1].MeasureString("Ay").Y * nameScale;
                        spriteBatch.DrawString(_fonts[1], personal,
                            new Vector2(leftX + callW + 12f, callPos.Y + (callH - nameH) * 0.5f),
                            Color.Gray, 0f, Vector2.Zero, nameScale, SpriteEffects.None, 0f);
                    }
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
                spriteBatch.DrawString(_fonts[1], "First Name:", new Vector2(rightX, detailY), Color.Gray);
                spriteBatch.DrawString(_fonts[1], pilot.FirstName ?? "", new Vector2(rightX + 120, detailY), Color.White);

                detailY += 40;
                spriteBatch.DrawString(_fonts[1], "Last Name:", new Vector2(rightX, detailY), Color.Gray);
                spriteBatch.DrawString(_fonts[1], pilot.LastName ?? "", new Vector2(rightX + 120, detailY), Color.White);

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
                    bool keyRow = _keysOwn && _panel == 1 && i == _behaviorCursor;
                    Color color = isDefault || hot || keyRow ? Color.Yellow : Color.LightGray;
                    string line = NpcPilot.BehaviorName(behavior) + (isDefault ? "   (default)" : "");
                    spriteBatch.DrawString(_fonts[1], line, new Vector2(rightX + 16, detailY + 28 + i * 28), color);
                }
            }
            else
            {
                spriteBatch.DrawString(_fonts[1], "Select a pilot to view details.", new Vector2(rightX, detailY), Color.Gray);
            }

            Rectangle backArea = UiChrome.Measure(_fonts[1], "Back", 50, height - 78);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Back", backArea, backHot, _keysOwn && _panel == 0 && !IsPilotCursor(_leftCursor) && _leftCursor > 0);

            spriteBatch.DrawString(_fonts[1], "U/D moves the column   |   Tab switches panels   |   L/R sets the default   |   Enter activates   |   Esc = Overview   |   M = Game Menu",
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
                bounds = Rectangle.Union(bounds, MeasureStat(rightX, 130, "First Name:", pilot.FirstName ?? ""));
                bounds = Rectangle.Union(bounds, MeasureStat(rightX, 170, "Last Name:", pilot.LastName ?? ""));
                bounds = Rectangle.Union(bounds, MeasureStat(rightX, 210, "Experience:", pilot.Experience.ToString("N0")));
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Behaviors:", rightX, 250));
                pilot.Behaviors.Sort();
                for (int i = 0; i < pilot.Behaviors.Count; i++)
                {
                    int behavior = pilot.Behaviors[i];
                    bool isDefault = behavior == pilot.DefaultBehavior;
                    string line = NpcPilot.BehaviorName(behavior) + (isDefault ? "   (default)" : "");
                    bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], line, rightX + 16, 278 + i * 28));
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

    }
}
