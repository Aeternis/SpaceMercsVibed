using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace SpaceMercsVibed
{
    // HangarDeck.png is a top-down bay. The pale crosshair in the landing square
    // is not the image center: on the 1600x2135 texture its stroke meets at (766, 1342).
    public static class HangarDeck
    {
        public const string Asset = "HangarDeck";
        public const float CrosshairX = 766f;
        public const float CrosshairY = 1342f;

        static Texture2D _texture;
        static bool _missing;

        public static void Draw(SpriteBatch spriteBatch, ContentManager content, Rectangle panel, Vector2 anchor)
        {
            if (spriteBatch == null || panel.Width < 1 || panel.Height < 1)
                return;
            Texture2D texture = Load(content);
            if (texture == null)
                return;

            float texW = texture.Width;
            float texH = texture.Height;
            float cx = CrosshairX;
            float cy = CrosshairY;
            if (cx < 1f)
                cx = 1f;
            if (cy < 1f)
                cy = 1f;
            if (cx > texW - 1f)
                cx = texW - 1f;
            if (cy > texH - 1f)
                cy = texH - 1f;

            // Smallest uniform scale that still covers the panel with the crosshair held on the anchor.
            float reachLeft = anchor.X - panel.Left;
            float reachRight = panel.Right - anchor.X;
            float reachTop = anchor.Y - panel.Top;
            float reachBottom = panel.Bottom - anchor.Y;
            float scale = 0f;
            if (reachLeft > 0f)
                scale = Math.Max(scale, reachLeft / cx);
            if (reachRight > 0f)
                scale = Math.Max(scale, reachRight / (texW - cx));
            if (reachTop > 0f)
                scale = Math.Max(scale, reachTop / cy);
            if (reachBottom > 0f)
                scale = Math.Max(scale, reachBottom / (texH - cy));
            if (scale <= 0f)
                scale = 1f;

            float destX = anchor.X - cx * scale;
            float destY = anchor.Y - cy * scale;
            float x0 = Math.Max(destX, panel.Left);
            float y0 = Math.Max(destY, panel.Top);
            float x1 = Math.Min(destX + texW * scale, panel.Right);
            float y1 = Math.Min(destY + texH * scale, panel.Bottom);
            if (x1 - x0 < 1f || y1 - y0 < 1f)
                return;

            // The screen's sprite batch is already open, so clip with the source rectangle.
            float srcX = (x0 - destX) / scale;
            float srcY = (y0 - destY) / scale;
            float srcW = (x1 - x0) / scale;
            float srcH = (y1 - y0) / scale;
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
            if (srcX + srcW > texW)
                srcW = texW - srcX;
            if (srcY + srcH > texH)
                srcH = texH - srcY;
            if (srcW < 1f || srcH < 1f)
                return;

            var destination = new Rectangle(
                (int)Math.Round(x0),
                (int)Math.Round(y0),
                Math.Max(1, (int)Math.Round(x1 - x0)),
                Math.Max(1, (int)Math.Round(y1 - y0)));
            var source = new Rectangle(
                (int)Math.Round(srcX),
                (int)Math.Round(srcY),
                Math.Max(1, (int)Math.Round(srcW)),
                Math.Max(1, (int)Math.Round(srcH)));
            if (source.X < 0)
                source.X = 0;
            if (source.Y < 0)
                source.Y = 0;
            if (source.Right > texture.Width)
                source.Width = texture.Width - source.X;
            if (source.Bottom > texture.Height)
                source.Height = texture.Height - source.Y;
            if (source.Width < 1 || source.Height < 1)
                return;
            spriteBatch.Draw(texture, destination, source, Color.White);
        }

        static Texture2D Load(ContentManager content)
        {
            if (_missing || content == null)
                return null;
            if (_texture != null)
                return _texture;
            try
            {
                _texture = content.Load<Texture2D>(Asset);
                return _texture;
            }
            catch (Exception)
            {
                _missing = true;
                return null;
            }
        }
    }
}
