using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace SpaceMercsVibed
{
    // Rounded outline used by simple buttons. The box is wide enough for a "> " prefix.
    static class UiChrome
    {
        public const int Radius = 5;
        public const int PadX = 12;
        public const int PadY = 5;

        public static Rectangle Measure(SpriteFont font, string label, float x, float y, float scale = 1f)
        {
            Vector2 size = font.MeasureString("> " + (string.IsNullOrEmpty(label) ? " " : label)) * scale;
            return UiPointer.MakeRect(x, y, size.X + PadX * 2f, size.Y + PadY * 2f);
        }

        public static void Draw(SpriteBatch spriteBatch, Texture2D pixel, SpriteFont font, string label, Rectangle area, bool hovered, bool selected, bool enabled = true, float scale = 1f)
        {
            if (spriteBatch == null || pixel == null || font == null || area.Width < 1 || area.Height < 1)
                return;
            bool hot = enabled && (hovered || selected);
            Color border = !enabled ? new Color(90, 94, 100) : hot ? Color.Yellow : MainMenuScreen.RoguesColor;
            Color text = !enabled ? new Color(110, 112, 118) : hot ? Color.Yellow : Color.White;
            if (hot)
                FillRounded(spriteBatch, pixel, area, Color.Black);
            StrokeRounded(spriteBatch, pixel, area, border);
            string shown = enabled && selected ? "> " + (label ?? "") : (label ?? "");
            Vector2 size = font.MeasureString(string.IsNullOrEmpty(shown) ? " " : shown) * scale;
            var pos = new Vector2(
                area.X + (area.Width - size.X) / 2f,
                area.Y + (area.Height - size.Y) / 2f);
            spriteBatch.DrawString(font, shown, pos, text, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        public static void FillRounded(SpriteBatch spriteBatch, Texture2D pixel, Rectangle area, Color color)
        {
            int r = Radius;
            if (area.Width <= r * 2 || area.Height <= r * 2)
            {
                spriteBatch.Draw(pixel, area, color);
                return;
            }
            spriteBatch.Draw(pixel, new Rectangle(area.X + r, area.Y, area.Width - r * 2, area.Height), color);
            spriteBatch.Draw(pixel, new Rectangle(area.X, area.Y + r, r, area.Height - r * 2), color);
            spriteBatch.Draw(pixel, new Rectangle(area.Right - r, area.Y + r, r, area.Height - r * 2), color);
            FillCorner(spriteBatch, pixel, area.X, area.Y, 0, color);
            FillCorner(spriteBatch, pixel, area.Right - r, area.Y, 1, color);
            FillCorner(spriteBatch, pixel, area.X, area.Bottom - r, 2, color);
            FillCorner(spriteBatch, pixel, area.Right - r, area.Bottom - r, 3, color);
        }

        public static void StrokeRounded(SpriteBatch spriteBatch, Texture2D pixel, Rectangle area, Color color)
        {
            int r = Radius;
            if (area.Width <= r * 2 || area.Height <= r * 2)
            {
                spriteBatch.Draw(pixel, new Rectangle(area.X, area.Y, area.Width, 1), color);
                spriteBatch.Draw(pixel, new Rectangle(area.X, area.Bottom - 1, area.Width, 1), color);
                spriteBatch.Draw(pixel, new Rectangle(area.X, area.Y, 1, area.Height), color);
                spriteBatch.Draw(pixel, new Rectangle(area.Right - 1, area.Y, 1, area.Height), color);
                return;
            }
            spriteBatch.Draw(pixel, new Rectangle(area.X + r, area.Y, area.Width - r * 2, 1), color);
            spriteBatch.Draw(pixel, new Rectangle(area.X + r, area.Bottom - 1, area.Width - r * 2, 1), color);
            spriteBatch.Draw(pixel, new Rectangle(area.X, area.Y + r, 1, area.Height - r * 2), color);
            spriteBatch.Draw(pixel, new Rectangle(area.Right - 1, area.Y + r, 1, area.Height - r * 2), color);
            StrokeCorner(spriteBatch, pixel, area.X, area.Y, 0, color);
            StrokeCorner(spriteBatch, pixel, area.Right - r, area.Y, 1, color);
            StrokeCorner(spriteBatch, pixel, area.X, area.Bottom - r, 2, color);
            StrokeCorner(spriteBatch, pixel, area.Right - r, area.Bottom - r, 3, color);
        }

        static void FillCorner(SpriteBatch spriteBatch, Texture2D pixel, int ox, int oy, int quadrant, Color color)
        {
            int r = Radius;
            float cx = quadrant == 0 || quadrant == 2 ? r : 0;
            float cy = quadrant == 0 || quadrant == 1 ? r : 0;
            float limit = r * r;
            for (int y = 0; y < r; y++)
            {
                for (int x = 0; x < r; x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= limit)
                        spriteBatch.Draw(pixel, new Rectangle(ox + x, oy + y, 1, 1), color);
                }
            }
        }

        static void StrokeCorner(SpriteBatch spriteBatch, Texture2D pixel, int ox, int oy, int quadrant, Color color)
        {
            int r = Radius;
            float cx = quadrant == 0 || quadrant == 2 ? r : 0;
            float cy = quadrant == 0 || quadrant == 1 ? r : 0;
            float outer = r * r;
            float inner = (r - 1) * (r - 1);
            for (int y = 0; y < r; y++)
            {
                for (int x = 0; x < r; x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float d = dx * dx + dy * dy;
                    if (d <= outer && d > inner)
                        spriteBatch.Draw(pixel, new Rectangle(ox + x, oy + y, 1, 1), color);
                }
            }
        }
    }

    static class UiInput
    {
        public static bool Moved(MouseState current, MouseState previous)
        {
            return current.X != previous.X || current.Y != previous.Y;
        }

        // Arrow keys move the selection when the pointer is still, or when it is not on a control.
        public static bool AllowArrows(MouseState current, MouseState previous, bool hovering)
        {
            return !Moved(current, previous) || !hovering;
        }
    }
}
