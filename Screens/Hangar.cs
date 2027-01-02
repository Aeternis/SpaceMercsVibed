using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public class HangarScreen : IScreen
    {
        private enum HitKind { Menu, Ship, Refit, Back, Repair, CancelRepair, QuoteAccept, QuoteCancel, Scrap, ScrapAccept, ScrapCancel, RepairNoticeClose }

        private const int FocusShips = 0;
        private const int FocusRefit = 1;
        private const int FocusBack = 2;
        private const int FocusRepair = 3;
        private const int FocusCancel = 4;
        private const int FocusScrap = 5;

        private struct HitButton
        {
            public Rectangle Area;
            public HitKind Kind;
            public int Index;
        }

        private struct DetailActions
        {
            public int NameY;
            public int ButtonY;
            public int StatsY;
            public bool ShowRepair;
            public bool ShowRefit;
            public bool ShowScrap;
            public bool ShowCancel;
            public string Status;
            public string Note;
            public Rectangle RepairRect;
            public Rectangle RefitRect;
            public Rectangle ScrapRect;
            public Rectangle CancelRect;
        }

        private readonly SpaceMercsGame _game;
        private readonly SpriteFont[] _fonts;

        private readonly List<HitButton> _buttons = new();
        private readonly List<HitButton> _quoteButtons = new();
        private readonly List<HitButton> _scrapButtons = new();
        private readonly List<HitButton> _repairNoticeButtons = new();
        private int _selectedIndex = 0;
        private int _focusedControl = 0; // 0 = ship list, 1 = Refit, 2 = Back, 3 = Repair, 4 = Cancel repairs
        private bool _hasHover;
        private bool _keysOwn = true;
        private bool _quoteKeysOwn = true;
        private bool _scrapKeysOwn = true;
        private int _quoteHover = -1;
        private int _scrapHover = -1;
        private HitButton _hover;
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;
        private Texture2D _pixel;
        private readonly ShipSchematicView _schematic = new();
        private bool _quoteOpen;
        private RepairOrder _quote;
        private int _quoteFocus;
        private bool _scrapOpen;
        private int _scrapFocus;
        private bool _repairNotice;
        private bool _repairNoticeKeys = true;
        private int _repairNoticeHover = -1;

        public HangarScreen(SpaceMercsGame game, SpriteFont[] fonts)
        {
            _game = game;
            _fonts = fonts;
        }

        public void Load()
        {
            _prevKeyboard = Keyboard.GetState();
            _prevMouse = Mouse.GetState();

            _pixel?.Dispose();
            _pixel = new Texture2D(_game.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _schematic.Attach(_pixel, _fonts[1], _game.Content);
            _schematic.ClearTip();

            var ships = _game.Company.Ships;
            if (ships.Count == 0)
                _selectedIndex = -1;
            else
                _selectedIndex = Math.Clamp(_selectedIndex, 0, ships.Count - 1);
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

            if (_repairNotice)
            {
                _hasHover = false;
                _schematic.ClearTip();
                UpdateRepairNotice(kb, mouse);
                _prevKeyboard = kb;
                _prevMouse = mouse;
                return;
            }

            if (_quoteOpen)
            {
                _hasHover = false;
                _schematic.ClearTip();
                UpdateQuote(kb, mouse);
                _prevKeyboard = kb;
                _prevMouse = mouse;
                return;
            }

            if (_scrapOpen)
            {
                _hasHover = false;
                _schematic.ClearTip();
                UpdateScrap(kb, mouse);
                _prevKeyboard = kb;
                _prevMouse = mouse;
                return;
            }

            if (!FocusCycle().Contains(_focusedControl))
                _focusedControl = FocusShips;

            var ships = _game.Company.Ships;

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

            if (IsPressed(kb, Keys.Tab))
            {
                List<int> cycle = FocusCycle();
                int pos = cycle.IndexOf(_focusedControl);
                if (pos < 0)
                    pos = 0;
                _focusedControl = cycle[(pos + 1) % cycle.Count];
                ClaimKeys();
            }

            if (UiInput.AllowArrows(mouse, _prevMouse, _hasHover))
            {
                bool steered = false;
                if (_focusedControl == FocusShips && ships.Count > 0)
                {
                    if (IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    {
                        _selectedIndex = Math.Max(0, _selectedIndex - 1);
                        steered = true;
                    }
                    if (IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    {
                        _selectedIndex = Math.Min(ships.Count - 1, _selectedIndex + 1);
                        steered = true;
                    }
                }
                else if (_focusedControl != FocusShips || ships.Count == 0)
                {
                    List<int> cycle = FocusCycle();
                    int pos = cycle.IndexOf(_focusedControl);
                    if (pos < 0)
                        pos = 0;
                    if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                    {
                        _focusedControl = cycle[Math.Max(0, pos - 1)];
                        steered = true;
                    }
                    if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S))
                    {
                        _focusedControl = cycle[Math.Min(cycle.Count - 1, pos + 1)];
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
                ActivateFocused();
            else if (clicked && _hover.Kind == HitKind.Ship)
            {
                _focusedControl = FocusShips;
                _selectedIndex = _hover.Index;
            }
            else if (clicked && _hover.Kind == HitKind.Refit)
            {
                _focusedControl = FocusRefit;
                ActivateRefit();
            }
            else if (clicked && _hover.Kind == HitKind.Repair)
            {
                _focusedControl = FocusRepair;
                OpenQuote();
            }
            else if (clicked && _hover.Kind == HitKind.Scrap)
            {
                _focusedControl = FocusScrap;
                OpenScrap();
            }
            else if (clicked && _hover.Kind == HitKind.CancelRepair)
            {
                _focusedControl = FocusCancel;
                CancelActiveRepair();
            }
            else if (clicked && _hover.Kind == HitKind.Back)
            {
                _focusedControl = FocusBack;
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            }

            _schematic.UpdateTip(gameTime, mouse);

            _prevKeyboard = kb;
            _prevMouse = mouse;
        }

        private void UpdateQuote(KeyboardState kb, MouseState mouse)
        {
            LayoutQuoteButtons();
            if (UiInput.Moved(mouse, _prevMouse))
            {
                int hit = UiPointer.HitTest(_quoteButtons, button => button.Area, mouse.Position);
                _quoteHover = hit;
                if (hit >= 0)
                    _quoteKeysOwn = false;
            }
            bool hover = _quoteHover >= 0;
            int hitIndex = _quoteHover;

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && hover;
            if (clicked && _quoteButtons[hitIndex].Kind == HitKind.QuoteCancel)
                _quoteFocus = 1;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back) || (clicked && _quoteButtons[hitIndex].Kind == HitKind.QuoteCancel))
            {
                CloseQuote();
                return;
            }

            if (UiInput.AllowArrows(mouse, _prevMouse, hover))
            {
                if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                {
                    _quoteFocus = 0;
                    _quoteKeysOwn = true;
                    _quoteHover = -1;
                }
                else if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S) || IsPressed(kb, Keys.Tab))
                {
                    _quoteFocus = _quoteFocus == 0 ? 1 : 0;
                    _quoteKeysOwn = true;
                    _quoteHover = -1;
                }
            }
            if ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _quoteKeysOwn)
            {
                if (_quoteFocus == 0)
                    AcceptQuote();
                else
                    CloseQuote();
            }
            else if (clicked && _quoteButtons[hitIndex].Kind == HitKind.QuoteAccept)
            {
                _quoteFocus = 0;
                AcceptQuote();
            }
        }

        private void ClaimKeys()
        {
            _keysOwn = true;
            _hasHover = false;
        }

        private void ActivateFocused()
        {
            if (_focusedControl == FocusRefit)
                ActivateRefit();
            else if (_focusedControl == FocusBack)
                _game.ChangeScreen(new OverviewScreen(_game, _fonts));
            else if (_focusedControl == FocusRepair)
                OpenQuote();
            else if (_focusedControl == FocusScrap)
                OpenScrap();
            else if (_focusedControl == FocusCancel)
                CancelActiveRepair();
        }

        private void ActivateRefit()
        {
            Ship ship = SelectedShip();
            if (ship == null)
                return;
            _game.ChangeScreen(new RefitScreen(_game, _fonts, ship));
        }

        private void OpenQuote()
        {
            if (!_game.Company.CanRepairShip)
            {
                _repairNotice = true;
                _repairNoticeKeys = true;
                _repairNoticeHover = -1;
                return;
            }
            Ship ship = SelectedShip();
            if (ship == null || _game.Company.ActiveRepair != null)
                return;
            if (_game.Company.DeployedShips.Contains(ship))
                return;
            RepairOrder quote = RepairWork.Quote(_game.Company, ship);
            if (quote == null)
                return;
            _quote = quote;
            _quoteOpen = true;
            _quoteKeysOwn = true;
            _quoteHover = -1;
            _quoteFocus = quote.Tasks.Count > 0 ? 0 : 1;
        }

        private void AcceptQuote()
        {
            if (_quote != null && _quote.TryAccept(_game.Company))
            {
                CloseQuote();
                _focusedControl = FocusCancel;
            }
        }

        private void CloseQuote()
        {
            _quoteOpen = false;
            _quote = null;
        }

        private void OpenScrap()
        {
            if (SelectedShip() == null)
                return;
            _scrapOpen = true;
            _scrapKeysOwn = true;
            _scrapHover = -1;
            ScrapOffer offer = _game.Company.InspectScrap(SelectedShip());
            _scrapFocus = offer != null && offer.Blocked == null ? 0 : 1;
        }

        private void UpdateScrap(KeyboardState kb, MouseState mouse)
        {
            LayoutScrapButtons();
            if (UiInput.Moved(mouse, _prevMouse))
            {
                _scrapHover = UiPointer.HitTest(_scrapButtons, button => button.Area, mouse.Position);
                if (_scrapHover >= 0)
                    _scrapKeysOwn = false;
            }
            bool hover = _scrapHover >= 0;
            int hit = _scrapHover;

            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && hover;
            if (clicked && _scrapButtons[hit].Kind == HitKind.ScrapCancel)
                _scrapFocus = 1;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back) || (clicked && _scrapButtons[hit].Kind == HitKind.ScrapCancel))
            {
                CloseScrap();
                return;
            }

            if (UiInput.AllowArrows(mouse, _prevMouse, hover))
            {
                if (IsPressed(kb, Keys.Left) || IsPressed(kb, Keys.A) || IsPressed(kb, Keys.Up) || IsPressed(kb, Keys.W))
                {
                    _scrapFocus = 0;
                    _scrapKeysOwn = true;
                    _scrapHover = -1;
                }
                else if (IsPressed(kb, Keys.Right) || IsPressed(kb, Keys.D) || IsPressed(kb, Keys.Down) || IsPressed(kb, Keys.S) || IsPressed(kb, Keys.Tab))
                {
                    _scrapFocus = _scrapFocus == 0 ? 1 : 0;
                    _scrapKeysOwn = true;
                    _scrapHover = -1;
                }
            }
            if ((IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space)) && _scrapKeysOwn)
            {
                if (_scrapFocus == 0)
                    ConfirmScrap();
                else
                    CloseScrap();
            }
            else if (clicked && _scrapButtons[hit].Kind == HitKind.ScrapAccept)
            {
                _scrapFocus = 0;
                ConfirmScrap();
            }
        }

        private void ConfirmScrap()
        {
            Ship ship = SelectedShip();
            if (ship == null)
            {
                CloseScrap();
                return;
            }
            ScrapOffer offer = _game.Company.InspectScrap(ship);
            if (offer == null || offer.Blocked != null)
                return;
            if (!_game.Company.CommitScrap(ship))
                return;
            CloseScrap();
            var ships = _game.Company.Ships;
            if (ships == null || ships.Count == 0)
                _selectedIndex = -1;
            else if (_selectedIndex >= ships.Count)
                _selectedIndex = ships.Count - 1;
            _focusedControl = FocusShips;
        }

        private void CloseScrap()
        {
            _scrapOpen = false;
        }

        private void CancelActiveRepair()
        {
            RepairOrder order = _game.Company.ActiveRepair;
            if (order == null)
                return;
            Ship ship = SelectedShip();
            if (ship == null || !ReferenceEquals(order.Ship, ship))
                return;
            order.Cancel(_game.Company);
            _focusedControl = FocusShips;
        }

        private Ship SelectedShip()
        {
            var ships = _game.Company.Ships;
            if (ships == null || _selectedIndex < 0 || _selectedIndex >= ships.Count)
                return null;
            return ships[_selectedIndex];
        }

        private List<int> FocusCycle()
        {
            List<int> cycle = new List<int> { FocusShips };
            DetailActions actions = DetailActionsFor(SelectedShip());
            if (actions.ShowRepair)
                cycle.Add(FocusRepair);
            if (actions.ShowRefit)
                cycle.Add(FocusRefit);
            if (actions.ShowScrap)
                cycle.Add(FocusScrap);
            if (actions.ShowCancel)
                cycle.Add(FocusCancel);
            cycle.Add(FocusBack);
            return cycle;
        }

        private DetailActions DetailActionsFor(Ship ship)
        {
            int rightX = DividedLayout.RightContentX(_game.GraphicsDevice.Viewport.Width);
            DetailActions actions = new DetailActions();
            if (ship == null)
                return actions;

            RepairOrder active = _game.Company.ActiveRepair;
            RepairOrder quote = RepairWork.Quote(_game.Company, ship);
            bool needsWork = quote != null;
            int y = 90;
            if (active != null && ReferenceEquals(active.Ship, ship))
            {
                actions.Status = "In repair: " + RepairWork.DayLabel(active.DaysRemaining) + " remaining";
                actions.ShowCancel = true;
                actions.CancelRect = UiChrome.Measure(_fonts[1], "Cancel Repairs", rightX, y + 32);
                y = actions.CancelRect.Bottom + 16;
            }
            else if (needsWork && _game.Company.DeployedShips.Contains(ship))
            {
                actions.Note = "Deployed ships cannot be repaired.";
                y = 122;
            }
            else if (needsWork && active != null)
            {
                actions.Note = "The hangar is already repairing a ship.";
                y = 122;
            }
            else if (needsWork)
                actions.ShowRepair = true;

            actions.NameY = y;
            actions.ButtonY = y + 32;
            if (actions.ShowRepair)
            {
                actions.RepairRect = UiChrome.Measure(_fonts[1], "REPAIR", rightX, actions.ButtonY);
                actions.RefitRect = UiChrome.Measure(_fonts[1], "Refit Ship", actions.RepairRect.Right + 16, actions.ButtonY);
            }
            else
                actions.RefitRect = UiChrome.Measure(_fonts[1], "Refit Ship", rightX, actions.ButtonY);
            actions.ShowRefit = true;
            actions.ScrapRect = UiChrome.Measure(_fonts[1], "Scrap", actions.RefitRect.Right + 16, actions.ButtonY);
            actions.ShowScrap = true;
            actions.StatsY = actions.ScrapRect.Bottom + 16;
            return actions;
        }

        // Top of the hangar schematic. Matches the detail walk: identifier, the gap, the pools line, then 20px.
        private int SchematicTop(Ship ship)
        {
            if (ship == null)
                return 90;
            DetailActions actions = DetailActionsFor(ship);
            return actions.StatsY + 32 + 10 + 32 + 20;
        }

        private void DrawHangarDeck(SpriteBatch spriteBatch, int width, int height)
        {
            int split = DividedLayout.Split(width);
            int rightX = split + 20;
            var panel = new Rectangle(split, 0, width - split, height);
            Ship ship = SelectedShip();
            Vector2 anchor;
            if (ship != null)
            {
                ShipSchematicView.HangarFrame(rightX, SchematicTop(ship), width, height, out float x, out float y, out _);
                anchor = new Vector2(x, y);
            }
            else
                anchor = new Vector2(panel.X + panel.Width * 0.5f, panel.Y + panel.Height * 0.5f);
            HangarDeck.Draw(spriteBatch, _game.Content, panel, anchor);
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            var viewport = _game.GraphicsDevice.Viewport;
            int shift = DividedLayout.LeftShift(_fonts[0]);
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Menu", 40, DividedLayout.TitleY),
                Kind = HitKind.Menu
            });

            int leftX = 50;
            int listStartY = 90 + shift;
            int rightX = DividedLayout.RightContentX(viewport.Width);
            float rowWidth = Math.Max(40, rightX - leftX - 16);
            var ships = _game.Company.Ships;
            for (int i = 0; i < ships.Count; i++)
            {
                _buttons.Add(new HitButton
                {
                    Area = UiPointer.MakeRect(leftX, listStartY + i * 32, rowWidth, 32),
                    Kind = HitKind.Ship,
                    Index = i
                });
            }

            DetailActions actions = DetailActionsFor(SelectedShip());
            if (actions.ShowRepair)
            {
                _buttons.Add(new HitButton
                {
                    Area = actions.RepairRect,
                    Kind = HitKind.Repair
                });
            }
            if (actions.ShowRefit)
            {
                _buttons.Add(new HitButton
                {
                    Area = actions.RefitRect,
                    Kind = HitKind.Refit
                });
            }
            if (actions.ShowScrap)
            {
                _buttons.Add(new HitButton
                {
                    Area = actions.ScrapRect,
                    Kind = HitKind.Scrap
                });
            }
            if (actions.ShowCancel)
            {
                _buttons.Add(new HitButton
                {
                    Area = actions.CancelRect,
                    Kind = HitKind.CancelRepair
                });
            }

            float buttonY = viewport.Height - 78;
            _buttons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Back", 50, buttonY),
                Kind = HitKind.Back
            });
        }

        private Rectangle QuotePanel()
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            int w = 860;
            int h = Math.Min(860, viewport.Height - 80);
            if (h < 320)
                h = 320;
            return new Rectangle((viewport.Width - w) / 2, (viewport.Height - h) / 2, w, h);
        }

        private void LayoutQuoteButtons()
        {
            _quoteButtons.Clear();
            Rectangle panel = QuotePanel();
            int y = panel.Bottom - 56;
            _quoteButtons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Accept Work Order", panel.X + 36, y),
                Kind = HitKind.QuoteAccept
            });
            _quoteButtons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Cancel", panel.X + 420, y),
                Kind = HitKind.QuoteCancel
            });
        }

        private Rectangle ScrapPanel(int lineCount)
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            int w = 720;
            int h = 250 + lineCount * 24;
            int max = viewport.Height - 80;
            if (max < 320)
                max = 320;
            if (h > max)
                h = max;
            if (h < 320)
                h = 320;
            return new Rectangle((viewport.Width - w) / 2, (viewport.Height - h) / 2, w, h);
        }

        private void LayoutScrapButtons()
        {
            _scrapButtons.Clear();
            ScrapOffer offer = _game.Company.InspectScrap(SelectedShip());
            int lines = ScrapLineCount(offer);
            Rectangle panel = ScrapPanel(lines);
            int y = panel.Bottom - 56;
            _scrapButtons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Scrap Ship", panel.X + 36, y),
                Kind = HitKind.ScrapAccept
            });
            _scrapButtons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Cancel", panel.X + 360, y),
                Kind = HitKind.ScrapCancel
            });
        }

        private static int ScrapLineCount(ScrapOffer offer)
        {
            int modules = offer == null || offer.Modules.Count == 0 ? 1 : offer.Modules.Count;
            int weapons = offer == null || offer.Weapons.Count == 0 ? 1 : offer.Weapons.Count;
            return modules + weapons + 4;
        }

        private bool IsPressed(KeyboardState current, Keys key)
            => current.IsKeyDown(key) && _prevKeyboard.IsKeyUp(key);

        public void Draw(SpriteBatch spriteBatch)
        {
            var viewport = _game.GraphicsDevice.Viewport;
            int width = viewport.Width;
            int height = viewport.Height;
            DrawHangarDeck(spriteBatch, width, height);

            bool menuHot = _hasHover && _hover.Kind == HitKind.Menu;
            int shift = DividedLayout.LeftShift(_fonts[0]);
            DividedLayout.DrawTitle(spriteBatch, _fonts[0], "HANGAR", width, 18 + shift);
            Rectangle menuArea = UiChrome.Measure(_fonts[1], "Menu", 40, DividedLayout.TitleY);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Menu", menuArea, menuHot, false);

            int leftX = 50;
            int listStartY = 90 + shift;

            var ships = _game.Company.Ships;

            if (ships.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(No ships in hangar)", new Vector2(leftX, listStartY), Color.Gray);
            }
            else
            {
                for (int i = 0; i < ships.Count; i++)
                {
                    bool selected = i == _selectedIndex;
                    bool hovered = _hasHover && _hover.Kind == HitKind.Ship && _hover.Index == i;
                    bool listFocused = _keysOwn && selected && _focusedControl == FocusShips;
                    Color color = (hovered || listFocused) ? Color.Yellow : selected ? Color.White : Color.LightGray;
                    string prefix = listFocused ? "> " : (selected ? "* " : "  ");

                    string displayName = ships[i].DisplayName();
                    if (_game.Company.ActiveRepair != null && ReferenceEquals(_game.Company.ActiveRepair.Ship, ships[i]))
                        displayName += "  [REPAIR]";

                    float rowY = listStartY + i * 32;
                    float textH = _fonts[1].MeasureString("Ay").Y;
                    float textY = rowY + (32f - textH) * 0.5f;
                    Vector2 prefixSize = _fonts[1].MeasureString(prefix);
                    spriteBatch.DrawString(_fonts[1], prefix, new Vector2(leftX, textY), color);
                    float cursor = leftX + prefixSize.X;
                    ShipSprites.DrawIcon(spriteBatch, _game.Content, ships[i].Sprite, new Vector2(cursor, rowY));
                    cursor += ShipSprites.IconSize + 6f;
                    spriteBatch.DrawString(_fonts[1], displayName, new Vector2(cursor, textY), color);
                }
            }

            int rightX = DividedLayout.RightContentX(width);
            int detailY = 90;
            Ship detailShip = ships.Count > 0 && _selectedIndex >= 0 && _selectedIndex < ships.Count
                ? ships[_selectedIndex]
                : null;
            DrawDetailBackdrop(spriteBatch, width, detailShip);

            if (ships.Count > 0 && _selectedIndex >= 0 && _selectedIndex < ships.Count)
            {
                var ship = ships[_selectedIndex];
                DetailActions actions = DetailActionsFor(ship);
                if (actions.Status != null)
                    spriteBatch.DrawString(_fonts[1], actions.Status, new Vector2(rightX, 90), Color.Orange);
                if (actions.ShowCancel)
                {
                    UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Cancel Repairs", actions.CancelRect,
                        _hasHover && _hover.Kind == HitKind.CancelRepair, _keysOwn && _focusedControl == FocusCancel);
                }
                if (actions.Note != null)
                    spriteBatch.DrawString(_fonts[1], actions.Note, new Vector2(rightX, 90), Color.Gray);
                detailY = actions.NameY;
                DrawStat(spriteBatch, "Name:", ship.DisplayName(), rightX, ref detailY);
                if (actions.ShowRepair)
                {
                    UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "REPAIR", actions.RepairRect,
                        _hasHover && _hover.Kind == HitKind.Repair, _keysOwn && _focusedControl == FocusRepair);
                }
                if (actions.ShowRefit)
                {
                    UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Refit Ship", actions.RefitRect,
                        _hasHover && _hover.Kind == HitKind.Refit, _keysOwn && _focusedControl == FocusRefit);
                }
                if (actions.ShowScrap)
                {
                    UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Scrap", actions.ScrapRect,
                        _hasHover && _hover.Kind == HitKind.Scrap, _keysOwn && _focusedControl == FocusScrap);
                }

                detailY = actions.StatsY;
                DrawStat(spriteBatch, "Identifier:", ship.Identifier, rightX, ref detailY);

                detailY += 10;

                DrawStat(spriteBatch, "POOLS:", $"WEP: {ship.WeaponPower} / {ship.MaxWeaponPower} | ENG: {ship.EnginePower} / {ship.MaxEnginePower} | CPU: {ship.ComputerPower} / {ship.MaxComputerPower}", rightX, ref detailY);

                detailY = SchematicTop(ship);

                int componentCount = ship.components == null ? 0 : ship.components.Count;
                if (componentCount >= 4 && componentCount <= 6)
                {
                    _schematic.DrawHangar(spriteBatch, ship, rightX, detailY, width, height);
                }
                else
                {
                    DrawSubHeader(spriteBatch, "---- COMPONENTS ---- ", rightX, ref detailY);
                    foreach (ShipComponent c in ship.components)
                    {
                        DrawStat(spriteBatch, c.Name, "", rightX, ref detailY);
                        detailY += 10;
                        if (c.Weapons.Count + c.Modules.Count == 0)
                        {
                            DrawStat(spriteBatch, "-", "(NO EQUIPMENT)", rightX + 3, ref detailY);
                        }
                        else
                        {
                            foreach (ShipWeapon w in c.Weapons)
                            {
                                DrawStat(spriteBatch, "-", w.DisplayName(), rightX + 3, ref detailY);
                            }
                            foreach (ShipModule m in c.Modules)
                            {
                                DrawStat(spriteBatch, "-", m.DisplayName(), rightX + 3, ref detailY);
                            }
                        }
                    }
                }
            }
            else
            {
                spriteBatch.DrawString(_fonts[1], "Select a ship to view details.", new Vector2(rightX, detailY), Color.Gray);
            }

            Rectangle backArea = UiChrome.Measure(_fonts[1], "Back", 50, height - 78);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Back", backArea,
                _hasHover && _hover.Kind == HitKind.Back, _keysOwn && _focusedControl == FocusBack);

            spriteBatch.DrawString(_fonts[1], "U/D Select Ship   |   Tab = Switch controls   |   Enter = Activate   |   Esc = Overview   |   M = Game Menu",
                new Vector2(50, height - 30), Color.DarkGray, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);

            if (!_quoteOpen && !_scrapOpen && !_repairNotice)
                _schematic.DrawTips(spriteBatch, viewport);

            if (_quoteOpen && _quote != null && _pixel != null)
                DrawQuote(spriteBatch, viewport);
            if (_scrapOpen && _pixel != null)
                DrawScrap(spriteBatch, viewport);
            if (_repairNotice && _pixel != null)
                DrawRepairNotice(spriteBatch, viewport);
        }

        private void UpdateRepairNotice(KeyboardState kb, MouseState mouse)
        {
            LayoutRepairNotice();
            if (UiInput.Moved(mouse, _prevMouse))
            {
                _repairNoticeHover = UiPointer.HitTest(_repairNoticeButtons, button => button.Area, mouse.Position);
                if (_repairNoticeHover >= 0)
                    _repairNoticeKeys = false;
            }
            bool hover = _repairNoticeHover >= 0;
            bool clicked = UiPointer.LeftPressed(mouse, _prevMouse) && hover
                && _repairNoticeButtons[_repairNoticeHover].Kind == HitKind.RepairNoticeClose;
            if (IsPressed(kb, Keys.Escape) || IsPressed(kb, Keys.Back) || IsPressed(kb, Keys.Enter) || IsPressed(kb, Keys.Space) || clicked)
                _repairNotice = false;
        }

        private void LayoutRepairNotice()
        {
            _repairNoticeButtons.Clear();
            Rectangle panel = RepairNoticePanel();
            _repairNoticeButtons.Add(new HitButton
            {
                Area = UiChrome.Measure(_fonts[1], "Close", panel.X + 28, panel.Bottom - 52),
                Kind = HitKind.RepairNoticeClose
            });
        }

        private Rectangle RepairNoticePanel()
        {
            Viewport viewport = _game.GraphicsDevice.Viewport;
            string message = "The repair systems need to be fixed first.";
            Vector2 size = _fonts[1].MeasureString(message);
            int w = (int)Math.Ceiling(size.X) + 80;
            if (w < 520)
                w = 520;
            if (w > viewport.Width - 48)
                w = Math.Max(320, viewport.Width - 48);
            int h = 180;
            return new Rectangle((viewport.Width - w) / 2, (viewport.Height - h) / 2, w, h);
        }

        private void DrawRepairNotice(SpriteBatch spriteBatch, Viewport viewport)
        {
            Rectangle panel = RepairNoticePanel();
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.55f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);
            spriteBatch.DrawString(_fonts[1], "The repair systems need to be fixed first.", new Vector2(panel.X + 28, panel.Y + 36), Color.LightGray);
            LayoutRepairNotice();
            bool hot = _repairNoticeHover >= 0;
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Close", _repairNoticeButtons[0].Area, hot, _repairNoticeKeys && !hot);
        }

        private void DrawQuote(SpriteBatch spriteBatch, Viewport viewport)
        {
            Rectangle panel = QuotePanel();
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.55f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);

            int x = panel.X + 28;
            int y = panel.Y + 24;
            spriteBatch.DrawString(_fonts[0], "REPAIR ORDER", new Vector2(x, y), Color.White);
            y += 40;
            string shipName = _quote.Ship != null ? _quote.Ship.DisplayName() : "Ship";
            spriteBatch.DrawString(_fonts[1], shipName, new Vector2(x, y), Color.CornflowerBlue);
            y += 34;

            int daysX = panel.X + 520;
            int creditsX = panel.X + 660;
            spriteBatch.DrawString(_fonts[1], "Work", new Vector2(x, y), Color.Gray);
            spriteBatch.DrawString(_fonts[1], "Days", new Vector2(daysX, y), Color.Gray);
            spriteBatch.DrawString(_fonts[1], "Credits", new Vector2(creditsX, y), Color.Gray);
            y += 28;

            int listBottom = panel.Bottom - 168;
            int rows = _quote.Tasks.Count + _quote.Unavailable.Count;
            if (rows < 1)
                rows = 1;
            int step = 24;
            if (rows > 1)
            {
                int fit = (listBottom - y) / rows;
                if (fit < step)
                    step = Math.Max(16, fit);
            }

            for (int i = 0; i < _quote.Tasks.Count && y <= listBottom; i++)
            {
                RepairTask task = _quote.Tasks[i];
                spriteBatch.DrawString(_fonts[1], task.Label, new Vector2(x, y), Color.White);
                spriteBatch.DrawString(_fonts[1], RepairWork.DayLabel(task.Days), new Vector2(daysX, y), Color.LightGray);
                spriteBatch.DrawString(_fonts[1], task.Credits + " cr", new Vector2(creditsX, y), Color.LightGray);
                y += step;
            }
            for (int i = 0; i < _quote.Unavailable.Count && y <= listBottom; i++)
            {
                spriteBatch.DrawString(_fonts[1], _quote.Unavailable[i], new Vector2(x, y), Color.Orange);
                y += step;
            }

            int footerY = panel.Bottom - 132;
            bool canWork = _quote.Tasks.Count > 0;
            int charge = _quote.TotalCredits < 0 ? 0 : _quote.TotalCredits;
            bool inDebt = canWork && _game.Company.Credits - charge < 0;
            string total = canWork
                ? "Total: " + RepairWork.DayLabel(_quote.TotalDays) + ", " + _quote.TotalCredits + " credits"
                : "No work can be started.";
            spriteBatch.DrawString(_fonts[1], total, new Vector2(x, footerY), Color.White);
            Color creditColor = canWork && _quote.TotalCredits <= _game.Company.Credits ? Color.LightGreen : Color.Orange;
            spriteBatch.DrawString(_fonts[1], "Credits on hand: " + _game.Company.Credits, new Vector2(x, footerY + 26), creditColor);
            if (inDebt)
                spriteBatch.DrawString(_fonts[1], "The company credit balance will be negative.", new Vector2(x + 280, footerY + 26), Color.Orange);

            LayoutQuoteButtons();
            bool acceptHover = _quoteHover >= 0 && _quoteButtons[_quoteHover].Kind == HitKind.QuoteAccept;
            bool cancelHover = _quoteHover >= 0 && _quoteButtons[_quoteHover].Kind == HitKind.QuoteCancel;
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Accept Work Order", _quoteButtons[0].Area,
                acceptHover, _quoteKeysOwn && _quoteFocus == 0, canWork);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Cancel", _quoteButtons[1].Area,
                cancelHover, _quoteKeysOwn && _quoteFocus == 1);
        }

        private void DrawScrap(SpriteBatch spriteBatch, Viewport viewport)
        {
            Ship ship = SelectedShip();
            ScrapOffer offer = _game.Company.InspectScrap(ship);
            int lines = ScrapLineCount(offer);
            Rectangle panel = ScrapPanel(lines);
            spriteBatch.Draw(_pixel, viewport.Bounds, Color.Black * 0.55f);
            spriteBatch.Draw(_pixel, panel, new Color(12, 16, 28) * 0.96f);
            DrawRect(spriteBatch, panel, Color.LightGray);

            int x = panel.X + 28;
            int y = panel.Y + 24;
            spriteBatch.DrawString(_fonts[0], "SCRAP SHIP", new Vector2(x, y), Color.White);
            y += 40;
            string shipName = ship != null ? ship.DisplayName() : "Ship";
            spriteBatch.DrawString(_fonts[1], shipName, new Vector2(x, y), Color.CornflowerBlue);
            y += 32;
            int credits = offer != null ? offer.Credits : 0;
            spriteBatch.DrawString(_fonts[1], "Hull scrap value: " + credits + " credits", new Vector2(x, y), Color.White);
            y += 32;

            bool blocked = offer != null && offer.Blocked != null;
            int listBottom = panel.Bottom - (blocked ? 124 : 96);
            int rows = lines;
            if (rows < 1)
                rows = 1;
            int step = 24;
            int fit = (listBottom - y) / rows;
            if (fit < step)
                step = Math.Max(16, fit);

            spriteBatch.DrawString(_fonts[1], "Modules returned", new Vector2(x, y), Color.Gray);
            y += step;
            if (offer == null || offer.Modules.Count == 0)
            {
                spriteBatch.DrawString(_fonts[1], "(none)", new Vector2(x + 16, y), Color.DarkGray);
                y += step;
            }
            else
            {
                for (int i = 0; i < offer.Modules.Count && y <= listBottom; i++)
                {
                    ShipModule module = offer.Modules[i];
                    string name = module != null ? module.DisplayName() : "Module";
                    spriteBatch.DrawString(_fonts[1], name, new Vector2(x + 16, y), Color.White);
                    y += step;
                }
            }

            if (y <= listBottom)
            {
                spriteBatch.DrawString(_fonts[1], "Weapons returned", new Vector2(x, y), Color.Gray);
                y += step;
            }
            if (offer == null || offer.Weapons.Count == 0)
            {
                if (y <= listBottom)
                    spriteBatch.DrawString(_fonts[1], "(none)", new Vector2(x + 16, y), Color.DarkGray);
            }
            else
            {
                for (int i = 0; i < offer.Weapons.Count && y <= listBottom; i++)
                {
                    ShipWeapon weapon = offer.Weapons[i];
                    string name = weapon != null ? weapon.DisplayName() : "Weapon";
                    spriteBatch.DrawString(_fonts[1], name, new Vector2(x + 16, y), Color.White);
                    y += step;
                }
            }

            if (blocked)
                spriteBatch.DrawString(_fonts[1], offer.Blocked, new Vector2(x, panel.Bottom - 96), Color.Orange);

            LayoutScrapButtons();
            bool acceptHover = _scrapHover >= 0 && _scrapButtons[_scrapHover].Kind == HitKind.ScrapAccept;
            bool cancelHover = _scrapHover >= 0 && _scrapButtons[_scrapHover].Kind == HitKind.ScrapCancel;
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Scrap Ship", _scrapButtons[0].Area,
                acceptHover, _scrapKeysOwn && _scrapFocus == 0, !blocked);
            UiChrome.Draw(spriteBatch, _pixel, _fonts[1], "Cancel", _scrapButtons[1].Area,
                cancelHover, _scrapKeysOwn && _scrapFocus == 1);
        }

        // Black plate behind the hangar details that sit above the schematic.
        private void DrawDetailBackdrop(SpriteBatch spriteBatch, int width, Ship ship)
        {
            if (_pixel == null || _fonts[0] == null || _fonts[1] == null)
                return;
            int rightX = DividedLayout.RightContentX(width);
            Rectangle bounds = MeasureText(_fonts[0], "Ship Details", rightX, 55);
            if (ship == null)
            {
                bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], "Select a ship to view details.", rightX, 90));
            }
            else
            {
                DetailActions actions = DetailActionsFor(ship);
                if (actions.Status != null)
                    bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], actions.Status, rightX, 90));
                if (actions.Note != null)
                    bounds = Rectangle.Union(bounds, MeasureText(_fonts[1], actions.Note, rightX, 90));
                if (actions.ShowCancel)
                    bounds = Rectangle.Union(bounds, actions.CancelRect);
                bounds = Rectangle.Union(bounds, MeasureStat(rightX, actions.NameY, "Name:", ship.DisplayName()));
                if (actions.ShowRepair)
                    bounds = Rectangle.Union(bounds, actions.RepairRect);
                if (actions.ShowRefit)
                    bounds = Rectangle.Union(bounds, actions.RefitRect);
                if (actions.ShowScrap)
                    bounds = Rectangle.Union(bounds, actions.ScrapRect);
                bounds = Rectangle.Union(bounds, MeasureStat(rightX, actions.StatsY, "Identifier:", ship.Identifier ?? ""));
                string pools = "WEP: " + ship.WeaponPower + " / " + ship.MaxWeaponPower
                    + " | ENG: " + ship.EnginePower + " / " + ship.MaxEnginePower
                    + " | CPU: " + ship.ComputerPower + " / " + ship.MaxComputerPower;
                bounds = Rectangle.Union(bounds, MeasureStat(rightX, actions.StatsY + 42, "POOLS:", pools));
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
            if (ship != null)
            {
                int maxBottom = SchematicTop(ship) - 6;
                if (bounds.Bottom > maxBottom)
                    bounds.Height = maxBottom - bounds.Y;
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
            return Rectangle.Union(MeasureText(_fonts[1], label, x, y), MeasureText(_fonts[1], value, x + 180, y));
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

        private void DrawStat(SpriteBatch sb, string label, string value, int x, ref int y)
        {
            sb.DrawString(_fonts[1], label, new Vector2(x, y), Color.Gray);
            sb.DrawString(_fonts[1], value, new Vector2(x + 180, y), Color.White);
            y += 32;
        }

        private void DrawSubHeader(SpriteBatch sb, string label, int x, ref int y)
        {
            sb.DrawString(_fonts[1], label, new Vector2(x, y), Color.Gray);
            y += 32;
        }
    }
}
