using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace SpaceMercsVibed
{
    public class NewGameSetupScreen : IScreen
    {
        private readonly Game1 _game;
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
        private KeyboardState _prevKeyboard;

        private readonly string[] _difficulties = { "Easy", "Normal", "Hard" };
        private readonly string[] _mothershipTypes = { "Junkyard Hulk", "Heavy Constructor", "Freighter Technical" };
        private readonly string[] _factions = { "Freelancer", "Cardonan", "Brigand" };

        public NewGameSetupScreen(Game1 game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
        }

        public void Unload() { }

        public void Update(GameTime gameTime)
        {
            var kb = Keyboard.GetState();

            // Escape always goes back to main menu
            if (IsPressed(kb, Keys.Escape))
            {
                _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
                return;
            }

            // Navigate between fields
            if (!_dropdownOpen)
            {
                if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    _focusedField = Math.Max(0, _focusedField - 1);

                if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    _focusedField = Math.Min(6, _focusedField + 1);
            }

            // Handle current field
            switch (_focusedField)
            {
                case 0: // Difficulty
                    if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A))
                        _difficulty = Math.Max(0, _difficulty - 1);
                    if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D))
                        _difficulty = Math.Min(2, _difficulty + 1);
                    break;

                case 1: // Commander Name
                    HandleTextInput(kb, ref _commanderName);
                    break;

                case 2: // Mothership Name
                    HandleTextInput(kb, ref _mothershipName);
                    break;

                case 3: // Mothership Type
                    HandleDropdown(kb, ref _mothershipType, _mothershipTypes.Length);
                    break;

                case 4: // Faction
                    HandleDropdown(kb, ref _faction, _factions.Length);
                    break;

                case 5: // Back
                    if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                        _game.ChangeScreen(new MainMenuScreen(_game, _fonts));
                    break;

                case 6: // Start Game
                    if (IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space))
                        StartNewGame();
                    break;
            }

            _prevKeyboard = kb;
        }

        private void StartNewGame()
        {
            // Copy setup data into the persistent GameState
            _game.Company.CommanderName = _commanderName;
            _game.Company.MothershipName = _mothershipName;
            _game.Company.MothershipType = _mothershipTypes[_mothershipType];
            _game.Company.Faction = _factions[_faction];
            _game.Company.Difficulty = _difficulty;
            _game.Company.CurrentDay = 1;
            _game.Company.ActiveMission = null;
            _game.Company.ActiveEvent = null;
            _game.Company.seed = new Random();
            Generator.PopulateGenerator(_game.Company.seed);
            Generator.GenerateNewMissions(_game.Company);
            _game.Company.GenerateStartingLoadout();

            // Go to the main game interface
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
            int leftCol = 80;
            int rightCol = 520;
            int startY = 80;
            int lineHeight = 48;

            // Title
            spriteBatch.DrawString(_fonts[0], "NEW GAME SETUP", new Vector2(leftCol, 30), Color.White);

            // ===== Difficulty =====
            DrawLabel(spriteBatch, "Difficulty:", leftCol, startY, _focusedField == 0);
            string diffText = "";
            for (int i = 0; i < 3; i++)
            {
                string marker = (i == _difficulty) ? "(*)" : "( )";
                diffText += $"{marker} {_difficulties[i]}   ";
            }
            spriteBatch.DrawString(_fonts[1], diffText, new Vector2(leftCol + 180, startY), Color.LightGray);
            DrawDescription(spriteBatch, GetDifficultyDescription(_difficulty), rightCol, startY);

            // ===== Commander Name =====
            startY += lineHeight;
            DrawLabel(spriteBatch, "Commander Name:", leftCol, startY, _focusedField == 1);
            DrawTextBox(spriteBatch, _commanderName, leftCol + 220, startY, _focusedField == 1);
            DrawDescription(spriteBatch, "Your personal callsign.", rightCol, startY);

            // ===== Mothership Name =====
            startY += lineHeight;
            DrawLabel(spriteBatch, "Mothership Name:", leftCol, startY, _focusedField == 2);
            DrawTextBox(spriteBatch, _mothershipName, leftCol + 220, startY, _focusedField == 2);
            DrawDescription(spriteBatch, "Name of your flagship.", rightCol, startY);

            // ===== Mothership Type =====
            startY += lineHeight;
            DrawLabel(spriteBatch, "Mothership Type:", leftCol, startY, _focusedField == 3);
            string typeDisplay = _dropdownOpen && _focusedField == 3
                ? $"[ {_mothershipTypes[_mothershipType]} ]"
                : $"  {_mothershipTypes[_mothershipType]}  ";
            spriteBatch.DrawString(_fonts[1], typeDisplay, new Vector2(leftCol + 220, startY),
                _focusedField == 3 ? Color.Yellow : Color.LightGray);
            DrawDescription(spriteBatch, GetMothershipDescription(_mothershipType), rightCol, startY);

            if (_dropdownOpen && _focusedField == 3)
            {
                for (int i = 0; i < _mothershipTypes.Length; i++)
                {
                    Color c = (i == _mothershipType) ? Color.Yellow : Color.Gray;
                    spriteBatch.DrawString(_fonts[1], (i == _mothershipType ? "> " : "  ") + _mothershipTypes[i],
                        new Vector2(leftCol + 240, startY + 30 + i * 28), c);
                }
            }

            // ===== Faction =====
            startY += lineHeight + (_dropdownOpen && _focusedField == 3 ? 100 : 0);
            DrawLabel(spriteBatch, "Faction:", leftCol, startY, _focusedField == 4);
            string factionDisplay = _dropdownOpen && _focusedField == 4
                ? $"[ {_factions[_faction]} ]"
                : $"  {_factions[_faction]}  ";
            spriteBatch.DrawString(_fonts[1], factionDisplay, new Vector2(leftCol + 220, startY),
                _focusedField == 4 ? Color.Yellow : Color.LightGray);
            DrawDescription(spriteBatch, GetFactionDescription(_faction), rightCol, startY);

            if (_dropdownOpen && _focusedField == 4)
            {
                for (int i = 0; i < _factions.Length; i++)
                {
                    Color c = (i == _faction) ? Color.Yellow : Color.Gray;
                    spriteBatch.DrawString(_fonts[1], (i == _faction ? "> " : "  ") + _factions[i],
                        new Vector2(leftCol + 240, startY + 30 + i * 28), c);
                }
            }

            // ===== Bottom Buttons =====
            float buttonY = _game.GraphicsDevice.Viewport.Height - 70;

            // Back button
            Color backColor = (_focusedField == 5) ? Color.Yellow : Color.Gray;
            string backText = (_focusedField == 5) ? "> Back <" : "  Back  ";
            spriteBatch.DrawString(_fonts[1], backText, new Vector2(60, buttonY), backColor);

            // Start Game button
            Color startColor = (_focusedField == 6) ? Color.Yellow : Color.LightGreen;
            string startText = (_focusedField == 6) ? "> Start Game <" : "  Start Game  ";
            spriteBatch.DrawString(_fonts[1], startText, new Vector2(280, buttonY), startColor);

            // Hint
            spriteBatch.DrawString(_fonts[1], "U/D Navigate  |  L/R Change  |  Enter Select  |  Esc Cancel",
                new Vector2(60, buttonY + 35), Color.DarkGray);
        }

        private void DrawLabel(SpriteBatch sb, string text, float x, float y, bool focused)
        {
            sb.DrawString(_fonts[1], text, new Vector2(x, y), focused ? Color.Yellow : Color.White);
        }

        private void DrawTextBox(SpriteBatch sb, string text, float x, float y, bool focused)
        {
            string display = focused ? text + "_" : text;
            sb.DrawString(_fonts[1], "[" + display.PadRight(18) + "]", new Vector2(x, y),
                focused ? Color.Yellow : Color.LightGray);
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

        private string GetMothershipDescription(int t) => t switch
        {
            0 => "A battered but reliable hull recovered from a scrapyard. Cheap and sturdy.",
            1 => "Specialized in construction and logistics. Excellent for base building.",
            2 => "A converted freighter packed with experimental systems and hidden compartments.",
            _ => ""
        };

        private string GetFactionDescription(int f) => f switch
        {
            0 => "Independent operators. No allegiances, complete freedom, limited support.",
            1 => "Proud industrialists of the Cardonan Combine. Strong economy and engineering.",
            2 => "Ruthless raiders and privateers. High risk, high reward lifestyle.",
            _ => ""
        };
    }
}