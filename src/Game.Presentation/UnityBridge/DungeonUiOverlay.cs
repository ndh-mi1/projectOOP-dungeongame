using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Core.ValueObjects;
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
        public int CrystalShards { get; set; }
        public string PlayerStateLabel { get; set; }
        public IReadOnlyList<StatusEffect> PlayerStatusEffects { get; set; }
        public IWeapon EquippedWeapon { get; set; }
        public string EquippedWeaponName { get; set; }
        public int EquippedArmorValue { get; set; }
        public int GroundLootCount { get; set; }
        public string ActiveBossName { get; set; }
        public int ActiveBossHp { get; set; }
        public int ActiveBossMaxHp { get; set; }
        public int ActiveBossPhase { get; set; }
        public float BossPhaseFlashTimer { get; set; }
        public string ReactionBannerTitle { get; set; }
        public string ReactionBannerSubtitle { get; set; }
        public Color ReactionBannerColor { get; set; }
        public float ReactionBannerTimer { get; set; }
        public int TotalReactionsTriggered { get; set; }
        public float RunSummaryRevealElapsed { get; set; }
        public float FireCooldown { get; set; }
        public float IceCooldown { get; set; }
        public float LightningCooldown { get; set; }
        public float PoisonCooldown { get; set; }
        public float DashCooldown { get; set; }
        public float DashMaxCooldown { get; set; } = 1.80f;
        public float MeleeCooldown { get; set; }
        public float MeleeMaxCooldown { get; set; } = 0.38f;
        public int AliveEnemyCount { get; set; }
        public int TotalFloorEnemies { get; set; }
        public bool ExitUnlocked { get; set; }
        public bool IsRoomLocked { get; set; }
        public int LockedRoomEnemiesLeft { get; set; }
        public bool IsGuarding { get; set; }
        public bool BoonVampireSoul { get; set; }
        public bool BoonElementalStorm { get; set; }
        public bool BoonWindStep { get; set; }
        public int PlayerExperience { get; set; }
        public int PlayerExperienceToNext { get; set; } = 100;
        public string SelectedHeroKey { get; set; } = "knight";
        public Action<string> OnStartWithHero { get; set; }
        public bool IsMuted { get; set; }
        public string CenterBannerTitle { get; set; }
        public string CenterBannerSubtitle { get; set; }
        public float CenterBannerTimer { get; set; }
        public bool IsBoonChoiceOpen { get; set; }
        public string[] BoonTitles { get; set; }
        public string[] BoonDescriptions { get; set; }
        public Action<int> OnSelectBoon { get; set; }
        public Action OnToggleMute { get; set; }
        public Action OnQuickHeal { get; set; }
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
    /// Pure visual IMGUI renderer for all 9 screens registered in <see cref="ScreenManager"/>.
    /// Uses <see cref="PixelUiSkin"/> (9-slice pixel frames + zero-GC cached styles) and existing
    /// Assets/Resources sprites for a cohesive Dark/Crystal Fantasy roguelike UI.
    /// </summary>
    public sealed class DungeonUiOverlay
    {
        private readonly PixelUiSkin _skin;
        private bool _assetsLoaded;

        private Texture2D _mainMenuBg;
        private Texture2D _victoryBg;
        private Texture2D _gameOverBg;
        private Texture2D _heroIdleSheet;
        private Texture2D _heroDashSheet;
        private Texture2D _heroGuardSheet;
        private Texture2D _mageIdleSheet;
        private Texture2D _mageDashSheet;
        private Texture2D _mageGuardSheet;
        private Texture2D _darkKnightIdleSheet;
        private Texture2D _darkKnightDashSheet;
        private Texture2D _darkKnightGuardSheet;
        private Texture2D _merchantIdleSheet;
        private Texture2D _iconGold;
        private Texture2D _iconHealthPotion;
        private Texture2D _iconManaPotion;
        private Texture2D _iconScroll;
        private Texture2D _iconSword;
        private Texture2D _iconShield;
        private Texture2D _iconBoonCrystal;
        private Texture2D _uiTitleCrest;
        private Texture2D _uiIconBossSkull;
        private Texture2D _uiIconLock;
        private Texture2D _uiIconGuideBook;
        private Texture2D _uiIconTrophy;
        private Texture2D _uiIconLevelUp;
        private Texture2D _iconFireball;
        private Texture2D _iconFrostLance;
        private Texture2D _iconLightningOrb;
        private Texture2D _iconPoisonBolt;

        private float _hpTrailRatio = 1.0f;
        private float _bossTrailRatio = 1.0f;
        private int _selectedInventoryIndex;
        private bool _isGuideOpen;
        private bool _isHeroSelectOpen;
        private int _guideTabIndex;
        private Vector2 _levelSelectScroll;

        private sealed class InventoryDisplayGroup
        {
            public int FirstRealIndex { get; set; }
            public Item SampleItem { get; set; }
            public ItemDescriptor Descriptor { get; set; }
            public int Count { get; set; }
        }

        public DungeonUiOverlay(Font font)
        {
            _skin = new PixelUiSkin(font);
        }

        public void Draw(DungeonUiViewModel vm)
        {
            if (vm == null || vm.ScreenManager == null || vm.ScreenManager.CurrentScreen == null)
            {
                return;
            }

            EnsureReady();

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
                    DrawScreenBackground(_mainMenuBg, 0.28f);
                    DrawMainMenu(vm);
                    break;
                case ScreenId.LevelSelect:
                    DrawScreenBackground(_mainMenuBg, 0.56f);
                    DrawLevelSelect(vm);
                    break;
                case ScreenId.Pause:
                    DrawBackdrop(0.58f);
                    DrawPauseOverlay(vm);
                    break;
                case ScreenId.Inventory:
                    DrawBackdrop(0.60f);
                    DrawInventoryOverlay(vm);
                    break;
                case ScreenId.Shop:
                    DrawBackdrop(0.60f);
                    DrawShopOverlay(vm);
                    break;
                case ScreenId.HighScore:
                    DrawScreenBackground(_mainMenuBg, 0.62f);
                    DrawHighScoreScreen(vm);
                    break;
                case ScreenId.Victory:
                    DrawScreenBackground(_victoryBg ?? _mainMenuBg, 0.42f);
                    DrawRunSummary(vm.VictoryScreen, vm, isVictory: true);
                    break;
                case ScreenId.GameOver:
                    DrawScreenBackground(_gameOverBg ?? _mainMenuBg, 0.54f);
                    DrawRunSummary(vm.GameOverScreen, vm, isVictory: false);
                    break;
                case ScreenId.Playing:
                default:
                    if (vm.IsBoonChoiceOpen)
                    {
                        DrawBackdrop(0.66f);
                        DrawBoonSelectionOverlay(vm);
                    }
                    break;
            }

            if (_isHeroSelectOpen)
            {
                DrawBackdrop(0.68f);
                DrawHeroSelectOverlay(vm);
            }

            if (_isGuideOpen)
            {
                DrawBackdrop(0.68f);
                DrawHowToPlayOverlay();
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

            float targetHpRatio = hud.PlayerMaxHealth > 0 ? (float)hud.PlayerCurrentHealth / hud.PlayerMaxHealth : 0.0f;
            _hpTrailRatio = _hpTrailRatio < targetHpRatio
                ? targetHpRatio
                : Mathf.MoveTowards(_hpTrailRatio, targetHpRatio, Time.deltaTime * 0.45f);

            bool isLowHp = targetHpRatio > 0.0f && targetHpRatio <= 0.30f;
            if (isLowHp)
            {
                float pulse = 0.14f + (0.10f * Mathf.Abs(Mathf.Sin(Time.time * 4.5f)));
                DrawLowHpVignette(pulse);
            }

            // 1. TOP-LEFT: Compact Hero Portrait + Vitals Card (HP, MP, XP + Stats)
            Rect card = new Rect(14, 14, 378, 128);
            GUI.Box(card, string.Empty, _skin.HudCardStyle);

            Rect portraitBox = new Rect(card.x + 10, card.y + 12, 56, 56);
            GUI.Box(portraitBox, string.Empty, _skin.InsetStyle);
            Texture2D activeIdle = ResolveHeroIdleSheet(vm.SelectedHeroKey);
            if (activeIdle != null)
            {
                _skin.DrawCroppedStripFrame(new Rect(portraitBox.x + 4, portraitBox.y + 4, 48, 48), activeIdle, 0);
            }

            Color portraitBorder = isLowHp
                ? PixelUiSkin.ColorCrimsonHi
                : (vm.IsGuarding ? PixelUiSkin.ColorCyanAccent : PixelUiSkin.ColorBevelLight);
            _skin.DrawBorderRect(portraitBox, portraitBorder, 1.5f);

            float barX = card.x + 76;
            float barW = card.width - 88;
            _skin.DrawCrystalBar(
                new Rect(barX, card.y + 12, barW, 22),
                targetHpRatio,
                _hpTrailRatio,
                PixelUiSkin.ColorCrimson,
                PixelUiSkin.ColorCrimsonHi,
                $"HP  {hud.PlayerCurrentHealth} / {hud.PlayerMaxHealth}",
                segments: 5);

            float mpRatio = hud.PlayerMaxMana > 0 ? (float)hud.PlayerCurrentMana / hud.PlayerMaxMana : 0.0f;
            _skin.DrawCrystalBar(
                new Rect(barX, card.y + 38, barW, 18),
                mpRatio,
                mpRatio,
                PixelUiSkin.ColorMana,
                PixelUiSkin.ColorManaHi,
                $"MP  {hud.PlayerCurrentMana} / {hud.PlayerMaxMana}",
                segments: 4);

            // XP Progress Bar with bespoke PixelLab Level-Up icon
            float xpRatio = vm.PlayerExperienceToNext > 0 ? (float)vm.PlayerExperience / vm.PlayerExperienceToNext : 0.0f;
            float xpBarX = barX;
            float xpBarW = barW;
            if (_uiIconLevelUp != null)
            {
                GUI.DrawTexture(new Rect(barX, card.y + 59, 16, 16), _uiIconLevelUp, ScaleMode.ScaleToFit);
                xpBarX = barX + 20;
                xpBarW = barW - 20;
            }

            _skin.DrawCrystalBar(
                new Rect(xpBarX, card.y + 60, xpBarW, 14),
                xpRatio,
                xpRatio,
                new Color(0.76f, 0.58f, 0.14f, 1.0f),
                PixelUiSkin.ColorGoldAccent,
                $"LV.{hud.PlayerLevel} · XP {vm.PlayerExperience}/{vm.PlayerExperienceToNext}",
                segments: 0);

            // Compact bottom row: 3 Crystal Pips + Gold + Armor + Kills
            float rowY = card.y + 88;
            for (int c = 0; c < 3; c++)
            {
                Rect pip = new Rect(card.x + 12 + (c * 20), rowY + 2, 18, 22);
                Color prev = GUI.color;
                GUI.color = c < vm.CrystalShards ? Color.white : new Color(0.28f, 0.34f, 0.45f, 0.55f);
                if (_iconBoonCrystal != null)
                {
                    GUI.DrawTexture(pip, _iconBoonCrystal, ScaleMode.ScaleToFit);
                }
                else
                {
                    GUI.DrawTexture(new Rect(pip.x + 3, pip.y + 4, 12, 12), _skin.PixelTex);
                }

                GUI.color = prev;
            }

            float statX = card.x + 78;
            if (_iconGold != null)
            {
                GUI.DrawTexture(new Rect(statX, rowY + 3, 20, 20), _iconGold, ScaleMode.ScaleToFit);
                statX += 24;
            }

            _skin.DrawShadowedLabel(new Rect(statX, rowY + 1, 74, 24), $"{vm.Gold} G", _skin.LabelStyle, PixelUiSkin.ColorGoldAccent);
            statX += 72;

            if (_iconShield != null)
            {
                GUI.DrawTexture(new Rect(statX, rowY + 3, 18, 20), _iconShield, ScaleMode.ScaleToFit);
                statX += 22;
            }

            _skin.DrawShadowedLabel(new Rect(statX, rowY + 1, 40, 24), $"{vm.EquippedArmorValue}", _skin.LabelStyle, PixelUiSkin.ColorCyanAccent);
            statX += 42;

            _skin.DrawShadowedLabel(
                new Rect(statX, rowY + 1, 130, 24),
                $"LV.{hud.PlayerLevel} · {hud.TotalKillsObserved} diệt",
                _skin.SmallLeftStyle,
                Color.white);

            // Active Boon Badges (Hades-style persistent run power indicators)
            DrawActiveBoonBadges(card.xMax + 8, card.y, vm);

            // Status Effect Pills directly below Hero Card
            DrawStatusEffectBadges(card.x, card.yMax + 6, vm.PlayerStatusEffects);

            if (vm.GroundLootCount > 0)
            {
                Rect lootPill = new Rect(card.x, card.yMax + 34, 260, 24);
                GUI.Box(lootPill, string.Empty, _skin.InsetStyle);
                _skin.DrawShadowedLabel(
                    lootPill,
                    $"[E] Nhặt {vm.GroundLootCount} vật phẩm trên sàn",
                    _skin.SmallCenteredStyle,
                    PixelUiSkin.ColorGoldAccent);
            }

            // 2. TOP-CENTER: Boss HP Bar OR Sleek Biome Floor Ribbon + Exit Gate Status
            bool hasBoss = !string.IsNullOrWhiteSpace(vm.ActiveBossName) && vm.ActiveBossMaxHp > 0 && vm.ActiveBossHp > 0;
            float reactionTopY = 86.0f;
            if (hasBoss)
            {
                DrawTopBossBar(vm);
                reactionTopY = 100.0f;
            }
            else
            {
                float ribW = 340.0f;
                Rect rib = new Rect((Screen.width - ribW) * 0.5f, 14, ribW, 32);
                GUI.Box(rib, string.Empty, _skin.HudCardStyle);
                _skin.DrawShadowedLabel(
                    rib,
                    $"TẦNG {vm.FloorNumber}  ·  {vm.BiomeName.ToUpperInvariant()}",
                    _skin.SubtitleStyle,
                    PixelUiSkin.ColorGoldAccent);

                // Gate Unlock / Room Lockdown Counter Pill (with PixelLab Lock Icon)
                Rect gatePill = new Rect((Screen.width - ribW) * 0.5f, 50, ribW, 24);
                GUI.Box(gatePill, string.Empty, _skin.InsetStyle);
                if (vm.IsRoomLocked)
                {
                    _skin.DrawBorderRect(gatePill, PixelUiSkin.ColorCrimsonHi, 1.5f);
                    if (_uiIconLock != null)
                    {
                        GUI.DrawTexture(new Rect(gatePill.x + 8, gatePill.y + 3, 18, 18), _uiIconLock, ScaleMode.ScaleToFit);
                    }

                    _skin.DrawShadowedLabel(
                        new Rect(gatePill.x + 24, gatePill.y, gatePill.width - 28, gatePill.height),
                        $"PHÒNG ĐANG KHÓA  ·  DIỆT CÒN {vm.LockedRoomEnemiesLeft} QUÁI",
                        _skin.SmallCenteredStyle,
                        PixelUiSkin.ColorCrimsonHi);
                }
                else if (vm.ExitUnlocked)
                {
                    _skin.DrawBorderRect(gatePill, PixelUiSkin.ColorUpgrade, 1.5f);
                    if (_iconBoonCrystal != null)
                    {
                        GUI.DrawTexture(new Rect(gatePill.x + 8, gatePill.y + 3, 18, 18), _iconBoonCrystal, ScaleMode.ScaleToFit);
                    }

                    _skin.DrawShadowedLabel(
                        new Rect(gatePill.x + 24, gatePill.y, gatePill.width - 28, gatePill.height),
                        "CỔNG TẦNG SAU ĐÃ MỞ! TÌM CẦU THANG",
                        _skin.SmallCenteredStyle,
                        PixelUiSkin.ColorUpgrade);
                }
                else
                {
                    _skin.DrawBorderRect(gatePill, PixelUiSkin.ColorGoldAccent, 1.0f);
                    if (_uiIconLock != null)
                    {
                        GUI.DrawTexture(new Rect(gatePill.x + 8, gatePill.y + 3, 18, 18), _uiIconLock, ScaleMode.ScaleToFit);
                    }

                    _skin.DrawShadowedLabel(
                        new Rect(gatePill.x + 24, gatePill.y, gatePill.width - 28, gatePill.height),
                        $"Quái còn lại: {vm.AliveEnemyCount}/{Math.Max(vm.AliveEnemyCount, vm.TotalFloorEnemies)}  ·  Diệt hết để mở cổng",
                        _skin.SmallCenteredStyle,
                        PixelUiSkin.ColorGoldAccent);
                }
            }

            // Elemental Reaction Banner (never collides with Boss Bar)
            if (vm.ReactionBannerTimer > 0.0f && !string.IsNullOrWhiteSpace(vm.ReactionBannerTitle))
            {
                DrawReactionBanner(vm.ReactionBannerTitle, vm.ReactionBannerSubtitle, vm.ReactionBannerColor, reactionTopY);
            }

            // Dramatic Center Banner (Boss Intro / Boss Defeated)
            if (vm.CenterBannerTimer > 0.0f && !string.IsNullOrWhiteSpace(vm.CenterBannerTitle))
            {
                DrawCenterBanner(vm.CenterBannerTitle, vm.CenterBannerSubtitle, vm.CenterBannerTimer);
            }

            // 3. TOP-RIGHT: Compact 1-Row Utility Pill Bar
            const float pillW = 76.0f;
            const float pillGap = 6.0f;
            float rightEdge = Screen.width - 14.0f;
            if (GUI.Button(new Rect(rightEdge - pillW, 14, pillW, 32), "[P] Dừng", _skin.PillButtonStyle))
            {
                vm.OnTogglePause?.Invoke();
            }

            if (GUI.Button(new Rect(rightEdge - (pillW * 2) - pillGap, 14, pillW, 32), vm.IsMuted ? "[M] Tắt" : "[M] Nhạc", _skin.PillButtonStyle))
            {
                vm.OnToggleMute?.Invoke();
            }

            if (GUI.Button(new Rect(rightEdge - (pillW * 3) - (pillGap * 2), 14, pillW, 32), "[H] Máu", _skin.PillButtonStyle))
            {
                vm.OnQuickHeal?.Invoke();
            }

            if (GUI.Button(new Rect(rightEdge - (pillW * 4) - (pillGap * 3), 14, pillW, 32), "[B] Shop", _skin.PillButtonStyle))
            {
                vm.OnToggleShop?.Invoke();
            }

            if (GUI.Button(new Rect(rightEdge - (pillW * 5) - (pillGap * 4), 14, pillW, 32), "[I] Túi", _skin.PillButtonStyle))
            {
                vm.OnToggleInventory?.Invoke();
            }

            // 4. BOTTOM-CENTER: Permanent 6-Slot Pixel Icon Action Hotbar (Always visible even during Boss!)
            DrawBottomSkillBar(vm, hud.PlayerCurrentMana);
        }

        private void DrawTopBossBar(DungeonUiViewModel vm)
        {
            float bossRatio = (float)vm.ActiveBossHp / vm.ActiveBossMaxHp;
            _bossTrailRatio = _bossTrailRatio < bossRatio
                ? bossRatio
                : Mathf.MoveTowards(_bossTrailRatio, bossRatio, Time.deltaTime * 0.35f);

            float bw = Mathf.Min(540.0f, Screen.width - 80.0f);
            float bx = (Screen.width - bw) * 0.5f;
            Rect frame = new Rect(bx - 10, 12, bw + 20, 74);
            GUI.Box(frame, string.Empty, _skin.HudCardStyle);

            if (vm.BossPhaseFlashTimer > 0.0f)
            {
                _skin.DrawBorderRect(frame, new Color(1.0f, 0.35f, 0.60f, Mathf.Clamp01(vm.BossPhaseFlashTimer)), 2.5f);
            }

            int phase = Math.Max(1, vm.ActiveBossPhase);
            string phasePips = phase >= 3 ? "PHA 3 · CUỒNG NỘ" : (phase == 2 ? "PHA 2 · TĂNG TỐC" : "PHA 1");
            float titleOffsetX = bx;
            if (_uiIconBossSkull != null)
            {
                GUI.DrawTexture(new Rect(bx, 14, 26, 26), _uiIconBossSkull, ScaleMode.ScaleToFit);
                titleOffsetX = bx + 32;
            }

            _skin.DrawShadowedLabel(
                new Rect(titleOffsetX, 16, bw * 0.62f, 24),
                $"BOSS · {vm.ActiveBossName.ToUpperInvariant()}",
                _skin.LabelStyle,
                PixelUiSkin.ColorGoldAccent);
            _skin.DrawShadowedLabel(
                new Rect(bx + (bw * 0.55f), 16, bw * 0.45f, 24),
                phasePips,
                _skin.LabelRightStyle,
                phase >= 3 ? PixelUiSkin.ColorCrimsonHi : PixelUiSkin.ColorCyanAccent);

            _skin.DrawCrystalBar(
                new Rect(bx, 44, bw, 28),
                bossRatio,
                _bossTrailRatio,
                PixelUiSkin.ColorBossFill,
                PixelUiSkin.ColorBossHi,
                $"{vm.ActiveBossHp} / {vm.ActiveBossMaxHp}",
                segments: 3);
        }

        private void DrawBottomSkillBar(DungeonUiViewModel vm, int currentMana)
        {
            const float slotW = 62.0f;
            const float slotH = 68.0f;
            const float gap = 8.0f;
            const int slotCount = 6;
            float totalW = (slotW * slotCount) + (gap * (slotCount - 1));
            float startX = (Screen.width - totalW) * 0.5f;
            float y = Screen.height - slotH - 14.0f;

            // Subtle dark tray behind the 6 skill slots
            GUI.Box(new Rect(startX - 10, y - 6, totalW + 20, slotH + 12), string.Empty, _skin.HudCardStyle);

            // Sleek melee swing cooldown indicator bar right above the hotbar
            if (vm.MeleeCooldown > 0.0f && vm.MeleeMaxCooldown > 0.01f)
            {
                float meleeRatio = 1.0f - Mathf.Clamp01(vm.MeleeCooldown / vm.MeleeMaxCooldown);
                _skin.DrawCrystalBar(
                    new Rect(startX + (totalW - 140.0f) * 0.5f, y - 16, 140.0f, 8.0f),
                    meleeRatio,
                    meleeRatio,
                    PixelUiSkin.ColorGoldAccent,
                    Color.white,
                    string.Empty);
            }

            float dashMax = vm.DashMaxCooldown > 0.05f ? vm.DashMaxCooldown : 1.80f;
            DrawSkillSlot(startX + (slotW + gap) * 0, y, slotW, slotH, "1", "12MP", vm.FireCooldown, 0.70f, currentMana >= 12, false, _iconFireball, false, new Color(1.0f, 0.48f, 0.18f, 1.0f));
            DrawSkillSlot(startX + (slotW + gap) * 1, y, slotW, slotH, "2/Q", "12MP", vm.IceCooldown, 0.85f, currentMana >= 12, false, _iconFrostLance, false, new Color(0.42f, 0.90f, 1.0f, 1.0f));
            DrawSkillSlot(startX + (slotW + gap) * 2, y, slotW, slotH, "3/F", "15MP", vm.LightningCooldown, 1.15f, currentMana >= 15, false, _iconLightningOrb, false, new Color(1.0f, 0.92f, 0.30f, 1.0f));
            DrawSkillSlot(startX + (slotW + gap) * 3, y, slotW, slotH, "4", "14MP", vm.PoisonCooldown, 1.40f, currentMana >= 14, false, _iconPoisonBolt, false, new Color(0.45f, 0.96f, 0.42f, 1.0f));
            Texture2D activeDash = ResolveHeroDashSheet(vm.SelectedHeroKey);
            Texture2D activeGuard = ResolveHeroGuardSheet(vm.SelectedHeroKey);
            DrawSkillSlot(startX + (slotW + gap) * 4, y, slotW, slotH, "SHF", "Lướt", vm.DashCooldown, dashMax, true, false, activeDash, true, PixelUiSkin.ColorCyanAccent);
            DrawSkillSlot(startX + (slotW + gap) * 5, y, slotW, slotH, "C", "Khiên", 0.0f, 1.0f, true, vm.IsGuarding, activeGuard, true, PixelUiSkin.ColorGoldAccent);
        }

        private void DrawSkillSlot(
            float x,
            float y,
            float w,
            float h,
            string keyLabel,
            string subLabel,
            float cd,
            float maxCd,
            bool hasMana,
            bool isActive,
            Texture2D iconTex,
            bool isStripSheet,
            Color accent)
        {
            Rect r = new Rect(x, y, w, h);
            GUI.Box(r, string.Empty, isActive ? _skin.ActiveSlotStyle : _skin.InsetStyle);

            bool ready = cd <= 0.0f && hasMana;
            Color prev = GUI.color;
            GUI.color = ready ? Color.white : new Color(0.42f, 0.44f, 0.52f, 0.72f);

            Rect iconRect = new Rect(x + (w - 34) * 0.5f, y + 12, 34, 34);
            if (iconTex != null)
            {
                if (isStripSheet)
                {
                    _skin.DrawCroppedStripFrame(iconRect, iconTex, 1);
                }
                else
                {
                    GUI.DrawTexture(iconRect, iconTex, ScaleMode.ScaleToFit);
                }
            }

            GUI.color = prev;

            // Vertical cooldown sweep curtain
            if (cd > 0.0f && maxCd > 0.01f)
            {
                float ratio = Mathf.Clamp01(cd / maxCd);
                float sweepH = (h - 4.0f) * ratio;
                GUI.color = new Color(0.02f, 0.04f, 0.08f, 0.72f);
                GUI.DrawTexture(new Rect(x + 2, y + h - 2 - sweepH, w - 4, sweepH), _skin.PixelTex);
                GUI.color = prev;
                _skin.DrawShadowedLabel(new Rect(x, y + 18, w, 24), $"{cd:F1}s", _skin.LabelCenteredStyle, Color.white);
            }

            // Keycap badge at top-left
            GUI.color = new Color(0.05f, 0.08f, 0.14f, 0.92f);
            GUI.DrawTexture(new Rect(x + 2, y + 2, 26, 15), _skin.PixelTex);
            GUI.color = prev;
            _skin.DrawShadowedLabel(new Rect(x + 2, y + 1, 26, 16), keyLabel, _skin.KeycapStyle, ready ? accent : PixelUiSkin.ColorMutedText);

            // Bottom label (MP cost or action)
            _skin.DrawShadowedLabel(
                new Rect(x, y + h - 19, w, 18),
                subLabel,
                _skin.SmallCenteredStyle,
                ready ? new Color(0.90f, 0.94f, 1.0f, 1.0f) : new Color(0.95f, 0.48f, 0.48f, 1.0f));
        }

        private void DrawMainMenu(DungeonUiViewModel vm)
        {
            // Left-aligned heroic panel crowned by bespoke PixelLab Title Crest (equal 32px edges)
            float panelW = Mathf.Min(420.0f, Screen.width - 48.0f);
            float panelH = 548.0f;
            float panelX = Screen.width >= 960 ? 56.0f : (Screen.width - panelW) * 0.5f;
            float panelY = (Screen.height - panelH) * 0.5f;
            Rect box = new Rect(panelX, panelY, panelW, panelH);

            GUI.Box(box, string.Empty, _skin.PanelStyle);

            if (_uiTitleCrest != null)
            {
                GUI.DrawTexture(new Rect(box.x + ((box.width - 136.0f) * 0.5f), box.y + 14, 136.0f, 68.0f), _uiTitleCrest, ScaleMode.ScaleToFit);
            }

            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 82, box.width, 40), "CRYSTAL DEPTHS", _skin.TitleStyle, PixelUiSkin.ColorCyanAccent);
            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 120, box.width, 24), "HẦM NGỤC PHA LÊ  ·  ROGUELIKE 2D", _skin.SubtitleStyle, PixelUiSkin.ColorGoldAccent);
            _skin.DrawDivider(box.x + 32, box.y + 150, box.width - 64, PixelUiSkin.ColorCyanAccent);

            float y = box.y + 166;
            float btnW = box.width - 64;
            float btnX = box.x + 32;

            if (_skin.DrawIconButton(new Rect(btnX, y, btnW, 44), _iconSword, "CHƠI MỚI (CHỌN NHÂN VẬT)", _skin.PrimaryButtonStyle))
            {
                _isGuideOpen = false;
                _isHeroSelectOpen = true;
            }

            y += 54;
            bool canContinue = vm.MainMenuScreen != null && vm.MainMenuScreen.CanContinue;
            GUI.enabled = canContinue;
            string continueLabel = canContinue ? "CHƠI TIẾP (TIẾP TỤC FILE LƯU)" : "CHƠI TIẾP (CHƯA CÓ FILE LƯU)";
            if (_skin.DrawIconButton(new Rect(btnX, y, btnW, 40), _uiIconLevelUp, continueLabel, _skin.ButtonStyle))
            {
                _isGuideOpen = false;
                vm.OnContinueGame?.Invoke();
            }

            GUI.enabled = true;
            y += 50;
            if (_skin.DrawIconButton(new Rect(btnX, y, btnW, 40), _iconBoonCrystal, "CHỌN TẦNG & CHẾ ĐỘ", _skin.ButtonStyle))
            {
                _isGuideOpen = false;
                vm.OnOpenLevelSelect?.Invoke();
            }

            y += 50;
            if (_skin.DrawIconButton(new Rect(btnX, y, btnW, 40), _uiIconGuideBook, "HƯỚNG DẪN CHƠI CHI TIẾT", _skin.ButtonStyle))
            {
                _isGuideOpen = true;
                _guideTabIndex = 0;
            }

            y += 50;
            if (_skin.DrawIconButton(new Rect(btnX, y, btnW, 40), _uiIconTrophy, "BẢNG XẾP HẠNG (TOP SCORES)", _skin.ButtonStyle))
            {
                _isGuideOpen = false;
                vm.OnOpenHighScores?.Invoke();
            }

            y += 52;
            if (_skin.DrawIconButton(new Rect(btnX, y, btnW, 38), null, "THOÁT TRÒ CHƠI", _skin.DangerButtonStyle))
            {
                vm.OnQuitGame?.Invoke();
            }

            _skin.DrawShadowedLabel(
                new Rect(box.x + 16, box.yMax - 30, box.width - 32, 22),
                "MI4090 OOP · Unity 6 URP 2D · 3 Nhân vật · 3 Boss · 5 Phản ứng",
                _skin.SmallCenteredStyle,
                PixelUiSkin.ColorMutedText);
        }

        private void DrawLevelSelect(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(680, 520);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 14, box.width, 34), "CHỌN TẦNG & CHẾ ĐỘ CHƠI", _skin.HeaderStyle, PixelUiSkin.ColorCyanAccent);
            _skin.DrawDivider(box.x + 28, box.y + 52, box.width - 56, PixelUiSkin.ColorGoldAccent);

            IReadOnlyList<LevelDefinition> levels = vm.LevelSelectScreen != null
                ? vm.LevelSelectScreen.Levels
                : Array.Empty<LevelDefinition>();

            Rect viewRect = new Rect(box.x + 20, box.y + 62, box.width - 40, 396);
            Rect contentRect = new Rect(0, 0, box.width - 60, Math.Max(396, (levels.Count * 38) + 4));
            _levelSelectScroll = GUI.BeginScrollView(viewRect, _levelSelectScroll, contentRect);

            float y = 2;
            for (int i = 0; i < levels.Count; i++)
            {
                LevelDefinition lv = levels[i];
                bool isStory = string.Equals(lv.Mode, "Story", StringComparison.OrdinalIgnoreCase);
                string prefix = isStory ? $"Tầng {lv.FloorNumber}" : "Chế độ";
                string bossTag = lv.HasBoss ? "  [★ BOSS]" : string.Empty;
                string label = $"{prefix}  ·  {lv.Name}   [{lv.Biome} - {lv.Mode}]{bossTag}";
                GUIStyle st = lv.HasBoss ? _skin.PrimaryButtonStyle : _skin.ButtonStyle;
                if (GUI.Button(new Rect(8, y, box.width - 64, 34), label, st))
                {
                    vm.OnStartSelectedLevel?.Invoke(i);
                }

                y += 38;
            }

            GUI.EndScrollView();

            if (GUI.Button(new Rect(box.x + ((box.width - 220) * 0.5f), box.yMax - 50, 220, 36), "QUAY LẠI MENU", _skin.ButtonStyle))
            {
                vm.OnReturnToMainMenu?.Invoke();
            }
        }

        private void DrawPauseOverlay(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(420, 405);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 18, box.width, 38), "TẠM DỪNG", _skin.HeaderStyle, PixelUiSkin.ColorCyanAccent);
            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 56, box.width, 24), $"Tầng {vm.FloorNumber} · {vm.BiomeName}", _skin.SubtitleStyle, PixelUiSkin.ColorGoldAccent);
            _skin.DrawDivider(box.x + 28, box.y + 86, box.width - 56, PixelUiSkin.ColorCyanAccent);

            float btnW = 280;
            float btnX = box.x + ((box.width - btnW) * 0.5f);
            float y = box.y + 104;

            if (GUI.Button(new Rect(btnX, y, btnW, 42), "TIẾP TỤC CHƠI [ESC/P]", _skin.PrimaryButtonStyle))
            {
                _isGuideOpen = false;
                vm.OnResumeGame?.Invoke();
            }

            y += 52;
            if (GUI.Button(new Rect(btnX, y, btnW, 40), "📖  HƯỚNG DẪN CHƠI", _skin.ButtonStyle))
            {
                _isGuideOpen = true;
                _guideTabIndex = 0;
            }

            y += 50;
            if (GUI.Button(new Rect(btnX, y, btnW, 40), "LƯU TIẾN TRÌNH (SAVE JSON)", _skin.ButtonStyle))
            {
                vm.OnSaveGame?.Invoke();
            }

            y += 50;
            if (GUI.Button(new Rect(btnX, y, btnW, 40), vm.IsMuted ? "ÂM THANH: ĐANG TẮT [M]" : "ÂM THANH: ĐANG BẬT [M]", _skin.ButtonStyle))
            {
                vm.OnToggleMute?.Invoke();
            }

            y += 52;
            if (GUI.Button(new Rect(btnX, y, btnW, 40), "VỀ MENU CHÍNH", _skin.DangerButtonStyle))
            {
                _isGuideOpen = false;
                vm.OnReturnToMainMenu?.Invoke();
            }
        }

        private void DrawInventoryOverlay(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(760, 510);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            IReadOnlyList<Item> items = vm.InventoryScreen != null
                ? vm.InventoryScreen.Items
                : Array.Empty<Item>();
            List<InventoryDisplayGroup> groups = BuildStackedInventoryGroups(items);

            string invHeader = items.Count > 0
                ? $"TÚI ĐỒ & TRANG BỊ  [I]  ·  {items.Count} món ({groups.Count} loại)"
                : "TÚI ĐỒ & TRANG BỊ  [I]";
            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 14, box.width, 36), invHeader, _skin.HeaderStyle, PixelUiSkin.ColorCyanAccent);
            _skin.DrawDivider(box.x + 24, box.y + 54, box.width - 48, PixelUiSkin.ColorGoldAccent);

            float leftX = box.x + 22;
            float leftW = 414;
            float rightX = leftX + leftW + 16;
            float rightW = box.xMax - rightX - 22;
            float contentY = box.y + 68;

            // LEFT COLUMN: Stacked Item List with Rarity Stripe & xN badge
            GUI.Box(new Rect(leftX, contentY, leftW, 376), string.Empty, _skin.InsetStyle);
            if (groups.Count == 0)
            {
                _skin.DrawShadowedLabel(
                    new Rect(leftX + 18, contentY + 40, leftW - 36, 60),
                    "Túi đồ đang trống.\nHạ quái để nhặt chiến lợi phẩm hoặc ghé Cửa hàng [B].",
                    _skin.LabelWrappedStyle,
                    PixelUiSkin.ColorMutedText);
            }
            else
            {
                if (_selectedInventoryIndex >= groups.Count) _selectedInventoryIndex = groups.Count - 1;
                if (_selectedInventoryIndex < 0) _selectedInventoryIndex = 0;

                float y = contentY + 10;
                int maxShown = Math.Min(groups.Count, 8);
                for (int i = 0; i < maxShown; i++)
                {
                    InventoryDisplayGroup g = groups[i];
                    ItemDescriptor desc = g.Descriptor;
                    bool isSelected = i == _selectedInventoryIndex;
                    Rect rowRect = new Rect(leftX + 10, y, leftW - 20, 40);

                    if (isSelected)
                    {
                        GUI.Box(rowRect, string.Empty, _skin.ActiveSlotStyle);
                    }

                    // 4px Rarity Accent Stripe
                    Color prev = GUI.color;
                    GUI.color = PixelUiSkin.ResolveRarityColor(desc.Rarity.ToString());
                    GUI.DrawTexture(new Rect(rowRect.x + 2, rowRect.y + 3, 4, rowRect.height - 6), _skin.PixelTex);
                    GUI.color = prev;

                    Texture2D icon = ResolveIconByKind(desc.Kind);
                    float textX = rowRect.x + 12;
                    if (icon != null)
                    {
                        GUI.DrawTexture(new Rect(rowRect.x + 12, rowRect.y + 6, 28, 28), icon, ScaleMode.ScaleToFit);
                        textX = rowRect.x + 46;
                    }

                    string qtySuffix = g.Count > 1 ? $"   ×{g.Count}" : string.Empty;
                    float btnWidth = rowRect.width - (textX - rowRect.x) - 6;
                    if (GUI.Button(new Rect(textX, rowRect.y + 2, btnWidth, 36), $"{desc.Name}  [{desc.Rarity}]{qtySuffix}", _skin.ButtonStyle))
                    {
                        _selectedInventoryIndex = i;
                    }

                    y += 44;
                }
            }

            // RIGHT COLUMN TOP: Equipped Loadout + Hero Portrait
            Rect equipBox = new Rect(rightX, contentY, rightW, 134);
            GUI.Box(equipBox, string.Empty, _skin.InsetStyle);
            _skin.DrawShadowedLabel(new Rect(equipBox.x + 10, equipBox.y + 6, equipBox.width - 20, 22), "TRANG BỊ HIỆN TẠI", _skin.SubtitleStyle, PixelUiSkin.ColorGoldAccent);

            Texture2D equipPortrait = ResolveHeroIdleSheet(vm.SelectedHeroKey);
            if (equipPortrait != null)
            {
                Rect pRect = new Rect(equipBox.x + 12, equipBox.y + 36, 56, 56);
                GUI.Box(pRect, string.Empty, _skin.HudCardStyle);
                _skin.DrawCroppedStripFrame(new Rect(pRect.x + 4, pRect.y + 4, 48, 48), equipPortrait, 0);
            }

            string eqDmg = vm.EquippedWeapon != null
                ? $"DMG {vm.EquippedWeapon.BaseDamage} · Crit {Mathf.RoundToInt(vm.EquippedWeapon.CritChance * 100)}%"
                : "Tay không";
            _skin.DrawShadowedLabel(new Rect(equipBox.x + 78, equipBox.y + 34, equipBox.width - 88, 22), vm.EquippedWeaponName, _skin.LabelStyle, PixelUiSkin.ColorCyanAccent);
            _skin.DrawShadowedLabel(new Rect(equipBox.x + 78, equipBox.y + 56, equipBox.width - 88, 20), eqDmg, _skin.SmallLeftStyle, Color.white);
            _skin.DrawShadowedLabel(new Rect(equipBox.x + 78, equipBox.y + 78, equipBox.width - 88, 20), $"Giáp: {vm.EquippedArmorValue}  ·  Vàng: {vm.Gold} G", _skin.SmallLeftStyle, PixelUiSkin.ColorGoldAccent);

            // RIGHT COLUMN BOTTOM: Selected Item Inspector & Comparison
            Rect inspectBox = new Rect(rightX, contentY + 144, rightW, 232);
            GUI.Box(inspectBox, string.Empty, _skin.InsetStyle);
            if (groups.Count > 0 && _selectedInventoryIndex >= 0 && _selectedInventoryIndex < groups.Count)
            {
                InventoryDisplayGroup sel = groups[_selectedInventoryIndex];
                DrawItemTooltipPanel(inspectBox, sel.SampleItem, vm, sel.FirstRealIndex);
            }
            else
            {
                _skin.DrawShadowedLabel(new Rect(inspectBox.x + 14, inspectBox.y + 18, inspectBox.width - 28, 40), "Chọn một vật phẩm bên trái để xem chi tiết & so sánh chỉ số.", _skin.LabelWrappedStyle, PixelUiSkin.ColorMutedText);
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 220) * 0.5f), box.yMax - 50, 220, 36), "ĐÓNG TÚI ĐỒ  [I]", _skin.ButtonStyle))
            {
                vm.OnToggleInventory?.Invoke();
            }
        }

        private static List<InventoryDisplayGroup> BuildStackedInventoryGroups(IReadOnlyList<Item> items)
        {
            var groups = new List<InventoryDisplayGroup>();
            var keyToIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item == null) continue;
                ItemDescriptor d = item.Describe();
                string key = $"{d.Kind}|{d.Name}|{d.Rarity}|{d.PrimaryValue}|{d.DamageTypeCode}|{d.IsBlunt}";
                if (keyToIndex.TryGetValue(key, out int gIdx))
                {
                    groups[gIdx].Count++;
                }
                else
                {
                    keyToIndex[key] = groups.Count;
                    groups.Add(new InventoryDisplayGroup
                    {
                        FirstRealIndex = i,
                        SampleItem = item,
                        Descriptor = d,
                        Count = 1
                    });
                }
            }

            return groups;
        }

        private void DrawHeroSelectOverlay(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(790, 440);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 16, box.width, 38), "CHỌN LỚP NHÂN VẬT CHÍNH (3 VAI TRÒ)", _skin.HeaderStyle, PixelUiSkin.ColorGoldAccent);
            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 54, box.width, 22), "Mỗi nhân vật có bộ hoạt ảnh 9 hành động, chỉ số và lối chiến đấu riêng biệt", _skin.SmallCenteredStyle, PixelUiSkin.ColorMutedText);
            _skin.DrawDivider(box.x + 30, box.y + 82, box.width - 60, PixelUiSkin.ColorCyanAccent);

            (string Key, string Title, string Stats, string Weapon, string Passive, Texture2D Sheet, Color Accent)[] heroes =
            {
                (
                    "knight",
                    "HIỆP SĨ PHA LÊ",
                    "HP 100 · MP 65 · Tốc 5.5",
                    "Vũ khí: Kiếm Pha Lê (18 DMG)",
                    "Thế mạnh: Cân bằng toàn diện, Giơ Khiên [C] giảm tới 70% sát thương!",
                    _heroIdleSheet,
                    PixelUiSkin.ColorCyanAccent
                ),
                (
                    "mage",
                    "PHÁP SƯ NGUYÊN TỐ",
                    "HP 80 · MP 110 · Tốc 5.7",
                    "Vũ khí: Trượng Băng (14 DMG)",
                    "Thế mạnh: +35% sát thương 4 Phép & hồi Mana nhanh hơn +50%!",
                    _mageIdleSheet ?? _heroIdleSheet,
                    new Color(0.55f, 0.78f, 1.0f, 1.0f)
                ),
                (
                    "dark_knight",
                    "HẮC KỴ SĨ",
                    "HP 130 · MP 45 · Tốc 5.1",
                    "Vũ khí: Đại Kiếm Nặng (24 DMG)",
                    "Thế mạnh: Máu cực trâu, chí mạng 18%, đòn nặng tự kích Băng Toái x2.5!",
                    _darkKnightIdleSheet ?? _heroIdleSheet,
                    new Color(0.92f, 0.42f, 0.96f, 1.0f)
                )
            };

            float cardW = 236.0f;
            float gap = 16.0f;
            float startX = box.x + ((box.width - ((cardW * 3) + (gap * 2))) * 0.5f);
            float y = box.y + 98.0f;
            int animIdx = Mathf.FloorToInt(Time.time * 5.0f);

            for (int i = 0; i < heroes.Length; i++)
            {
                var h = heroes[i];
                Rect baseCard = new Rect(startX + (cardW + gap) * i, y, cardW, 278.0f);
                Rect card = _skin.GetHoverLiftedCardRect(baseCard, out bool isHov);
                GUI.Box(card, string.Empty, isHov ? _skin.ActiveSlotStyle : _skin.InsetStyle);
                _skin.DrawBorderRect(card, isHov ? PixelUiSkin.ColorGoldAccent : h.Accent, isHov ? 2.0f : 1.5f);

                Rect well = new Rect(card.x + (cardW - 84) * 0.5f, card.y + 12, 84, 84);
                GUI.Box(well, string.Empty, _skin.HudCardStyle);
                if (h.Sheet != null)
                {
                    int cols = Math.Max(1, Mathf.RoundToInt((float)h.Sheet.width / Math.Max(1, h.Sheet.height)));
                    _skin.DrawCroppedStripFrame(new Rect(well.x + 6, well.y + 6, 72, 72), h.Sheet, animIdx % cols);
                }

                _skin.DrawShadowedLabel(new Rect(card.x + 8, card.y + 102, cardW - 16, 26), h.Title, _skin.SubtitleStyle, h.Accent);
                _skin.DrawShadowedLabel(new Rect(card.x + 8, card.y + 128, cardW - 16, 20), h.Stats, _skin.SmallCenteredStyle, PixelUiSkin.ColorGoldAccent);
                _skin.DrawShadowedLabel(new Rect(card.x + 12, card.y + 150, cardW - 24, 22), h.Weapon, _skin.SmallCenteredStyle, Color.white);
                _skin.DrawShadowedLabel(new Rect(card.x + 12, card.y + 174, cardW - 24, 54), h.Passive, _skin.LabelWrappedStyle, PixelUiSkin.ColorMutedText);

                if (GUI.Button(new Rect(card.x + 16, card.yMax - 46, cardW - 32, 36), "CHỌN & BẮT ĐẦU", _skin.PrimaryButtonStyle))
                {
                    _isHeroSelectOpen = false;
                    vm.OnStartWithHero?.Invoke(h.Key);
                }
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 180) * 0.5f), box.yMax - 48, 180, 34), "QUAY LẠI", _skin.ButtonStyle))
            {
                _isHeroSelectOpen = false;
            }
        }

        private Texture2D ResolveHeroIdleSheet(string heroKey)
        {
            if (string.Equals(heroKey, "mage", StringComparison.OrdinalIgnoreCase) && _mageIdleSheet != null) return _mageIdleSheet;
            if (string.Equals(heroKey, "dark_knight", StringComparison.OrdinalIgnoreCase) && _darkKnightIdleSheet != null) return _darkKnightIdleSheet;
            return _heroIdleSheet;
        }

        private Texture2D ResolveHeroDashSheet(string heroKey)
        {
            if (string.Equals(heroKey, "mage", StringComparison.OrdinalIgnoreCase) && _mageDashSheet != null) return _mageDashSheet;
            if (string.Equals(heroKey, "dark_knight", StringComparison.OrdinalIgnoreCase) && _darkKnightDashSheet != null) return _darkKnightDashSheet;
            return _heroDashSheet;
        }

        private Texture2D ResolveHeroGuardSheet(string heroKey)
        {
            if (string.Equals(heroKey, "mage", StringComparison.OrdinalIgnoreCase) && _mageGuardSheet != null) return _mageGuardSheet;
            if (string.Equals(heroKey, "dark_knight", StringComparison.OrdinalIgnoreCase) && _darkKnightGuardSheet != null) return _darkKnightGuardSheet;
            return _heroGuardSheet;
        }

        private void DrawHowToPlayOverlay()
        {
            Rect box = CenteredRect(780, 520);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            if (_uiIconGuideBook != null)
            {
                GUI.DrawTexture(new Rect(box.x + 28, box.y + 14, 30, 30), _uiIconGuideBook, ScaleMode.ScaleToFit);
            }

            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 14, box.width, 36), "HƯỚNG DẪN CHƠI CHI TIẾT — CRYSTAL DEPTHS", _skin.HeaderStyle, PixelUiSkin.ColorCyanAccent);
            _skin.DrawDivider(box.x + 26, box.y + 54, box.width - 52, PixelUiSkin.ColorGoldAccent);

            // 3 Navigation Tabs
            string[] tabTitles = { "1. ĐIỀU KHIỂN & CHIẾN ĐẤU", "2. 5 PHẢN ỨNG NGUYÊN TỐ", "3. QUA TẦNG, BOSS & MẸO" };
            float tabW = (box.width - 68) / 3.0f;
            float tabY = box.y + 66;
            for (int t = 0; t < tabTitles.Length; t++)
            {
                GUIStyle st = _guideTabIndex == t ? _skin.PrimaryButtonStyle : _skin.ButtonStyle;
                if (GUI.Button(new Rect(box.x + 24 + (tabW + 10) * t, tabY, tabW, 34), tabTitles[t], st))
                {
                    _guideTabIndex = t;
                }
            }

            Rect body = new Rect(box.x + 24, box.y + 110, box.width - 48, 344);
            GUI.Box(body, string.Empty, _skin.InsetStyle);

            if (_guideTabIndex == 0)
            {
                string[] lines =
                {
                    "• DI CHUYỂN: Phím [W A S D] hoặc các phím mũi tên.",
                    "• TẤN CÔNG CẬN CHIẾN: [Chuột Trái] hoặc [Space] — Combo 3 nhịp (hồi chiêu 0.38s; nhịp 3 chém rộng + đẩy lùi, hồi 0.54s). Mỗi cú đánh trúng hồi +5 MP.",
                    "• LƯỚT NÉ ĐÒN: [Left Shift] — Lướt xa ~3.2 ô xuyên qua đạn địch kèm bất tử ngắn (hồi chiêu 1.8s; giảm còn 0.95s với Phước Lành Bước Chân Gió).",
                    "• GIƠ KHIÊN & PHẢN ĐÒN [C]: Giữ [C] đỡ giảm 60% sát thương! Bấm [C] đúng khoảnh khắc trúng đòn (0.28s) sẽ PHẢN ĐÒN giảm 90% sát thương & hồi ngay +12 MP!",
                    "• 4 PHÉP NGUYÊN TỐ (nhắm theo tâm ngắm chuột):",
                    "    [1 / Chuột Phải] Cầu Lửa (12 MP)  ·  [2 / Q] Thương Băng (12 MP)",
                    "    [3 / F] Sét Lan (15 MP)            ·  [4] Nổ Độc (14 MP)",
                    "• TƯƠNG TÁC & TIỆN ÍCH: [E] Mở Rương / Chạm Bệ Pha Lê hồi HP-MP / Nhặt đồ · [H] Uống bình máu nhanh · [I] Túi đồ · [B] Cửa hàng · [M] Tắt/Bật nhạc · [P/Esc] Tạm dừng."
                };
                DrawGuideLines(body, lines);
            }
            else if (_guideTabIndex == 1)
            {
                string[] lines =
                {
                    "Tận dụng địa hình Nước / Dung Nham và 4 phép để kích hoạt 5 phản ứng mạnh mẽ:",
                    "1. DẬP HỎA (EXTINGUISH): Nước gặp mục tiêu đang Cháy → dập lửa, tạo màn khói trắng che tầm nhìn.",
                    "2. THỦY ĐIỆN KÍCH (ELECTROCUTE): Bắn Sét [3/F] vào vũng Nước → tia điện lan truyền qua toàn bộ vũng nước gây sát thương & làm choáng!",
                    "3. BÙNG NỔ ĐỘC HỎA (COMBUSTION): Bắn Lửa [1] vào kẻ địch đang Trúng Độc [4] → phát nổ diện rộng cực lớn!",
                    "4. BĂNG TOÁI x2.5 (SHATTER): Dùng đòn nặng / nhịp 3 đánh vào mục tiêu đang Đóng Băng [2/Q] → phá băng gây sát thương x2.5!",
                    "5. ĐÔNG CỨNG (SOLIDIFY): Bắn Băng [2/Q] vào Dung Nham → hóa đá Basalt đi qua an toàn trong 5 giây (nhấp nháy cam báo hiệu trước khi tan!)."
                };
                DrawGuideLines(body, lines);
            }
            else
            {
                string[] lines =
                {
                    "• KHÓA PHÒNG KIỂU SOUL KNIGHT: Khi bước vào phòng có quái, rào năng lượng tự động chặn kín mọi cửa ra vào! Diệt sạch quái trong phòng để mở cửa & nhận thưởng dọn phòng kiểu Hades (+Vàng, +HP, +MP).",
                    "• LUẬT MỞ CỔNG SANG TẦNG: Cổng cầu thang pha lê chỉ mở khi tiêu diệt toàn bộ quái và Boss của tầng!",
                    "• PHƯỚC LÀNH PHA LÊ (BOON 1/3): Mỗi khi xuống tầng mới, chọn 1 trong 3 sức mạnh cổ đại (Hút Máu, Bão Nguyên Tố, Bước Chân Gió) cộng dồn vĩnh viễn.",
                    "• 3 BOSS CHÍNH KHỔNG LỒ CHO 3 TẦNG: Tầng 1 — Tù Trưởng Orc (2.0×) · Tầng 2 — Cự Nhân Dung Nham (2.2×) · Tầng 3 — Hắc Kỵ Sĩ Pha Lê 3 Pha (2.1×).",
                    "• CẨN THẬN RƯƠNG GIẢ MIMIC: Từ Tầng 2–3, một số rương vàng là Mimic/Mimic Hoàng Kim ngụy trang!"
                };
                DrawGuideLines(body, lines);
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 220) * 0.5f), box.yMax - 50, 220, 36), "ĐÃ HIỂU — ĐÓNG HƯỚNG DẪN", _skin.PrimaryButtonStyle))
            {
                _isGuideOpen = false;
            }
        }

        private void DrawGuideLines(Rect body, string[] lines)
        {
            float y = body.y + 12;
            for (int i = 0; i < lines.Length; i++)
            {
                float h = lines[i].Length > 85 ? 44.0f : 32.0f;
                Color c = i == 0 && _guideTabIndex == 1 ? PixelUiSkin.ColorGoldAccent : Color.white;
                _skin.DrawShadowedLabel(new Rect(body.x + 16, y, body.width - 32, h), lines[i], _skin.LabelWrappedStyle, c);
                y += h + 2.0f;
            }
        }

        private void DrawItemTooltipPanel(Rect rect, Item item, DungeonUiViewModel vm, int itemIndex)
        {
            ItemDescriptor d = item.Describe();
            Color rarityCol = PixelUiSkin.ResolveRarityColor(d.Rarity.ToString());
            _skin.DrawShadowedLabel(new Rect(rect.x + 12, rect.y + 8, rect.width - 24, 24), d.Name, _skin.LabelStyle, rarityCol);
            _skin.DrawShadowedLabel(new Rect(rect.x + 12, rect.y + 30, rect.width - 24, 20), $"{d.Kind}  ·  {d.Rarity}", _skin.SmallLeftStyle, PixelUiSkin.ColorMutedText);
            _skin.DrawDivider(rect.x + 12, rect.y + 54, rect.width - 24, rarityCol);

            string detailLine;
            string compareLine;
            Color compareColor = new Color(0.86f, 0.90f, 0.96f, 1.0f);
            string actionLabel = "SỬ DỤNG";

            if (string.Equals(d.Kind, "Weapon", StringComparison.OrdinalIgnoreCase))
            {
                DamageType elem = (DamageType)d.DamageTypeCode;
                string bluntTag = d.IsBlunt ? "\n• Vũ khí nặng (Phá băng x2.5)" : string.Empty;
                int newCritPct = Mathf.RoundToInt(d.CritChance * 100);
                detailLine = $"Sát thương: {d.PrimaryValue}  |  Nguyên tố: {elem}\nChí mạng: {newCritPct}%{bluntTag}";
                int curDmg = vm.EquippedWeapon != null ? vm.EquippedWeapon.BaseDamage : 0;
                int curCritPct = vm.EquippedWeapon != null ? Mathf.RoundToInt(vm.EquippedWeapon.CritChance * 100) : 0;
                int dmgDiff = d.PrimaryValue - curDmg;
                int critDiff = newCritPct - curCritPct;
                string dmgSign = dmgDiff >= 0 ? $"+{dmgDiff}" : dmgDiff.ToString();
                string critSign = critDiff >= 0 ? $"+{critDiff}%" : $"{critDiff}%";
                compareLine = $"So sánh: {dmgSign} DMG  |  {critSign} Crit";
                compareColor = dmgDiff > 0 ? PixelUiSkin.ColorUpgrade : (dmgDiff < 0 ? PixelUiSkin.ColorDowngrade : Color.white);
                actionLabel = "TRANG BỊ VŨ KHÍ";
            }
            else if (string.Equals(d.Kind, "Armor", StringComparison.OrdinalIgnoreCase))
            {
                detailLine = $"Chỉ số Giáp: +{d.PrimaryValue}\nGiảm trực tiếp sát thương nhận vào.";
                int diff = d.PrimaryValue - vm.EquippedArmorValue;
                string sign = diff >= 0 ? $"+{diff}" : diff.ToString();
                compareLine = $"So với giáp hiện tại: {sign} Giáp";
                compareColor = diff > 0 ? PixelUiSkin.ColorUpgrade : (diff < 0 ? PixelUiSkin.ColorDowngrade : Color.white);
                actionLabel = "MẶC GIÁP";
            }
            else if (string.Equals(d.Kind, "HealthPotion", StringComparison.OrdinalIgnoreCase))
            {
                detailLine = $"Hồi ngay +{d.PrimaryValue} HP cho nhân vật.";
                compareLine = "Mẹo: Nhấn nhanh phím [H] trong chiến đấu!";
                compareColor = PixelUiSkin.ColorUpgrade;
                actionLabel = "UỐNG BÌNH MÁU";
            }
            else if (string.Equals(d.Kind, "ManaPotion", StringComparison.OrdinalIgnoreCase))
            {
                detailLine = $"Hồi ngay +{d.PrimaryValue} MP cho nhân vật.";
                compareLine = "Dùng để tung liên hoàn 4 phép [1-4].";
                compareColor = PixelUiSkin.ColorCyanAccent;
                actionLabel = "UỐNG BÌNH MANA";
            }
            else
            {
                detailLine = "Cuộn phép phù phép nguyên tố trực tiếp lên vũ khí đang cầm (WeaponDecorator).";
                compareLine = "Cộng dồn hiệu ứng nguyên tố & phản ứng!";
                compareColor = new Color(0.95f, 0.78f, 1.0f, 1.0f);
                actionLabel = "PHÙ PHÉP VŨ KHÍ";
            }

            _skin.DrawShadowedLabel(new Rect(rect.x + 12, rect.y + 62, rect.width - 24, 62), detailLine, _skin.LabelWrappedStyle, Color.white);
            _skin.DrawShadowedLabel(new Rect(rect.x + 12, rect.y + 128, rect.width - 24, 38), compareLine, _skin.LabelWrappedStyle, compareColor);

            if (GUI.Button(new Rect(rect.x + 14, rect.yMax - 48, rect.width - 28, 38), actionLabel, _skin.PrimaryButtonStyle))
            {
                vm.OnUseInventoryIndex?.Invoke(itemIndex);
            }
        }

        private void DrawShopOverlay(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(700, 505);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            // Merchant Header with Portrait & Gold Balance Pill
            Rect head = new Rect(box.x + 20, box.y + 16, box.width - 40, 68);
            GUI.Box(head, string.Empty, _skin.InsetStyle);
            if (_merchantIdleSheet != null)
            {
                _skin.DrawCroppedStripFrame(new Rect(head.x + 10, head.y + 8, 52, 52), _merchantIdleSheet, 0);
            }

            _skin.DrawShadowedLabel(new Rect(head.x + 72, head.y + 8, 340, 28), "CỬA HÀNG THƯƠNG NHÂN  [B]", _skin.LabelStyle, PixelUiSkin.ColorGoldAccent);
            _skin.DrawShadowedLabel(new Rect(head.x + 72, head.y + 36, 360, 22), "\"Chọn trang bị tốt nhất trước khi xuống tầng sâu!\"", _skin.SmallLeftStyle, PixelUiSkin.ColorMutedText);

            Rect goldPill = new Rect(head.xMax - 154, head.y + 16, 142, 36);
            GUI.Box(goldPill, string.Empty, _skin.HudCardStyle);
            if (_iconGold != null)
            {
                GUI.DrawTexture(new Rect(goldPill.x + 10, goldPill.y + 7, 22, 22), _iconGold, ScaleMode.ScaleToFit);
            }

            _skin.DrawShadowedLabel(new Rect(goldPill.x + 36, goldPill.y + 6, 98, 24), $"{vm.Gold} G", _skin.LabelStyle, PixelUiSkin.ColorGoldAccent);

            IReadOnlyList<ShopOffer> offers = vm.ShopScreen != null
                ? vm.ShopScreen.Offers
                : Array.Empty<ShopOffer>();

            float y = box.y + 98;
            int maxShown = Math.Min(offers.Count, 7);
            for (int i = 0; i < maxShown; i++)
            {
                ShopOffer offer = offers[i];
                Rect row = new Rect(box.x + 20, y, box.width - 40, 44);
                GUI.Box(row, string.Empty, _skin.InsetStyle);

                Texture2D icon = ResolveIconByOfferId(offer.OfferId, offer.DisplayName);
                float textX = row.x + 12;
                if (icon != null)
                {
                    GUI.DrawTexture(new Rect(row.x + 10, row.y + 7, 30, 30), icon, ScaleMode.ScaleToFit);
                    textX = row.x + 48;
                }

                bool enoughGold = vm.Gold >= offer.Price;
                string statusText = offer.IsSoldOut
                    ? "[HẾT HÀNG]"
                    : (enoughGold ? $"Còn: {offer.Stock} · Đủ vàng" : $"Còn: {offer.Stock} · Thiếu {offer.Price - vm.Gold} G");
                Color statusCol = offer.IsSoldOut
                    ? PixelUiSkin.ColorMutedText
                    : (enoughGold ? PixelUiSkin.ColorUpgrade : PixelUiSkin.ColorDowngrade);

                _skin.DrawShadowedLabel(new Rect(textX, row.y + 3, 320, 22), offer.DisplayName, _skin.LabelStyle, Color.white);
                _skin.DrawShadowedLabel(new Rect(textX, row.y + 23, 320, 18), statusText, _skin.SmallLeftStyle, statusCol);

                GUI.enabled = !offer.IsSoldOut;
                GUIStyle btnStyle = offer.IsSoldOut
                    ? _skin.ButtonStyle
                    : (enoughGold ? _skin.PrimaryButtonStyle : _skin.DangerButtonStyle);
                string btnText = offer.IsSoldOut ? "Hết hàng" : $"Mua · {offer.Price} G";
                if (GUI.Button(new Rect(row.xMax - 134, row.y + 5, 124, 34), btnText, btnStyle))
                {
                    vm.OnBuyShopOffer?.Invoke(offer.OfferId);
                }

                GUI.enabled = true;
                y += 49;
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 220) * 0.5f), box.yMax - 48, 220, 36), "ĐÓNG CỬA HÀNG  [B]", _skin.ButtonStyle))
            {
                vm.OnToggleShop?.Invoke();
            }
        }

        private void DrawHighScoreScreen(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(620, 450);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            if (_uiIconTrophy != null)
            {
                GUI.DrawTexture(new Rect(box.x + 28, box.y + 16, 32, 32), _uiIconTrophy, ScaleMode.ScaleToFit);
            }

            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 16, box.width, 38), "BẢNG XẾP HẠNG (TOP SCORES)", _skin.HeaderStyle, PixelUiSkin.ColorGoldAccent);
            _skin.DrawDivider(box.x + 28, box.y + 58, box.width - 56, PixelUiSkin.ColorGoldAccent);

            IReadOnlyList<HighScoreEntry> entries = vm.HighScoreScreen != null
                ? vm.HighScoreScreen.Entries
                : Array.Empty<HighScoreEntry>();

            float y = box.y + 74;
            if (entries.Count == 0)
            {
                _skin.DrawShadowedLabel(new Rect(box.x + 24, y + 30, box.width - 48, 30), "Chưa có kỷ lục nào được ghi nhận.", _skin.SubtitleStyle, PixelUiSkin.ColorMutedText);
            }
            else
            {
                int maxShown = Math.Min(entries.Count, 8);
                for (int i = 0; i < maxShown; i++)
                {
                    HighScoreEntry e = entries[i];
                    Rect row = new Rect(box.x + 24, y, box.width - 48, 34);
                    GUI.Box(row, string.Empty, _skin.InsetStyle);

                    Color rankCol = i == 0
                        ? PixelUiSkin.ColorGoldAccent
                        : (i == 1 ? new Color(0.82f, 0.88f, 0.96f, 1.0f) : (i == 2 ? new Color(0.90f, 0.60f, 0.36f, 1.0f) : Color.white));
                    string tag = e.Victory ? "CHIẾN THẮNG" : "GỤC NGÃ";
                    string line = $"#{i + 1}   {e.PlayerName}   ·   {e.Score} điểm   ·   Tầng {e.FloorReached}   ·   Diệt {e.EnemiesDefeated}";
                    _skin.DrawShadowedLabel(new Rect(row.x + 12, row.y + 5, row.width - 130, 24), line, _skin.LabelStyle, rankCol);
                    _skin.DrawShadowedLabel(new Rect(row.xMax - 120, row.y + 5, 110, 24), tag, _skin.LabelRightStyle, e.Victory ? PixelUiSkin.ColorUpgrade : PixelUiSkin.ColorDowngrade);
                    y += 38;
                }
            }

            if (GUI.Button(new Rect(box.x + ((box.width - 220) * 0.5f), box.yMax - 52, 220, 38), "QUAY LẠI MENU", _skin.ButtonStyle))
            {
                vm.OnReturnToMainMenu?.Invoke();
            }
        }

        private void DrawRunSummary(RunSummaryScreen summary, DungeonUiViewModel vm, bool isVictory)
        {
            Rect box = CenteredRect(560, 420);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            string heading = isVictory ? "CHIẾN THẮNG HẦM NGỤC!" : "BẠN ĐÃ GỤC NGÃ!";
            Color headCol = isVictory ? PixelUiSkin.ColorGoldAccent : PixelUiSkin.ColorCrimsonHi;
            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 18, box.width, 42), heading, _skin.TitleStyle, headCol);
            _skin.DrawShadowedLabel(
                new Rect(box.x, box.y + 60, box.width, 24),
                isVictory ? "TRÁI TIM PHA LÊ ĐÃ ĐƯỢC KHÔI PHỤC" : "HÀNH TRÌNH TẠM DỪNG NƠI HẦM TỐI",
                _skin.SubtitleStyle,
                PixelUiSkin.ColorCyanAccent);
            _skin.DrawDivider(box.x + 32, box.y + 92, box.width - 64, headCol);

            if (summary != null)
            {
                float reveal = vm.RunSummaryRevealElapsed;
                (string Label, string Value, Color Col)[] rows =
                {
                    ("Điểm tổng kết", $"{summary.FinalScore}", PixelUiSkin.ColorGoldAccent),
                    ("Tầng đạt được", $"Tầng {Math.Max(vm.FloorNumber, summary.FloorsCleared + 1)} (vượt {summary.FloorsCleared})", Color.white),
                    ("Quái / Boss hạ gục", $"{summary.EnemiesKilled} quái  ·  {summary.BossesKilled} Boss", Color.white),
                    ("Vàng & Phản ứng", $"{vm.Gold} G  ·  {vm.TotalReactionsTriggered} phản ứng", PixelUiSkin.ColorCyanAccent),
                    ("Trang bị cuối", $"{vm.EquippedWeaponName}  (Giáp {vm.EquippedArmorValue})", Color.white),
                    ("Thời gian", $"{summary.ElapsedSeconds:F1} giây", PixelUiSkin.ColorMutedText)
                };

                Rect statsBox = new Rect(box.x + 28, box.y + 106, box.width - 56, 212);
                GUI.Box(statsBox, string.Empty, _skin.InsetStyle);

                float y = statsBox.y + 10;
                for (int i = 0; i < rows.Length; i++)
                {
                    if (reveal >= i * 0.14f)
                    {
                        _skin.DrawShadowedLabel(new Rect(statsBox.x + 16, y, 210, 26), rows[i].Label, _skin.LabelStyle, PixelUiSkin.ColorMutedText);
                        _skin.DrawShadowedLabel(new Rect(statsBox.x + 220, y, statsBox.width - 236, 26), rows[i].Value, _skin.LabelRightStyle, rows[i].Col);
                    }

                    y += 32;
                }
            }

            if (GUI.Button(new Rect(box.x + 56, box.yMax - 64, 206, 44), "CHƠI LẠI", _skin.PrimaryButtonStyle))
            {
                vm.OnStartNewGame?.Invoke();
            }

            if (GUI.Button(new Rect(box.xMax - 262, box.yMax - 64, 206, 44), "VỀ MENU CHÍNH", _skin.ButtonStyle))
            {
                vm.OnReturnToMainMenu?.Invoke();
            }
        }

        private void DrawBoonSelectionOverlay(DungeonUiViewModel vm)
        {
            Rect box = CenteredRect(760, 380);
            GUI.Box(box, string.Empty, _skin.PanelStyle);

            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 16, box.width, 38), "PHƯỚC LÀNH PHA LÊ  —  CHỌN 1 TRONG 3", _skin.HeaderStyle, PixelUiSkin.ColorGoldAccent);
            _skin.DrawShadowedLabel(new Rect(box.x, box.y + 54, box.width, 24), "Sức mạnh cổ đại gia cường vĩnh viễn cho hành trình xuống tầng sau", _skin.SmallCenteredStyle, PixelUiSkin.ColorMutedText);
            _skin.DrawDivider(box.x + 32, box.y + 84, box.width - 64, PixelUiSkin.ColorCyanAccent);

            if (vm.BoonTitles == null || vm.BoonDescriptions == null) return;
            int count = Math.Min(3, Math.Min(vm.BoonTitles.Length, vm.BoonDescriptions.Length));
            Color[] accents =
            {
                PixelUiSkin.ColorCrimsonHi,
                PixelUiSkin.ColorCyanAccent,
                PixelUiSkin.ColorUpgrade
            };

            float cardW = 224.0f;
            float gap = 16.0f;
            float startX = box.x + ((box.width - ((cardW * count) + (gap * (count - 1)))) * 0.5f);
            float y = box.y + 100.0f;

            for (int i = 0; i < count; i++)
            {
                Rect baseCard = new Rect(startX + (cardW + gap) * i, y, cardW, 252.0f);
                Rect card = _skin.GetHoverLiftedCardRect(baseCard, out bool isHov);
                GUI.Box(card, string.Empty, isHov ? _skin.ActiveSlotStyle : _skin.InsetStyle);
                Color acc = accents[i % accents.Length];
                _skin.DrawBorderRect(card, isHov ? PixelUiSkin.ColorGoldAccent : acc, isHov ? 2.0f : 1.5f);

                // Top color ribbon
                Color prev = GUI.color;
                GUI.color = new Color(acc.r, acc.g, acc.b, 0.22f);
                GUI.DrawTexture(new Rect(card.x + 2, card.y + 2, card.width - 4, 62), _skin.PixelTex);
                GUI.color = prev;

                if (_iconBoonCrystal != null)
                {
                    GUI.DrawTexture(new Rect(card.x + (cardW - 46) * 0.5f, card.y + 10, 46, 46), _iconBoonCrystal, ScaleMode.ScaleToFit);
                }

                _skin.DrawShadowedLabel(new Rect(card.x + 10, card.y + 72, cardW - 20, 28), vm.BoonTitles[i], _skin.SubtitleStyle, acc);
                _skin.DrawShadowedLabel(new Rect(card.x + 14, card.y + 106, cardW - 28, 86), vm.BoonDescriptions[i], _skin.LabelWrappedStyle, Color.white);

                if (GUI.Button(new Rect(card.x + 18, card.yMax - 48, cardW - 36, 36), "CHỌN PHƯỚC LÀNH", _skin.PrimaryButtonStyle))
                {
                    vm.OnSelectBoon?.Invoke(i);
                }
            }
        }

        private void DrawActiveBoonBadges(float startX, float startY, DungeonUiViewModel vm)
        {
            float y = startY;
            if (vm.BoonVampireSoul)
            {
                DrawBoonPill(startX, y, "Hút Hồn", PixelUiSkin.ColorCrimsonHi);
                y += 28.0f;
            }

            if (vm.BoonElementalStorm)
            {
                DrawBoonPill(startX, y, "Bão NT", PixelUiSkin.ColorCyanAccent);
                y += 28.0f;
            }

            if (vm.BoonWindStep)
            {
                DrawBoonPill(startX, y, "Bước Gió", PixelUiSkin.ColorUpgrade);
            }
        }

        private void DrawBoonPill(float x, float y, string label, Color accent)
        {
            Rect r = new Rect(x, y, 86.0f, 24.0f);
            GUI.Box(r, string.Empty, _skin.InsetStyle);
            _skin.DrawBorderRect(r, accent, 1.5f);
            if (_iconBoonCrystal != null)
            {
                GUI.DrawTexture(new Rect(x + 4, y + 3, 16, 18), _iconBoonCrystal, ScaleMode.ScaleToFit);
            }

            _skin.DrawShadowedLabel(new Rect(x + 22, y + 1, 60, 22), label, _skin.SmallLeftStyle, accent);
        }

        private void DrawStatusEffectBadges(float startX, float y, IReadOnlyList<StatusEffect> effects)
        {
            if (effects == null || effects.Count == 0)
            {
                return;
            }

            float x = startX;
            for (int i = 0; i < effects.Count && i < 4; i++)
            {
                StatusEffect eff = effects[i];
                if (eff == null || eff.IsExpired) continue;

                Color badgeCol = ResolveStatusColor(eff.EffectType);
                Rect pill = new Rect(x, y, 92, 22);
                GUI.Box(pill, string.Empty, _skin.InsetStyle);
                _skin.DrawBorderRect(pill, badgeCol, 1.5f);
                _skin.DrawShadowedLabel(pill, $"{eff.EffectType.ToString().ToUpperInvariant()} {eff.RemainingDuration:F1}s", _skin.SmallCenteredStyle, badgeCol);
                x += 98;
            }
        }

        private void DrawCenterBanner(string title, string subtitle, float timer)
        {
            float alpha = Mathf.Clamp01(timer * 1.4f);
            float w = Mathf.Min(580.0f, Screen.width - 40.0f);
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.22f, w, 80.0f);
            Color prev = GUI.color;
            GUI.color = new Color(1.0f, 1.0f, 1.0f, alpha);
            GUI.Box(r, string.Empty, _skin.PanelStyle);
            _skin.DrawShadowedLabel(new Rect(r.x, r.y + 10, r.width, 34), title, _skin.HeaderStyle, PixelUiSkin.ColorGoldAccent);
            _skin.DrawShadowedLabel(new Rect(r.x, r.y + 46, r.width, 24), subtitle ?? string.Empty, _skin.SubtitleStyle, Color.white);
            GUI.color = prev;
        }

        private void DrawReactionBanner(string title, string subtitle, Color color, float topY)
        {
            float w = Mathf.Min(430.0f, Screen.width - 60.0f);
            Rect r = new Rect((Screen.width - w) * 0.5f, topY, w, 54.0f);
            GUI.Box(r, string.Empty, _skin.HudCardStyle);
            _skin.DrawBorderRect(r, color, 1.5f);
            _skin.DrawShadowedLabel(new Rect(r.x, r.y + 4, r.width, 26), title, _skin.SubtitleStyle, color);
            _skin.DrawShadowedLabel(new Rect(r.x + 10, r.y + 28, r.width - 20, 20), subtitle, _skin.SmallCenteredStyle, Color.white);
        }

        private void DrawLowHpVignette(float alpha)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.85f, 0.08f, 0.12f, alpha);
            const float t = 18.0f;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, t), _skin.PixelTex);
            GUI.DrawTexture(new Rect(0, Screen.height - t, Screen.width, t), _skin.PixelTex);
            GUI.DrawTexture(new Rect(0, t, t, Screen.height - (t * 2)), _skin.PixelTex);
            GUI.DrawTexture(new Rect(Screen.width - t, t, t, Screen.height - (t * 2)), _skin.PixelTex);
            GUI.color = prev;
        }

        private void DrawToast(string message)
        {
            float w = Mathf.Min(540.0f, Screen.width - 40.0f);
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - 122.0f, w, 34.0f);
            GUI.Box(r, message, _skin.ToastStyle);
        }

        private void DrawScreenBackground(Texture2D bgTex, float dimAlpha)
        {
            if (bgTex != null)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), bgTex, ScaleMode.ScaleAndCrop);
            }

            DrawBackdrop(dimAlpha);
        }

        private void DrawBackdrop(float alpha)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.07f, alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _skin.PixelTex);
            GUI.color = prev;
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

        private static Color ResolveStatusColor(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn: return new Color(1.0f, 0.45f, 0.18f, 1.0f);
                case StatusEffectType.Poison: return new Color(0.45f, 0.92f, 0.35f, 1.0f);
                case StatusEffectType.Freeze: return new Color(0.45f, 0.90f, 1.0f, 1.0f);
                case StatusEffectType.Regen: return new Color(0.55f, 1.0f, 0.65f, 1.0f);
                default: return Color.white;
            }
        }

        private static Rect CenteredRect(float width, float height)
        {
            float w = Mathf.Min(width, Screen.width - 28.0f);
            float h = Mathf.Min(height, Screen.height - 28.0f);
            return new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        }

        private void EnsureReady()
        {
            _skin.EnsureReady();
            if (_assetsLoaded)
            {
                return;
            }

            _mainMenuBg = Resources.Load<Texture2D>("Art/UI/main_menu_bg");
            _victoryBg = Resources.Load<Texture2D>("Art/UI/victory_bg");
            _gameOverBg = Resources.Load<Texture2D>("Art/UI/gameover_bg");
            _heroIdleSheet = LoadCrispIcon("Art/Heroes/knight/knight_down_idle");
            _heroDashSheet = LoadCrispIcon("Art/Heroes/knight/knight_down_dash");
            _heroGuardSheet = LoadCrispIcon("Art/Heroes/knight/knight_down_guard");
            _mageIdleSheet = LoadCrispIcon("Art/Heroes/mage/mage_down_idle");
            _mageDashSheet = LoadCrispIcon("Art/Heroes/mage/mage_down_dash");
            _mageGuardSheet = LoadCrispIcon("Art/Heroes/mage/mage_down_guard");
            _darkKnightIdleSheet = LoadCrispIcon("Art/Heroes/dark_knight/dark_knight_down_idle");
            _darkKnightDashSheet = LoadCrispIcon("Art/Heroes/dark_knight/dark_knight_down_dash");
            _darkKnightGuardSheet = LoadCrispIcon("Art/Heroes/dark_knight/dark_knight_down_guard");
            _merchantIdleSheet = LoadCrispIcon("Art/NPC/merchant/merchant_down_idle");
            _iconGold = LoadCrispIcon("Art/Loot/loot_gold_pile");
            _iconHealthPotion = LoadCrispIcon("Art/Loot/loot_health_potion");
            _iconManaPotion = LoadCrispIcon("Art/Loot/loot_mana_potion");
            _iconScroll = LoadCrispIcon("Art/Loot/loot_enchant_scroll");
            _iconSword = LoadCrispIcon("Art/Loot/loot_crystal_sword");
            _iconShield = LoadCrispIcon("Art/Loot/loot_crystal_shield");
            _iconBoonCrystal = LoadCrispIcon("Art/UI/ui_boon_crystal");
            _uiTitleCrest = LoadCrispIcon("Art/UI/ui_title_crest");
            _uiIconBossSkull = LoadCrispIcon("Art/UI/ui_icon_boss_skull");
            _uiIconLock = LoadCrispIcon("Art/UI/ui_icon_lock");
            _uiIconGuideBook = LoadCrispIcon("Art/UI/ui_icon_guide_book");
            _uiIconTrophy = LoadCrispIcon("Art/UI/ui_icon_trophy");
            _uiIconLevelUp = LoadCrispIcon("Art/UI/ui_icon_levelup");
            _iconFireball = LoadCrispIcon("Art/Vfx/fx_fireball");
            _iconFrostLance = LoadCrispIcon("Art/Vfx/fx_frost_lance");
            _iconLightningOrb = LoadCrispIcon("Art/Vfx/fx_lightning_orb");
            _iconPoisonBolt = LoadCrispIcon("Art/Vfx/fx_poison_bolt");
            _assetsLoaded = true;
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
    }
#endif
}
