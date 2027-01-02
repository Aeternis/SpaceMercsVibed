using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace SpaceMercsVibed
{
    // Two-column company screens. The left column is 30% of the window.
    public static class DividedLayout
    {
        public const float TitleScale = 1.5f;
        public const int TitleY = 12;

        public static int Split(int screenWidth)
        {
            return (int)System.Math.Round(screenWidth * 0.30);
        }

        public static int RightContentX(int screenWidth, int inset = 20)
        {
            return Split(screenWidth) + inset;
        }

        public static int TitleBlockBottom(SpriteFont font)
        {
            float line = font == null ? 36f : font.MeasureString("Ay").Y * TitleScale;
            return TitleY + (int)System.Math.Ceiling(line);
        }

        // Left-column rows that used to start at y=25 drop by this much to clear the larger title.
        public static int LeftShift(SpriteFont font)
        {
            int menuY = TitleBlockBottom(font) + 10;
            int shift = menuY - 25;
            return shift > 0 ? shift : 0;
        }

        public static void DrawTitle(SpriteBatch spriteBatch, SpriteFont font, string title, int screenWidth, float y = TitleY)
        {
            if (spriteBatch == null || font == null || string.IsNullOrEmpty(title))
                return;
            float scale = TitleScale;
            float textW = font.MeasureString(title).X * scale;
            float maxW = Split(screenWidth) - 56f;
            if (maxW < 40f)
                maxW = 40f;
            if (textW > maxW && textW > 1f)
                scale *= maxW / textW;
            spriteBatch.DrawString(font, title, new Vector2(40, y), MainMenuScreen.RoguesColor,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }
}
