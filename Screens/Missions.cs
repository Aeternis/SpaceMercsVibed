using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceMercsVibed
{
    public class MissionsScreen : IScreen
    {
        private enum HitKind { Menu, Mission, Accept, Back }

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
        private int _focusedControl = 0; // 0 = list, 1 = Accept, 2 = Back
        private bool _hasHover;
        private bool _keysOwn = true;
        private HitButton _hover;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;
        private Texture2D _pixel;
        private Texture2D _missions;

        public MissionsScreen(SpaceMercsGame game, SpriteFont[] fonts)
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
                _missions = _game.Content.Load<Texture2D>("Missions");
            }
            catch (Exception)
            {
                _missions = null;
            }
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            var missions = AvailableMissions();
            if (missions.Count == 0) _selectedIndex = -1;
            else _selectedIndex = Math.Clamp(_selectedIndex, 0, missions.Count - 1);
        }

        public void Unload()
        {
            _pixel?.Dispose();
            _pixel = null;
        }

        private List<Mission> AvailableMissions()
        {
            return _game.Company.Missions
                .Where(m => _game.Company.IsPosted(m))
                .ToList();
        }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var missions = AvailableMissions();

            LayoutButtons(missions);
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

            if (IsPressed(kb, Keys.Tab))
            {
                int[] cycle = { 0, 2, 1 };
                int pos = 0;
                for (int i = 0; i < cycle.Length; i++)
                    if (cycle[i] == _focusedControl)
                        pos = i;
                _focusedControl = cycle[(pos + 1) % cycle.Length];
                ClaimKeys();
            }

            if (UiInput.AllowArrows(mouse, _prevMouse, _hasHover))
            {
                bool steered = false;
                if (_focusedControl == 0 && missions.Count > 0)
                {
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    {
                        _selectedIndex = Math.Max(0, _selectedIndex - 1);
                        steered = true;
                    }
                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    {
                        _selectedIndex = Math.Min(missions.Count - 1, _selectedIndex + 1);
                        steered = true;
                    }
                }
                else
                {
                    int[] order = { 2, 1 };
                    int pos = 0;
                    for (int i = 0; i < order.Length; i++)
                        if (order[i] == _focusedControl)
                            pos = i;
                    if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    {
                        _focusedControl = order[Math.Max(0, pos - 1)];
                        steered = true;
                    }
                    if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    {
                        _focusedControl = order[Math.Min(order.Length - 1, pos + 1)];
                        steered = true;
                    }
                }
                if (steered)
                    ClaimKeys();
            }

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back))
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (IsPressed(kb, Keys.M) || (clicked && _hover.Kind == HitKind.Menu))
                _game.ChangeScreen(new InGameMenuScreen(_game, _fonts, this));
            else if ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _keysOwn)
                ActivateFocused(missions);
            else if (clicked && _hover.Kind == HitKind.Mission)
            {
                _focusedControl = 0;
                _selectedIndex = _hover.Index;
            }
            else if (clicked && _hover.Kind == HitKind.Accept)
            {
                _focusedControl = 1;
                AcceptSelected(missions);
            }
            else if (clicked && _hover.Kind == HitKind.Back)
            {
                _focusedControl = 2;
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            }

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void ClaimKeys()
        {
            _keysOwn = true;
            _hasHover = false;
        }

        private void ActivateFocused(List<Mission> missions)
        {
            if (_focusedControl == 1)
                AcceptSelected(missions);
            else if (_focusedControl == 2)
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
        }

        private void AcceptSelected(List<Mission> missions)
        {
            if (missions.Count > 0 && _selectedIndex >= 0 && _selectedIndex < missions.Count)
                _game.ChangeScreen(new MissionDeployScreen(_game, _fonts, missions[_selectedIndex]));
        }

        private void LayoutButtons(List<Mission> missions)
        {
            _buttons.Clear();
            var viewport = _game.GraphicsDevice.Viewport;
            int shift = DividedLayout.LeftShift(_fonts[0]);
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[0], "Game Menu", 40, 18 + shift),
                Kind = HitKind.Menu
            });

            int leftX = 50;
            int listY = 90 + shift;
            int rightX = DividedLayout.RightContentX(viewport.Width);
            float rowWidth = Math.Max(40, rightX - leftX - 16);
            float textWidth = SubtitleWidth(viewport.Width);
            MissionRows(missions, listY, textWidth, out float[] tops, out float[] heights);
            for (int i = 0; i < missions.Count; i++)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(leftX, tops[i], rowWidth, heights[i]),
                    Kind = HitKind.Mission,
                    Index = i
                });
            }

            float buttonY = viewport.Height - 78;
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Accept Mission", rightX, buttonY),
                Kind = HitKind.Accept
            });
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Back", 50, buttonY),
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
            DrawMissionsPanel(spriteBatch, width, height);

            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            int shift = DividedLayout.LeftShift(_fonts[0]);
            DividedLayout.DrawTitle(spriteBatch, _fonts[0], "MISSIONS", width);
            Rectangle menuArea = UiChrome.Measure(_fonts[0], "Game Menu", 40, 18 + shift);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[0], "Game Menu", menuArea, menuHot, false);

            int leftX = 50;
            int listY = 90 + shift;

            spriteBatch.DrawString(_fonts[0], "Available Missions", new Vector2(leftX, listY - 35), Color.CornflowerBlue);

            var missions = AvailableMissions();
            float textWidth = SubtitleWidth(width);
            MissionRows(missions, listY, textWidth, out float[] tops, out _);

            if (missions.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(No missions available)", new Vector2(leftX, listY), Color.Gray);
            }
            else
            {
                float lineH = _fonts[1].MeasureString("Ay").Y * 0.8f;
                for (int i = 0; i < missions.Count; i++)
                {
                    bool selected = i == _selectedIndex;
                    bool hovered = _hasHover && _hover.Kind == HitKind.Mission && _hover.Index == i;
                    bool listFocused = _keysOwn && selected && _focusedControl == 0;
                    Color color = (hovered || listFocused) ? Color.Yellow : selected ? Color.White : Color.LightGray;
                    string prefix = listFocused ? "> " : (selected ? "* " : "  ");

                    var m = missions[i];
                    spriteBatch.DrawString(_fonts[1], prefix + m.Name, new Vector2(leftX, tops[i]), color);

                    string sub = MissionSubtitle(m);
                    Color subColor = (hovered || listFocused) ? Color.Yellow : selected ? Color.Gray : Color.DarkGray;
                    List<string> lines = WrapLine(_fonts[1], sub, textWidth, 0.8f);
                    float subY = tops[i] + 22f;
                    for (int line = 0; line < lines.Count; line++)
                    {
                        spriteBatch.DrawString(_fonts[1], lines[line], new Vector2(leftX, subY),
                            subColor, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
                        subY += lineH;
                    }
                }
            }

            int rightX = DividedLayout.RightContentX(width);
            int detailY = 90;
            Mission detail = missions.Count > 0 && _selectedIndex >= 0 && _selectedIndex < missions.Count
                ? missions[_selectedIndex]
                : null;
            DrawDetailPlate(spriteBatch, width, detail);

            spriteBatch.DrawString(_fonts[0], "Mission Details", new Vector2(rightX, detailY - 35), Color.CornflowerBlue);

            if (detail != null)
            {
                var m = detail;
                spriteBatch.DrawString(_fonts[1], m.Name, new Vector2(rightX, detailY), Color.White);
                detailY += 40;
                spriteBatch.DrawString(_fonts[1], m.Description, new Vector2(rightX, detailY), Color.LightGray, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);
                detailY += 80;
                spriteBatch.DrawString(_fonts[1], $"Pay: {m.Pay}", new Vector2(rightX, detailY), Color.LightGreen);
                detailY += 32;
                spriteBatch.DrawString(_fonts[1], $"Difficulty: {m.Difficulty}    {m.CombatEstimate()}", new Vector2(rightX, detailY), Color.Orange);
                detailY += 32;
                spriteBatch.DrawString(_fonts[1], $"Duration: {m.Duration} days", new Vector2(rightX, detailY), Color.LightBlue);
                detailY += 32;
                spriteBatch.DrawString(_fonts[1], $"Max Ships: {m.MaxShips}", new Vector2(rightX, detailY), Color.Gray);
            }

            float buttonY = height - 78;
            int acceptX = DividedLayout.RightContentX(width);
            bool acceptEnabled = missions.Count > 0 && _selectedIndex >= 0;
            Rectangle acceptArea = UiChrome.Measure(_fonts[1], "Accept Mission", acceptX, buttonY);
            Rectangle backArea = UiChrome.Measure(_fonts[1], "Back", 50, buttonY);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Accept Mission", acceptArea,
                _hasHover && _hover.Kind == HitKind.Accept, _keysOwn && _focusedControl == 1, acceptEnabled);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Back", backArea,
                _hasHover && _hover.Kind == HitKind.Back, _keysOwn && _focusedControl == 2);

            spriteBatch.DrawString(_fonts[1], "U/D Select   |   Tab = Switch   |   Enter = Accept   |   Esc = Overview   |   M = Game Menu",
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
        }

        private static string MissionSubtitle(Mission mission)
        {
            return $"    Diff {mission.Difficulty}  |  {mission.CombatEstimate()}  |  {mission.Duration} days  |  Pay {mission.Pay}";
        }

        private static float SubtitleWidth(int screenWidth)
        {
            float width = DividedLayout.Split(screenWidth) - 50f - 8f;
            return width < 40f ? 40f : width;
        }

        private void MissionRows(List<Mission> missions, int listY, float textWidth, out float[] tops, out float[] heights)
        {
            tops = new float[missions.Count];
            heights = new float[missions.Count];
            float y = listY;
            float lineH = _fonts[1].MeasureString("Ay").Y * 0.8f;
            for (int i = 0; i < missions.Count; i++)
            {
                int lines = WrapLine(_fonts[1], MissionSubtitle(missions[i]), textWidth, 0.8f).Count;
                float height = 22f + lines * lineH + 6f;
                if (height < 48f)
                    height = 48f;
                tops[i] = y;
                heights[i] = height;
                y += height;
            }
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

        private void DrawMissionsPanel(SpriteBatch spriteBatch, int width, int height)
        {
            if (_missions == null || _missions.Width < 1 || _missions.Height < 1)
                return;
            int split = DividedLayout.Split(width);
            var panel = new Rectangle(split, 0, width - split, height);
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

        private void DrawDetailPlate(SpriteBatch spriteBatch, int width, Mission mission)
        {
            if (_pixel == null || _fonts[0] == null || _fonts[1] == null)
                return;
            int rightX = DividedLayout.RightContentX(width);
            Rectangle bounds = MeasureText(_fonts[0], "Mission Details", rightX, 55);
            if (mission != null)
            {
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], mission.Name ?? " ", rightX, 90));
                bounds = Rectangle.Union(bounds, MeasureScaled(_fonts[1], mission.Description ?? " ", rightX, 130, 0.9f));
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Pay: " + mission.Pay, rightX, 210));
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Difficulty: " + mission.Difficulty + "    " + mission.CombatEstimate(), rightX, 242));
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Duration: " + mission.Duration + " days", rightX, 274));
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Max Ships: " + mission.MaxShips, rightX, 306));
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
            if (bounds.Y < 40)
            {
                bounds.Height -= 40 - bounds.Y;
                bounds.Y = 40;
            }
            if (bounds.Width < 1 || bounds.Height < 1)
                return;
            spriteBatch.Draw(_pixel, bounds, Color.Black * 0.75f);
            DrawRect(spriteBatch, bounds, new Color(64, 68, 76));
        }

        private Rectangle MeasureText(SpriteFont font, string text, float x, float y)
        {
            return MeasureScaled(font, text, x, y, 1f);
        }

        private Rectangle MeasureScaled(SpriteFont font, string text, float x, float y, float scale)
        {
            Vector2 size = font.MeasureString(string.IsNullOrEmpty(text) ? " " : text) * scale;
            return new Rectangle((int)x, (int)y, Math.Max(1, (int)Math.Ceiling(size.X)), Math.Max(1, (int)Math.Ceiling(size.Y)));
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
