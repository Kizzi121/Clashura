#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using Clashura.Battle;
using Clashura.Characters.Managers;
using Clashura.UI.Responsive;

namespace Clashura.Battle.Editor
{
    /// <summary>
    /// Premium Royal Fantasy 2D Battle Scene Builder for all THREE CLASHURA game modes:
    /// 1. PvP_BattleScene.unity (Player vs Player)
    /// 2. RandomMatch_BattleScene.unity (Random Match)
    /// 3. AI_BattleScene.unity (AI Battle)
    ///
    /// Visual Design System:
    /// - Color Palette: Deep Royal Purple, Dark Midnight Blue, Rich Metallic Gold, Glowing Cyan, Controlled Crimson.
    /// - Battlefield: Painted 2D Royal Sanctum Cathedral Arena with seamless side wings + BattleArenaAtmosphere2D
    ///   (drifting ethereal mist, swaying volumetric light rays, rising golden/cyan magical motes, arcane floor runes).
    /// - Top HUD (Android SafeArea compliant):
    ///     * Balanced Left (Player 1) & Right (Player 2 / AI) royal framed panels with real Hero Portrait Avatars,
    ///       bold stylized typography, Points badges, smooth animated HP bars, and Energy bars.
    ///     * Top-Center Mode Crest Ribbon + Ornate Circular Medallion Timer with Radial360 countdown ring & low-time glow
    ///       + sleek connected Battle Status pill.
    /// - Bottom Command Dock:
    ///     * Integrated Rage Burst Arcane Bar flanked by TURN & PIP royal badges.
    ///     * Exactly 5 large Android touch-friendly fantasy buttons with real Hero Ability Icons, gold borders,
    ///       selection highlight rims, cooldown overlays, and Next-Hero Portrait on the SWAP button.
    /// </summary>
    public static class ClashuraBattleSceneBuilder
    {
        private const string BattleScenesDir = "Assets/Clashura/Scenes/Battle";
        private const string BattleArtDir = "Assets/Clashura/Art/UI/Battle";
        private const string BattleArtPath = "Assets/Clashura/Art/UI/Battle/BattleArena_RoyalSanctum.jpg";
        private const string MainMenuArtDir = "Assets/Clashura/Art/UI/MainMenu";
        private const string MultiplayerArtDir = "Assets/Clashura/Art/UI/Multiplayer";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static TMP_FontAsset _cachedFont;
        private static TMP_FontAsset GetFont()
        {
            if (_cachedFont == null)
                _cachedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            return _cachedFont;
        }

        [MenuItem("Clashura/Battle/Build All 3 Battle Scenes")]
        public static void BuildAllThreeBattleScenes()
        {
            EnsureDirectories();
            EnsureBattleArtImportedAsSprite();

            BuildScene(BattleMode.PlayerVsPlayer, "PvP_BattleScene.unity");
            BuildScene(BattleMode.RandomMatch, "RandomMatch_BattleScene.unity");
            BuildScene(BattleMode.AIBattle, "AI_BattleScene.unity");

            RegisterScenesInBuildSettings();

            Debug.Log("<color=#FBBF24><b>[Clashura] Successfully built all 3 Premium Royal Fantasy 2D Battle Scenes!</b></color>");
        }

        private static void EnsureDirectories()
        {
            if (!Directory.Exists(BattleScenesDir))
            {
                Directory.CreateDirectory(BattleScenesDir);
                AssetDatabase.Refresh();
            }
        }

        private static void EnsureBattleArtImportedAsSprite()
        {
            if (!File.Exists(BattleArtPath)) return;
            AssetDatabase.ImportAsset(BattleArtPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(BattleArtPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 100f;
                importer.maxTextureSize = 2048;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
        }

        private static void BuildScene(BattleMode mode, string sceneFileName)
        {
            string scenePath = Path.Combine(BattleScenesDir, sceneFileName).Replace("\\", "/");
            var newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. EventSystem
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<StandaloneInputModule>();

            // 2. 2D Orthographic Camera (Deep Royal Midnight-Purple sky)
            var cameraGo = new GameObject("BattleCamera");
            cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.orthographicSize = 6.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.03f, 0.11f, 1f);
            cameraGo.transform.position = new Vector3(0f, 0.15f, -10f);
            var camController = cameraGo.AddComponent<ClashuraCameraController2D>();

            // 3. Royal Sanctum 2D Battlefield Arena + Animated Atmosphere
            var arenaRoot = new GameObject("Battlefield2D");
            BuildRoyalSanctumBattlefield(arenaRoot.transform);
            arenaRoot.AddComponent<BattleArenaAtmosphere2D>();

            // Player 1 (Far-Left) and Player 2 (Far-Right) Character Entities (Original Uncropped 2D Sprites)
            var playerCharGo = new GameObject("PlayerCharacter_Active");
            playerCharGo.transform.SetParent(arenaRoot.transform);
            playerCharGo.transform.position = new Vector3(-9.2f, 0.55f, 0f);
            var playerSr = playerCharGo.AddComponent<SpriteRenderer>();
            playerSr.sortingOrder = 10;
            var playerEntity = playerCharGo.AddComponent<BattleCharacterEntity2D>();

            var opponentCharGo = new GameObject("OpponentCharacter_Active");
            opponentCharGo.transform.SetParent(arenaRoot.transform);
            opponentCharGo.transform.position = new Vector3(9.2f, 0.55f, 0f);
            var opponentSr = opponentCharGo.AddComponent<SpriteRenderer>();
            opponentSr.sortingOrder = 10;
            var opponentEntity = opponentCharGo.AddComponent<BattleCharacterEntity2D>();

            // 4. Premium Fantasy Battle Canvas (Android Responsive + SafeArea)
            var canvasGo = new GameObject("BattleCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var battleUI = canvasGo.AddComponent<ClashuraBattleUI2D>();

            // SafeArea container inside Canvas
            var safeAreaGo = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaHandler));
            safeAreaGo.transform.SetParent(canvasGo.transform, false);
            var saRt = safeAreaGo.GetComponent<RectTransform>();
            saRt.anchorMin = Vector2.zero;
            saRt.anchorMax = Vector2.one;
            saRt.sizeDelta = Vector2.zero;

            BuildPremiumFantasyUIHierarchy(safeAreaGo, battleUI, mode);

            // 5. Master Battle Engine & Dedicated Server Authority
            var engineGo = new GameObject("ClashuraBattleEngine2D");
            var engine = engineGo.AddComponent<ClashuraBattleEngine2D>();
            var serverAuth = engineGo.AddComponent<ClashuraBattleServerAuthority>();

            var so = new SerializedObject(engine);
            so.FindProperty("battleMode").enumValueIndex = (int)mode;
            so.FindProperty("battleCamera").objectReferenceValue = camController;
            so.FindProperty("battleUI").objectReferenceValue = battleUI;
            so.FindProperty("playerEntity").objectReferenceValue = playerEntity;
            so.FindProperty("opponentEntity").objectReferenceValue = opponentEntity;
            so.FindProperty("serverAuthority").objectReferenceValue = serverAuth;

            var db = AssetDatabase.LoadAssetAtPath<CharacterDatabaseSO>("Assets/Clashura/Data/Characters/ScriptableObjects/CharacterDatabase.asset");
            if (db != null)
            {
                so.FindProperty("characterDatabase").objectReferenceValue = db;
            }
            so.ApplyModifiedProperties();

            switch (mode)
            {
                case BattleMode.PlayerVsPlayer: engineGo.AddComponent<PvPBattleCoordinator>(); break;
                case BattleMode.RandomMatch: engineGo.AddComponent<RandomMatchBattleCoordinator>(); break;
                case BattleMode.AIBattle: engineGo.AddComponent<AIBattleCoordinator>(); break;
            }

            EditorSceneManager.SaveScene(newScene, scenePath);
            Debug.Log($"[Clashura] Built Premium Royal Fantasy Battle Scene: {scenePath}");
        }

        private static void BuildRoyalSanctumBattlefield(Transform arenaRoot)
        {
            Sprite arenaSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BattleArtPath);
            if (arenaSprite == null)
            {
                arenaSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{MainMenuArtDir}/CharSelect_Background.png");
            }

            if (arenaSprite != null)
            {
                float spriteW = arenaSprite.rect.width / arenaSprite.pixelsPerUnit;
                float spriteH = arenaSprite.rect.height / arenaSprite.pixelsPerUnit;

                // Target ~28.5 world units wide so the painted braziers & cyan runes frame both fighters cleanly without double-brazier seam
                float desiredW = 28.5f;
                float scale = desiredW / Mathf.Max(0.1f, spriteW);
                float worldW = spriteW * scale;

                // Main Centerpiece Arena Stage
                var centerBg = new GameObject("ArenaBackdrop_Center");
                centerBg.transform.SetParent(arenaRoot, false);
                var srCenter = centerBg.AddComponent<SpriteRenderer>();
                srCenter.sprite = arenaSprite;
                srCenter.sortingOrder = -12;
                srCenter.color = new Color(0.92f, 0.90f, 1.0f, 1f);
                centerBg.transform.position = new Vector3(0f, 0.45f, 1f);
                centerBg.transform.localScale = new Vector3(scale, scale, 1f);

                // Seamless Mirrored Left Wing (visible when camera centers on far-left Player 1 on ultra-wide Android screens)
                var leftWing = new GameObject("ArenaBackdrop_LeftWing");
                leftWing.transform.SetParent(arenaRoot, false);
                var srLeft = leftWing.AddComponent<SpriteRenderer>();
                srLeft.sprite = arenaSprite;
                srLeft.sortingOrder = -13;
                srLeft.color = new Color(0.75f, 0.72f, 0.88f, 1f);
                leftWing.transform.position = new Vector3(-worldW + 0.1f, 0.45f, 1.1f);
                leftWing.transform.localScale = new Vector3(-scale, scale, 1f);

                // Seamless Mirrored Right Wing (visible when camera centers on far-right Player 2)
                var rightWing = new GameObject("ArenaBackdrop_RightWing");
                rightWing.transform.SetParent(arenaRoot, false);
                var srRight = rightWing.AddComponent<SpriteRenderer>();
                srRight.sprite = arenaSprite;
                srRight.sortingOrder = -13;
                srRight.color = new Color(0.75f, 0.72f, 0.88f, 1f);
                rightWing.transform.position = new Vector3(worldW - 0.1f, 0.45f, 1.1f);
                rightWing.transform.localScale = new Vector3(-scale, scale, 1f);
            }
            else
            {
                // Fallback rich royal gradient
                var fallbackBg = new GameObject("ArenaBackdrop_Fallback");
                fallbackBg.transform.SetParent(arenaRoot, false);
                var sr = fallbackBg.AddComponent<SpriteRenderer>();
                sr.sprite = CreateRoyalBackdropFallbackSprite();
                sr.sortingOrder = -12;
                fallbackBg.transform.localScale = new Vector3(48f, 16f, 1f);
                fallbackBg.transform.position = new Vector3(0f, 0.25f, 1f);
            }

            // Subtle dark vignette floor depth strip so Bottom Command Dock merges harmoniously with the arena stone floor
            var floorGlow = new GameObject("ArenaFloorHorizonAccent");
            floorGlow.transform.SetParent(arenaRoot, false);
            var fgSr = floorGlow.AddComponent<SpriteRenderer>();
            fgSr.sprite = GetOrCreateHorizontalGlowAsset("Arena_HorizonGlow.png");
            fgSr.color = new Color(0.28f, 0.85f, 1.0f, 0.18f);
            fgSr.sortingOrder = -9;
            floorGlow.transform.position = new Vector3(0f, -2.05f, 0.4f);
            floorGlow.transform.localScale = new Vector3(36f, 0.14f, 1f);
        }

        private static void BuildPremiumFantasyUIHierarchy(GameObject rootGo, ClashuraBattleUI2D ui, BattleMode mode)
        {
            var so = new SerializedObject(ui);

            // Load existing ornate sprites from the project
            Sprite lobbyFrameSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MultiplayerArtDir}/UI_Multiplayer_Lobby_Frame.png");
            Sprite cardFrameSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MainMenuArtDir}/UI_Card_Ability_Frame.png");
            Sprite slotFrameSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MainMenuArtDir}/UI_Slot_Frame.png");
            Sprite statTrackSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MainMenuArtDir}/UI_StatBar_Track.png");
            Sprite hpTealSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MainMenuArtDir}/UI_StatBar_Fill_Teal.png");
            Sprite hpRedSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MainMenuArtDir}/UI_StatBar_Fill_Red.png");
            Sprite enBlueSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MainMenuArtDir}/UI_StatBar_Fill_Blue.png");
            Sprite rageOrangeSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MainMenuArtDir}/UI_StatBar_Fill_Orange.png");
            Sprite pillSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{MultiplayerArtDir}/UI_Versus_Pill.png");
            Sprite radialRingSpr = GetOrCreateRingAsset("UI_Timer_Ring.png", 128, 0.78f, 0.98f);
            Sprite solidDiscSpr = GetOrCreateDiscAsset("UI_Timer_Disc.png", 128);
            Sprite glowHaloSpr = GetOrCreateHaloAsset("UI_Timer_Halo.png", 128);
            Sprite panelGradSpr = GetOrCreateGradientAsset("UI_Royal_PanelGrad.png", 32, 64, new Color(0.11f, 0.08f, 0.24f, 0.96f), new Color(0.05f, 0.06f, 0.14f, 0.97f));
            Sprite headerFadeSpr = GetOrCreateGradientAsset("UI_Royal_HeaderFade.png", 16, 64, new Color(0.04f, 0.03f, 0.10f, 0.92f), new Color(0.04f, 0.03f, 0.10f, 0.0f));

            // Color Palette Constants
            Color royalGold = new Color(0.98f, 0.82f, 0.30f, 1f);
            Color softGold = new Color(0.95f, 0.86f, 0.56f, 1f);
            Color magicCyan = new Color(0.32f, 0.92f, 1.00f, 1f);
            Color crimsonRed = new Color(1.00f, 0.38f, 0.44f, 1f);
            Color deepRoyalBg = new Color(0.07f, 0.05f, 0.16f, 0.92f);

            // =========================================================================
            // 1. TOP COMBAT HUD HEADER (Connected Royal Gold & Midnight-Purple Bar)
            // =========================================================================
            var topHeader = CreatePanel(rootGo.transform, "TopHUDHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 168f));
            var topHeaderImg = topHeader.AddComponent<Image>();
            topHeaderImg.sprite = headerFadeSpr;
            topHeaderImg.raycastTarget = false;

            // Ornamental Gold Connector Line spanning across the Top HUD behind the Timer Medallion
            var topConnector = CreatePanel(topHeader.transform, "GoldConnectorBar", new Vector2(0.04f, 1f), new Vector2(0.96f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(0f, 3f));
            var tcImg = topConnector.AddComponent<Image>();
            tcImg.color = new Color(0.95f, 0.78f, 0.28f, 0.45f);

            // -------------------------------------------------------------------------
            // 1A. LEFT PLAYER 1 PANEL (Ornate Royal Frame + Avatar + Animated HP/EN)
            // -------------------------------------------------------------------------
            var p1Panel = CreatePanel(topHeader.transform, "Player1Panel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -14f), new Vector2(720f, 134f));
            var p1Bg = p1Panel.AddComponent<Image>();
            p1Bg.sprite = panelGradSpr;
            p1Bg.color = new Color(0.90f, 0.94f, 1.0f, 0.96f);
            var p1Outline = p1Panel.AddComponent<Outline>();
            p1Outline.effectColor = new Color(0.96f, 0.80f, 0.28f, 0.92f);
            p1Outline.effectDistance = new Vector2(2.5f, -2.5f);
            var p1Shadow = p1Panel.AddComponent<Shadow>();
            p1Shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            p1Shadow.effectDistance = new Vector2(0f, -6f);
            so.FindProperty("playerPanelRoot").objectReferenceValue = p1Panel.GetComponent<RectTransform>();

            // Cyan top accent strip on Player 1 panel
            var p1Accent = CreatePanel(p1Panel.transform, "P1AccentStrip", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 4f));
            p1Accent.AddComponent<Image>().color = magicCyan;

            // Player 1 Ornate Avatar Portrait Box (Left)
            var p1AvatarFrame = CreatePanel(p1Panel.transform, "P1AvatarFrame", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(104f, 104f));
            var p1AvFrameImg = p1AvatarFrame.AddComponent<Image>();
            p1AvFrameImg.sprite = slotFrameSpr != null ? slotFrameSpr : panelGradSpr;
            p1AvFrameImg.color = new Color(0.10f, 0.14f, 0.28f, 1f);
            var p1AvOut = p1AvatarFrame.AddComponent<Outline>();
            p1AvOut.effectColor = magicCyan;
            p1AvOut.effectDistance = new Vector2(2f, -2f);

            var p1AvatarMask = CreatePanel(p1AvatarFrame.transform, "AvatarMask", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -10f));
            p1AvatarMask.AddComponent<RectMask2D>();
            var p1AvatarImgGo = CreatePanel(p1AvatarMask.transform, "AvatarImage", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var p1AvatarImg = p1AvatarImgGo.AddComponent<Image>();
            p1AvatarImg.preserveAspect = true;
            p1AvatarImg.color = new Color(0.3f, 0.6f, 0.8f, 0.35f);
            so.FindProperty("playerAvatarImage").objectReferenceValue = p1AvatarImg;

            // Player 1 Info Column (Right of Avatar: x=132..704)
            var p1Name = CreateShadowText(p1Panel.transform, "P1Name", "PLAYER 1", 25, FontStyles.Bold, magicCyan, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(132f, -10f), new Vector2(250f, 32f));
            p1Name.characterSpacing = 1.4f;
            so.FindProperty("playerNameText").objectReferenceValue = p1Name;

            var p1Char = CreateShadowText(p1Panel.transform, "P1Char", "Aethelgard · Vanguard", 17, FontStyles.Bold, softGold, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(132f, -40f), new Vector2(360f, 24f));
            so.FindProperty("playerCharNameText").objectReferenceValue = p1Char;

            // Player 1 Score / Points Royal Pill (Top-Right of P1 Panel)
            var p1PtsPill = CreatePanel(p1Panel.transform, "P1PointsPill", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(156f, 30f));
            var p1PtsImg = p1PtsPill.AddComponent<Image>();
            p1PtsImg.sprite = pillSpr;
            p1PtsImg.type = pillSpr != null ? Image.Type.Sliced : Image.Type.Simple;
            p1PtsImg.color = new Color(0.14f, 0.10f, 0.28f, 0.95f);
            var p1PtsOut = p1PtsPill.AddComponent<Outline>();
            p1PtsOut.effectColor = new Color(0.95f, 0.78f, 0.25f, 0.75f);
            p1PtsOut.effectDistance = new Vector2(1.5f, -1.5f);
            var p1PtsTxt = CreateShadowText(p1PtsPill.transform, "PointsText", "1,450 PTS", 15, FontStyles.Bold, royalGold, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            so.FindProperty("playerPointsText").objectReferenceValue = p1PtsTxt;

            // Player 1 Smooth Health Bar
            var (p1HpSlider, p1HpTxt) = CreateFantasyStatBar(p1Panel.transform, "P1HealthBar", new Vector2(132f, -72f), new Vector2(572f, 30f), statTrackSpr, hpTealSpr, new Color(0.12f, 0.88f, 0.58f, 1f), royalGold, "HP  1600 / 1600", 16, false);
            so.FindProperty("playerHpSlider").objectReferenceValue = p1HpSlider;
            so.FindProperty("playerHpText").objectReferenceValue = p1HpTxt;

            // Player 1 Smooth Energy Bar
            var (p1EnSlider, p1EnTxt) = CreateFantasyStatBar(p1Panel.transform, "P1EnergyBar", new Vector2(132f, -108f), new Vector2(572f, 18f), statTrackSpr, enBlueSpr, new Color(0.24f, 0.72f, 1.00f, 1f), new Color(0.32f, 0.88f, 1.0f, 0.75f), "EN  100 / 100", 13, false);
            so.FindProperty("playerEnergySlider").objectReferenceValue = p1EnSlider;
            so.FindProperty("playerEnergyText").objectReferenceValue = p1EnTxt;

            // -------------------------------------------------------------------------
            // 1B. RIGHT PLAYER 2 / AI PANEL (Mirrored Royal Frame + Avatar + HP/EN)
            // -------------------------------------------------------------------------
            var p2Panel = CreatePanel(topHeader.transform, "Player2Panel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -14f), new Vector2(720f, 134f));
            var p2Bg = p2Panel.AddComponent<Image>();
            p2Bg.sprite = panelGradSpr;
            p2Bg.color = new Color(1.0f, 0.90f, 0.94f, 0.96f);
            var p2Outline = p2Panel.AddComponent<Outline>();
            p2Outline.effectColor = new Color(0.96f, 0.80f, 0.28f, 0.92f);
            p2Outline.effectDistance = new Vector2(2.5f, -2.5f);
            var p2Shadow = p2Panel.AddComponent<Shadow>();
            p2Shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            p2Shadow.effectDistance = new Vector2(0f, -6f);
            so.FindProperty("opponentPanelRoot").objectReferenceValue = p2Panel.GetComponent<RectTransform>();

            // Crimson top accent strip on Player 2 panel
            var p2Accent = CreatePanel(p2Panel.transform, "P2AccentStrip", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 4f));
            p2Accent.AddComponent<Image>().color = crimsonRed;

            // Player 2 Ornate Avatar Portrait Box (Right)
            var p2AvatarFrame = CreatePanel(p2Panel.transform, "P2AvatarFrame", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(104f, 104f));
            var p2AvFrameImg = p2AvatarFrame.AddComponent<Image>();
            p2AvFrameImg.sprite = slotFrameSpr != null ? slotFrameSpr : panelGradSpr;
            p2AvFrameImg.color = new Color(0.22f, 0.08f, 0.16f, 1f);
            var p2AvOut = p2AvatarFrame.AddComponent<Outline>();
            p2AvOut.effectColor = crimsonRed;
            p2AvOut.effectDistance = new Vector2(2f, -2f);

            var p2AvatarMask = CreatePanel(p2AvatarFrame.transform, "AvatarMask", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -10f));
            p2AvatarMask.AddComponent<RectMask2D>();
            var p2AvatarImgGo = CreatePanel(p2AvatarMask.transform, "AvatarImage", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var p2AvatarImg = p2AvatarImgGo.AddComponent<Image>();
            p2AvatarImg.preserveAspect = true;
            p2AvatarImg.color = new Color(0.8f, 0.3f, 0.4f, 0.35f);
            so.FindProperty("opponentAvatarImage").objectReferenceValue = p2AvatarImg;

            // Player 2 Info Column (Left of Avatar)
            var p2Name = CreateShadowText(p2Panel.transform, "P2Name", mode == BattleMode.AIBattle ? "NOVA AI" : "PLAYER 2", 25, FontStyles.Bold, crimsonRed, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-132f, -10f), new Vector2(260f, 32f));
            p2Name.characterSpacing = 1.4f;
            so.FindProperty("opponentNameText").objectReferenceValue = p2Name;

            var p2Char = CreateShadowText(p2Panel.transform, "P2Char", "Seraphina · Support", 17, FontStyles.Bold, softGold, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-132f, -40f), new Vector2(360f, 24f));
            so.FindProperty("opponentCharNameText").objectReferenceValue = p2Char;

            // Player 2 Score / Points Pill (Top-Left of P2 Panel)
            var p2PtsPill = CreatePanel(p2Panel.transform, "P2PointsPill", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(156f, 30f));
            var p2PtsImg = p2PtsPill.AddComponent<Image>();
            p2PtsImg.sprite = pillSpr;
            p2PtsImg.type = pillSpr != null ? Image.Type.Sliced : Image.Type.Simple;
            p2PtsImg.color = new Color(0.20f, 0.08f, 0.18f, 0.95f);
            var p2PtsOut = p2PtsPill.AddComponent<Outline>();
            p2PtsOut.effectColor = new Color(0.95f, 0.78f, 0.25f, 0.75f);
            p2PtsOut.effectDistance = new Vector2(1.5f, -1.5f);
            var p2PtsTxt = CreateShadowText(p2PtsPill.transform, "PointsText", "1,390 PTS", 15, FontStyles.Bold, royalGold, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            so.FindProperty("opponentPointsText").objectReferenceValue = p2PtsTxt;

            // Player 2 Smooth Health Bar (Right-to-Left mirrored fill)
            var (p2HpSlider, p2HpTxt) = CreateFantasyStatBar(p2Panel.transform, "P2HealthBar", new Vector2(16f, -72f), new Vector2(572f, 30f), statTrackSpr, hpRedSpr, new Color(0.96f, 0.28f, 0.34f, 1f), royalGold, "HP  950 / 950", 16, true);
            so.FindProperty("opponentHpSlider").objectReferenceValue = p2HpSlider;
            so.FindProperty("opponentHpText").objectReferenceValue = p2HpTxt;

            // Player 2 Smooth Energy Bar
            var (p2EnSlider, p2EnTxt) = CreateFantasyStatBar(p2Panel.transform, "P2EnergyBar", new Vector2(16f, -108f), new Vector2(572f, 18f), statTrackSpr, enBlueSpr, new Color(0.68f, 0.38f, 1.00f, 1f), new Color(0.85f, 0.50f, 1.0f, 0.75f), "EN  100 / 100", 13, true);
            so.FindProperty("opponentEnergySlider").objectReferenceValue = p2EnSlider;
            so.FindProperty("opponentEnergyText").objectReferenceValue = p2EnTxt;

            // -------------------------------------------------------------------------
            // 1C. TOP CENTER: MODE CREST + ORNATE CIRCULAR TIMER MEDALLION + STATUS PILL
            // -------------------------------------------------------------------------
            // Mode Crest Ribbon
            var modeRibbon = CreatePanel(topHeader.transform, "ModeCrestRibbon", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(320f, 26f));
            var mrImg = modeRibbon.AddComponent<Image>();
            mrImg.color = new Color(0.09f, 0.05f, 0.20f, 0.94f);
            var mrOut = modeRibbon.AddComponent<Outline>();
            mrOut.effectColor = new Color(0.96f, 0.80f, 0.28f, 0.85f);
            mrOut.effectDistance = new Vector2(1.5f, -1.5f);
            var modeBadge = CreateShadowText(modeRibbon.transform, "ModeBadgeText", GetModeTitle(mode), 14, FontStyles.Bold, royalGold, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            modeBadge.characterSpacing = 2.0f;
            so.FindProperty("modeBadgeText").objectReferenceValue = modeBadge;

            // Ornate Circular Timer Medallion
            var medallion = CreatePanel(topHeader.transform, "TimerMedallion", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -72f), new Vector2(98f, 98f));
            so.FindProperty("timerMedallionRoot").objectReferenceValue = medallion.GetComponent<RectTransform>();

            // Ambient Glow Halo behind Medallion
            var haloGo = CreatePanel(medallion.transform, "TimerGlowHalo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(134f, 134f));
            var haloImg = haloGo.AddComponent<Image>();
            haloImg.sprite = glowHaloSpr;
            haloImg.color = new Color(0.95f, 0.78f, 0.28f, 0.28f);
            haloImg.raycastTarget = false;
            so.FindProperty("timerRingGlowImage").objectReferenceValue = haloImg;

            // Medallion Dark Royal Disc Backing
            var discGo = CreatePanel(medallion.transform, "MedallionDisc", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var discImg = discGo.AddComponent<Image>();
            discImg.sprite = solidDiscSpr;
            discImg.color = new Color(0.06f, 0.04f, 0.15f, 0.98f);

            // Outer Gold Decorative Ring
            var goldRimGo = CreatePanel(medallion.transform, "GoldRim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
            var goldRimImg = goldRimGo.AddComponent<Image>();
            goldRimImg.sprite = radialRingSpr;
            goldRimImg.color = new Color(0.96f, 0.78f, 0.25f, 0.85f);

            // Radial360 Animated Countdown Ring
            var ringFillGo = CreatePanel(medallion.transform, "TimerRadialFill", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f));
            var ringFillImg = ringFillGo.AddComponent<Image>();
            ringFillImg.sprite = radialRingSpr;
            ringFillImg.type = Image.Type.Filled;
            ringFillImg.fillMethod = Image.FillMethod.Radial360;
            ringFillImg.fillOrigin = (int)Image.Origin360.Top;
            ringFillImg.fillClockwise = false;
            ringFillImg.fillAmount = 1f;
            ringFillImg.color = magicCyan;
            so.FindProperty("timerRingFillImage").objectReferenceValue = ringFillImg;

            // Bold Digital Countdown Text inside Medallion
            var timerTxt = CreateShadowText(medallion.transform, "TimerText", "01:00", 27, FontStyles.Bold, new Color(1f, 0.92f, 0.56f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), Vector2.zero);
            so.FindProperty("timerText").objectReferenceValue = timerTxt;

            var secLabel = CreateShadowText(medallion.transform, "TimerSub", "TIME", 10, FontStyles.Bold, new Color(0.75f, 0.85f, 1f, 0.8f), TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 15f), new Vector2(60f, 14f));
            secLabel.characterSpacing = 1.8f;

            // Sleek Connected Status Pill right beneath Medallion (clear gap above character world nameplate!)
            var statusPill = CreatePanel(topHeader.transform, "ActiveStatusPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(330f, 28f));
            var spImg = statusPill.AddComponent<Image>();
            spImg.color = new Color(0.08f, 0.05f, 0.20f, 0.95f);
            var spOut = statusPill.AddComponent<Outline>();
            spOut.effectColor = new Color(0.32f, 0.88f, 1.0f, 0.85f);
            spOut.effectDistance = new Vector2(1.8f, -1.8f);
            var statusTxt = CreateShadowText(statusPill.transform, "BattleStatusBanner", "Choose Your Ability", 16, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, new Vector2(0.04f, 0f), new Vector2(0.96f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            so.FindProperty("statusBannerRoot").objectReferenceValue = statusPill;
            so.FindProperty("battleStatusBannerText").objectReferenceValue = statusTxt;
            so.FindProperty("activeStatusPanelRoot").objectReferenceValue = statusPill;
            so.FindProperty("activeStatusText").objectReferenceValue = statusTxt;

            // =========================================================================
            // 2. BOTTOM ROYAL COMMAND DOCK (Integrated Rage Bar + 5 Premium Buttons)
            // =========================================================================
            var dockRoot = CreatePanel(rootGo.transform, "BottomCommandDock", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1780f, 248f));
            var dockBg = dockRoot.AddComponent<Image>();
            dockBg.sprite = panelGradSpr;
            dockBg.color = new Color(0.88f, 0.85f, 1.0f, 0.96f);
            var dockOut = dockRoot.AddComponent<Outline>();
            dockOut.effectColor = new Color(0.96f, 0.80f, 0.28f, 0.92f);
            dockOut.effectDistance = new Vector2(2.5f, -2.5f);
            var dockShadow = dockRoot.AddComponent<Shadow>();
            dockShadow.effectColor = new Color(0f, 0f, 0f, 0.80f);
            dockShadow.effectDistance = new Vector2(0f, 6f);
            so.FindProperty("bottomDeckRoot").objectReferenceValue = dockRoot.GetComponent<RectTransform>();

            // Ornamental Gold Top Trim on Command Dock
            var dockTopTrim = CreatePanel(dockRoot.transform, "DockGoldTrim", new Vector2(0.02f, 1f), new Vector2(0.98f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f));
            dockTopTrim.AddComponent<Image>().color = royalGold;

            // -------------------------------------------------------------------------
            // 2A. TOP TELEMETRY & RAGE BURST ARCANE METER STRIP (Inside Dock Top)
            // -------------------------------------------------------------------------
            var telemetryStrip = CreatePanel(dockRoot.transform, "DockTelemetryStrip", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-40f, 40f));

            // Turn Royal Badge (Left)
            var turnBadge = CreatePanel(telemetryStrip.transform, "TurnBadge", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(160f, 34f));
            turnBadge.AddComponent<Image>().color = new Color(0.14f, 0.09f, 0.28f, 0.95f);
            var tbOut = turnBadge.AddComponent<Outline>();
            tbOut.effectColor = royalGold;
            tbOut.effectDistance = new Vector2(1.5f, -1.5f);
            var turnTxt = CreateShadowText(turnBadge.transform, "TurnText", "Turn: 1", 18, FontStyles.Bold, royalGold, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            so.FindProperty("turnText").objectReferenceValue = turnTxt;

            // Pip Royal Badge (Right)
            var pipBadge = CreatePanel(telemetryStrip.transform, "PipBadge", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(160f, 34f));
            pipBadge.AddComponent<Image>().color = new Color(0.10f, 0.14f, 0.30f, 0.95f);
            var pbOut = pipBadge.AddComponent<Outline>();
            pbOut.effectColor = magicCyan;
            pbOut.effectDistance = new Vector2(1.5f, -1.5f);
            var pipTxt = CreateShadowText(pipBadge.transform, "PipsText", "Pip:12", 18, FontStyles.Bold, magicCyan, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            so.FindProperty("pipsText").objectReferenceValue = pipTxt;

            // Center Rage Burst Arcane Progress Bar
            var rageRoot = CreatePanel(telemetryStrip.transform, "RageBurstBar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 30f));
            var rageBgImg = rageRoot.AddComponent<Image>();
            rageBgImg.sprite = statTrackSpr;
            rageBgImg.color = new Color(0.06f, 0.04f, 0.14f, 0.98f);
            var rageOut = rageRoot.AddComponent<Outline>();
            rageOut.effectColor = royalGold;
            rageOut.effectDistance = new Vector2(1.8f, -1.8f);

            var rageSlider = rageRoot.AddComponent<Slider>();
            rageSlider.minValue = 0f; rageSlider.maxValue = 1f; rageSlider.value = 0f;
            rageSlider.interactable = false;

            var rageFillArea = CreatePanel(rageRoot.transform, "FillArea", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
            var rageFillGo = CreatePanel(rageFillArea.transform, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            var rageFillImg = rageFillGo.AddComponent<Image>();
            rageFillImg.sprite = rageOrangeSpr;
            rageFillImg.color = new Color(1.0f, 0.72f, 0.16f, 1f);
            rageSlider.fillRect = rageFillGo.GetComponent<RectTransform>();
            so.FindProperty("rageBurstSlider").objectReferenceValue = rageSlider;

            var ragePercentTxt = CreateShadowText(rageRoot.transform, "RagePercent", "RAGE BURST  0%", 16, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ragePercentTxt.characterSpacing = 1.5f;
            so.FindProperty("rageBurstPercentText").objectReferenceValue = ragePercentTxt;

            var rageStatusTxt = CreateShadowText(rageRoot.transform, "RageHitsStatus", "HITS: 0/4", 15, FontStyles.Bold, royalGold, TextAlignmentOptions.Right, new Vector2(0.75f, 0f), new Vector2(0.98f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            so.FindProperty("rageBurstStatusText").objectReferenceValue = rageStatusTxt;

            // -------------------------------------------------------------------------
            // 2B. EXACTLY 5 LARGE FANTASY ACTION BUTTONS (With Real Icons & Glow)
            // -------------------------------------------------------------------------
            var buttonsRow = CreatePanel(dockRoot.transform, "CombatButtonsRow", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(-40f, 174f));
            var hlg = buttonsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            // Button 1: Ability 1 (Royal Sapphire & Gold)
            CreatePremiumAbilityButton(buttonsRow.transform, "BtnAbility1", "Dawn's Bastion", "STRIKE",
                new Color(0.10f, 0.24f, 0.52f, 0.96f), new Color(0.06f, 0.12f, 0.30f, 0.98f), magicCyan, cardFrameSpr, slotFrameSpr,
                out Button b1, out Image b1Icon, out TextMeshProUGUI b1Name, out Image b1Cd, out TextMeshProUGUI b1CdTxt, out GameObject b1Hl);
            so.FindProperty("btnAbility1").objectReferenceValue = b1;
            so.FindProperty("ab1IconImage").objectReferenceValue = b1Icon;
            so.FindProperty("ab1NameText").objectReferenceValue = b1Name;
            so.FindProperty("ab1CdOverlay").objectReferenceValue = b1Cd;
            so.FindProperty("ab1CdText").objectReferenceValue = b1CdTxt;
            so.FindProperty("ab1SelectedHighlight").objectReferenceValue = b1Hl;

            // Button 2: Ability 2 (Arcane Teal-Indigo & Gold)
            CreatePremiumAbilityButton(buttonsRow.transform, "BtnAbility2", "Aegis Strike", "SKILL",
                new Color(0.08f, 0.36f, 0.38f, 0.96f), new Color(0.04f, 0.18f, 0.22f, 0.98f), new Color(0.26f, 0.95f, 0.78f, 1f), cardFrameSpr, slotFrameSpr,
                out Button b2, out Image b2Icon, out TextMeshProUGUI b2Name, out Image b2Cd, out TextMeshProUGUI b2CdTxt, out GameObject b2Hl);
            so.FindProperty("btnAbility2").objectReferenceValue = b2;
            so.FindProperty("ab2IconImage").objectReferenceValue = b2Icon;
            so.FindProperty("ab2NameText").objectReferenceValue = b2Name;
            so.FindProperty("ab2CdOverlay").objectReferenceValue = b2Cd;
            so.FindProperty("ab2CdText").objectReferenceValue = b2CdTxt;
            so.FindProperty("ab2SelectedHighlight").objectReferenceValue = b2Hl;

            // Button 3: Ability 3 (Molten Amber-Bronze & Gold — Ranged/Arcane)
            CreatePremiumAbilityButton(buttonsRow.transform, "BtnAbility3", "Solar Radiance", "ARCANE",
                new Color(0.48f, 0.24f, 0.10f, 0.96f), new Color(0.24f, 0.10f, 0.06f, 0.98f), new Color(1.0f, 0.72f, 0.25f, 1f), cardFrameSpr, slotFrameSpr,
                out Button b3, out Image b3Icon, out TextMeshProUGUI b3Name, out Image b3Cd, out TextMeshProUGUI b3CdTxt, out GameObject b3Hl);
            so.FindProperty("btnAbility3").objectReferenceValue = b3;
            so.FindProperty("ab3IconImage").objectReferenceValue = b3Icon;
            so.FindProperty("ab3NameText").objectReferenceValue = b3Name;
            so.FindProperty("ab3CdOverlay").objectReferenceValue = b3Cd;
            so.FindProperty("ab3CdText").objectReferenceValue = b3CdTxt;
            so.FindProperty("ab3SelectedHighlight").objectReferenceValue = b3Hl;

            // Button 4: RAGE BURST (Royal Gold & Radiant Violet Ultimate)
            CreatePremiumAbilityButton(buttonsRow.transform, "BtnAbility4", "RAGE BURST", "ULTIMATE",
                new Color(0.36f, 0.16f, 0.56f, 0.96f), new Color(0.18f, 0.08f, 0.30f, 0.98f), royalGold, cardFrameSpr, slotFrameSpr,
                out Button b4, out Image b4Icon, out TextMeshProUGUI b4Name, out Image b4Cd, out TextMeshProUGUI b4CdTxt, out GameObject b4Hl);
            so.FindProperty("btnAbility4").objectReferenceValue = b4;
            so.FindProperty("ab4IconImage").objectReferenceValue = b4Icon;
            so.FindProperty("ab4NameText").objectReferenceValue = b4Name;
            so.FindProperty("ab4CdOverlay").objectReferenceValue = b4Cd;
            so.FindProperty("ab4CdText").objectReferenceValue = b4CdTxt;
            so.FindProperty("ab4SelectedHighlight").objectReferenceValue = b4Hl;

            // Rage Burst Unlock Luminous Glow Rim (crisp border glow without washing out text)
            var ab4Glow = CreatePanel(b4.transform, "UltimateUnlockGlow", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
            var ab4GlowImg = ab4Glow.AddComponent<Image>();
            ab4GlowImg.color = new Color(1.0f, 0.85f, 0.25f, 0.05f);
            ab4GlowImg.raycastTarget = false;
            var ab4GlowOut = ab4Glow.AddComponent<Outline>();
            ab4GlowOut.effectColor = royalGold;
            ab4GlowOut.effectDistance = new Vector2(4.5f, -4.5f);
            ab4Glow.SetActive(false);
            so.FindProperty("ab4GlowEffect").objectReferenceValue = ab4Glow;

            // Rage Burst Readable Lock Veil (cleanly covers lower text with crisp progress badge)
            var ab4Lock = CreatePanel(b4.transform, "RageLockOverlay", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var ab4LockImg = ab4Lock.AddComponent<Image>();
            ab4LockImg.color = new Color(0.05f, 0.03f, 0.12f, 0.68f);
            var lockBadge = CreatePanel(ab4Lock.transform, "LockBadgePill", new Vector2(0.5f, 0.21f), new Vector2(0.5f, 0.21f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236f, 48f));
            lockBadge.AddComponent<Image>().color = new Color(0.20f, 0.04f, 0.10f, 0.98f);
            var lbOut = lockBadge.AddComponent<Outline>();
            lbOut.effectColor = crimsonRed;
            lbOut.effectDistance = new Vector2(1.8f, -1.8f);
            var ab4LockTxt = CreateShadowText(lockBadge.transform, "LockText", "LOCKED · 0%", 17, FontStyles.Bold, new Color(1f, 0.76f, 0.76f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            so.FindProperty("ab4LockOverlay").objectReferenceValue = ab4Lock;
            so.FindProperty("ab4LockText").objectReferenceValue = ab4LockTxt;

            // Button 5: SWAP (Distinct Royal Amethyst-Gold Frame with Next Hero Portrait)
            CreatePremiumSwapButton(buttonsRow.transform, slotFrameSpr, royalGold,
                out Button bSwap, out Image swapPortrait, out TextMeshProUGUI swapLbl, out TextMeshProUGUI swapNext);
            so.FindProperty("btnSwap").objectReferenceValue = bSwap;
            so.FindProperty("swapNextPortraitImage").objectReferenceValue = swapPortrait;
            so.FindProperty("swapLabelText").objectReferenceValue = swapLbl;
            so.FindProperty("swapNextHeroText").objectReferenceValue = swapNext;

            // =========================================================================
            // 3. PREMIUM ROYAL VICTORY / DEFEAT RESULT MODAL
            // =========================================================================
            var modalRoot = CreatePanel(rootGo.transform, "BattleResultModal", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            modalRoot.AddComponent<Image>().color = new Color(0.03f, 0.02f, 0.08f, 0.82f);

            var modalCard = CreatePanel(modalRoot.transform, "ResultCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 390f));
            var mcImg = modalCard.AddComponent<Image>();
            mcImg.sprite = lobbyFrameSpr != null ? lobbyFrameSpr : panelGradSpr;
            mcImg.type = lobbyFrameSpr != null ? Image.Type.Sliced : Image.Type.Simple;
            mcImg.color = Color.white;
            var mcOut = modalCard.AddComponent<Outline>();
            mcOut.effectColor = royalGold;
            mcOut.effectDistance = new Vector2(3f, -3f);

            var resTitle = CreateShadowText(modalCard.transform, "ResultTitle", "VICTORY!", 54, FontStyles.Bold, royalGold, TextAlignmentOptions.Center, new Vector2(0.05f, 0.60f), new Vector2(0.95f, 0.90f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            resTitle.characterSpacing = 3f;
            var resSub = CreateShadowText(modalCard.transform, "ResultSubtitle", "You conquered the Royal Sanctum!", 22, FontStyles.Bold, new Color(0.90f, 0.94f, 1f), TextAlignmentOptions.Center, new Vector2(0.08f, 0.36f), new Vector2(0.92f, 0.58f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var rematchBtn = CreateResultButton(modalCard.transform, "BtnRematch", "REMATCH", new Vector2(-150f, -110f), new Color(0.10f, 0.58f, 0.44f), royalGold);
            var menuBtn = CreateResultButton(modalCard.transform, "BtnMainMenu", "MAIN MENU", new Vector2(150f, -110f), new Color(0.18f, 0.32f, 0.68f), royalGold);

            modalRoot.SetActive(false);
            so.FindProperty("resultModalRoot").objectReferenceValue = modalRoot;
            so.FindProperty("resultTitleText").objectReferenceValue = resTitle;
            so.FindProperty("resultSubtitleText").objectReferenceValue = resSub;
            so.FindProperty("resultRematchButton").objectReferenceValue = rematchBtn;
            so.FindProperty("resultContinueButton").objectReferenceValue = menuBtn;

            so.ApplyModifiedProperties();
        }

        private static (Slider slider, TextMeshProUGUI label) CreateFantasyStatBar(
            Transform parent, string name, Vector2 pos, Vector2 size,
            Sprite trackSpr, Sprite fillSpr, Color fillColor, Color borderColor,
            string defaultText, int fontSize, bool rightToLeft)
        {
            var barGo = CreatePanel(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            var trackImg = barGo.AddComponent<Image>();
            trackImg.sprite = trackSpr;
            trackImg.type = trackSpr != null ? Image.Type.Sliced : Image.Type.Simple;
            trackImg.color = new Color(0.04f, 0.03f, 0.10f, 0.96f);

            var outline = barGo.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var slider = barGo.AddComponent<Slider>();
            slider.minValue = 0f; slider.maxValue = 100f; slider.value = 100f;
            slider.interactable = false;
            slider.direction = rightToLeft ? Slider.Direction.RightToLeft : Slider.Direction.LeftToRight;

            var fillArea = CreatePanel(barGo.transform, "FillArea", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
            var fillGo = CreatePanel(fillArea.transform, "Fill", Vector2.zero, Vector2.one, new Vector2(rightToLeft ? 1f : 0f, 0.5f), Vector2.zero, Vector2.zero);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = fillSpr;
            fillImg.type = fillSpr != null ? Image.Type.Sliced : Image.Type.Simple;
            fillImg.color = fillColor;
            slider.fillRect = fillGo.GetComponent<RectTransform>();

            // Subtle glossy top highlight inside bar
            var gloss = CreatePanel(barGo.transform, "TopGloss", new Vector2(0f, 0.55f), new Vector2(1f, 0.95f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-4f, 0f));
            var glossImg = gloss.AddComponent<Image>();
            glossImg.color = new Color(1f, 1f, 1f, 0.14f);
            glossImg.raycastTarget = false;

            var txt = CreateShadowText(barGo.transform, "BarText", defaultText, fontSize, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return (slider, txt);
        }

        private static void CreatePremiumAbilityButton(
            Transform parent, string name, string defaultAbilityName, string typeTag,
            Color topGradCol, Color botGradCol, Color accentCol, Sprite cardFrameSpr, Sprite slotFrameSpr,
            out Button button, out Image iconImage, out TextMeshProUGUI nameText,
            out Image cdOverlay, out TextMeshProUGUI cdText, out GameObject selectedHighlight)
        {
            var btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(Shadow));
            btnGo.transform.SetParent(parent, false);

            var bgImg = btnGo.GetComponent<Image>();
            bgImg.sprite = GetOrCreateGradientAsset($"UI_Grad_{name}.png", 32, 64, topGradCol, botGradCol);
            bgImg.color = Color.white;

            var outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.96f, 0.80f, 0.28f, 0.90f);
            outline.effectDistance = new Vector2(2.2f, -2.2f);

            var shadow = btnGo.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(0f, -5f);

            button = btnGo.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.15f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.92f, 1f);
            colors.disabledColor = new Color(0.55f, 0.52f, 0.62f, 0.85f);
            button.colors = colors;

            // Top glowing accent strip matching ability category
            var accentStrip = CreatePanel(btnGo.transform, "AccentStrip", new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(0f, 4f));
            var asImg = accentStrip.AddComponent<Image>();
            asImg.color = accentCol;
            asImg.raycastTarget = false;

            // Top Type Tag Pill
            var tagGo = CreatePanel(btnGo.transform, "TypeTag", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(110f, 22f));
            var tagImg = tagGo.AddComponent<Image>();
            tagImg.color = new Color(0.04f, 0.03f, 0.10f, 0.80f);
            tagImg.raycastTarget = false;
            var tagTxt = CreateShadowText(tagGo.transform, "TagText", typeTag, 12, FontStyles.Bold, accentCol, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            tagTxt.characterSpacing = 1.6f;

            // Gold-Framed Real Ability Icon Medallion (Upper-Center)
            var iconFrame = CreatePanel(btnGo.transform, "IconFrame", new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 68f));
            var ifImg = iconFrame.AddComponent<Image>();
            ifImg.sprite = slotFrameSpr;
            ifImg.color = new Color(0.08f, 0.06f, 0.18f, 0.95f);
            ifImg.raycastTarget = false;
            var ifOut = iconFrame.AddComponent<Outline>();
            ifOut.effectColor = accentCol;
            ifOut.effectDistance = new Vector2(1.8f, -1.8f);

            var iconGo = CreatePanel(iconFrame.transform, "AbilityIcon", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f));
            iconImage = iconGo.AddComponent<Image>();
            iconImage.preserveAspect = true;
            iconImage.color = new Color(1f, 1f, 1f, 0.95f);
            iconImage.raycastTarget = false;

            // Bright Readable Ability Name (Lower Half — auto-sized, zero clipping)
            nameText = CreateShadowText(btnGo.transform, "AbilityName", defaultAbilityName, 21, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.36f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = 14;
            nameText.fontSizeMax = 22;

            // Selected Highlight Frame (Glowing Gold-Cyan Rim)
            selectedHighlight = CreatePanel(btnGo.transform, "SelectedHighlight", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
            var hlImg = selectedHighlight.AddComponent<Image>();
            hlImg.color = new Color(0.32f, 0.95f, 1.0f, 0.18f);
            hlImg.raycastTarget = false;
            var hlOut = selectedHighlight.AddComponent<Outline>();
            hlOut.effectColor = new Color(0.35f, 0.98f, 1.0f, 1f);
            hlOut.effectDistance = new Vector2(4f, -4f);
            selectedHighlight.SetActive(false);

            // Cooldown Overlay
            var cdGo = CreatePanel(btnGo.transform, "CooldownOverlay", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            cdOverlay = cdGo.AddComponent<Image>();
            cdOverlay.color = new Color(0.03f, 0.02f, 0.09f, 0.78f);
            cdOverlay.type = Image.Type.Filled;
            cdOverlay.fillMethod = Image.FillMethod.Radial360;
            cdText = CreateShadowText(cdGo.transform, "CooldownText", "", 30, FontStyles.Bold, new Color(1f, 0.85f, 0.3f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            cdGo.SetActive(false);
        }

        private static void CreatePremiumSwapButton(
            Transform parent, Sprite slotFrameSpr, Color royalGold,
            out Button swapBtn, out Image nextPortraitImg, out TextMeshProUGUI swapLabel, out TextMeshProUGUI nextHeroText)
        {
            var btnGo = new GameObject("BtnSwap", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(Shadow));
            btnGo.transform.SetParent(parent, false);

            var bgImg = btnGo.GetComponent<Image>();
            bgImg.sprite = GetOrCreateGradientAsset("UI_Grad_BtnSwap.png", 32, 64, new Color(0.34f, 0.14f, 0.54f, 0.96f), new Color(0.14f, 0.06f, 0.28f, 0.98f));
            bgImg.color = Color.white;

            var outline = btnGo.GetComponent<Outline>();
            outline.effectColor = royalGold;
            outline.effectDistance = new Vector2(2.4f, -2.4f);

            var shadow = btnGo.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(0f, -5f);

            swapBtn = btnGo.GetComponent<Button>();

            // Top Royal Amethyst-Gold Accent Strip
            var strip = CreatePanel(btnGo.transform, "SwapAccent", new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(0f, 4f));
            strip.AddComponent<Image>().color = new Color(0.84f, 0.55f, 1.0f, 1f);

            // Next Hero Portrait Preview (Gold-Framed)
            var portFrame = CreatePanel(btnGo.transform, "NextHeroPortraitFrame", new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f));
            var pfImg = portFrame.AddComponent<Image>();
            pfImg.sprite = slotFrameSpr;
            pfImg.color = new Color(0.10f, 0.06f, 0.22f, 0.95f);
            pfImg.raycastTarget = false;
            var pfOut = portFrame.AddComponent<Outline>();
            pfOut.effectColor = royalGold;
            pfOut.effectDistance = new Vector2(2f, -2f);

            var portMask = CreatePanel(portFrame.transform, "Mask", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f));
            portMask.AddComponent<RectMask2D>();
            var portGo = CreatePanel(portMask.transform, "PortraitImg", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            nextPortraitImg = portGo.AddComponent<Image>();
            nextPortraitImg.preserveAspect = true;
            nextPortraitImg.raycastTarget = false;

            swapLabel = CreateShadowText(btnGo.transform, "SwapLabel", "SWAP HERO", 21, FontStyles.Bold, royalGold, TextAlignmentOptions.Center, new Vector2(0.05f, 0.20f), new Vector2(0.95f, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            swapLabel.characterSpacing = 1.6f;

            nextHeroText = CreateShadowText(btnGo.transform, "SwapNextHero", "NEXT: Valkira", 15, FontStyles.Bold, new Color(0.90f, 0.88f, 1f), TextAlignmentOptions.Center, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.22f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        private static Button CreateResultButton(Transform parent, string name, string label, Vector2 pos, Color bgCol, Color borderCol)
        {
            var go = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(250f, 66f));
            go.AddComponent<Image>().color = bgCol;
            var outl = go.AddComponent<Outline>();
            outl.effectColor = borderCol;
            outl.effectDistance = new Vector2(2f, -2f);
            var btn = go.AddComponent<Button>();
            CreateShadowText(go.transform, "Label", label, 22, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return btn;
        }

        #region Procedural UI Sprite & Layout Helpers

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private static TextMeshProUGUI CreateShadowText(Transform parent, string name, string text, int fontSize, FontStyles style, Color color, TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = CreatePanel(parent, name, anchorMin, anchorMax, pivot, pos, size);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (GetFont() != null) tmp.font = GetFont();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return tmp;
        }

        private static Sprite SaveTextureAsSpriteAsset(string fileName, Texture2D tex)
        {
            if (!Directory.Exists(BattleArtDir)) Directory.CreateDirectory(BattleArtDir);
            string assetPath = $"{BattleArtDir}/{fileName}";
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite GetOrCreateGradientAsset(string fileName, int w, int h, Color topColor, Color bottomColor)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);
                Color col = Color.Lerp(bottomColor, topColor, t);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, col);
            }
            tex.Apply();
            return SaveTextureAsSpriteAsset(fileName, tex);
        }

        private static Sprite GetOrCreateDiscAsset(string fileName, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((1f - dist) * 28f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return SaveTextureAsSpriteAsset(fileName, tex);
        }

        private static Sprite GetOrCreateRingAsset(string fileName, int size, float innerR, float outerR)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float inEdge = Mathf.Clamp01((dist - innerR) * 28f);
                    float outEdge = Mathf.Clamp01((outerR - dist) * 28f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, inEdge * outEdge));
                }
            }
            tex.Apply();
            return SaveTextureAsSpriteAsset(fileName, tex);
        }

        private static Sprite GetOrCreateHaloAsset(string fileName, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            return SaveTextureAsSpriteAsset(fileName, tex);
        }

        private static Sprite GetOrCreateHorizontalGlowAsset(string fileName)
        {
            int w = 64, h = 16;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float v = 1f - Mathf.Abs(((float)y / (h - 1)) * 2f - 1f);
                for (int x = 0; x < w; x++)
                {
                    float u = 1f - Mathf.Abs(((float)x / (w - 1)) * 2f - 1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, v * v * Mathf.SmoothStep(0f, 1f, u * 2f)));
                }
            }
            tex.Apply();
            return SaveTextureAsSpriteAsset(fileName, tex);
        }

        private static Sprite CreateRoyalBackdropFallbackSprite()
        {
            return GetOrCreateGradientAsset("UI_Royal_FallbackArena.png", 32, 64, new Color(0.12f, 0.06f, 0.24f), new Color(0.04f, 0.04f, 0.12f));
        }

        private static string GetModeTitle(BattleMode mode)
        {
            switch (mode)
            {
                case BattleMode.PlayerVsPlayer: return "PLAYER VS PLAYER";
                case BattleMode.RandomMatch: return "RANDOM MATCH";
                case BattleMode.AIBattle: return "AI BATTLE";
                default: return "CLASHURA ARENA";
            }
        }

        private static void RegisterScenesInBuildSettings()
        {
            var existingScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            string[] targetPaths =
            {
                $"{BattleScenesDir}/PvP_BattleScene.unity",
                $"{BattleScenesDir}/RandomMatch_BattleScene.unity",
                $"{BattleScenesDir}/AI_BattleScene.unity"
            };

            foreach (string path in targetPaths)
            {
                bool found = false;
                foreach (var s in existingScenes)
                {
                    if (s.path == path) { s.enabled = true; found = true; break; }
                }
                if (!found) existingScenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = existingScenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        #endregion
    }
}
#endif
