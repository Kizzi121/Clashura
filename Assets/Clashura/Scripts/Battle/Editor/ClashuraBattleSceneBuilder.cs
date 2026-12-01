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

namespace Clashura.Battle.Editor
{
    /// <summary>
    /// Automated Scene Builder that constructs all THREE complete and separate 2D battle scenes:
    /// 1. PvP_BattleScene.unity (Player vs Player)
    /// 2. RandomMatch_BattleScene.unity (Random Match)
    /// 3. AI_BattleScene.unity (AI Battle)
    /// 
    /// Matches the exact Color Rumble battle design:
    /// - Oceanic cyan / electric blue arena backdrop with horizontal energy lines.
    /// - Top Combat HUD:
    ///     * Centered framed Active Status Effect panel ("Active Status Effect" + "Damage +3 on next hit").
    ///     * Left: Player name, Tempo: 12, HP bar with "HP: 100".
    ///     * Right: Opponent name, Tempo: 12, HP bar with "HP: 100".
    ///     * Mode badge & digital timer.
    /// - Two large original 2D character sprites with procedural electric fist charging & luminous cyan orb ultimate VFX.
    /// - Bottom Combat Deck:
    ///     * Exactly 5 large buttons: ⚔️ ATK, 🛡️ DEF, ✨ SKILL, ⚡ ULTIMATE [RAGE BURST], 🔄 SWAP.
    ///     * Bottom telemetry strip: Turn: 1, Pip: 12, horizontal Timer bar.
    /// </summary>
    public static class ClashuraBattleSceneBuilder
    {
        private const string BattleScenesDir = "Assets/Clashura/Scenes/Battle";

        [MenuItem("Clashura/Battle/Build All 3 Battle Scenes")]
        public static void BuildAllThreeBattleScenes()
        {
            EnsureDirectories();

            BuildScene(BattleMode.PlayerVsPlayer, "PvP_BattleScene.unity");
            BuildScene(BattleMode.RandomMatch, "RandomMatch_BattleScene.unity");
            BuildScene(BattleMode.AIBattle, "AI_BattleScene.unity");

            RegisterScenesInBuildSettings();

            Debug.Log("<color=#00FFFF><b>[Clashura] Successfully built and registered all 3 Color Rumble 2D Battle Scenes!</b></color>");
        }

        private static void EnsureDirectories()
        {
            if (!Directory.Exists(BattleScenesDir))
            {
                Directory.CreateDirectory(BattleScenesDir);
                AssetDatabase.Refresh();
            }
        }

        private static void BuildScene(BattleMode mode, string sceneFileName)
        {
            string scenePath = Path.Combine(BattleScenesDir, sceneFileName).Replace("\\", "/");

            // Create fresh scene
            var newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Setup EventSystem
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<StandaloneInputModule>();

            // 2. Setup 2D Orthographic Camera (Color Rumble Teal/Cyan Background)
            var cameraGo = new GameObject("BattleCamera");
            var cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6.3f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.44f, 0.58f); // Color Rumble vibrant cyan sky
            cameraGo.transform.position = new Vector3(0f, 0.15f, -10f);
            var camController = cameraGo.AddComponent<ClashuraCameraController2D>();

            // 3. Setup Color Rumble 2D Battlefield Arena
            var arenaRoot = new GameObject("Battlefield2D");

            // Electric Cyan Arena Backdrop (extra wide so centering camera on -9.2 or +9.2 across any Android aspect ratio never exposes edges)
            var arenaBackdrop = new GameObject("ArenaGroundBackdrop");
            arenaBackdrop.transform.SetParent(arenaRoot.transform);
            var groundSr = arenaBackdrop.AddComponent<SpriteRenderer>();
            groundSr.sprite = CreateColorRumbleArenaSprite();
            groundSr.sortingOrder = -10;
            arenaBackdrop.transform.localScale = new Vector3(48f, 15f, 1f);
            arenaBackdrop.transform.position = new Vector3(0f, 0.15f, 0f);

            // Subtle glowing cyan floor baseline
            var floorLine = new GameObject("ArenaFloorLine");
            floorLine.transform.SetParent(arenaRoot.transform);
            var lineSr = floorLine.AddComponent<SpriteRenderer>();
            lineSr.sprite = CreateSoftShadowSprite();
            lineSr.color = new Color(0.35f, 0.85f, 0.95f, 0.35f);
            lineSr.sortingOrder = -8;
            floorLine.transform.localScale = new Vector3(40f, 0.08f, 1f);
            floorLine.transform.position = new Vector3(0f, -2.05f, 0f);

            // Player and Opponent Character Entities (Far-Left & Far-Right Positions)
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

            // 4. Setup Canvas and Color Rumble Battle UI
            var canvasGo = new GameObject("BattleCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var battleUI = canvasGo.AddComponent<ClashuraBattleUI2D>();

            // Construct Color Rumble UI Hierarchy
            BuildColorRumbleUIHierarchy(canvasGo, battleUI, mode);

            // 5. Setup Master Battle Engine & Dedicated Server Authority
            var engineGo = new GameObject("ClashuraBattleEngine2D");
            var engine = engineGo.AddComponent<ClashuraBattleEngine2D>();
            var serverAuth = engineGo.AddComponent<ClashuraBattleServerAuthority>();

            // Wire serialized fields via SerializedObject
            var so = new SerializedObject(engine);
            so.FindProperty("battleMode").enumValueIndex = (int)mode;
            so.FindProperty("battleCamera").objectReferenceValue = camController;
            so.FindProperty("battleUI").objectReferenceValue = battleUI;
            so.FindProperty("playerEntity").objectReferenceValue = playerEntity;
            so.FindProperty("opponentEntity").objectReferenceValue = opponentEntity;
            so.FindProperty("serverAuthority").objectReferenceValue = serverAuth;

            // Character Database
            var db = AssetDatabase.LoadAssetAtPath<CharacterDatabaseSO>("Assets/Clashura/Data/Characters/ScriptableObjects/CharacterDatabase.asset");
            if (db != null)
            {
                so.FindProperty("characterDatabase").objectReferenceValue = db;
            }
            so.ApplyModifiedProperties();

            // Attach mode coordinator
            switch (mode)
            {
                case BattleMode.PlayerVsPlayer:
                    engineGo.AddComponent<PvPBattleCoordinator>();
                    break;
                case BattleMode.RandomMatch:
                    engineGo.AddComponent<RandomMatchBattleCoordinator>();
                    break;
                case BattleMode.AIBattle:
                    engineGo.AddComponent<AIBattleCoordinator>();
                    break;
            }

            // Save Scene
            EditorSceneManager.SaveScene(newScene, scenePath);
            Debug.Log($"[Clashura] Created Color Rumble 2D Battle Scene: {scenePath}");
        }

        private static void BuildColorRumbleUIHierarchy(GameObject canvasGo, ClashuraBattleUI2D ui, BattleMode mode)
        {
            var so = new SerializedObject(ui);

            // =========================================================================
            // TOP COMBAT HUD (Color Rumble Asymmetric Layout with Active Status Panel)
            // =========================================================================
            var topPanel = CreateUIPanel(canvasGo.transform, "TopHUDPanel", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 150f));
            var topPanelImg = topPanel.AddComponent<Image>();
            topPanelImg.color = new Color(0.03f, 0.08f, 0.14f, 0.88f);

            // Mode Badge (Very top center)
            var modeBadge = CreateText(topPanel.transform, "ModeBadge", $"[ {GetModeTitle(mode)} ]", 14, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(360f, 22f));
            modeBadge.color = new Color(1f, 0.82f, 0.28f);
            modeBadge.fontStyle = FontStyles.Bold;
            so.FindProperty("modeBadgeText").objectReferenceValue = modeBadge;

            // -------------------------------------------------------------
            // CENTER: Framed Active Status Effect Panel (Color Rumble Style)
            // -------------------------------------------------------------
            var statusPanelGo = CreateUIPanel(topPanel.transform, "ActiveStatusPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(490f, 66f));
            var statusPanelImg = statusPanelGo.AddComponent<Image>();
            statusPanelImg.color = new Color(0.05f, 0.15f, 0.25f, 0.95f);
            
            // Cyan border outline
            var statusOutline = statusPanelGo.AddComponent<Outline>();
            statusOutline.effectColor = new Color(0.35f, 0.88f, 0.98f, 0.95f);
            statusOutline.effectDistance = new Vector2(2f, -2f);

            var statusHeader = CreateText(statusPanelGo.transform, "StatusHeader", "Active Status Effect", 13, TextAlignmentOptions.Center, new Vector2(0f, 0.55f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(-10f, 0f));
            statusHeader.color = new Color(0.42f, 0.86f, 1f);
            statusHeader.fontStyle = FontStyles.Bold;

            var statusMsg = CreateText(statusPanelGo.transform, "StatusText", "Damage +3 on next hit", 16, TextAlignmentOptions.Center, new Vector2(0f, 0f), new Vector2(1f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(-10f, 0f));
            statusMsg.color = Color.white;
            statusMsg.fontStyle = FontStyles.Bold;

            so.FindProperty("activeStatusPanelRoot").objectReferenceValue = statusPanelGo;
            so.FindProperty("activeStatusHeader").objectReferenceValue = statusHeader;
            so.FindProperty("activeStatusText").objectReferenceValue = statusMsg;

            // Legacy banner mirror
            so.FindProperty("statusBannerRoot").objectReferenceValue = statusPanelGo;
            so.FindProperty("battleStatusBannerText").objectReferenceValue = statusMsg;

            // Center Digital Timer (Placed with clear spacing below Active Status panel)
            var timerText = CreateText(topPanel.transform, "TimerText", "01:00", 22, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(180f, 26f));
            timerText.color = new Color(1f, 0.9f, 0.35f);
            timerText.fontStyle = FontStyles.Bold;
            so.FindProperty("timerText").objectReferenceValue = timerText;

            // -------------------------------------------------------------
            // LEFT: Player Combatant Panel (LordGazer style)
            // -------------------------------------------------------------
            var pName = CreateText(topPanel.transform, "PlayerNameText", "LordGazer", 22, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -24f), new Vector2(360f, 30f));
            pName.color = Color.white;
            pName.fontStyle = FontStyles.Bold;
            so.FindProperty("playerNameText").objectReferenceValue = pName;

            var pTempo = CreateText(topPanel.transform, "PlayerTempoText", "Tempo: 12", 15, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -54f), new Vector2(300f, 22f));
            pTempo.color = new Color(0.38f, 0.85f, 1f);
            pTempo.fontStyle = FontStyles.Bold;
            so.FindProperty("playerPointsText").objectReferenceValue = pTempo;

            var pCharName = CreateText(topPanel.transform, "PlayerCharNameText", "Aethelgard (Active)", 14, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(160f, -54f), new Vector2(250f, 22f));
            pCharName.color = new Color(0.85f, 0.95f, 1f, 0.8f);
            so.FindProperty("playerCharNameText").objectReferenceValue = pCharName;

            var pHpSlider = CreateColorRumbleHpSlider(topPanel.transform, "PlayerHpSlider", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 18f), new Vector2(430f, 28f), new Color(0.12f, 0.78f, 0.38f));
            so.FindProperty("playerHpSlider").objectReferenceValue = pHpSlider;

            var pHpText = CreateText(pHpSlider.transform, "PlayerHpText", "HP: 100", 15, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            pHpText.color = Color.white;
            pHpText.fontStyle = FontStyles.Bold;
            so.FindProperty("playerHpText").objectReferenceValue = pHpText;

            // -------------------------------------------------------------
            // RIGHT: Opponent Combatant Panel (AurumHornet style)
            // -------------------------------------------------------------
            var oName = CreateText(topPanel.transform, "OpponentNameText", "AurumHornet", 22, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -24f), new Vector2(360f, 30f));
            oName.color = Color.white;
            oName.fontStyle = FontStyles.Bold;
            so.FindProperty("opponentNameText").objectReferenceValue = oName;

            var oTempo = CreateText(topPanel.transform, "OpponentTempoText", "Tempo: 12", 15, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -54f), new Vector2(300f, 22f));
            oTempo.color = new Color(0.38f, 0.85f, 1f);
            oTempo.fontStyle = FontStyles.Bold;
            so.FindProperty("opponentPointsText").objectReferenceValue = oTempo;

            var oCharName = CreateText(topPanel.transform, "OpponentCharNameText", "Lyra Thorne (Active)", 14, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-160f, -54f), new Vector2(250f, 22f));
            oCharName.color = new Color(1f, 0.85f, 0.85f, 0.8f);
            so.FindProperty("opponentCharNameText").objectReferenceValue = oCharName;

            var oHpSlider = CreateColorRumbleHpSlider(topPanel.transform, "OpponentHpSlider", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 18f), new Vector2(430f, 28f), new Color(0.12f, 0.78f, 0.38f));
            so.FindProperty("opponentHpSlider").objectReferenceValue = oHpSlider;

            var oHpText = CreateText(oHpSlider.transform, "OpponentHpText", "HP: 100", 15, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            oHpText.color = Color.white;
            oHpText.fontStyle = FontStyles.Bold;
            so.FindProperty("opponentHpText").objectReferenceValue = oHpText;

            // =========================================================================
            // RAGE BURST ENERGY METER PANEL (Floating just above action deck)
            // =========================================================================
            var ragePanel = CreateUIPanel(canvasGo.transform, "RageBurstPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 275f), new Vector2(920f, 38f));
            var ragePanelImg = ragePanel.AddComponent<Image>();
            ragePanelImg.color = new Color(0.04f, 0.08f, 0.15f, 0.92f);
            var rageOutline = ragePanel.AddComponent<Outline>();
            rageOutline.effectColor = new Color(1f, 0.65f, 0.15f, 0.7f);
            rageOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var rageSlider = CreateColorRumbleHpSlider(ragePanel.transform, "RageSlider", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-250f, -8f), new Color(1f, 0.62f, 0.12f));
            so.FindProperty("rageBurstSlider").objectReferenceValue = rageSlider;

            var ragePercent = CreateText(rageSlider.transform, "RagePercentText", "0%", 15, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ragePercent.fontStyle = FontStyles.Bold;
            so.FindProperty("rageBurstPercentText").objectReferenceValue = ragePercent;

            var rageStatus = CreateText(ragePanel.transform, "RageStatusText", "HITS: 0/4 | RAGE: 0%", 15, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-15f, 0f), new Vector2(300f, 28f));
            rageStatus.color = new Color(1f, 0.85f, 0.45f);
            rageStatus.fontStyle = FontStyles.Bold;
            so.FindProperty("rageBurstStatusText").objectReferenceValue = rageStatus;

            // =========================================================================
            // BOTTOM COMBAT DECK PANEL (Enlarged 5 Action Buttons + Telemetry)
            // =========================================================================
            var bottomPanel = CreateUIPanel(canvasGo.transform, "BottomCombatDeck", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 15f), new Vector2(1680f, 250f));
            var bottomPanelImg = bottomPanel.AddComponent<Image>();
            bottomPanelImg.color = new Color(0.03f, 0.08f, 0.14f, 0.95f);
            var bottomOutline = bottomPanel.AddComponent<Outline>();
            bottomOutline.effectColor = new Color(0.2f, 0.6f, 0.85f, 0.55f);
            bottomOutline.effectDistance = new Vector2(2f, -2f);

            // Container for 5 Large Buttons (Enlarged for thumb accessibility)
            var buttonsContainer = CreateUIPanel(bottomPanel.transform, "ButtonsRow", new Vector2(0f, 0.22f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, -12f));
            var hlg = buttonsContainer.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            // Button 1: [1] ⚔️ ATK (Aegis Strike)
            var b1 = CreateColorRumbleCombatButton(buttonsContainer.transform, "Btn_Ability1", "[1] ⚔️ ATK\nAegis Strike", new Color(0.12f, 0.45f, 0.78f), out var t1, out var cdO1, out var cdT1);
            so.FindProperty("btnAbility1").objectReferenceValue = b1;
            so.FindProperty("ab1NameText").objectReferenceValue = t1;
            so.FindProperty("ab1CdOverlay").objectReferenceValue = cdO1;
            so.FindProperty("ab1CdText").objectReferenceValue = cdT1;

            // Button 2: [2] 🛡️ DEF (Dawn's Bastion)
            var b2 = CreateColorRumbleCombatButton(buttonsContainer.transform, "Btn_Ability2", "[2] 🛡️ DEF\nDawn's Bastion", new Color(0.12f, 0.58f, 0.54f), out var t2, out var cdO2, out var cdT2);
            so.FindProperty("btnAbility2").objectReferenceValue = b2;
            so.FindProperty("ab2NameText").objectReferenceValue = t2;
            so.FindProperty("ab2CdOverlay").objectReferenceValue = cdO2;
            so.FindProperty("ab2CdText").objectReferenceValue = cdT2;

            // Button 3: [3] ✨ SKILL (Solar Shock)
            var b3 = CreateColorRumbleCombatButton(buttonsContainer.transform, "Btn_Ability3", "[3] ✨ SKILL\nSolar Shock", new Color(0.72f, 0.42f, 0.14f), out var t3, out var cdO3, out var cdT3);
            so.FindProperty("btnAbility3").objectReferenceValue = b3;
            so.FindProperty("ab3NameText").objectReferenceValue = t3;
            so.FindProperty("ab3CdOverlay").objectReferenceValue = cdO3;
            so.FindProperty("ab3CdText").objectReferenceValue = cdT3;

            // Button 4: [4] ⚡ ULTIMATE (RAGE BURST)
            var b4 = CreateColorRumbleUltimateButton(buttonsContainer.transform, "Btn_Ability4_RageBurst", "[4] ⚡ ULTIMATE\nRAGE BURST", new Color(0.78f, 0.14f, 0.22f), out var t4, out var lockO, out var lockT, out var glow, out var cdO4, out var cdT4);
            so.FindProperty("btnAbility4").objectReferenceValue = b4;
            so.FindProperty("ab4NameText").objectReferenceValue = t4;
            so.FindProperty("ab4LockOverlay").objectReferenceValue = lockO;
            so.FindProperty("ab4LockText").objectReferenceValue = lockT;
            so.FindProperty("ab4GlowEffect").objectReferenceValue = glow;
            so.FindProperty("ab4CdOverlay").objectReferenceValue = cdO4;
            so.FindProperty("ab4CdText").objectReferenceValue = cdT4;

            // Button 5: [SPACE] 🔄 SWAP (Rotate Hero)
            var b5 = CreateColorRumbleSwapButton(buttonsContainer.transform, "Btn_Swap", "[SPACE] 🔄 SWAP", out var swapLabel, out var swapPreview);
            so.FindProperty("btnSwap").objectReferenceValue = b5;
            so.FindProperty("swapLabelText").objectReferenceValue = swapLabel;
            so.FindProperty("swapNextHeroText").objectReferenceValue = swapPreview;

            // -------------------------------------------------------------
            // BOTTOM TELEMETRY STRIP (Turn: 1 | Pip: 12 | Timer: [Bar])
            // -------------------------------------------------------------
            var telemetryStrip = CreateUIPanel(bottomPanel.transform, "TelemetryStrip", new Vector2(0f, 0f), new Vector2(1f, 0.22f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(-28f, 0f));

            // Left: Turn: 1
            var turnTmp = CreateText(telemetryStrip.transform, "TurnText", "Turn: 1", 20, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(160f, 30f));
            turnTmp.color = Color.white;
            turnTmp.fontStyle = FontStyles.Bold;
            so.FindProperty("turnText").objectReferenceValue = turnTmp;

            // Center: Pip: 12
            var pipsTmp = CreateText(telemetryStrip.transform, "PipsText", "Pip: 12", 20, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 30f));
            pipsTmp.color = new Color(0.38f, 0.88f, 1f);
            pipsTmp.fontStyle = FontStyles.Bold;
            so.FindProperty("pipsText").objectReferenceValue = pipsTmp;

            // Right: Timer: [Progress Bar]
            var timerLabel = CreateText(telemetryStrip.transform, "TimerBarLabel", "Timer:", 17, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-420f, 0f), new Vector2(100f, 28f));
            timerLabel.color = new Color(0.85f, 0.9f, 0.95f);
            timerLabel.fontStyle = FontStyles.Bold;

            var timerSlider = CreateColorRumbleHpSlider(telemetryStrip.transform, "TimerBarSlider", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(390f, 24f), new Color(0.2f, 0.85f, 0.95f));
            so.FindProperty("timerBarSlider").objectReferenceValue = timerSlider;

            // =========================================================================
            // MATCH RESULT MODAL
            // =========================================================================
            var resultModal = CreateResultModal(canvasGo.transform, out var resTitle, out var resSub, out var resCont, out var resRem);
            so.FindProperty("resultModalRoot").objectReferenceValue = resultModal;
            so.FindProperty("resultTitleText").objectReferenceValue = resTitle;
            so.FindProperty("resultSubtitleText").objectReferenceValue = resSub;
            so.FindProperty("resultContinueButton").objectReferenceValue = resCont;
            so.FindProperty("resultRematchButton").objectReferenceValue = resRem;

            so.ApplyModifiedProperties();
        }

        private static string GetModeTitle(BattleMode mode)
        {
            switch (mode)
            {
                case BattleMode.PlayerVsPlayer: return "PLAYER VS PLAYER";
                case BattleMode.RandomMatch: return "RANDOM MATCH";
                case BattleMode.AIBattle: return "AI BATTLE";
                default: return "2D BATTLE";
            }
        }

        private static GameObject CreateUIPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float fontSize, TextAlignmentOptions alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            return tmp;
        }

        private static Slider CreateColorRumbleHpSlider(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color fillColor)
        {
            var sliderGo = new GameObject(name);
            sliderGo.transform.SetParent(parent, false);
            var rt = sliderGo.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            var slider = sliderGo.AddComponent<Slider>();

            // Background
            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.sizeDelta = Vector2.zero;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.08f, 0.12f, 0.18f, 0.95f);

            var outline = bgGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.25f, 0.65f, 0.85f, 0.5f);
            outline.effectDistance = new Vector2(1f, -1f);

            // Fill Area
            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = fillArea.AddComponent<RectTransform>();
            fillAreaRt.anchorMin = Vector2.zero;
            fillAreaRt.anchorMax = Vector2.one;
            fillAreaRt.sizeDelta = Vector2.zero;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(fillArea.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.sizeDelta = Vector2.zero;
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.color = fillColor;

            slider.fillRect = fillRt;
            slider.targetGraphic = fillImg;
            slider.value = 1f;

            return slider;
        }

        private static Button CreateColorRumbleCombatButton(Transform parent, string name, string label, Color baseColor, out TextMeshProUGUI titleText, out Image cdOverlay, out TextMeshProUGUI cdText)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.color = baseColor;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.4f, 0.85f, 1f, 0.65f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = baseColor * 1.25f;
            colors.pressedColor = baseColor * 0.8f;
            btn.colors = colors;

            titleText = CreateText(go.transform, "Title", label, 23, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, -10f));
            titleText.fontStyle = FontStyles.Bold;

            // Cooldown overlay
            var cdGo = new GameObject("CooldownOverlay");
            cdGo.transform.SetParent(go.transform, false);
            var cdRt = cdGo.AddComponent<RectTransform>();
            cdRt.anchorMin = Vector2.zero;
            cdRt.anchorMax = Vector2.one;
            cdRt.sizeDelta = Vector2.zero;
            cdOverlay = cdGo.AddComponent<Image>();
            cdOverlay.color = new Color(0f, 0f, 0f, 0.75f);
            cdOverlay.type = Image.Type.Filled;
            cdOverlay.fillMethod = Image.FillMethod.Radial360;
            cdOverlay.gameObject.SetActive(false);

            cdText = CreateText(cdGo.transform, "CooldownText", "3.0s", 28, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            cdText.color = Color.yellow;
            cdText.fontStyle = FontStyles.Bold;
            cdText.gameObject.SetActive(false);

            return btn;
        }

        private static Button CreateColorRumbleUltimateButton(Transform parent, string name, string label, Color baseColor, out TextMeshProUGUI titleText, out GameObject lockOverlay, out TextMeshProUGUI lockText, out GameObject glowEffect, out Image cdOverlay, out TextMeshProUGUI cdText)
        {
            var btn = CreateColorRumbleCombatButton(parent, name, label, baseColor, out titleText, out cdOverlay, out cdText);

            // Radiant Golden/Cyan Glow Border
            glowEffect = new GameObject("GlowBorder");
            glowEffect.transform.SetParent(btn.transform, false);
            var glowRt = glowEffect.AddComponent<RectTransform>();
            glowRt.anchorMin = Vector2.zero;
            glowRt.anchorMax = Vector2.one;
            glowRt.sizeDelta = new Vector2(10f, 10f);
            var glowImg = glowEffect.AddComponent<Image>();
            glowImg.color = new Color(0.2f, 0.9f, 1f, 0.75f);
            glowEffect.transform.SetAsFirstSibling();
            glowEffect.SetActive(false);

            // Lock Overlay
            lockOverlay = new GameObject("LockOverlay");
            lockOverlay.transform.SetParent(btn.transform, false);
            var lockRt = lockOverlay.AddComponent<RectTransform>();
            lockRt.anchorMin = Vector2.zero;
            lockRt.anchorMax = Vector2.one;
            lockRt.sizeDelta = Vector2.zero;
            var lockImg = lockOverlay.AddComponent<Image>();
            lockImg.color = new Color(0.05f, 0.07f, 0.12f, 0.98f);

            lockText = CreateText(lockOverlay.transform, "LockText", "🔒 LOCKED\n(4 HITS & 100% RAGE)", 16, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -10f));
            lockText.color = new Color(1f, 0.5f, 0.5f);
            lockText.fontStyle = FontStyles.Bold;

            return btn;
        }

        private static Button CreateColorRumbleSwapButton(Transform parent, string name, string label, out TextMeshProUGUI swapLabel, out TextMeshProUGUI swapPreview)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.color = new Color(0.48f, 0.22f, 0.72f); // Deep amethyst

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.75f, 0.45f, 1f, 0.65f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = go.AddComponent<Button>();

            swapLabel = CreateText(go.transform, "SwapTitle", label, 23, TextAlignmentOptions.Center, new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(-8f, 0f));
            swapLabel.fontStyle = FontStyles.Bold;
            swapLabel.color = Color.white;

            swapPreview = CreateText(go.transform, "SwapPreview", "NEXT: Valkira", 16, TextAlignmentOptions.Center, new Vector2(0f, 0f), new Vector2(1f, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(-8f, 0f));
            swapPreview.color = new Color(0.9f, 0.8f, 1f);

            return btn;
        }

        private static GameObject CreateResultModal(Transform parent, out TextMeshProUGUI title, out TextMeshProUGUI subtitle, out Button continueBtn, out Button rematchBtn)
        {
            var modalRoot = CreateUIPanel(parent, "MatchResultModal", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var backdrop = modalRoot.AddComponent<Image>();
            backdrop.color = new Color(0f, 0f, 0f, 0.85f);

            var dialogBox = CreateUIPanel(modalRoot.transform, "DialogBox", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 380f));
            var boxImg = dialogBox.AddComponent<Image>();
            boxImg.color = new Color(0.06f, 0.12f, 0.20f, 0.98f);
            var boxOutline = dialogBox.AddComponent<Outline>();
            boxOutline.effectColor = new Color(0.35f, 0.85f, 1f, 0.8f);
            boxOutline.effectDistance = new Vector2(2f, -2f);

            title = CreateText(dialogBox.transform, "ResultTitle", "VICTORY!", 44, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(500f, 60f));
            title.fontStyle = FontStyles.Bold;

            subtitle = CreateText(dialogBox.transform, "ResultSubtitle", "All enemy combatants defeated!", 18, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(500f, 70f));
            subtitle.color = new Color(0.85f, 0.9f, 0.95f);

            // Rematch Button
            var remGo = new GameObject("Btn_Rematch");
            remGo.transform.SetParent(dialogBox.transform, false);
            var remRt = remGo.AddComponent<RectTransform>();
            remRt.anchoredPosition = new Vector2(-120f, -120f);
            remRt.sizeDelta = new Vector2(200f, 55f);
            var remImg = remGo.AddComponent<Image>();
            remImg.color = new Color(0.18f, 0.55f, 0.85f);
            rematchBtn = remGo.AddComponent<Button>();
            var remText = CreateText(remGo.transform, "Text", "REMATCH", 18, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            remText.fontStyle = FontStyles.Bold;

            // Continue Button
            var contGo = new GameObject("Btn_Continue");
            contGo.transform.SetParent(dialogBox.transform, false);
            var contRt = contGo.AddComponent<RectTransform>();
            contRt.anchoredPosition = new Vector2(120f, -120f);
            contRt.sizeDelta = new Vector2(200f, 55f);
            var contImg = contGo.AddComponent<Image>();
            contImg.color = new Color(0.85f, 0.65f, 0.15f);
            continueBtn = contGo.AddComponent<Button>();
            var contText = CreateText(contGo.transform, "Text", "MAIN MENU", 18, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            contText.fontStyle = FontStyles.Bold;

            modalRoot.SetActive(false);
            return modalRoot;
        }

        /// <summary>
        /// Generates the oceanic cyan / teal gradient arena backdrop texture matching Color Rumble.
        /// </summary>
        private static Sprite CreateColorRumbleArenaSprite()
        {
            int w = 512, h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color topCyan = new Color(0.08f, 0.32f, 0.48f, 1f);
            Color midTeal = new Color(0.14f, 0.52f, 0.62f, 1f);
            Color botDeep = new Color(0.07f, 0.28f, 0.40f, 1f);

            for (int y = 0; y < h; y++)
            {
                float t = (float)y / h;
                Color baseCol = t > 0.5f ? Color.Lerp(midTeal, topCyan, (t - 0.5f) * 2f) : Color.Lerp(botDeep, midTeal, t * 2f);

                // Horizontal energy scanlines
                float scan = Mathf.Sin(y * 0.35f) * 0.04f;
                baseCol = new Color(
                    Mathf.Clamp01(baseCol.r + scan),
                    Mathf.Clamp01(baseCol.g + scan * 1.2f),
                    Mathf.Clamp01(baseCol.b + scan * 1.5f),
                    1f
                );

                for (int x = 0; x < w; x++)
                {
                    // Subtle central glow
                    float distX = Mathf.Abs((float)x / w - 0.5f) * 2f;
                    float glow = (1f - distX) * 0.05f;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(baseCol.r + glow),
                        Mathf.Clamp01(baseCol.g + glow * 1.2f),
                        Mathf.Clamp01(baseCol.b + glow * 1.4f),
                        1f
                    ));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSoftShadowSprite()
        {
            int w = 32, h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    tex.SetPixel(x, y, Color.white);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        public static void RegisterScenesInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            string[] targetScenes = new string[]
            {
                "Assets/Clashura/Scenes/MainMenu/MainMenu.unity",
                "Assets/Clashura/Scenes/CharacterSelection/CharacterSelection.unity",
                "Assets/Clashura/Scenes/BetterWithAI/AICareerMenu.unity",
                "Assets/Clashura/Scenes/Multiplayer/PvP_Matchmaking.unity",
                "Assets/Clashura/Scenes/Battle/PvP_BattleScene.unity",
                "Assets/Clashura/Scenes/Battle/RandomMatch_BattleScene.unity",
                "Assets/Clashura/Scenes/Battle/AI_BattleScene.unity"
            };

            foreach (var s in targetScenes)
            {
                bool exists = false;
                for (int i = 0; i < scenes.Count; i++)
                {
                    if (scenes[i].path.Equals(s, System.StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        scenes[i].enabled = true;
                        break;
                    }
                }
                if (!exists)
                {
                    scenes.Add(new EditorBuildSettingsScene(s, true));
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
