using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace SpaceMercsVibed
{
    // One baked star texture, scrolled as a whole. The first screen that shows
    // it builds the stars and picks a drift. Later screens keep that same field.
    // For 5–25 seconds the field then keeps one course: faster
    // or slower, clockwise or counterclockwise, or straight. A 0.2 second
    // straight gap separates one course from the next. Drawing it is a few
    // wrapped sprites.
    public sealed class Starfield
    {
        enum DriftSpeed { Hold, Faster, Slower }
        enum DriftTurn { Hold, Clockwise, Counterclockwise }

        // Stars per pixel. About 720 stars on the 1400x1024 window.
        public const float Density = 0.0005f;

        const int MaxStars = 20000;
        const float MinSpeed = 1f;
        const float MaxSpeed = 40f;
        const float SpeedStep = 0.8f;
        const float TurnStep = 5f * MathF.PI / 180f;
        const float CourseGap = 0.2f;

        Texture2D _texture;
        Random _wander;
        float _x;
        float _y;
        float _angle;
        float _speed;
        float _commitLeft;
        float _gapLeft;
        DriftSpeed _speedIntent;
        DriftTurn _turnIntent;
        float _vx;
        float _vy;

        public void Load(GraphicsDevice device)
        {
            if (device == null)
                return;
            int width = device.Viewport.Width;
            int height = device.Viewport.Height;
            if (_texture != null && _texture.Width == width && _texture.Height == height)
                return;
            bool first = _wander == null;
            Rebuild(device);
            if (first)
                RollDrift();
        }

        public void Dispose()
        {
            _texture?.Dispose();
            _texture = null;
        }

        public void Update(GameTime gameTime)
        {
            if (_texture == null || gameTime == null)
                return;
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (dt < 0f)
                dt = 0f;
            else if (dt > 0.1f)
                dt = 0.1f;
            Wander(dt);
            _x = Wrap(_x + _vx * dt, _texture.Width);
            _y = Wrap(_y + _vy * dt, _texture.Height);
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            if (spriteBatch == null || _texture == null)
                return;
            int width = _texture.Width;
            int height = _texture.Height;
            int ox = (int)_x;
            int oy = (int)_y;
            if (ox < 0)
                ox = 0;
            if (oy < 0)
                oy = 0;
            spriteBatch.Draw(_texture, new Rectangle(-ox, -oy, width, height), Color.White);
            spriteBatch.Draw(_texture, new Rectangle(width - ox, -oy, width, height), Color.White);
            spriteBatch.Draw(_texture, new Rectangle(-ox, height - oy, width, height), Color.White);
            spriteBatch.Draw(_texture, new Rectangle(width - ox, height - oy, width, height), Color.White);
        }

        void RollDrift()
        {
            _wander = new Random();
            _angle = (float)(_wander.NextDouble() * Math.PI * 2.0);
            _speed = _wander.Next(1, 41);
            _x = 0f;
            _y = 0f;
            _gapLeft = 0f;
            ChooseCourse();
            ApplyVelocity();
        }

        void ChooseCourse()
        {
            int set = _wander.Next(5);
            if (set == 0)
            {
                _speedIntent = DriftSpeed.Hold;
                _turnIntent = DriftTurn.Hold;
            }
            else
            {
                _speedIntent = set <= 2 ? DriftSpeed.Faster : DriftSpeed.Slower;
                _turnIntent = (set % 2) == 1 ? DriftTurn.Clockwise : DriftTurn.Counterclockwise;
            }
            _commitLeft = 5f + _wander.Next(0, 2001) / 100f;
        }

        void Wander(float dt)
        {
            if (_wander == null)
                RollDrift();
            if (_gapLeft > 0f)
            {
                _gapLeft -= dt;
                if (_gapLeft <= 0f)
                    ChooseCourse();
                ApplyVelocity();
                return;
            }

            _commitLeft -= dt;
            if (_commitLeft <= 0f)
            {
                _gapLeft = CourseGap;
                ApplyVelocity();
                return;
            }

            bool nudgeSpeed = _speedIntent != DriftSpeed.Hold && _wander.Next(2) == 0;
            bool nudgeTurn = _turnIntent != DriftTurn.Hold && _wander.Next(2) == 0;
            if (nudgeSpeed)
            {
                float delta = SpeedStep * dt;
                if (_speedIntent == DriftSpeed.Slower)
                    delta = -delta;
                _speed += delta;
                if (_speed < MinSpeed)
                    _speed = MinSpeed;
                else if (_speed > MaxSpeed)
                    _speed = MaxSpeed;
            }
            if (nudgeTurn)
            {
                // Screen Y grows downward, so a positive angle is clockwise.
                float delta = TurnStep * dt;
                if (_turnIntent == DriftTurn.Counterclockwise)
                    delta = -delta;
                _angle += delta;
            }
            ApplyVelocity();
        }

        void ApplyVelocity()
        {
            _vx = MathF.Cos(_angle) * _speed;
            _vy = MathF.Sin(_angle) * _speed;
        }

        void Rebuild(GraphicsDevice device)
        {
            Dispose();
            if (device == null)
                return;
            int width = device.Viewport.Width;
            int height = device.Viewport.Height;
            if (width < 2 || height < 2)
                return;

            var pixels = new Color[width * height];
            var random = new Random();
            int count = (int)(width * (long)height * Density);
            if (count < 0)
                count = 0;
            if (count > MaxStars)
                count = MaxStars;

            for (int i = 0; i < count; i++)
            {
                int cx = random.Next(width);
                int cy = random.Next(height);
                PickStar(random, out int diameter, out bool dim, out byte r, out byte g, out byte b, out bool cool);
                byte alpha = dim ? (byte)random.Next(48, 170) : (byte)255;
                if (random.Next(100) < FlareChance(diameter, cool))
                    PlotFlare(pixels, width, height, cx, cy, FlareWidth(diameter), r, g, b, alpha);
                PlotDisk(pixels, width, height, cx, cy, diameter, r, g, b, alpha);
            }

            _texture = new Texture2D(device, width, height);
            _texture.SetData(pixels);
        }

        static void PickStar(Random random, out int diameter, out bool dim, out byte r, out byte g, out byte b, out bool cool)
        {
            int roll = random.Next(100);
            dim = false;
            if (roll < 60)
            {
                diameter = 1;
                dim = true;
            }
            else if (roll < 80)
                diameter = 1;
            else if (roll < 92)
                diameter = 2;
            else if (roll < 97)
                diameter = 3;
            else if (roll < 99)
                diameter = 4;
            else
                diameter = 5;

            int tint = random.Next(100);
            cool = tint < 84;
            if (tint < 72)
            {
                r = 255;
                g = 255;
                b = 255;
            }
            else if (tint < 84)
            {
                r = 176;
                g = 206;
                b = 255;
            }
            else if (tint < 93)
            {
                r = 255;
                g = 228;
                b = 160;
            }
            else
            {
                r = 255;
                g = 176;
                b = 168;
            }
        }

        // Large white and blue stars carry most of the flares.
        static int FlareChance(int diameter, bool cool)
        {
            if (diameter >= 4)
                return cool ? 75 : 35;
            if (diameter == 3)
                return cool ? 50 : 18;
            if (diameter == 2)
                return cool ? 8 : 3;
            return cool ? 2 : 0;
        }

        static int FlareWidth(int diameter)
        {
            if (diameter >= 5)
                return 15;
            if (diameter == 4)
                return 13;
            if (diameter == 3)
                return 11;
            if (diameter == 2)
                return 9;
            return 7;
        }

        static void PlotFlare(Color[] pixels, int width, int height, int cx, int cy, int span, byte r, byte g, byte b, byte starAlpha)
        {
            int half = span / 2;
            for (int d = 1; d <= half; d++)
            {
                float fade = 1f - d / (float)(half + 1);
                int alpha = (int)(starAlpha * 0.45f * fade);
                if (alpha < 1)
                    continue;
                byte a = (byte)alpha;
                Add(pixels, width, height, cx + d, cy, r, g, b, a);
                Add(pixels, width, height, cx - d, cy, r, g, b, a);
                Add(pixels, width, height, cx, cy + d, r, g, b, a);
                Add(pixels, width, height, cx, cy - d, r, g, b, a);
            }
        }

        static void PlotDisk(Color[] pixels, int width, int height, int cx, int cy, int diameter, byte r, byte g, byte b, byte a)
        {
            if (diameter <= 1)
            {
                Add(pixels, width, height, cx, cy, r, g, b, a);
                return;
            }
            int min = -(diameter / 2);
            int max = min + diameter - 1;
            float center = (min + max) / 2f;
            float limit = diameter * 0.5f;
            limit *= limit;
            for (int y = min; y <= max; y++)
            {
                for (int x = min; x <= max; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    if (dx * dx + dy * dy <= limit)
                        Add(pixels, width, height, cx + x, cy + y, r, g, b, a);
                }
            }
        }

        static void Add(Color[] pixels, int width, int height, int x, int y, byte r, byte g, byte b, byte a)
        {
            x %= width;
            if (x < 0)
                x += width;
            y %= height;
            if (y < 0)
                y += height;
            int i = y * width + x;
            Color p = pixels[i];
            int nr = p.R + (r * a) / 255;
            int ng = p.G + (g * a) / 255;
            int nb = p.B + (b * a) / 255;
            int na = p.A + a;
            if (nr > 255)
                nr = 255;
            if (ng > 255)
                ng = 255;
            if (nb > 255)
                nb = 255;
            if (na > 255)
                na = 255;
            pixels[i] = new Color((byte)nr, (byte)ng, (byte)nb, (byte)na);
        }

        static float Wrap(float value, int size)
        {
            if (size <= 0)
                return 0f;
            value %= size;
            if (value < 0f)
                value += size;
            return value;
        }
    }
}
