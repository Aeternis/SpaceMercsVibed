using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class NewGameSetupScreen : IScreen
    {
        private enum HitKind
        {
            Difficulty,
            Commander,
            MothershipName,
            Hull,
            HullOption,
            Faction,
            FactionOption,
            Back,
            Start
        }

        private struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        // === Form Data ===
        private int _difficulty = 1; // 0=Easy, 1=Normal, 2=Hard
        private string _commanderName = "Commander";
        private string _mothershipName = "Starseeker";
        private int _mothershipType = 0;
        private int _faction = 0;

        // === UI State ===
        private int _focusedField = 0; // 0=Difficulty ... 5=Back, 6=Start Game
        private bool _dropdownOpen = false;
        private readonly List<HitButton> _buttons = new();
        private bool _hasHover;
        private HitButton _hover;
        private bool _keysOwn = true;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;
        private Texture2D _pixel;

        private readonly string[] _difficulties = { "Easy", "Normal", "Hard" };
        private readonly string[] _factions = { "Freelancer", "Cardonan", "Brigand" };

        private const int LeftCol = 80;
        private const int LineHeight = 48;

        public NewGameSetupScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();
            _game.Stars.Load(_game.GraphicsDevice);
            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Unload()
        {
            _pixel?.Dispose();
            _pixel = null;
        }

        public void Update(GameTime gameTime)
        {
            _game.Stars.Update(gameTime);
            var kb = Keyboard.GetState();
            var mouse = Mouse.GetState();

            if (IsPressed(kb, Keys.Escape))
            {
                _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
                return;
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

            bool allow = UiInput.AllowArrows(mouse, _prevMouse, _hasHover);
            bool up = IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W);
            bool down = IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S);
            if (!_dropdownOpen && allow && (up || down))
            {
                if (up)
                    _focusedField = Math.Max(0, _focusedField - 1);
                if (down)
                    _focusedField = Math.Min(6, _focusedField + 1);
                ClaimKeys();
            }
            else if (_dropdownOpen && allow && (up || down))
                ClaimKeys();

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && _hasHover;
            if (clicked)
                ActivatePointer(_hover, _focusedField, _dropdownOpen);
            else if (_keysOwn)
            {
                switch (_focusedField)
                {
                    case 0:
                        if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A))
                            _difficulty = Math.Max(0, _difficulty - 1);
                        if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D))
                            _difficulty = Math.Min(2, _difficulty + 1);
                        break;

                    case 1:
                        HandleTextInput(kb, ref _commanderName);
                        break;

                    case 2:
                        HandleTextInput(kb, ref _mothershipName);
                        break;

                    case 3:
                        HandleDropdown(kb, ref _mothershipType, Mothership.MOTHERSHIP_TYPES.Length);
                        break;

                    case 4:
                        HandleDropdown(kb, ref _faction, _factions.Length);
                        break;

                    case 5:
                        if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                            _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
                        break;

                    case 6:
                        if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                            StartNewGame();
                        break;
                }
            }

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void ActivatePointer(HitButton button, int focusBeforeHover, bool openBeforeHover)
        {
            switch (button.Kind)
            {
                case HitKind.Difficulty:
                    _focusedField = 0;
                    _dropdownOpen = false;
                    _difficulty = button.Index;
                    break;
                case HitKind.Commander:
                    _focusedField = 1;
                    _dropdownOpen = false;
                    break;
                case HitKind.MothershipName:
                    _focusedField = 2;
                    _dropdownOpen = false;
                    break;
                case HitKind.Hull:
                    if (openBeforeHover && focusBeforeHover == 3)
                        _dropdownOpen = false;
                    else
                    {
                        _focusedField = 3;
                        _dropdownOpen = true;
                    }
                    break;
                case HitKind.HullOption:
                    _focusedField = 3;
                    _mothershipType = button.Index;
                    _dropdownOpen = false;
                    break;
                case HitKind.Faction:
                    if (openBeforeHover && focusBeforeHover == 4)
                        _dropdownOpen = false;
                    else
                    {
                        _focusedField = 4;
                        _dropdownOpen = true;
                    }
                    break;
                case HitKind.FactionOption:
                    _focusedField = 4;
                    _faction = button.Index;
                    _dropdownOpen = false;
                    break;
                case HitKind.Back:
                    _focusedField = 5;
                    _dropdownOpen = false;
                    _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
                    break;
                case HitKind.Start:
                    _focusedField = 6;
                    _dropdownOpen = false;
                    StartNewGame();
                    break;
            }
        }

        private int FieldY(int field)
        {
            int y = 80 + field * LineHeight;
            if (field >= 4 && _dropdownOpen && _focusedField == 3)
                y += 100;
            return y;
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            float x = LeftCol + 180;
            int difficultyY = FieldY(0);
            for (int i = 0; i < _difficulties.Length; i++)
            {
                string wide = $"(*) {_difficulties[i]}   ";
                string narrow = $"( ) {_difficulties[i]}   ";
                Vector2 wideSize = _fonts[1].MeasureString(wide);
                Vector2 narrowSize = _fonts[1].MeasureString(narrow);
                float w = Math.Max(wideSize.X, narrowSize.X);
                float h = Math.Max(wideSize.Y, narrowSize.Y);
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(x, difficultyY, w, h),
                    Kind = HitKind.Difficulty,
                    Index = i
                });
                x += w;
            }

            Rectangle box = TextBoxRect();
            float boxWidth = Math.Min(box.Width, 190);
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MakeRect(LeftCol + 220, FieldY(1), boxWidth, box.Height),
                Kind = HitKind.Commander
            });
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MakeRect(LeftCol + 220, FieldY(2), boxWidth, box.Height),
                Kind = HitKind.MothershipName
            });

            string hull = Mothership.MOTHERSHIP_TYPES[_mothershipType];
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], $"[ {hull} ]", $"  {hull}  ", LeftCol + 220, FieldY(3)),
                Kind = HitKind.Hull
            });
            if (_dropdownOpen && _focusedField == 3)
            {
                for (int i = 0; i < Mothership.MOTHERSHIP_TYPES.Length; i++)
                {
                    string label = Mothership.MOTHERSHIP_TYPES[i];
                    _buttons.Add(new HitButton
                    {
                        Area = UiPointer.MeasureStable(_fonts[1], "> " + label, "  " + label, LeftCol + 240, FieldY(3) + 30 + i * 28),
                        Kind = HitKind.HullOption,
                        Index = i
                    });
                }
            }

            string faction = _factions[_faction];
            _buttons.Add(new HitButton
            {
                Area = UiPointer.MeasureStable(_fonts[1], $"[ {faction} ]", $"  {faction}  ", LeftCol + 220, FieldY(4)),
                Kind = HitKind.Faction
            });
            if (_dropdownOpen && _focusedField == 4)
            {
                for (int i = 0; i < _factions.Length; i++)
                {
                    _buttons.Add(new HitButton
                    {
                        Area = UiPointer.MeasureStable(_fonts[1], "> " + _factions[i], "  " + _factions[i], LeftCol + 240, FieldY(4) + 30 + i * 28),
                        Kind = HitKind.FactionOption,
                        Index = i
                    });
                }
            }

            float buttonY = _game.GraphicsDevice.Viewport.Height - 70;
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Back", 60, buttonY),
                Kind = HitKind.Back
            });
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Start Game", 280, buttonY),
                Kind = HitKind.Start
            });
        }

        private Rectangle TextBoxRect()
        {
            return UiPointer.Measure(_fonts[1], "[" + new string('M', 18) + "]", 0, 0);
        }

        // Easy 20,000, Normal 10,000, Hard 5,000. Any other index uses the Normal purse.
        private static int StartingCredits(int difficulty)
        {
            if (difficulty == 0)
                return 20000;
            if (difficulty == 2)
                return 5000;
            return 10000;
        }

        private void StartNewGame()
        {
            _game.Company = new DataLoader().NewRun();
            _game.Company.CommanderName = _commanderName;
            _game.Company.MothershipName = _mothershipName;
            _game.Company.Mothership = new Mothership(_mothershipName, Mothership.MOTHERSHIP_TYPES[_mothershipType]);
            _game.Company.Faction = _factions[_faction];
            _game.Company.Difficulty = _difficulty;
            _game.Company.Credits = StartingCredits(_difficulty);
            _game.Company.CurrentDay = 1;
            _game.Company.ActiveMission = null;
            _game.Company.ActiveEvent = null;
            _game.Company.ActiveEventChoice = -1;
            DatasphereLibrary.EnsureFile();
            _game.Company.Generator.GenerateNewMissions(_game.Company);
            _game.Company.GenerateStartingLoadout();

            _game.ChangeScreen(new OverviewScreen(_game, _fonts));
        }

        private void HandleTextInput(KeyboardState kb, ref string target)
        {
            foreach (Keys key in Enum.GetValues(typeof(Keys)))
            {
                if (IsPressed(kb, key))
                {
                    char? c = KeyToChar(key, kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift));
                    if (c.HasValue && target.Length < 20)
                        target += c.Value;
                }
            }

            if (IsPressed(kb, Keys.Back) && target.Length > 0)
                target = target.Substring(0, target.Length - 1);
        }

        private void HandleDropdown(KeyboardState kb, ref int selected, int count)
        {
            if (IsPressed(kb, Keys.Enter))
                _dropdownOpen = !_dropdownOpen;

            if (_dropdownOpen)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    selected = Math.Max(0, selected - 1);
                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    selected = Math.Min(count - 1, selected + 1);

                if (IsPressed(kb, Keys.Enter))
                    _dropdownOpen = false;
            }
            else
            {
                if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A))
                    selected = Math.Max(0, selected - 1);
                if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D))
                    selected = Math.Min(count - 1, selected + 1);
            }
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        private char? KeyToChar(Keys key, bool shift)
        {
            if (key >= Keys.A && key <= Keys.Z)
            {
                char c = (char)('a' + (key - Keys.A));
                return shift ? char.ToUpper(c) : c;
            }
            if (key >= Keys.D0 && key <= Keys.D9)
                return (char)('0' + (key - Keys.D0));
            if (key == Keys.Space) return ' ';
            if (key == Keys.OemMinus) return shift ? '_' : '-';
            return null;
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            _game.Stars.Draw(spriteBatch);
            LayoutButtons();
            DrawFormPanel(spriteBatch);
            int rightCol = 520;

            spriteBatch.DrawString(_fonts[0], "NEW GAME SETUP", new Vector2(LeftCol, 30), Color.White);

            DrawLabel(spriteBatch, "Difficulty:", LeftCol, FieldY(0), FieldLit(0));
            foreach (HitButton button in _buttons)
            {
                if (button.Kind != HitKind.Difficulty)
                    continue;
                int i = button.Index;
                string marker = (i == _difficulty) ? "(*)" : "( )";
                bool hot = _hasHover && _hover.Kind == HitKind.Difficulty && _hover.Index == i;
                bool keyed = _keysOwn && _focusedField == 0 && i == _difficulty;
                spriteBatch.DrawString(_fonts[1], $"{marker} {_difficulties[i]}   ",
                    new Vector2(button.Area.X, button.Area.Y), hot || keyed ? Color.Yellow : Color.LightGray);
            }
            DrawDescription(spriteBatch, GetDifficultyDescription(_difficulty), rightCol, FieldY(0));

            DrawLabel(spriteBatch, "Commander Name:", LeftCol, FieldY(1), FieldLit(1));
            DrawTextBox(spriteBatch, _commanderName, LeftCol + 220, FieldY(1), FieldLit(1), _keysOwn && _focusedField == 1);
            DrawDescription(spriteBatch, "Your personal callsign.", rightCol, FieldY(1));

            DrawLabel(spriteBatch, "Mothership Name:", LeftCol, FieldY(2), FieldLit(2));
            DrawTextBox(spriteBatch, _mothershipName, LeftCol + 220, FieldY(2), FieldLit(2), _keysOwn && _focusedField == 2);
            DrawDescription(spriteBatch, "Name of your carrier.", rightCol, FieldY(2));

            DrawLabel(spriteBatch, "Mothership Type:", LeftCol, FieldY(3), FieldLit(3));
            string typeDisplay = _dropdownOpen && _focusedField == 3
                ? $"[ {Mothership.MOTHERSHIP_TYPES[_mothershipType]} ]"
                : $"  {Mothership.MOTHERSHIP_TYPES[_mothershipType]}  ";
            spriteBatch.DrawString(_fonts[1], typeDisplay, new Vector2(LeftCol + 220, FieldY(3)),
                FieldLit(3) ? Color.Yellow : Color.LightGray);
            DrawDescription(spriteBatch, GetMothershipDescription(_mothershipType), rightCol, FieldY(3));

            if (_dropdownOpen && _focusedField == 3)
            {
                foreach (HitButton button in _buttons)
                {
                    if (button.Kind != HitKind.HullOption)
                        continue;
                    int i = button.Index;
                    bool selected = i == _mothershipType;
                    bool hot = _hasHover && _hover.Kind == HitKind.HullOption && _hover.Index == i;
                    bool keyed = _keysOwn && _focusedField == 3 && selected;
                    spriteBatch.DrawString(_fonts[1], (selected ? "> " : "  ") + Mothership.MOTHERSHIP_TYPES[i],
                        new Vector2(button.Area.X, button.Area.Y), (keyed || hot) ? Color.Yellow : Color.Gray);
                }
            }

            DrawLabel(spriteBatch, "Faction:", LeftCol, FieldY(4), FieldLit(4));
            string factionDisplay = _dropdownOpen && _focusedField == 4
                ? $"[ {_factions[_faction]} ]"
                : $"  {_factions[_faction]}  ";
            spriteBatch.DrawString(_fonts[1], factionDisplay, new Vector2(LeftCol + 220, FieldY(4)),
                FieldLit(4) ? Color.Yellow : Color.LightGray);
            DrawDescription(spriteBatch, GetFactionDescription(_faction), rightCol, FieldY(4));

            if (_dropdownOpen && _focusedField == 4)
            {
                foreach (HitButton button in _buttons)
                {
                    if (button.Kind != HitKind.FactionOption)
                        continue;
                    int i = button.Index;
                    bool selected = i == _faction;
                    bool hot = _hasHover && _hover.Kind == HitKind.FactionOption && _hover.Index == i;
                    bool keyed = _keysOwn && _focusedField == 4 && selected;
                    spriteBatch.DrawString(_fonts[1], (selected ? "> " : "  ") + _factions[i],
                        new Vector2(button.Area.X, button.Area.Y), (keyed || hot) ? Color.Yellow : Color.Gray);
                }
            }

            float buttonY = _game.GraphicsDevice.Viewport.Height - 70;
            Rectangle backArea = UiChrome.Measure(_fonts[1], "Back", 60, buttonY);
            Rectangle startArea = UiChrome.Measure(_fonts[1], "Start Game", 280, buttonY);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Back", backArea,
                _hasHover && _hover.Kind == HitKind.Back, _keysOwn && _focusedField == 5);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Start Game", startArea,
                _hasHover && _hover.Kind == HitKind.Start, _keysOwn && _focusedField == 6);

            spriteBatch.DrawString(_fonts[1], "U/D Navigate  |  L/R Change  |  Enter Select  |  Esc Cancel",
                new Vector2(60, buttonY + 35), Color.DarkGray);
        }

        void DrawFormPanel(SpriteBatch spriteBatch)
        {
            if (_pixel == null)
                return;
            Rectangle bounds = FormBounds();
            bounds.Inflate(22, 16);
            Viewport view = _game.GraphicsDevice.Viewport;
            const int margin = 8;
            if (bounds.X < margin)
            {
                bounds.Width -= margin - bounds.X;
                bounds.X = margin;
            }
            if (bounds.Y < margin)
            {
                bounds.Height -= margin - bounds.Y;
                bounds.Y = margin;
            }
            if (bounds.Right > view.Width - margin)
                bounds.Width = view.Width - margin - bounds.X;
            if (bounds.Bottom > view.Height - margin)
                bounds.Height = view.Height - margin - bounds.Y;
            if (bounds.Width < 1 || bounds.Height < 1)
                return;
            spriteBatch.Draw(_pixel, bounds, Color.Black);
            DrawRect(spriteBatch, bounds, new Color(64, 68, 76));
        }

        Rectangle FormBounds()
        {
            Rectangle bounds = TextRect(LeftCol, 30, _fonts[0].MeasureString("NEW GAME SETUP"), 1f);
            for (int i = 0; i < _buttons.Count; i++)
                bounds = Rectangle.Union(bounds, _buttons[i].Area);
            string[] labels =
            {
                "Difficulty:",
                "Commander Name:",
                "Mothership Name:",
                "Mothership Type:",
                "Faction:"
            };
            for (int i = 0; i < labels.Length; i++)
                bounds = Rectangle.Union(bounds, TextRect(LeftCol, FieldY(i), _fonts[1].MeasureString(labels[i]), 1f));
            string[] notes =
            {
                GetDifficultyDescription(_difficulty),
                "Your personal callsign.",
                "Name of your carrier.",
                GetMothershipDescription(_mothershipType),
                GetFactionDescription(_faction)
            };
            for (int i = 0; i < notes.Length; i++)
                bounds = Rectangle.Union(bounds, TextRect(520, FieldY(i), _fonts[1].MeasureString(notes[i] ?? ""), 0.85f));
            float buttonY = _game.GraphicsDevice.Viewport.Height - 70;
            bounds = Rectangle.Union(bounds, TextRect(60, buttonY + 35, _fonts[1].MeasureString("U/D Navigate  |  L/R Change  |  Enter Select  |  Esc Cancel"), 1f));
            return bounds;
        }

        static Rectangle TextRect(float x, float y, Vector2 size, float scale)
        {
            return new Rectangle(
                (int)Math.Floor(x),
                (int)Math.Floor(y),
                Math.Max(1, (int)Math.Ceiling(size.X * scale)),
                Math.Max(1, (int)Math.Ceiling(size.Y * scale)));
        }

        void DrawRect(SpriteBatch spriteBatch, Rectangle rect, Color color)
        {
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), color);
            spriteBatch.Draw(_pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), color);
        }

        private void ClaimKeys()
        {
            _keysOwn = true;
            _hasHover = false;
        }

        private bool FieldLit(int field)
        {
            if (_keysOwn && _focusedField == field)
                return true;
            if (!_hasHover)
                return false;
            switch (field)
            {
                case 0: return _hover.Kind == HitKind.Difficulty;
                case 1: return _hover.Kind == HitKind.Commander;
                case 2: return _hover.Kind == HitKind.MothershipName;
                case 3: return _hover.Kind == HitKind.Hull || _hover.Kind == HitKind.HullOption;
                case 4: return _hover.Kind == HitKind.Faction || _hover.Kind == HitKind.FactionOption;
                case 5: return _hover.Kind == HitKind.Back;
                case 6: return _hover.Kind == HitKind.Start;
                default: return false;
            }
        }

        private void DrawLabel(SpriteBatch sb, string text, float x, float y, bool lit)
        {
            sb.DrawString(_fonts[1], text, new Vector2(x, y), lit ? Color.Yellow : Color.White);
        }

        private void DrawTextBox(SpriteBatch sb, string text, float x, float y, bool lit, bool focused)
        {
            string display = focused ? text + "_" : text;
            sb.DrawString(_fonts[1], "[" + display.PadRight(18) + "]", new Vector2(x, y),
                lit ? Color.Yellow : Color.LightGray);
        }

        private void DrawDescription(SpriteBatch sb, string text, float x, float y)
        {
            sb.DrawString(_fonts[1], text, new Vector2(x, y), Color.CornflowerBlue, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
        }

        private string GetDifficultyDescription(int d) => d switch
        {
            0 => "Forgiving. Good for learning the systems.",
            1 => "Balanced challenge. Recommended for most players.",
            2 => "Brutal. Resources are scarce and enemies hit hard.",
            _ => ""
        };

        private string GetMothershipDescription(int m)
        {
            return Mothership.MOTHERSHIP_DESCRIPTIONS[m];
        }

        private string GetFactionDescription(int f) => f switch
        {
            0 => "Independent operators. No allegiances, complete freedom, limited support.",
            1 => "Proud industrialists of the Cardonan Combine. Strong economy and engineering.",
            2 => "Ruthless raiders and privateers. High risk, high reward lifestyle.",
            _ => ""
        };
    }
}
