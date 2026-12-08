using System;
using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Presentation.CombatViews;
using Game.Presentation.UI;

#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace Game.Presentation.UnityBridge
{
#if UNITY_5_3_OR_NEWER
    /// <summary>
    /// Snapshot of read-only state and action callbacks provided by <see cref="DungeonRunController"/>
    /// to render all 9 <see cref="ScreenId"/> flows in Unity IMGUI without embedding any gameplay rules.
    /// </summary>
    public sealed class DungeonUiViewModel
    {
        public ScreenManager ScreenManager { get; set; }
        public MainMenuScreen MainMenuScreen { get; set; }
        public LevelSelectScreen LevelSelectScreen { get; set; }
        public PauseScreen PauseScreen { get; set; }
        public InventoryScreen InventoryScreen { get; set; }
        public ShopScreen ShopScreen { get; set; }
        public HighScoreScreen HighScoreScreen { get; set; }
        public RunSummaryScreen VictoryScreen { get; set; }
        public RunSummaryScreen GameOverScreen { get; set; }

        public CombatHudView HudView { get; set; }
        public int FloorNumber { get; set; }
        public string BiomeName { get; set; }
        public int DungeonSeed { get; set; }
        public int Gold { get; set; }
        public string EquippedWeaponName { get; set; }
        public int EquippedArmorValue { get; set; }
        public int GroundLootCount { get; set; }
        public string ActiveBossName { get; set; }
        public int ActiveBossHp { get; set; }
        public int ActiveBossMaxHp { get; set; }
        public string ToastMessage { get; set; }
        public float ToastTimer { get; set; }

        public Action OnStartNewGame { get; set; }
        public Action OnContinueGame { get; set; }
        public Action OnOpenLevelSelect { get; set; }
        public Action OnOpenHighScores { get; set; }
        public Action OnQuitGame { get; set; }
        public Action<int> OnStartSelectedLevel { get; set; }
        public Action OnResumeGame { get; set; }
        public Action OnSaveGame { get; set; }
        public Action OnToggleInventory { get; set; }
        public Action OnToggleShop { get; set; }
        public Action OnTogglePause { get; set; }
        public Action<int> OnUseInventoryIndex { get; set; }
        public Action<string> OnBuyShopOffer { get; set; }
        public Action OnReturnToMainMenu { get; set; }
    }

    /// <summary>
    /// Pure visual IMGUI renderer for all screens registered in TV2's <see cref="ScreenManager"/>
    /// (MainMenu, LevelSelect, Playing HUD, Pause, Inventory, Shop, HighScore, Victory, GameOver).
    /// Contains zero gameplay logic; every button dispatches back to core commands via callbacks.
    /// </summary>
    public sealed class DungeonUiOverlay
    {
        private readonly Font _font;
        private Texture2D _mainMenuBg;
        private Texture2D _victoryBg;
        private Texture2D _gameOverBg;
        private Texture2D _iconGold;
        private Texture2D _iconHealthPotion;
        private Texture2D _iconManaPotion;
        private Texture2D _iconScroll;
        private Texture2D _iconSword;
        private Texture2D _iconShield;
        private Texture2D _panelBgTex;
        private Texture2D _backdropTex;
        private Texture2D _hpFillTex;
        private Texture2D _mpFillTex;
        private Texture2D _bossFillTex;
        private Texture2D _barBgTex;
        private Texture2D _buttonBgTex;
        private Texture2D _buttonHoverTex;
        private bool _stylesReady;

        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _hudBoxStyle;
        private GUIStyle _toastStyle;

        public DungeonUiOverlay(Font font)
        {
            _font = font;
        }

        public void Draw(DungeonUiViewModel vm)
        {
            if (vm == null || vm.ScreenManager == null || vm.ScreenManager.CurrentScreen == null)
            {
                return;
            }

            EnsureStyles();

            ScreenId currentId = vm.ScreenManager.CurrentScreen.Id;
            if (currentId == ScreenId.Playing ||
                currentId == ScreenId.Pause ||
                currentId == ScreenId.Inventory ||
                currentId == ScreenId.Shop)
            {
                DrawPlayingHud(vm);
            }

            switch (currentId)
            {
                case ScreenId.MainMenu:
                    DrawMenuBackground(0.42f);
                    DrawMainMenu(vm);
                    break;
                case ScreenId.LevelSelect:
                    DrawMenuBackground(0.58f);
                    DrawLevelSelect(vm);
                    break;
                case ScreenId.Pause:
                    DrawBackdrop(0.55f);
                    DrawPauseOverlay(vm);
                    break;
                case ScreenId.Inventory:
                    DrawBackdrop(0.55f);
                    DrawInventoryOverlay(vm);
                    break;
                case ScreenId.Shop:
                    DrawBackdrop(0.55f);
                    DrawShopOverlay(vm);
                    break;
                case ScreenId.HighScore:
                    DrawMenuBackground(0.62f);
                    DrawHighScoreScreen(vm);
                    break;
                case ScreenId.Victory:
                    DrawScreenBackground(_victoryBg ?? _mainMenuBg, 0.45f);
                    DrawRunSummary(vm.VictoryScreen, vm, isVictory: true);
                    break;
                case ScreenId.GameOver:
                    DrawScreenBackground(_gameOverBg ?? _mainMenuBg, 0.55f);
                    DrawRunSummary(vm.GameOverScreen, vm, isVictory: false);
                    break;
                case ScreenId.Playing:
                default:
                    break;
            }

            if (!string.IsNullOrWhiteSpace(vm.ToastMessage) && vm.ToastTimer > 0.0f)
            {
                DrawToast(vm.ToastMessage);
            }
        }

        private void DrawPlayingHud(DungeonUiViewModel vm)
        {
            CombatHudView hud = vm.HudView;
            if (hud == null)
            {
                return;
            }

            Rect hudRect = new Rect(14, 14, 430, 128);
            GUI.Box(hudRect, string.Empty, _hudBoxStyle);

            GUI.Label(
                new Rect(26, 20, 410, 26),
                $"TANG {vm.FloorNumber} - {vm.BiomeName}  (Seed {vm.DungeonSeed})",
                _subtitleStyle);

            // HP bar
            DrawBar(
                new Rect(26, 48, 220, 20),
                hud.PlayerMaxHealth > 0 ? (float)hud.PlayerCurrentHealth / hud.PlayerMaxHealth : 0.0f,
                _hpFillTex,
                $"HP {hud.PlayerCurrentHealth}/{hud.PlayerMaxHealth}");

            // MP bar
            DrawBar(
                new Rect(26, 72, 220, 18),
                hud.PlayerMaxMana > 0 ? (float)hud.PlayerCurrentMana / hud.PlayerMaxMana : 0.0f,
                _mpFillTex,
                $"MP {hud.PlayerCurrentMana}/{hud.PlayerMaxMana}");

            // Right stats column
            if (_iconGold != null)
            {
                GUI.DrawTexture(new Rect(256, 47, 20, 20), _iconGold, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(280, 46, 155, 24), $"{vm.Gold} G", _labelStyle);
            }
            else
            {
                GUI.Label(new Rect(258, 46, 175, 24), $"VANG: {vm.Gold} G", _labelStyle);
            }
            GUI.Label(new Rect(258, 68, 175, 24), $"LV {hud.PlayerLevel} | HA GUC: {hud.TotalKillsObserved}", _labelStyle);

            string weaponLine = $"VU KHI: {vm.EquippedWeaponName}  |  GIAP: {vm.EquippedArmorValue}";
            GUI.Label(new Rect(26, 94, 408, 22), weaponLine, _labelStyle);

            string lootHint = vm.GroundLootCount > 0
                ? $"Vat pham tren san: {vm.GroundLootCount} (Nhan [E] de nhat)"
                : "Di chuyen: WASD | Danh: Space/Click | Luot: Shift";
            GUI.Label(new Rect(26, 114, 408, 22), lootHint, _labelStyle);

            // Top-right quick buttons
            float btnW = 104.0f;
            float topRight = Screen.width - 14.0f;
            if (GUI.Button(new Rect(topRight - btnW, 14, btnW, 34), "Tam dung [P]", _buttonStyle))
            {
                vm.OnTogglePause?.Invoke();
            }

            if (GUI.Button(new Rect(topRight - (btnW * 2) - 8, 14, btnW, 34), "Cua hang [B]", _buttonStyle))
            {
                vm.OnToggleShop?.Invoke();
            }

            if (GUI.Button(new Rect(topRight - (btnW * 3) - 16, 14, btnW, 34), "Tui do [I]", _buttonStyle))
            {
                vm.OnToggleInventory?.Invoke();
            }

            // Boss HP bar at bottom center when boss is alive
            if (!string.IsNullOrWhiteSpace(vm.ActiveBossName) && vm.ActiveBossMaxHp > 0 && vm.ActiveBossHp > 0)
            {
                float bw = Mathf.Min(540.0f, Screen.width - 60.0f);
                float bx = (Screen.width - bw) * 0.5f;
                float by = Screen.height - 54.0f;
                DrawBar(
                    new Rect(bx, by, bw, 28),
                    (float)vm.ActiveBossHp / vm.ActiveBossMaxHp,
                    _bossFillTex,
                    $"BOSS: {vm.ActiveBossName} ({vm.ActiveBossHp}/{vm.ActiveBossMaxHp})");
            }
        }

        private void DrawMainMenu(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(440, 390);
            GUI.Box(box, string.Empty, _panelStyle);

            GUI.Label(new Rect(box.x, box.y + 22, box.width, 46), "CRYSTAL DEPTHS", _titleStyle);
            GUI.Label(new Rect(box.x, box.y + 68, box.width, 28), "HAM NGUC PHA LE  -  MI4090 OOP", _subtitleStyle);

            float y = box.y + 116;
            float btnW = 300;
            float btnX = box.x + ((box.width - btnW) * 0.5f);

            if (GUI.Button(new Rect(btnX, y, btnW, 42), "CHOI MOI (NEW GAME)", _buttonStyle))
            {
                vm.OnStartNewGame?.Invoke();
            }

            y += 52;
            bool canContinue = vm.MainMenuScreen != null && vm.MainMenuScreen.CanContinue;
            GUI.enabled = canContinue;
            string continueLabel = canContinue ? "CHOI TIEP (CONTINUE SAVE)" : "CHOI TIEP (CHUA CO FILE LUU)";
            if (GUI.Button(new Rect(btnX, y, btnW, 42), continueLabel, _buttonStyle))
            {
                vm.OnContinueGame?.Invoke();
            }

            GUI.enabled = true;
            y += 52;
            if (GUI.Button(new Rect(btnX, y, btnW, 42), "CHON TANG & CHE DO (10 PCU)", _buttonStyle))
            {
                vm.OnOpenLevelSelect?.Invoke();
            }

            y += 52;
            if (GUI.Button(new Rect(btnX, y, btnW, 42), "BANG XEP HANG (HIGH SCORES)", _buttonStyle))
            {
                vm.OnOpenHighScores?.Invoke();
            }

            y += 52;
            if (GUI.Button(new Rect(btnX, y, btnW, 38), "THOAT GAME", _buttonStyle))
            {
                vm.OnQuitGame?.Invoke();
            }
        }

        private void DrawLevelSelect(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(620, 460);
            GUI.Box(box, string.Empty, _panelStyle);

            GUI.Label(new Rect(box.x, box.y + 18, box.width, 40), "CHON TANG & CHE DO (LEVELS.JSON)", _titleStyle);

            IReadOnlyList<LevelDefinition> levels = vm.LevelSelectScreen != null
                ? vm.LevelSelectScreen.Levels
                : Array.Empty<LevelDefinition>();

            float y = box.y + 72;
            int maxShown = Math.Min(levels.Count, 8);
            for (int i = 0; i < maxShown; i++)
            {
                LevelDefinition lv = levels[i];
                string bossTag = lv.HasBoss ? " [BOSS]" : string.Empty;
                string label = $"Tang {lv.FloorNumber}: {lv.Name} [{lv.Biome} - {lv.Mode}]{bossTag}";
                if (GUI.Button(new Rect(box.x + 28, y, box.width - 56, 36), label, _buttonStyle))
                {
                    vm.OnStartSelectedLevel?.Invoke(i);
                }

                y += 42;
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 220) * 0.5f), box.y + box.height - 52, 220, 38), "QUAY LAI MENU", _buttonStyle))
            {
                vm.OnReturnToMainMenu?.Invoke();
            }
        }

        private void DrawPauseOverlay(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(400, 310);
            GUI.Box(box, string.Empty, _panelStyle);

            GUI.Label(new Rect(box.x, box.y + 20, box.width, 40), "TAM DUNG", _titleStyle);

            float btnW = 270;
            float btnX = box.x + ((box.width - btnW) * 0.5f);
            float y = box.y + 82;

            if (GUI.Button(new Rect(btnX, y, btnW, 42), "TIEP TUC CHOI [ESC/P]", _buttonStyle))
            {
                vm.OnResumeGame?.Invoke();
            }

            y += 52;
            if (GUI.Button(new Rect(btnX, y, btnW, 42), "LUU GAME (SAVE SLOT 1)", _buttonStyle))
            {
                vm.OnSaveGame?.Invoke();
            }

            y += 52;
            if (GUI.Button(new Rect(btnX, y, btnW, 42), "VE MENU CHINH", _buttonStyle))
            {
                vm.OnReturnToMainMenu?.Invoke();
            }

            if (vm.PauseScreen != null && !string.IsNullOrWhiteSpace(vm.PauseScreen.LastSaveMessage))
            {
                GUI.Label(new Rect(box.x + 20, box.y + 252, box.width - 40, 32), vm.PauseScreen.LastSaveMessage, _subtitleStyle);
            }
        }

        private void DrawInventoryOverlay(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(560, 440);
            GUI.Box(box, string.Empty, _panelStyle);

            GUI.Label(new Rect(box.x, box.y + 16, box.width, 40), "TUI DO & TRANG BI [I]", _titleStyle);
            GUI.Label(
                new Rect(box.x + 24, box.y + 58, box.width - 48, 26),
                $"Dang cam: {vm.EquippedWeaponName}  |  Giap: {vm.EquippedArmorValue}  |  Vang: {vm.Gold} G",
                _subtitleStyle);

            IReadOnlyList<Item> items = vm.InventoryScreen != null
                ? vm.InventoryScreen.Items
                : Array.Empty<Item>();

            float y = box.y + 96;
            if (items.Count == 0)
            {
                GUI.Label(new Rect(box.x + 24, y + 30, box.width - 48, 34), "Tui do trong. Ha quai de nhat vat pham hoac mua o Cua hang [B].", _labelStyle);
            }
            else
            {
                int maxShown = Math.Min(items.Count, 7);
                for (int i = 0; i < maxShown; i++)
                {
                    Item item = items[i];
                    ItemDescriptor desc = item.Describe();
                    Texture2D icon = ResolveIconByKind(desc.Kind);
                    float textX = box.x + 24;
                    if (icon != null)
                    {
                        GUI.DrawTexture(new Rect(box.x + 24, y + 3, 28, 28), icon, ScaleMode.ScaleToFit);
                        textX = box.x + 58;
                    }

                    string info = $"{i + 1}. [{desc.Kind}] {desc.Name} ({desc.Rarity})";
                    GUI.Label(new Rect(textX, y + 6, box.width - 204, 30), info, _labelStyle);
                    if (GUI.Button(new Rect(box.x + box.width - 138, y, 114, 34), "Dung/Mac", _buttonStyle))
                    {
                        vm.OnUseInventoryIndex?.Invoke(i);
                    }

                    y += 40;
                }
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 200) * 0.5f), box.y + box.height - 50, 200, 36), "DONG TUI DO [I]", _buttonStyle))
            {
                vm.OnToggleInventory?.Invoke();
            }
        }

        private void DrawShopOverlay(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(600, 450);
            GUI.Box(box, string.Empty, _panelStyle);

            GUI.Label(new Rect(box.x, box.y + 16, box.width, 40), "CUA HANG HAM NGUC [B]", _titleStyle);
            GUI.Label(new Rect(box.x + 24, box.y + 56, box.width - 48, 26), $"Vang hien co: {vm.Gold} G", _subtitleStyle);

            IReadOnlyList<ShopOffer> offers = vm.ShopScreen != null
                ? vm.ShopScreen.Offers
                : Array.Empty<ShopOffer>();

            float y = box.y + 94;
            int maxShown = Math.Min(offers.Count, 7);
            for (int i = 0; i < maxShown; i++)
            {
                ShopOffer offer = offers[i];
                Texture2D icon = ResolveIconByOfferId(offer.OfferId, offer.DisplayName);
                float textX = box.x + 24;
                if (icon != null)
                {
                    GUI.DrawTexture(new Rect(box.x + 24, y + 3, 28, 28), icon, ScaleMode.ScaleToFit);
                    textX = box.x + 58;
                }

                string line = $"{offer.DisplayName}  -  {offer.Price} G  (Con: {offer.Stock})";
                GUI.Label(new Rect(textX, y + 6, box.width - 200, 30), line, _labelStyle);

                bool canBuy = !offer.IsSoldOut && vm.Gold >= offer.Price;
                GUI.enabled = canBuy;
                string btnText = offer.IsSoldOut ? "Het hang" : "Mua";
                if (GUI.Button(new Rect(box.x + box.width - 130, y, 106, 34), btnText, _buttonStyle))
                {
                    vm.OnBuyShopOffer?.Invoke(offer.OfferId);
                }

                GUI.enabled = true;
                y += 42;
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 220) * 0.5f), box.y + box.height - 50, 220, 36), "DONG CUA HANG [B]", _buttonStyle))
            {
                vm.OnToggleShop?.Invoke();
            }
        }

        private void DrawHighScoreScreen(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(560, 430);
            GUI.Box(box, string.Empty, _panelStyle);

            GUI.Label(new Rect(box.x, box.y + 18, box.width, 40), "BANG XEP HANG (TOP SCORES)", _titleStyle);

            IReadOnlyList<HighScoreEntry> entries = vm.HighScoreScreen != null
                ? vm.HighScoreScreen.Entries
                : Array.Empty<HighScoreEntry>();

            float y = box.y + 74;
            if (entries.Count == 0)
            {
                GUI.Label(new Rect(box.x + 24, y + 30, box.width - 48, 30), "Chua co ky luc nao duoc ghi nhan.", _subtitleStyle);
            }
            else
            {
                int maxShown = Math.Min(entries.Count, 8);
                for (int i = 0; i < maxShown; i++)
                {
                    HighScoreEntry e = entries[i];
                    string tag = e.Victory ? "THANG" : "THUA";
                    string line = $"#{i + 1}  {e.PlayerName}  |  Diem: {e.Score}  |  Tang {e.FloorReached}  |  Ha guc: {e.EnemiesDefeated}  [{tag}]";
                    GUI.Label(new Rect(box.x + 26, y, box.width - 52, 30), line, _labelStyle);
                    y += 34;
                }
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 220) * 0.5f), box.y + box.height - 52, 220, 38), "QUAY LAI MENU", _buttonStyle))
            {
                vm.OnReturnToMainMenu?.Invoke();
            }
        }

        private void DrawRunSummary(RunSummaryScreen summary, DungeonUiViewModel vm, bool isVictory)
        {
            Rect box = CenteredRect(460, 340);
            GUI.Box(box, string.Empty, _panelStyle);

            string heading = isVictory ? "CHIEN THANG HAM NGUC!" : "BAN DA GUC NGA!";
            GUI.Label(new Rect(box.x, box.y + 22, box.width, 44), heading, _titleStyle);

            if (summary != null)
            {
                GUI.Label(new Rect(box.x + 36, box.y + 84, box.width - 72, 28), $"Diem tong: {summary.FinalScore}", _subtitleStyle);
                GUI.Label(new Rect(box.x + 36, box.y + 116, box.width - 72, 26), $"So tang vuot qua: {summary.FloorsCleared}", _labelStyle);
                GUI.Label(new Rect(box.x + 36, box.y + 144, box.width - 72, 26), $"Quai ha guc: {summary.EnemiesKilled}  |  Boss: {summary.BossesKilled}", _labelStyle);
                GUI.Label(new Rect(box.x + 36, box.y + 172, box.width - 72, 26), $"Thoi gian: {summary.ElapsedSeconds:F1}s", _labelStyle);
            }

            if (GUI.Button(new Rect(box.x + 40, box.y + 224, 180, 42), "CHOI LAI", _buttonStyle))
            {
                vm.OnStartNewGame?.Invoke();
            }

            if (GUI.Button(new Rect(box.x + 240, box.y + 224, 180, 42), "VE MENU CHINH", _buttonStyle))
            {
                vm.OnReturnToMainMenu?.Invoke();
            }
        }

        private void DrawToast(string message)
        {
            float w = Mathf.Min(540.0f, Screen.width - 40.0f);
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - 96.0f, w, 34.0f);
            GUI.Box(r, message, _toastStyle);
        }

        private void DrawBar(Rect rect, float ratio, Texture2D fillTex, string text)
        {
            float clamped = Mathf.Clamp01(ratio);
            GUI.DrawTexture(rect, _barBgTex);
            if (clamped > 0.0f)
            {
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * clamped, rect.height), fillTex);
            }

            var centered = new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(rect, text, centered);
        }

        private void DrawMenuBackground(float dimAlpha)
        {
            DrawScreenBackground(_mainMenuBg, dimAlpha);
        }

        private void DrawScreenBackground(Texture2D bgTex, float dimAlpha)
        {
            if (bgTex != null)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), bgTex, ScaleMode.ScaleAndCrop);
            }

            DrawBackdrop(dimAlpha);
        }

        private Texture2D ResolveIconByKind(string kind)
        {
            if (string.Equals(kind, "HealthPotion", StringComparison.OrdinalIgnoreCase)) return _iconHealthPotion;
            if (string.Equals(kind, "ManaPotion", StringComparison.OrdinalIgnoreCase)) return _iconManaPotion;
            if (string.Equals(kind, "Weapon", StringComparison.OrdinalIgnoreCase)) return _iconSword;
            if (string.Equals(kind, "Armor", StringComparison.OrdinalIgnoreCase)) return _iconShield;
            if (kind != null && kind.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) >= 0) return _iconScroll;
            return _iconGold;
        }

        private Texture2D ResolveIconByOfferId(string offerId, string displayName)
        {
            string probe = $"{offerId} {displayName}";
            if (probe.IndexOf("mana", StringComparison.OrdinalIgnoreCase) >= 0) return _iconManaPotion;
            if (probe.IndexOf("potion", StringComparison.OrdinalIgnoreCase) >= 0 || probe.IndexOf("hp", StringComparison.OrdinalIgnoreCase) >= 0) return _iconHealthPotion;
            if (probe.IndexOf("scroll", StringComparison.OrdinalIgnoreCase) >= 0 || probe.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0 || probe.IndexOf("frost", StringComparison.OrdinalIgnoreCase) >= 0) return _iconScroll;
            if (probe.IndexOf("armor", StringComparison.OrdinalIgnoreCase) >= 0 || probe.IndexOf("shield", StringComparison.OrdinalIgnoreCase) >= 0 || probe.IndexOf("mail", StringComparison.OrdinalIgnoreCase) >= 0 || probe.IndexOf("plate", StringComparison.OrdinalIgnoreCase) >= 0) return _iconShield;
            return _iconSword;
        }

        private void DrawBackdrop(float alpha)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.03f, 0.04f, 0.08f, alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _backdropTex);
            GUI.color = prev;
        }

        private static Rect CenteredRect(float width, float height)
        {
            float w = Mathf.Min(width, Screen.width - 28.0f);
            float h = Mathf.Min(height, Screen.height - 28.0f);
            return new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
            {
                return;
            }

            _mainMenuBg = Resources.Load<Texture2D>("Art/UI/main_menu_bg");
            _victoryBg = Resources.Load<Texture2D>("Art/UI/victory_bg");
            _gameOverBg = Resources.Load<Texture2D>("Art/UI/gameover_bg");
            _iconGold = LoadCrispIcon("Art/Loot/loot_gold_pile");
            _iconHealthPotion = LoadCrispIcon("Art/Loot/loot_health_potion");
            _iconManaPotion = LoadCrispIcon("Art/Loot/loot_mana_potion");
            _iconScroll = LoadCrispIcon("Art/Loot/loot_enchant_scroll");
            _iconSword = LoadCrispIcon("Art/Loot/loot_crystal_sword");
            _iconShield = LoadCrispIcon("Art/Loot/loot_crystal_shield");

            _panelBgTex = MakeSolidTexture(new Color(0.09f, 0.11f, 0.17f, 0.94f));
            _backdropTex = MakeSolidTexture(Color.white);
            _hpFillTex = MakeSolidTexture(new Color(0.80f, 0.18f, 0.22f, 1.0f));
            _mpFillTex = MakeSolidTexture(new Color(0.18f, 0.45f, 0.85f, 1.0f));
            _bossFillTex = MakeSolidTexture(new Color(0.68f, 0.14f, 0.62f, 1.0f));
            _barBgTex = MakeSolidTexture(new Color(0.16f, 0.17f, 0.22f, 1.0f));
            _buttonBgTex = MakeSolidTexture(new Color(0.18f, 0.23f, 0.34f, 1.0f));
            _buttonHoverTex = MakeSolidTexture(new Color(0.28f, 0.36f, 0.52f, 1.0f));

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _panelBgTex;

            _hudBoxStyle = new GUIStyle(GUI.skin.box);
            _hudBoxStyle.normal.background = MakeSolidTexture(new Color(0.06f, 0.08f, 0.13f, 0.86f));

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 30,
                fontStyle = FontStyle.Bold
            };
            _titleStyle.normal.textColor = new Color(0.55f, 0.88f, 1.0f, 1.0f);

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18
            };
            _subtitleStyle.normal.textColor = new Color(0.96f, 0.88f, 0.55f, 1.0f);

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 17
            };
            _labelStyle.normal.textColor = new Color(0.93f, 0.94f, 0.96f, 1.0f);

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18
            };
            _buttonStyle.normal.background = _buttonBgTex;
            _buttonStyle.hover.background = _buttonHoverTex;
            _buttonStyle.normal.textColor = Color.white;
            _buttonStyle.hover.textColor = new Color(1.0f, 0.96f, 0.72f, 1.0f);

            _toastStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18
            };
            _toastStyle.normal.background = MakeSolidTexture(new Color(0.10f, 0.30f, 0.24f, 0.94f));
            _toastStyle.normal.textColor = new Color(0.95f, 1.0f, 0.92f, 1.0f);

            if (_font != null)
            {
                _titleStyle.font = _font;
                _subtitleStyle.font = _font;
                _labelStyle.font = _font;
                _buttonStyle.font = _font;
                _toastStyle.font = _font;
            }

            _stylesReady = true;
        }

        private static Texture2D LoadCrispIcon(string resourcePath)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
            }

            return tex;
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }
    }
#endif
}
