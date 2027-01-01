using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace SpaceMercsVibed
{
    // Loads the YAML sprite and the matching schematic sizes. Every 32px icon
    // swaps magenta for the requested color, white unless combat says otherwise.
    // Schematic sizes are drawn unchanged.
    public static class ShipSprites
    {
        public const int IconSize = 32;
        public static readonly Color PlayerColor = Color.White;

        static readonly Dictionary<string, Texture2D> Raw = new();
        static readonly Dictionary<string, Texture2D> Tinted = new();
        static readonly HashSet<string> Missing = new();

        public static string SchematicAsset(string sprite, bool small)
        {
            if (string.IsNullOrWhiteSpace(sprite))
                return "";
            return sprite + (small ? "_small" : "_large");
        }

        public static Texture2D Original(ContentManager content, string asset)
        {
            return Load(content, asset);
        }

        public static Texture2D Colored(ContentManager content, GraphicsDevice device, string asset, Color color)
        {
            Texture2D raw = Load(content, asset);
            if (raw == null || device == null)
                return null;
            if (color.A == 0)
                return null;
            string key = asset + ":" + color.PackedValue;
            if (Tinted.TryGetValue(key, out Texture2D cached))
                return cached;

            int count = raw.Width * raw.Height;
            Color[] pixels = new Color[count];
            raw.GetData(pixels);
            for (int i = 0; i < count; i++)
            {
                Color pixel = pixels[i];
                if (pixel.A == 0 || pixel.R < 180 || pixel.B < 180 || pixel.G > 80)
                    continue;
                pixels[i] = new Color(color.R, color.G, color.B, pixel.A);
            }
            Texture2D tinted = new Texture2D(device, raw.Width, raw.Height);
            tinted.SetData(pixels);
            Tinted[key] = tinted;
            return tinted;
        }

        public static void DrawIcon(SpriteBatch spriteBatch, ContentManager content, string sprite, Vector2 position)
        {
            DrawIcon(spriteBatch, content, sprite, position, PlayerColor);
        }

        public static void DrawIcon(SpriteBatch spriteBatch, ContentManager content, string sprite, Vector2 position, Color color)
        {
            if (spriteBatch == null)
                return;
            Texture2D texture = Colored(content, spriteBatch.GraphicsDevice, sprite, color);
            if (texture == null)
                return;
            spriteBatch.Draw(texture, position, Color.White);
        }

        public static void DrawRotated(SpriteBatch spriteBatch, ContentManager content, string sprite, Vector2 position, float rotation, float displaySize, Color color)
        {
            if (spriteBatch == null)
                return;
            Texture2D texture = Colored(content, spriteBatch.GraphicsDevice, sprite, color);
            if (texture == null || texture.Width < 1)
                return;
            float scale = displaySize / texture.Width;
            spriteBatch.Draw(texture, position, null, Color.White, rotation,
                new Vector2(texture.Width * 0.5f, texture.Height * 0.5f), scale, SpriteEffects.None, 0f);
        }

        static Texture2D Load(ContentManager content, string asset)
        {
            if (content == null || string.IsNullOrWhiteSpace(asset) || Missing.Contains(asset))
                return null;
            if (Raw.TryGetValue(asset, out Texture2D cached))
                return cached;
            try
            {
                Texture2D texture = content.Load<Texture2D>(asset);
                Raw[asset] = texture;
                return texture;
            }
            catch (Exception)
            {
                Missing.Add(asset);
                return null;
            }
        }
    }
}
