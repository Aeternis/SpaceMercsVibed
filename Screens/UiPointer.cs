using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    static class UiPointer
    {
        public static Rectangle MakeRect(float x, float y, float w, float h)
        {
            return new Rectangle(
                (int)Math.Floor(x),
                (int)Math.Floor(y),
                Math.Max(1, (int)Math.Ceiling(w)),
                Math.Max(1, (int)Math.Ceiling(h)));
        }

        public static Rectangle Measure(SpriteFont font, string text, float x, float y, float scale = 1f)
        {
            Vector2 size = font.MeasureString(text) * scale;
            return MakeRect(x, y, size.X, size.Y);
        }

        public static Rectangle MeasureStable(SpriteFont font, string marked, string plain, float x, float y, float scale = 1f)
        {
            Vector2 markedSize = font.MeasureString(marked) * scale;
            Vector2 plainSize = font.MeasureString(plain) * scale;
            return MakeRect(x, y, Math.Max(markedSize.X, plainSize.X), Math.Max(markedSize.Y, plainSize.Y));
        }

        public static int HitTest<T>(IReadOnlyList<T> items, Func<T, Rectangle> area, Point pos)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < items.Count; i++)
            {
                Rectangle rect = area(items[i]);
                if (rect.Width <= 0 || !rect.Contains(pos))
                    continue;

                float dx = pos.X - (rect.X + rect.Width / 2f);
                float dy = pos.Y - (rect.Y + rect.Height / 2f);
                float dist = dx * dx + dy * dy;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }
            return best;
        }

        public static bool LeftPressed(MouseState current, MouseState previous)
        {
            return current.LeftButton == ButtonState.Pressed &&
                   previous.LeftButton == ButtonState.Released;
        }
    }
}
