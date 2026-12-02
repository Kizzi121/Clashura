using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Clashura.Characters.Data;
using Clashura.Characters.Managers;
using Clashura.Multiplayer;

namespace Clashura.Battle
{
    /// <summary>
    /// Authoritative Turn-Based Battle State Machine:
    /// INTRO -> CAMERA_FOCUS -> ABILITY_SELECTION / WAITING_FOR_OPPONENT -> ABILITIES_LOCKED ->
    /// PLAYER_ABILITY_EXECUTION / OPPONENT_ABILITY_EXECUTION (in server-decided order, with shared overview between attacks) ->
    /// ACTIONS_COMPLETED (Turn Completed) -> Repeats for Turn N+1 until Battle Ended!
    /// </summary>
    public enum BattleTurnState
    {
        INTRO,
        CAMERA_FOCUS,
        ABILITY_SELECTION,
        WAITING_FOR_OPPONENT,
        ABILITIES_LOCKED,
        PLAYER_ABILITY_EXECUTION,
        OPPONENT_ABILITY_EXECUTION,
        ACTIONS_COMPLETED,
        BATTLE_ENDED
    }

    /// <summary>
    /// Master 2D Clashura Turn-Based Battle Engine powering all three game modes:
    /// 1. Player vs Player
    /// 2. Random Match
    /// 3. AI Battle
    ///
    /// Complete System Features:
    /// - Larger original uncropped 2D character sprites (5.2 world units) with Android-responsive camera framing.
    /// - Far-left (-9.2) and far-right (+9.2) positions during zoomed-out overview with floating nameplates.
    /// - EXACT screen centering during camera zoom for BOTH left-side and right-side characters via DOTween.
    /// - Dedicated server-authoritative ability selection, validation, 60s timer, and first-attacker decision
    ///   (ClashuraBattleServerAuthority) with unique Turn IDs and Execution IDs.
    /// - Premium animated top notifications below the Top HUD (never overlapping timer/names/HP/EN bars).
    /// - Complete melee runs and visible flying fireball/energy projectile journeys with live camera tracking.
    /// - Strict sequential turn flow: Timer stops on lock -> Zoom out -> First Attacker -> Zoom out ->
    ///   Second Attacker -> Zoom out -> Turn Completed -> Next 60s Turn -> Repeats until battle ends.
    /// </summary>
    public class ClashuraBattleEngine2D : MonoBehaviour
    {
        [Header("Mode Configuration")]
        [SerializeField] private BattleMode battleMode = BattleMode.AIBattle;
        public BattleMode Mode => battleMode;

        [Header("Databases")]
        [SerializeField] private CharacterDatabaseSO characterDatabase;

        [Header("Scene References")]
        [SerializeField] private ClashuraCameraController2D battleCamera;
        [SerializeField] private ClashuraBattleUI2D battleUI;
        [SerializeField] private BattleCharacterEntity2D playerEntity;
        [SerializeField] private BattleCharacterEntity2D opponentEntity;
        [SerializeField] private ClashuraBattleServerAuthority serverAuthority;

        [Header("Spawn Positions (Far-Left & Far-Right Overview Positions)")]
        [SerializeField] private Vector3 playerSpawnPos = new Vector3(-9.2f, 0.55f, 0f);
        [SerializeField] private Vector3 opponentSpawnPos = new Vector3(9.2f, 0.55f, 0f);

        [Header("Player Orientation")]
        [SerializeField] private bool isLocalPlayerOnLeft = true;

        [Header("State Machine")]
        [SerializeField] private BattleTurnState currentTurnState = BattleTurnState.INTRO;
        public BattleTurnState CurrentTurnState => currentTurnState;
        public ClashuraBattleServerAuthority ServerAuthority => serverAuthority;

        // Team Sequence State (3 characters each)
        private List<BattleCombatantState> _playerTeam = new List<BattleCombatantState>();
        private List<BattleCombatantState> _opponentTeam = new List<BattleCombatantState>();

        // Active index pointers
        private int _playerActiveIndex = 0;
        private int _opponentActiveIndex = 0;

        // RAGE BURST state
        private int _playerSuccessfulHits = 0;
        private float _playerRageEnergy = 0f;
        private int _opponentSuccessfulHits = 0;
        private float _opponentRageEnergy = 0f;

        // Points & Energy State (500 Max EN; starts at 250; normal turn gain = +125, reduced to e.g. 25 under EnergyReduction)
        private int _playerPoints = 1450;
        private int _opponentPoints = 1390;
        private int _playerEnergy = 250;
        private int _opponentEnergy = 250;
        private int _currentTurn = 1;
        private int _playerPips = 12;

        // Turn runtime flags
        private bool _isSwappingPlayer = false;
        private bool _isExecutingTurn = false;
        private Coroutine _aiDecisionCoroutine;

        // Names
        private string _playerDisplayName = "PLAYER 1";
        private string _opponentDisplayName = "NOVA AI";

        public BattleCombatantState ActivePlayerCombatant => (_playerTeam != null && _playerTeam.Count > _playerActiveIndex) ? _playerTeam[_playerActiveIndex] : null;
        public BattleCombatantState ActiveOpponentCombatant => (_opponentTeam != null && _opponentTeam.Count > _opponentActiveIndex) ? _opponentTeam[_opponentActiveIndex] : null;
        public BattleCharacterEntity2D LocalPlayerEntity => isLocalPlayerOnLeft ? playerEntity : opponentEntity;

        private void Awake()
        {
            if (serverAuthority == null)
            {
                serverAuthority = GetComponent<ClashuraBattleServerAuthority>();
                if (serverAuthority == null)
                {
                    serverAuthority = gameObject.AddComponent<ClashuraBattleServerAuthority>();
                }
            }
        }

        private void Start()
        {
            InitializeDatabases();
            SetupTeamsForMode();
            HookUIButtons();
            HookServerAuthorityEvents();
            StartBattleFlow();
        }

        private void OnDestroy()
        {
            UnhookServerAuthorityEvents();
        }

        private void Update()
        {
            // Keyboard Shortcuts for testing:
            // [1], [2], [3], [4] -> Player 1 Abilities; [SPACE] -> SWAP; [C] -> Toggle Camera
            // [7], [8], [9], [0] -> Player 2 / Rival Abilities (in PvP)
            HandleKeyboardInput();
        }

        private void HandleKeyboardInput()
        {
            if (currentTurnState == BattleTurnState.ABILITY_SELECTION || currentTurnState == BattleTurnState.WAITING_FOR_OPPONENT)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) OnPlayerAbilityButtonClicked(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) OnPlayerAbilityButtonClicked(1);
                if (Input.GetKeyDown(KeyCode.Alpha3)) OnPlayerAbilityButtonClicked(2);
                if (Input.GetKeyDown(KeyCode.Alpha4)) OnPlayerAbilityButtonClicked(3);
                if (Input.GetKeyDown(KeyCode.Space)) OnPlayerSwapButtonClicked();
                if (Input.GetKeyDown(KeyCode.D)) OnPlayerDefenceButtonClicked();

                // Player 2 / Rival keyboard selection (PvP local dual testing)
                if (Input.GetKeyDown(KeyCode.Alpha7)) OnOpponentAbilitySelected(0);
                if (Input.GetKeyDown(KeyCode.Alpha8)) OnOpponentAbilitySelected(1);
                if (Input.GetKeyDown(KeyCode.Alpha9)) OnOpponentAbilitySelected(2);
                if (Input.GetKeyDown(KeyCode.Alpha0)) OnOpponentAbilitySelected(3);
                if (Input.GetKeyDown(KeyCode.Minus)) OnOpponentSwapSelected();
                if (Input.GetKeyDown(KeyCode.Equals)) OnOpponentDefenceSelected();
            }

            if (Input.GetKeyDown(KeyCode.C) && battleCamera != null)
            {
                if (battleCamera.IsOverviewMode)
                {
                    battleCamera.FocusOnCharacter(LocalPlayerEntity);
                }
                else
                {
                    battleCamera.ShowDuelOverview();
                }
            }
        }

        #region Initialization & Server Wiring

        private void InitializeDatabases()
        {
            if (characterDatabase == null)
            {
                characterDatabase = Resources.Load<CharacterDatabaseSO>("CharacterDatabase");
            }
        }

        private void HookServerAuthorityEvents()
        {
            if (serverAuthority == null) return;
            serverAuthority.OnTurnSelectionStarted += HandleServerTurnSelectionStarted;
            serverAuthority.OnSelectionTimerTick += HandleServerTimerTick;
            serverAuthority.OnPlayerSelectionConfirmed += HandleServerPlayerSelectionConfirmed;
            serverAuthority.OnBothSelectionsLocked += HandleServerBothSelectionsLocked;
            serverAuthority.OnSelectionRejected += HandleServerSelectionRejected;
        }

        private void UnhookServerAuthorityEvents()
        {
            if (serverAuthority == null) return;
            serverAuthority.OnTurnSelectionStarted -= HandleServerTurnSelectionStarted;
            serverAuthority.OnSelectionTimerTick -= HandleServerTimerTick;
            serverAuthority.OnPlayerSelectionConfirmed -= HandleServerPlayerSelectionConfirmed;
            serverAuthority.OnBothSelectionsLocked -= HandleServerBothSelectionsLocked;
            serverAuthority.OnSelectionRejected -= HandleServerSelectionRejected;
        }

        private void SetupTeamsForMode()
        {
            _playerTeam.Clear();
            _opponentTeam.Clear();

            // Load Player's 3 selected characters from TeamSelectionManager / PlayerPrefs in exact saved order
            List<string> selectedIds = TeamSelectionManager.GetSelectedTeam();
            if (selectedIds == null || selectedIds.Count == 0)
            {
                selectedIds = new List<string> { "clashura_char_01", "clashura_char_16", "clashura_char_18" };
            }

            foreach (var id in selectedIds)
            {
                var data = GetCharacterDataById(id);
                if (data != null)
                {
                    _playerTeam.Add(new BattleCombatantState(data));
                }
            }
            EnsureTeamHas3Heroes(_playerTeam, "clashura_char_01");

            // Setup Opponent based on Mode
            switch (battleMode)
            {
                case BattleMode.PlayerVsPlayer:
                    _playerDisplayName = "PLAYER 1";
                    _opponentDisplayName = "PLAYER 2";
                    _playerPoints = 1450;
                    _opponentPoints = 1420;
                    SetupPvPOpponentTeam();
                    break;
                case BattleMode.RandomMatch:
                    _playerDisplayName = "PLAYER 1";
                    _opponentDisplayName = "PLAYER 2";
                    _playerPoints = 1450;
                    _opponentPoints = 1435;
                    SetupRandomMatchOpponentTeam();
                    break;
                case BattleMode.AIBattle:
                    _playerDisplayName = "PLAYER 1";
                    _opponentDisplayName = "NOVA AI";
                    _playerPoints = 1450;
                    _opponentPoints = 1390;
                    SetupAIOpponentTeam();
                    break;
            }

            _playerActiveIndex = 0;
            _opponentActiveIndex = 0;
            _currentTurn = 1;

            if (battleUI != null)
            {
                battleUI.SetModeBadge(GetModeBadgeTitle());
            }
        }

        private string GetModeBadgeTitle()
        {
            switch (battleMode)
            {
                case BattleMode.PlayerVsPlayer: return "PLAYER VS PLAYER";
                case BattleMode.RandomMatch: return "RANDOM MATCH (SBMM)";
                case BattleMode.AIBattle: return "AI BATTLE (CHALLENGE)";
                default: return "2D BATTLE ARENA";
            }
        }

        private void SetupPvPOpponentTeam()
        {
            List<string> rivalIds = new List<string> { "clashura_char_08", "clashura_char_10", "clashura_char_06" };
            foreach (var id in rivalIds)
            {
                var data = GetCharacterDataById(id);
                if (data != null) _opponentTeam.Add(new BattleCombatantState(data));
            }
            EnsureTeamHas3Heroes(_opponentTeam, "clashura_char_08");
        }

        private void SetupRandomMatchOpponentTeam()
        {
            List<string> randomIds = new List<string> { "clashura_char_08", "clashura_char_16", "clashura_char_06" };
            foreach (var id in randomIds)
            {
                var data = GetCharacterDataById(id);
                if (data != null) _opponentTeam.Add(new BattleCombatantState(data));
            }
            EnsureTeamHas3Heroes(_opponentTeam, "clashura_char_08");
        }

        private void SetupAIOpponentTeam()
        {
            List<string> aiIds = new List<string> { "clashura_char_08", "clashura_char_10", "clashura_char_06" };
            foreach (var id in aiIds)
            {
                var data = GetCharacterDataById(id);
                if (data != null) _opponentTeam.Add(new BattleCombatantState(data));
            }
            EnsureTeamHas3Heroes(_opponentTeam, "clashura_char_08");
        }

        private void EnsureTeamHas3Heroes(List<BattleCombatantState> team, string fallbackId)
        {
            while (team.Count < 3)
            {
                var data = GetCharacterDataById(fallbackId);
                if (data == null && characterDatabase != null && characterDatabase.Characters.Count > 0)
                {
                    data = characterDatabase.Characters[0];
                }
                team.Add(new BattleCombatantState(data));
            }
        }

        private CharacterDataSO GetCharacterDataById(string id)
        {
            if (characterDatabase != null)
            {
                var found = characterDatabase.GetCharacterById(id);
                if (found != null) return found;

                foreach (var c in characterDatabase.Characters)
                {
                    if (c != null && (c.CharacterId == id || c.CharacterName == id)) return c;
                }
            }
            return null;
        }

        private void HookUIButtons()
        {
            if (battleUI == null) return;

            if (battleUI.BtnAbility1 != null) battleUI.BtnAbility1.onClick.AddListener(() => OnPlayerAbilityButtonClicked(0));
            if (battleUI.BtnAbility2 != null) battleUI.BtnAbility2.onClick.AddListener(() => OnPlayerAbilityButtonClicked(1));
            if (battleUI.BtnAbility3 != null) battleUI.BtnAbility3.onClick.AddListener(() => OnPlayerAbilityButtonClicked(2));
            if (battleUI.BtnAbility4 != null) battleUI.BtnAbility4.onClick.AddListener(() => OnPlayerAbilityButtonClicked(3));
            if (battleUI.BtnSwap != null) battleUI.BtnSwap.onClick.AddListener(ExecutePlayerSwap);
            if (battleUI.BtnDefence != null) battleUI.BtnDefence.onClick.AddListener(OnPlayerDefenceButtonClicked);
        }

        #endregion

        #region Battle Flow & Complete Multi-Turn Loop

        private void StartBattleFlow()
        {
            serverAuthority.InitializeBattleSession(battleMode);
            StartCoroutine(BattleIntroRoutine());
        }

        private IEnumerator BattleIntroRoutine()
        {
            // ==========================================
            // STATE 1: INTRO — Both Characters at Far-Left & Far-Right with Nameplates
            // ==========================================
            currentTurnState = BattleTurnState.INTRO;
            Debug.Log("[ClashuraBattle] ENTER STATE 1: INTRO");

            if (PhotonFusionManager.Instance != null && PhotonFusionManager.Instance.IsConnected)
            {
                isLocalPlayerOnLeft = PhotonFusionManager.Instance.IsHost;
            }

            // Spawn both active heroes (Index 0) at far-left and far-right battlefield positions
            SpawnActiveHero(playerEntity, ActivePlayerCombatant, true, playerSpawnPos, true);
            SpawnActiveHero(opponentEntity, ActiveOpponentCombatant, false, opponentSpawnPos, true);

            SetupBothNameplates();

            // Start zoomed out showing both far-left and far-right heroes cleanly
            if (battleCamera != null)
            {
                battleCamera.ShowIntroductionOverview();
            }

            if (battleUI != null)
            {
                battleUI.SetStatusMessage("BATTLE ARENA READY", new Color(0.4f, 0.85f, 1f));
                battleUI.SetButtonsInteractable(false, false);
                battleUI.UpdateTimer(60f);
            }
            RefreshUI();

            float introWait = battleCamera != null ? battleCamera.IntroDuration : 1.8f;
            yield return new WaitForSeconds(introWait);

            // ==========================================
            // STATE 2: CAMERA_FOCUS — Smoothly Zoom & EXACTLY CENTER Local Player
            // ==========================================
            yield return StartCoroutine(FocusLocalPlayerAndStartTurnRoutine());
        }

        private IEnumerator FocusLocalPlayerAndStartTurnRoutine()
        {
            if (currentTurnState == BattleTurnState.BATTLE_ENDED) yield break;

            currentTurnState = BattleTurnState.CAMERA_FOCUS;
            Debug.Log($"[ClashuraBattle] TURN {_currentTurn}: Focusing and EXACTLY CENTERING local player...");

            if (battleUI != null)
            {
                battleUI.SetStatusMessage($"TURN {_currentTurn} — PREPARE FOR BATTLE", new Color(0.4f, 0.85f, 1f));
                battleUI.SetButtonsInteractable(false, false);
            }

            // Transition smoothly from ENTRY pose into permanent aggressive GAMEPLAY_IDLE fighting stance as camera zooms in!
            if (playerEntity != null) playerEntity.TransitionToGameplayStance();
            if (opponentEntity != null) opponentEntity.TransitionToGameplayStance();

            bool cameraDone = false;
            if (battleCamera != null)
            {
                // Dynamically computes camera target from actual character position so character is EXACTLY CENTERED
                battleCamera.FocusOnCharacter(LocalPlayerEntity, () => cameraDone = true, 0.95f);
            }
            else
            {
                cameraDone = true;
            }

            float timeout = 1.25f;
            while (!cameraDone && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            // Ask authoritative server to open the 60-second selection phase for this turn
            serverAuthority.BeginNewTurn(_currentTurn, ActivePlayerCombatant, ActiveOpponentCombatant);
        }

        #endregion

        #region Server Authority Event Handlers

        private void HandleServerTurnSelectionStarted(int turnId, float durationSeconds)
        {
            if (currentTurnState == BattleTurnState.BATTLE_ENDED) return;

            currentTurnState = BattleTurnState.ABILITY_SELECTION;
            Debug.Log($"[ClashuraBattle] TURN {turnId}: ENTER ABILITY_SELECTION ({durationSeconds:0}s)");

            int localSlot = isLocalPlayerOnLeft ? 1 : 2;
            bool localHasReserve = HasAliveReserve(isLocalPlayerOnLeft ? _playerTeam : _opponentTeam, isLocalPlayerOnLeft ? _playerActiveIndex : _opponentActiveIndex);
            bool localSwapLocked = serverAuthority.IsSwapLocked(localSlot, out _);
            bool localDefAlreadyActive = serverAuthority.IsDefenceActive(localSlot);

            if (battleUI != null)
            {
                battleUI.ClearAbilityHighlights();
                battleUI.UpdateTimer(durationSeconds);
                battleUI.SetButtonsInteractable(true, allowSwap: localHasReserve && !localSwapLocked, allowDefence: !localDefAlreadyActive);
                battleUI.SetStatusMessage("Choose Ability, SWAP, or DEFENCE", Color.white);
            }
            RefreshUI();

            // In AI Battle or Random Match, trigger AI opponent decision routine through the exact same server submission pipeline
            if (battleMode == BattleMode.AIBattle || battleMode == BattleMode.RandomMatch)
            {
                if (_aiDecisionCoroutine != null) StopCoroutine(_aiDecisionCoroutine);
                _aiDecisionCoroutine = StartCoroutine(OpponentAIDecisionRoutine(turnId));
            }
        }

        private void HandleServerTimerTick(float remainingSeconds)
        {
            if (battleUI != null)
            {
                battleUI.UpdateTimer(remainingSeconds);
            }
        }

        private void HandleServerPlayerSelectionConfirmed(int turnId, int playerSlot, TurnActionType actionType)
        {
            if (turnId != _currentTurn) return;

            string actorName = playerSlot == 1 ? _playerDisplayName : _opponentDisplayName;
            BattleNotificationTheme theme = playerSlot == 1 ? BattleNotificationTheme.Player1 : BattleNotificationTheme.Player2;

            string notifMsg = actionType == TurnActionType.Swap
                ? $"{actorName} SELECTED SWAP!"
                : actionType == TurnActionType.Defence
                    ? $"{actorName} ACTIVATED DEFENCE!"
                    : $"{actorName} HAS SELECTED AN ABILITY!";

            // Attractive animated notification when a player submits their action
            if (battleUI != null)
            {
                battleUI.ShowBattleNotification(notifMsg, theme, 1.45f);
            }

            int localSlot = isLocalPlayerOnLeft ? 1 : 2;
            bool localSelected = (localSlot == 1) ? serverAuthority.HasPlayer1Selected : serverAuthority.HasPlayer2Selected;
            bool remoteSelected = (localSlot == 1) ? serverAuthority.HasPlayer2Selected : serverAuthority.HasPlayer1Selected;

            if (localSelected && !remoteSelected)
            {
                currentTurnState = BattleTurnState.WAITING_FOR_OPPONENT;
                if (battleUI != null)
                {
                    battleUI.SetStatusMessage("Waiting For Opponent", new Color(1f, 0.85f, 0.4f));
                    battleUI.SetButtonsInteractable(false, allowSwap: false);
                }
            }
            else if (!localSelected && remoteSelected)
            {
                if (battleUI != null)
                {
                    battleUI.SetStatusMessage($"{actorName} has selected. Choose your action!", new Color(0.4f, 0.9f, 1f));
                }
            }
        }

        private void HandleServerSelectionRejected(string reason)
        {
            Debug.Log($"[ClashuraBattle] Selection rejected by server: {reason}");
            if (battleUI != null)
            {
                battleUI.ShowBattleNotification(reason, BattleNotificationTheme.Warning, 1.2f);
            }
        }

        private void HandleServerBothSelectionsLocked(TurnExecutionPlan plan)
        {
            if (_isExecutingTurn || currentTurnState == BattleTurnState.BATTLE_ENDED) return;
            if (_aiDecisionCoroutine != null)
            {
                StopCoroutine(_aiDecisionCoroutine);
                _aiDecisionCoroutine = null;
            }

            currentTurnState = BattleTurnState.ABILITIES_LOCKED;
            if (battleUI != null)
            {
                battleUI.SetButtonsInteractable(false, allowSwap: false);
                battleUI.SetStatusMessage("BOTH PLAYERS HAVE SELECTED!", new Color(0.3f, 1f, 0.55f));
                battleUI.ShowBattleNotification("BOTH PLAYERS HAVE SELECTED!", BattleNotificationTheme.BothSelected, 1.5f);
            }

            StartCoroutine(ExecuteAuthoritativeTurnRoutine(plan));
        }

        #endregion

        #region Player & AI Ability Submissions

        /// <summary>
        /// Local player clicks one of the 4 ability buttons.
        /// Submits to the authoritative server — NEVER executes locally without server confirmation!
        /// </summary>
        public void OnPlayerAbilityButtonClicked(int abilityIndex)
        {
            int slot = isLocalPlayerOnLeft ? 1 : 2;
            var combatant = isLocalPlayerOnLeft ? ActivePlayerCombatant : ActiveOpponentCombatant;
            int hits = isLocalPlayerOnLeft ? _playerSuccessfulHits : _opponentSuccessfulHits;
            float rage = isLocalPlayerOnLeft ? _playerRageEnergy : _opponentRageEnergy;
            int energy = isLocalPlayerOnLeft ? _playerEnergy : _opponentEnergy;

            bool accepted = serverAuthority.SubmitAbilitySelection(slot, abilityIndex, combatant, hits, rage, energy);
            if (accepted && battleUI != null)
            {
                battleUI.SetSelectedAbilityHighlight(abilityIndex);
            }
        }

        /// <summary>
        /// Local player clicks SWAP.
        /// CRITICAL RULE: Does NOT swap immediately! Submits SWAP as the player's action for the turn
        /// to ClashuraBattleServerAuthority so all SWAP actions execute sequentially BEFORE offensive abilities.
        /// </summary>
        public void OnPlayerSwapButtonClicked()
        {
            int slot = isLocalPlayerOnLeft ? 1 : 2;
            var team = isLocalPlayerOnLeft ? _playerTeam : _opponentTeam;
            int activeIdx = isLocalPlayerOnLeft ? _playerActiveIndex : _opponentActiveIndex;
            var combatant = isLocalPlayerOnLeft ? ActivePlayerCombatant : ActiveOpponentCombatant;
            bool hasReserve = HasAliveReserve(team, activeIdx);

            bool accepted = serverAuthority.SubmitSwapSelection(slot, combatant, hasReserve);
            if (accepted && battleUI != null)
            {
                battleUI.SetSwapSelectedHighlight();
            }
        }

        /// <summary>
        /// Local player presses DEFENCE.
        /// Activates Defence Mode (next incoming attack reduced by 75% -> 25% damage, works against every attack type,
        /// reduces punishment received, and automatically deactivates after absorbing that attack).
        /// </summary>
        public void OnPlayerDefenceButtonClicked()
        {
            int slot = isLocalPlayerOnLeft ? 1 : 2;
            var combatant = isLocalPlayerOnLeft ? ActivePlayerCombatant : ActiveOpponentCombatant;

            bool accepted = serverAuthority.SubmitDefenceSelection(slot, combatant);
            if (accepted && battleUI != null)
            {
                battleUI.ClearAbilityHighlights();
                battleUI.SetDefenceActiveVisual(true);
            }
        }

        /// <summary>
        /// Player 2 / AI / Remote Rival DEFENCE submission into the authoritative server.
        /// </summary>
        public void OnOpponentDefenceSelected()
        {
            int slot = isLocalPlayerOnLeft ? 2 : 1;
            var combatant = isLocalPlayerOnLeft ? ActiveOpponentCombatant : ActivePlayerCombatant;
            serverAuthority.SubmitDefenceSelection(slot, combatant);
        }

        /// <summary>
        /// Player 2 / AI / Remote Rival ability submission into the authoritative server.
        /// </summary>
        public void OnOpponentAbilitySelected(int abilityIndex)
        {
            int slot = isLocalPlayerOnLeft ? 2 : 1;
            var combatant = isLocalPlayerOnLeft ? ActiveOpponentCombatant : ActivePlayerCombatant;
            int hits = isLocalPlayerOnLeft ? _opponentSuccessfulHits : _playerSuccessfulHits;
            float rage = isLocalPlayerOnLeft ? _opponentRageEnergy : _playerRageEnergy;
            int energy = isLocalPlayerOnLeft ? _opponentEnergy : _playerEnergy;

            serverAuthority.SubmitAbilitySelection(slot, abilityIndex, combatant, hits, rage, energy);
        }

        /// <summary>
        /// Player 2 / AI / Remote Rival SWAP submission into the authoritative server.
        /// </summary>
        public void OnOpponentSwapSelected()
        {
            int slot = isLocalPlayerOnLeft ? 2 : 1;
            var team = isLocalPlayerOnLeft ? _opponentTeam : _playerTeam;
            int activeIdx = isLocalPlayerOnLeft ? _opponentActiveIndex : _playerActiveIndex;
            var combatant = isLocalPlayerOnLeft ? ActiveOpponentCombatant : ActivePlayerCombatant;
            bool hasReserve = HasAliveReserve(team, activeIdx);

            serverAuthority.SubmitSwapSelection(slot, combatant, hasReserve);
        }

        private IEnumerator OpponentAIDecisionRoutine(int expectedTurnId)
        {
            float thinkTime = UnityEngine.Random.Range(1.6f, 3.2f);
            yield return new WaitForSeconds(thinkTime);

            if (currentTurnState == BattleTurnState.BATTLE_ENDED) yield break;
            if (serverAuthority.CurrentTurnId != expectedTurnId || serverAuthority.CurrentPhase != ServerBattlePhase.Selection) yield break;
            if (serverAuthority.HasPlayer2Selected) yield break;

            var aiCombatant = ActiveOpponentCombatant;
            bool aiHasReserve = HasAliveReserve(_opponentTeam, _opponentActiveIndex);
            bool aiSwapLocked = serverAuthority.IsSwapLocked(2, out _);

            // Strategic AI SWAP (respecting server Swap Lock!)
            if (!aiSwapLocked && aiCombatant != null && aiCombatant.HealthPercent < 0.40f && aiHasReserve)
            {
                int nextIdx = FindNextAliveIndex(_opponentTeam, _opponentActiveIndex);
                if (nextIdx >= 0 && _opponentTeam[nextIdx].HealthPercent > aiCombatant.HealthPercent + 0.20f)
                {
                    OnOpponentSwapSelected();
                    yield break;
                }
            }

            // Strategic AI DEFENCE: when player has Ultraviolet Rage Burst ready (100%) and AI isn't already defending
            if (!serverAuthority.IsDefenceActive(2) && _playerRageEnergy >= 100f && _playerSuccessfulHits >= 4 && UnityEngine.Random.value < 0.45f)
            {
                OnOpponentDefenceSelected();
                yield break;
            }

            int choice = 0;
            bool aiUvLocked = serverAuthority.IsUltravioletLocked(2, out _);
            int uvCost = (aiCombatant != null && aiCombatant.Abilities[3] != null) ? aiCombatant.Abilities[3].EnergyCost : 160;

            if (!aiUvLocked && _opponentRageEnergy >= 100f && _opponentSuccessfulHits >= 4 && _opponentEnergy >= uvCost && aiCombatant != null && aiCombatant.IsAbilityReady(3))
            {
                choice = 3;
            }
            else
            {
                // AI respects server Ability Lock, Cooldowns, AND Energy Cost identically to human players!
                List<int> validSlots = new List<int>();
                for (int i = 0; i < 3; i++)
                {
                    if (serverAuthority.IsAbilitySlotLocked(2, i, out _)) continue;
                    if (aiCombatant != null && !aiCombatant.IsAbilityReady(i)) continue;
                    int cost = (aiCombatant != null && aiCombatant.Abilities[i] != null) ? aiCombatant.Abilities[i].EnergyCost : 45;
                    if (_opponentEnergy >= cost) validSlots.Add(i);
                }
                if (validSlots.Count == 0)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        if (!serverAuthority.IsAbilitySlotLocked(2, i, out _) && (aiCombatant == null || aiCombatant.IsAbilityReady(i)))
                            validSlots.Add(i);
                    }
                }
                choice = validSlots.Count > 0 ? validSlots[UnityEngine.Random.Range(0, validSlots.Count)] : 0;
            }

            OnOpponentAbilitySelected(choice);
        }

        #endregion

        #region Authoritative Sequential Execution Routine

        private IEnumerator ExecuteAuthoritativeTurnRoutine(TurnExecutionPlan plan)
        {
            if (plan == null || plan.Step1 == null || plan.Step2 == null) yield break;
            _isExecutingTurn = true;

            // =========================================================================
            // STEP 0: BOTH ACTIONS SUBMITTED -> ZOOM OUT & SHOW BOTH PLAYERS TOGETHER
            // =========================================================================
            if (battleCamera != null)
            {
                battleCamera.ShowDuelOverview(null, 0.85f);
            }
            yield return new WaitForSeconds(1.30f);

            // =========================================================================
            // STEP 1: EXECUTE SERVER-PRIORITY STEP 1 (ALL SWAPS FIRST, OR HIGHER-POWER ABILITY)
            // =========================================================================
            if (serverAuthority.BeginFirstExecution(plan.Step1.ExecutionId))
            {
                yield return StartCoroutine(ExecutePlannedStepRoutine(plan.Step1, isFirstStep: true));
                if (battleCamera != null) battleCamera.StopLiveFollow();
                serverAuthority.ConfirmFirstExecutionCompleted(plan.Step1.ExecutionId);
            }

            // =========================================================================
            // BETWEEN STEPS: RETURN TO BOTH-PLAYER SHARED VIEW & CHECK KO/RESERVE SWAP
            // =========================================================================
            if (battleCamera != null)
            {
                battleCamera.ShowDuelOverview(null, 0.80f);
            }
            yield return new WaitForSeconds(1.05f);

            bool teamWipedAfterStep1 = false;
            yield return StartCoroutine(CheckDefeatsAndAutoSwapRoutine((ended) => teamWipedAfterStep1 = ended));
            if (teamWipedAfterStep1)
            {
                _isExecutingTurn = false;
                yield break;
            }

            // =========================================================================
            // STEP 2: EXECUTE SERVER-PRIORITY STEP 2 (SECOND SWAP, OR ABILITY AFTER SWAP, OR LOWER-POWER ABILITY)
            // =========================================================================
            if (serverAuthority.BeginSecondExecution(plan.Step2.ExecutionId))
            {
                yield return StartCoroutine(ExecutePlannedStepRoutine(plan.Step2, isFirstStep: false));
                if (battleCamera != null) battleCamera.StopLiveFollow();
                serverAuthority.ConfirmSecondExecutionCompleted(plan.Step2.ExecutionId);
            }

            // =========================================================================
            // TURN COMPLETE: RETURN TO SHARED VIEW -> CHECK BATTLE END -> TURN COMPLETED
            // =========================================================================
            if (battleCamera != null)
            {
                battleCamera.ShowDuelOverview(null, 0.85f);
            }
            yield return new WaitForSeconds(0.95f);

            bool battleEnded = false;
            yield return StartCoroutine(CheckDefeatsAndAutoSwapRoutine((ended) => battleEnded = ended));
            if (battleEnded)
            {
                _isExecutingTurn = false;
                yield break;
            }

            currentTurnState = BattleTurnState.ACTIONS_COMPLETED;
            Debug.Log($"[ClashuraBattle] === TURN {_currentTurn} COMPLETED! Preparing Turn {_currentTurn + 1} ===");

            if (battleUI != null)
            {
                battleUI.ClearAbilityHighlights();
                battleUI.SetStatusMessage($"TURN {_currentTurn} COMPLETED!", new Color(1f, 0.85f, 0.25f));
                battleUI.ShowBattleNotification($"TURN {_currentTurn} COMPLETED!", BattleNotificationTheme.TurnCompleted, 1.55f);
            }

            yield return new WaitForSeconds(1.65f);

            // =========================================================================
            // NEXT TURN: ADVANCE RESOURCES & COOLDOWNS -> RE-CENTER LOCAL PLAYER -> 60s TIMER
            // =========================================================================
            AdvanceTurnResourcesAndCooldowns();
            _isExecutingTurn = false;

            yield return StartCoroutine(FocusLocalPlayerAndStartTurnRoutine());
        }

        private IEnumerator ExecutePlannedStepRoutine(PlannedTurnStep step, bool isFirstStep)
        {
            if (step == null) yield break;

            bool actorIsP1 = (step.ActorSlot == 1);
            currentTurnState = actorIsP1 ? BattleTurnState.PLAYER_ABILITY_EXECUTION : BattleTurnState.OPPONENT_ABILITY_EXECUTION;

            string actorName = actorIsP1 ? _playerDisplayName : _opponentDisplayName;
            BattleNotificationTheme theme = actorIsP1 ? BattleNotificationTheme.Player1 : BattleNotificationTheme.Player2;
            Color statusCol = actorIsP1 ? new Color(0.35f, 0.9f, 1f) : new Color(1f, 0.45f, 0.45f);

            BattleCharacterEntity2D actorEntity = actorIsP1 ? playerEntity : opponentEntity;
            BattleCharacterEntity2D targetEntity = actorIsP1 ? opponentEntity : playerEntity;

            if (step.ActionType == TurnActionType.Swap)
            {
                // =================================================================
                // AUTHORITATIVE SWAP EXECUTION (CENTERED CAMERA + FULL HERO ROTATION)
                // =================================================================
                _isSwappingPlayer = true;

                if (battleUI != null)
                {
                    string orderLabel = isFirstStep ? $"{actorName} SWAPS FIRST!" : $"{actorName} SWAPS NEXT!";
                    battleUI.ShowBattleNotification(orderLabel, theme, 1.4f);
                    battleUI.SetStatusMessage($"{actorName} SWAPPING HERO...", statusCol);
                }

                // Focus & EXACTLY CENTER camera on the swapping character
                if (battleCamera != null)
                {
                    battleCamera.FocusOnCharacter(actorEntity, null, 0.75f);
                }
                yield return new WaitForSeconds(0.85f);

                // Play exit animation of outgoing hero
                if (actorEntity != null)
                {
                    actorEntity.PlayExitAnimation();
                }
                yield return new WaitForSeconds(0.38f);

                // Rotate previous active character to the END of that player's rotation and activate next waiting alive hero
                var team = actorIsP1 ? _playerTeam : _opponentTeam;
                bool rotated = RotateTeamToNextAlive(team);
                if (rotated)
                {
                    if (actorIsP1)
                    {
                        _playerActiveIndex = 0;
                        SpawnActiveHero(playerEntity, ActivePlayerCombatant, true, playerSpawnPos, true);
                    }
                    else
                    {
                        _opponentActiveIndex = 0;
                        SpawnActiveHero(opponentEntity, ActiveOpponentCombatant, false, opponentSpawnPos, true);
                    }

                    SetupBothNameplates();
                    RefreshUI();

                    // Re-center camera cleanly onto the newly spawned active hero sprite
                    if (battleCamera != null)
                    {
                        battleCamera.FocusOnCharacter(actorEntity, null, 0.45f);
                    }

                    string newHeroName = actorIsP1
                        ? (ActivePlayerCombatant != null ? ActivePlayerCombatant.CharacterName : "Hero")
                        : (ActiveOpponentCombatant != null ? ActiveOpponentCombatant.CharacterName : "Rival");

                    if (battleUI != null)
                    {
                        battleUI.ShowBattleNotification($"{actorName} SENT OUT {newHeroName}!", theme, 1.3f);
                        battleUI.SetStatusMessage($"{newHeroName} ENTERS THE ARENA!", statusCol);
                    }
                    Debug.Log($"[ClashuraBattle] Server SWAP complete ({step.ExecutionId}): {actorName} -> {newHeroName}");
                }

                // Wait until full entrance animation completes, then transition new hero from ENTRY -> GAMEPLAY_IDLE fighting stance!
                yield return new WaitForSeconds(0.75f);
                if (actorEntity != null) actorEntity.TransitionToGameplayStance();
                _isSwappingPlayer = false;
                yield break;
            }

            if (step.ActionType == TurnActionType.Defence)
            {
                // =================================================================
                // AUTHORITATIVE DEFENCE STANCE ACTIVATION (-75% NEXT INCOMING HIT)
                // =================================================================
                serverAuthority.ActivateDefenceStance(step.ActorSlot, step.ExecutionId);

                if (battleUI != null)
                {
                    battleUI.ShowBattleNotification($"{actorName} DEFENCE ACTIVE! (NEXT HIT: 25% DMG)", theme, 1.45f);
                    battleUI.SetStatusMessage($"{actorName} GUARDING (-75% DMG)", new Color(0.24f, 0.96f, 0.86f));
                }

                if (battleCamera != null)
                {
                    battleCamera.FocusOnCharacter(actorEntity, null, 0.65f);
                }
                RefreshUI();
                yield return new WaitForSeconds(1.05f);
                yield break;
            }

            // =====================================================================
            // AUTHORITATIVE OFFENSIVE ABILITY EXECUTION (CHECK TURN DISRUPTION FIRST!)
            // =====================================================================
            if (serverAuthority.ConsumeTurnDisruption(step.ActorSlot, out string disruptLabel))
            {
                if (battleCamera != null) battleCamera.FocusOnCharacter(actorEntity, null, 0.70f);
                if (battleUI != null)
                {
                    battleUI.ShowBattleNotification($"{actorName} {disruptLabel} — ACTION SKIPPED!", BattleNotificationTheme.Warning, 1.55f);
                    battleUI.SetStatusMessage($"{actorName} DISRUPTED!", new Color(1f, 0.65f, 0.25f));
                }
                if (actorEntity != null) actorEntity.PlayHitReaction();
                RefreshUI();
                yield return new WaitForSeconds(1.35f);
                yield break;
            }

            BattleCombatantState attackerCombatant = actorIsP1 ? ActivePlayerCombatant : ActiveOpponentCombatant;
            BattleCombatantState defenderCombatant = actorIsP1 ? ActiveOpponentCombatant : ActivePlayerCombatant;

            if (battleUI != null)
            {
                battleUI.ShowAbilityActivationNotification(actorName, step.ColorIdentity, step.AbilityName, step.ConfiguredAbilityPower, isFirstStep, 1.50f);
                string colTag = AbilityColorPalette.GetDisplayName(step.ColorIdentity);
                battleUI.SetStatusMessage($"[{colTag}] {actorName}: {step.AbilityName}", AbilityColorPalette.GetPrimaryColor(step.ColorIdentity));
            }

            // Smoothly zoom toward Attacker and EXACTLY CENTER it on screen
            if (battleCamera != null)
            {
                battleCamera.FocusOnCharacter(actorEntity, null, 0.78f);
            }
            yield return new WaitForSeconds(0.92f);

            // Play COMPLETE ability animation (full melee run or flying projectile + camera live follow + server impact + hit reaction + return)
            bool actionDone = false;
            ExecuteSingleAbility(step.ExecutionId, attackerCombatant, defenderCombatant, actorEntity, targetEntity, step.AbilityIndex, actorIsP1, () =>
            {
                actionDone = true;
            });

            while (!actionDone)
            {
                yield return null;
            }
        }

        private void ExecuteSingleAbility(string executionId, BattleCombatantState attacker, BattleCombatantState defender,
            BattleCharacterEntity2D attackerEntity, BattleCharacterEntity2D defenderEntity,
            int abilityIndex, bool isPlayer1, Action onComplete)
        {
            if (attacker == null || defender == null || attacker.IsDefeated)
            {
                onComplete?.Invoke();
                return;
            }

            bool isUltimate = (abilityIndex == 3);
            AbilityDataSO ab = (attacker.Abilities != null && abilityIndex >= 0 && abilityIndex < attacker.Abilities.Length) ? attacker.Abilities[abilityIndex] : null;
            int energyCost = ab != null ? ab.EnergyCost : (isUltimate ? 160 : 45);

            // Consume configured ability energy cost & apply cooldown
            if (isPlayer1) _playerEnergy = Mathf.Max(0, _playerEnergy - energyCost);
            else _opponentEnergy = Mathf.Max(0, _opponentEnergy - energyCost);
            attacker.TriggerAbilityCooldown(abilityIndex);

            Action resolveHitOnServer = () =>
            {
                int attackerSlot = isPlayer1 ? 1 : 2;
                int defenderSlot = isPlayer1 ? 2 : 1;
                int defEnergy = isPlayer1 ? _opponentEnergy : _playerEnergy;

                AuthoritativeImpactResult impact = serverAuthority.ResolveAuthoritativeImpact(
                    executionId,
                    attackerSlot,
                    defenderSlot,
                    attacker,
                    defender,
                    abilityIndex,
                    ref defEnergy);

                if (impact.WasDuplicateIgnored) return;

                if (isPlayer1)
                {
                    _opponentEnergy = defEnergy;
                    _playerPoints += impact.ScoreAwarded;
                    _opponentPoints += impact.DefenderGuardScoreBonus;
                }
                else
                {
                    _playerEnergy = defEnergy;
                    _opponentPoints += impact.ScoreAwarded;
                    _playerPoints += impact.DefenderGuardScoreBonus;
                }

                if (impact.WasDefended && battleUI != null)
                {
                    string defName = isPlayer1 ? _opponentDisplayName : _playerDisplayName;
                    battleUI.ShowBattleNotification($"{defName} DEFENDED! (-75% DMG · REDUCED PUNISHMENT)", BattleNotificationTheme.BothSelected, 1.45f);
                }

                if (defenderEntity != null)
                {
                    // Deterministic attack-to-damage-pose mapping from attacker's AbilityDataSO (never random!)
                    IncomingAttackImpactType impactType = (attackerEntity != null && attackerEntity.PoseController != null)
                        ? attackerEntity.PoseController.GetImpactTypeForAbility(abilityIndex, ab, isUltimate || impact.IsCritical)
                        : (isUltimate ? IncomingAttackImpactType.Knockback : IncomingAttackImpactType.Body);

                    defenderEntity.PlayHitReaction(impactType, isFatal: defender.IsDefeated);
                    if (battleUI != null)
                    {
                        battleUI.SpawnFloatingDamage(
                            defenderEntity.GetVisualCenterWorldPos(),
                            impact.FinalDamageDealt,
                            isUltimate || impact.IsCritical,
                            impact.SummaryTag,
                            impact.ScoreAwarded);
                    }
                }

                if (isPlayer1)
                {
                    if (!isUltimate)
                    {
                        _playerSuccessfulHits++;
                        _playerRageEnergy = Mathf.Min(100f, _playerRageEnergy + 25f);
                    }
                    else
                    {
                        _playerRageEnergy = 0f;
                        _playerSuccessfulHits = 0;
                        if (battleCamera != null) battleCamera.TriggerScreenShake(0.35f, 0.42f);
                    }
                }
                else
                {
                    if (!isUltimate)
                    {
                        _opponentSuccessfulHits++;
                        _opponentRageEnergy = Mathf.Min(100f, _opponentRageEnergy + 25f);
                    }
                    else
                    {
                        _opponentRageEnergy = 0f;
                        _opponentSuccessfulHits = 0;
                        if (battleCamera != null) battleCamera.TriggerScreenShake(0.35f, 0.42f);
                    }
                }

                RefreshUI();
            };

            if (attackerEntity != null && defenderEntity != null)
            {
                attackerEntity.PlayAbilityAnimation(
                    abilityIndex,
                    defenderEntity.HomePosition,
                    onHit: resolveHitOnServer,
                    onComplete: () =>
                    {
                        onComplete?.Invoke();
                    },
                    onTravelStart: (travelDuration) =>
                    {
                        if (battleCamera != null)
                        {
                            battleCamera.BeginLiveFollow(travelDuration);
                        }
                    },
                    onTrackWorldPos: (movingPos) =>
                    {
                        if (battleCamera != null)
                        {
                            battleCamera.UpdateLiveFollowTarget(movingPos);
                        }
                    }
                );
            }
            else
            {
                resolveHitOnServer();
                onComplete?.Invoke();
            }
        }

        private void AdvanceTurnResourcesAndCooldowns()
        {
            // Server-authoritative end-of-turn DoT ticks, normal (+125) vs EnergyReduction (+25) energy gains, and duration expiry!
            EndOfTurnStatusSummary statusSummary = serverAuthority.ProcessEndOfTurnStatusEffects(ActivePlayerCombatant, ActiveOpponentCombatant);

            if (statusSummary.Player1DotDamage > 0 && playerEntity != null && battleUI != null)
            {
                battleUI.SpawnFloatingDamage(playerEntity.GetVisualCenterWorldPos(), statusSummary.Player1DotDamage, false, "DoT TICK");
                playerEntity.PlayHitReaction(IncomingAttackImpactType.Energy, isFatal: ActivePlayerCombatant != null && ActivePlayerCombatant.IsDefeated);
            }
            if (statusSummary.Player2DotDamage > 0 && opponentEntity != null && battleUI != null)
            {
                battleUI.SpawnFloatingDamage(opponentEntity.GetVisualCenterWorldPos(), statusSummary.Player2DotDamage, false, "DoT TICK");
                opponentEntity.PlayHitReaction(IncomingAttackImpactType.Energy, isFatal: ActiveOpponentCombatant != null && ActiveOpponentCombatant.IsDefeated);
            }

            _currentTurn++;
            _playerPips = Mathf.Min(16, _playerPips + 2);
            _playerEnergy = Mathf.Min(ClashuraBattleServerAuthority.MaxBattleEnergy, _playerEnergy + statusSummary.Player1EnergyGain);
            _opponentEnergy = Mathf.Min(ClashuraBattleServerAuthority.MaxBattleEnergy, _opponentEnergy + statusSummary.Player2EnergyGain);

            foreach (var c in _playerTeam) c?.UpdateCooldowns(2f);
            foreach (var c in _opponentTeam) c?.UpdateCooldowns(2f);

            RefreshUI();
        }

        #endregion

        #region Defeat Detection, Auto-Reserve Swap & Victory/Defeat Handling

        private IEnumerator CheckDefeatsAndAutoSwapRoutine(Action<bool> onResult)
        {
            bool p1Defeated = ActivePlayerCombatant != null && ActivePlayerCombatant.IsDefeated;
            bool p2Defeated = ActiveOpponentCombatant != null && ActiveOpponentCombatant.IsDefeated;

            if (p1Defeated)
            {
                int nextAlive = FindNextAliveIndex(_playerTeam, _playerActiveIndex);
                if (nextAlive < 0)
                {
                    TriggerBattleEnd(winnerSlot: 2);
                    onResult?.Invoke(true);
                    yield break;
                }
                else
                {
                    yield return StartCoroutine(ForceSwapHeroRoutine(isPlayer1: true, nextAlive));
                }
            }

            if (p2Defeated)
            {
                int nextAlive = FindNextAliveIndex(_opponentTeam, _opponentActiveIndex);
                if (nextAlive < 0)
                {
                    TriggerBattleEnd(winnerSlot: 1);
                    onResult?.Invoke(true);
                    yield break;
                }
                else
                {
                    yield return StartCoroutine(ForceSwapHeroRoutine(isPlayer1: false, nextAlive));
                }
            }

            onResult?.Invoke(false);
        }

        private int FindNextAliveIndex(List<BattleCombatantState> team, int currentIdx)
        {
            if (team == null) return -1;
            for (int offset = 1; offset < team.Count; offset++)
            {
                int idx = (currentIdx + offset) % team.Count;
                if (team[idx] != null && !team[idx].IsDefeated) return idx;
            }
            return -1;
        }

        private IEnumerator ForceSwapHeroRoutine(bool isPlayer1, int nextIndex)
        {
            var entity = isPlayer1 ? playerEntity : opponentEntity;
            if (entity != null) entity.PlayExitAnimation();
            yield return new WaitForSeconds(0.35f);

            if (isPlayer1)
            {
                RotateTeamToNextAlive(_playerTeam);
                _playerActiveIndex = 0;
                SpawnActiveHero(playerEntity, ActivePlayerCombatant, true, playerSpawnPos, true);
            }
            else
            {
                RotateTeamToNextAlive(_opponentTeam);
                _opponentActiveIndex = 0;
                SpawnActiveHero(opponentEntity, ActiveOpponentCombatant, false, opponentSpawnPos, true);
            }

            SetupBothNameplates();
            RefreshUI();

            string owner = isPlayer1 ? _playerDisplayName : _opponentDisplayName;
            string heroName = isPlayer1 ? ActivePlayerCombatant.CharacterName : ActiveOpponentCombatant.CharacterName;
            if (battleUI != null)
            {
                battleUI.ShowBattleNotification($"{owner} SENDS OUT {heroName}!", isPlayer1 ? BattleNotificationTheme.Player1 : BattleNotificationTheme.Player2, 1.4f);
            }
            yield return new WaitForSeconds(0.75f);
            if (entity != null) entity.TransitionToGameplayStance();
        }

        private void TriggerBattleEnd(int winnerSlot)
        {
            currentTurnState = BattleTurnState.BATTLE_ENDED;
            serverAuthority.MarkBattleEnded(winnerSlot);

            // Automatic Victory & Death end-state poses confirmed by authoritative battle system!
            if (winnerSlot == 1)
            {
                if (playerEntity != null) playerEntity.PlayVictoryCelebration();
                if (opponentEntity != null) opponentEntity.PlayDeathReaction();
            }
            else
            {
                if (opponentEntity != null) opponentEntity.PlayVictoryCelebration();
                if (playerEntity != null) playerEntity.PlayDeathReaction();
            }

            if (battleCamera != null) battleCamera.ShowDuelOverview(null, 0.9f);

            bool localWon = (isLocalPlayerOnLeft && winnerSlot == 1) || (!isLocalPlayerOnLeft && winnerSlot == 2);
            string title = localWon ? "VICTORY!" : "DEFEAT";
            string winnerName = winnerSlot == 1 ? _playerDisplayName : _opponentDisplayName;
            string subtitle = $"{winnerName} conquered the arena in {_currentTurn} turn(s)!";

            if (battleUI != null)
            {
                battleUI.SetButtonsInteractable(false, false);
                battleUI.SetStatusMessage(title, localWon ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.35f, 0.35f));
                battleUI.ShowMatchResult(
                    localWon,
                    title,
                    subtitle,
                    onRematch: () => SceneManager.LoadScene(SceneManager.GetActiveScene().name),
                    onMainMenu: () =>
                    {
                        if (Application.CanStreamedLevelBeLoaded("MainMenu")) SceneManager.LoadScene("MainMenu");
                        else SceneManager.LoadScene(0);
                    }
                );
            }
        }

        #endregion

        #region Character Swap & Rotation Helpers

        /// <summary>
        /// Public entrypoint wired to the SWAP UI button and [SPACE] key.
        /// Routes strictly through ClashuraBattleServerAuthority (NEVER swaps immediately).
        /// </summary>
        public void ExecutePlayerSwap()
        {
            OnPlayerSwapButtonClicked();
        }

        private bool HasAliveReserve(List<BattleCombatantState> team, int currentIdx)
        {
            return FindNextAliveIndex(team, currentIdx) >= 0;
        }

        /// <summary>
        /// Moves the previous active character (index 0) to the END of that player's rotation
        /// and advances until index 0 is the next waiting alive hero.
        /// </summary>
        private bool RotateTeamToNextAlive(List<BattleCombatantState> team)
        {
            if (team == null || team.Count < 2) return false;

            int attempts = 0;
            while (attempts < team.Count)
            {
                var outgoing = team[0];
                team.RemoveAt(0);
                team.Add(outgoing);
                attempts++;

                if (team[0] != null && !team[0].IsDefeated)
                {
                    return true;
                }
            }
            return false;
        }

        #endregion

        #region Helpers & UI Refresh

        private void SpawnActiveHero(BattleCharacterEntity2D entity, BattleCombatantState combatant, bool isPlayer, Vector3 pos, bool isVisible = true)
        {
            if (entity == null || combatant == null) return;
            entity.SetupCharacter(combatant.CharacterData, isPlayer, pos, isVisible);
            entity.PlayEntranceAnimation();
        }

        private void SetupBothNameplates()
        {
            string pChar = ActivePlayerCombatant?.CharacterData != null ? ActivePlayerCombatant.CharacterData.CharacterName : "Hero";
            string oChar = ActiveOpponentCombatant?.CharacterData != null ? ActiveOpponentCombatant.CharacterData.CharacterName : "Rival";
            if (playerEntity != null) playerEntity.SetupNameplate(_playerDisplayName, pChar, true);
            if (opponentEntity != null) opponentEntity.SetupNameplate(_opponentDisplayName, oChar, false);
        }

        private void RefreshUI()
        {
            if (battleUI == null) return;

            battleUI.SetTurn(_currentTurn);
            battleUI.SetPips(_playerPips);

            var player = ActivePlayerCombatant;
            var opponent = ActiveOpponentCombatant;

            int maxEn = ClashuraBattleServerAuthority.MaxBattleEnergy;

            if (player != null)
            {
                string pChar = player.CharacterData != null ? $"{player.CharacterData.CharacterName} · {player.CharacterData.Role}" : "Hero";
                Sprite pPortrait = player.CharacterData != null ? (player.CharacterData.Portrait != null ? player.CharacterData.Portrait : player.CharacterData.SelectionArtwork) : null;
                battleUI.UpdatePlayerHUD(_playerDisplayName, pChar, player.CurrentHp, player.MaxHp, _playerPoints, _playerEnergy, maxEn, pPortrait);
            }

            if (opponent != null)
            {
                string oChar = opponent.CharacterData != null ? $"{opponent.CharacterData.CharacterName} · {opponent.CharacterData.Role}" : "Rival";
                Sprite oPortrait = opponent.CharacterData != null ? (opponent.CharacterData.Portrait != null ? opponent.CharacterData.Portrait : opponent.CharacterData.SelectionArtwork) : null;
                battleUI.UpdateOpponentHUD(_opponentDisplayName, oChar, opponent.CurrentHp, opponent.MaxHp, _opponentPoints, _opponentEnergy, maxEn, oPortrait);
            }

            if (serverAuthority != null)
            {
                battleUI.UpdateActiveStatusBadges(
                    serverAuthority.Player1Statuses,
                    serverAuthority.Player2Statuses,
                    serverAuthority.IsPlayer1DefenceActive,
                    serverAuthority.IsPlayer2DefenceActive);
            }

            var localTeam = isLocalPlayerOnLeft ? _playerTeam : _opponentTeam;
            int localActiveIdx = isLocalPlayerOnLeft ? _playerActiveIndex : _opponentActiveIndex;
            var localCombatant = isLocalPlayerOnLeft ? player : opponent;
            int localHits = isLocalPlayerOnLeft ? _playerSuccessfulHits : _opponentSuccessfulHits;
            float localRage = isLocalPlayerOnLeft ? _playerRageEnergy : _opponentRageEnergy;
            int localSlot = isLocalPlayerOnLeft ? 1 : 2;
            int localEnergy = isLocalPlayerOnLeft ? _playerEnergy : _opponentEnergy;

            int nextIdx = FindNextAliveIndex(localTeam, localActiveIdx);
            string nextName = (nextIdx >= 0 && localTeam[nextIdx].CharacterData != null)
                ? localTeam[nextIdx].CharacterData.CharacterName
                : "None";
            Sprite nextPortrait = (nextIdx >= 0 && localTeam[nextIdx].CharacterData != null)
                ? (localTeam[nextIdx].CharacterData.Portrait != null ? localTeam[nextIdx].CharacterData.Portrait : localTeam[nextIdx].CharacterData.SelectionArtwork)
                : null;

            battleUI.UpdateAbilityDeck(localCombatant, localHits, localRage, nextName, nextPortrait, serverAuthority, localSlot, localEnergy);
        }

        #endregion
    }
}
