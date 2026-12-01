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

        // Points & Energy State
        private int _playerPoints = 1450;
        private int _opponentPoints = 1390;
        private int _playerEnergy = 100;
        private int _opponentEnergy = 100;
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
                if (Input.GetKeyDown(KeyCode.Space)) ExecutePlayerSwap();

                // Player 2 / Rival keyboard selection (PvP local dual testing)
                if (Input.GetKeyDown(KeyCode.Alpha7)) OnOpponentAbilitySelected(0);
                if (Input.GetKeyDown(KeyCode.Alpha8)) OnOpponentAbilitySelected(1);
                if (Input.GetKeyDown(KeyCode.Alpha9)) OnOpponentAbilitySelected(2);
                if (Input.GetKeyDown(KeyCode.Alpha0)) OnOpponentAbilitySelected(3);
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
            int p1Speed = ActivePlayerCombatant?.CharacterData != null ? ActivePlayerCombatant.CharacterData.BaseStats.Speed : 50;
            int p2Speed = ActiveOpponentCombatant?.CharacterData != null ? ActiveOpponentCombatant.CharacterData.BaseStats.Speed : 50;
            serverAuthority.BeginNewTurn(_currentTurn, p1Speed, p2Speed);
        }

        #endregion

        #region Server Authority Event Handlers

        private void HandleServerTurnSelectionStarted(int turnId, float durationSeconds)
        {
            if (currentTurnState == BattleTurnState.BATTLE_ENDED) return;

            currentTurnState = BattleTurnState.ABILITY_SELECTION;
            Debug.Log($"[ClashuraBattle] TURN {turnId}: ENTER ABILITY_SELECTION ({durationSeconds:0}s)");

            if (battleUI != null)
            {
                battleUI.ClearAbilityHighlights();
                battleUI.UpdateTimer(durationSeconds);
                battleUI.SetButtonsInteractable(true, allowSwap: true);
                battleUI.SetStatusMessage("Choose Your Ability", Color.white);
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

        private void HandleServerPlayerSelectionConfirmed(int turnId, int playerSlot)
        {
            if (turnId != _currentTurn) return;

            string actorName = playerSlot == 1 ? _playerDisplayName : _opponentDisplayName;
            BattleNotificationTheme theme = playerSlot == 1 ? BattleNotificationTheme.Player1 : BattleNotificationTheme.Player2;

            // Attractive animated notification when a player selects an ability
            if (battleUI != null)
            {
                battleUI.ShowBattleNotification($"{actorName} HAS SELECTED AN ABILITY!", theme, 1.45f);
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
                    battleUI.SetStatusMessage($"{actorName} has selected. Choose your ability!", new Color(0.4f, 0.9f, 1f));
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

            bool accepted = serverAuthority.SubmitAbilitySelection(slot, abilityIndex, combatant, hits, rage);
            if (accepted && battleUI != null)
            {
                battleUI.SetSelectedAbilityHighlight(abilityIndex);
            }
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

            serverAuthority.SubmitAbilitySelection(slot, abilityIndex, combatant, hits, rage);
        }

        private IEnumerator OpponentAIDecisionRoutine(int expectedTurnId)
        {
            float thinkTime = UnityEngine.Random.Range(1.6f, 3.2f);
            yield return new WaitForSeconds(thinkTime);

            if (currentTurnState == BattleTurnState.BATTLE_ENDED) yield break;
            if (serverAuthority.CurrentTurnId != expectedTurnId || serverAuthority.CurrentPhase != ServerBattlePhase.Selection) yield break;
            if (serverAuthority.HasPlayer2Selected) yield break;

            var aiCombatant = ActiveOpponentCombatant;
            int choice = 0;

            if (_opponentRageEnergy >= 100f && _opponentSuccessfulHits >= 4 && aiCombatant != null && aiCombatant.IsAbilityReady(3))
            {
                choice = 3;
            }
            else
            {
                // Pick a valid ready ability from 0..2 (includes both melee and ranged projectile abilities!)
                List<int> readySlots = new List<int>();
                for (int i = 0; i < 3; i++)
                {
                    if (aiCombatant == null || aiCombatant.IsAbilityReady(i)) readySlots.Add(i);
                }
                choice = readySlots.Count > 0 ? readySlots[UnityEngine.Random.Range(0, readySlots.Count)] : 0;
            }

            OnOpponentAbilitySelected(choice);
        }

        #endregion

        #region Authoritative Sequential Execution Routine

        private IEnumerator ExecuteAuthoritativeTurnRoutine(TurnExecutionPlan plan)
        {
            _isExecutingTurn = true;

            // =========================================================================
            // STEP 1: BOTH ABILITIES SELECTED -> ZOOM OUT & SHOW BOTH PLAYERS TOGETHER
            // =========================================================================
            if (battleCamera != null)
            {
                battleCamera.ShowDuelOverview(null, 0.85f);
            }
            yield return new WaitForSeconds(1.35f);

            // =========================================================================
            // STEP 2: SERVER-DECIDED FIRST ATTACKER -> CENTER CAMERA -> COMPLETE ATTACK
            // =========================================================================
            if (serverAuthority.BeginFirstExecution(plan.FirstExecutionId))
            {
                bool firstIsP1 = (plan.FirstAttackerSlot == 1);
                currentTurnState = firstIsP1 ? BattleTurnState.PLAYER_ABILITY_EXECUTION : BattleTurnState.OPPONENT_ABILITY_EXECUTION;

                string firstName = firstIsP1 ? _playerDisplayName : _opponentDisplayName;
                BattleNotificationTheme firstTheme = firstIsP1 ? BattleNotificationTheme.Player1 : BattleNotificationTheme.Player2;

                if (battleUI != null)
                {
                    battleUI.ShowBattleNotification($"{firstName} WILL ATTACK FIRST!", firstTheme, 1.45f);
                    battleUI.SetStatusMessage($"{firstName} ATTACKS FIRST!", firstIsP1 ? new Color(0.35f, 0.9f, 1f) : new Color(1f, 0.45f, 0.45f));
                }

                BattleCharacterEntity2D firstEntity = firstIsP1 ? playerEntity : opponentEntity;
                BattleCharacterEntity2D firstTargetEntity = firstIsP1 ? opponentEntity : playerEntity;
                BattleCombatantState firstCombatant = firstIsP1 ? ActivePlayerCombatant : ActiveOpponentCombatant;
                BattleCombatantState firstTargetCombatant = firstIsP1 ? ActiveOpponentCombatant : ActivePlayerCombatant;

                // Smoothly zoom toward First Attacker and EXACTLY CENTER it on screen
                if (battleCamera != null)
                {
                    battleCamera.FocusOnCharacter(firstEntity, null, 0.8f);
                }
                yield return new WaitForSeconds(0.95f);

                // Play COMPLETE ability animation (full melee run or flying projectile + camera live follow + impact + hit reaction + return)
                bool firstDone = false;
                ExecuteSingleAbility(firstCombatant, firstTargetCombatant, firstEntity, firstTargetEntity, plan.FirstAbilityIndex, firstIsP1, () =>
                {
                    firstDone = true;
                });

                while (!firstDone)
                {
                    yield return null;
                }

                if (battleCamera != null) battleCamera.StopLiveFollow();
                serverAuthority.ConfirmFirstExecutionCompleted(plan.FirstExecutionId);
            }

            // =========================================================================
            // STEP 3: RETURN TO BOTH-PLAYER SHARED VIEW AFTER FIRST ABILITY
            // =========================================================================
            if (battleCamera != null)
            {
                battleCamera.ShowDuelOverview(null, 0.85f);
            }
            yield return new WaitForSeconds(1.1f);

            // Check if Defender was defeated by First Ability (swap reserve or end battle!)
            bool defenderTeamWiped = false;
            yield return StartCoroutine(CheckDefeatsAndAutoSwapRoutine((ended) => defenderTeamWiped = ended));
            if (defenderTeamWiped)
            {
                _isExecutingTurn = false;
                yield break;
            }

            // =========================================================================
            // STEP 4: SECOND ATTACKER -> CENTER CAMERA -> COMPLETE SECOND ATTACK
            // =========================================================================
            if (serverAuthority.BeginSecondExecution(plan.SecondExecutionId))
            {
                bool secondIsP1 = (plan.SecondAttackerSlot == 1);
                currentTurnState = secondIsP1 ? BattleTurnState.PLAYER_ABILITY_EXECUTION : BattleTurnState.OPPONENT_ABILITY_EXECUTION;

                string secondName = secondIsP1 ? _playerDisplayName : _opponentDisplayName;
                BattleNotificationTheme secondTheme = secondIsP1 ? BattleNotificationTheme.Player1 : BattleNotificationTheme.Player2;

                if (battleUI != null)
                {
                    battleUI.ShowBattleNotification($"{secondName} ATTACKS NEXT!", secondTheme, 1.4f);
                    battleUI.SetStatusMessage($"{secondName} COUNTER-ATTACKS!", secondIsP1 ? new Color(0.35f, 0.9f, 1f) : new Color(1f, 0.45f, 0.45f));
                }

                BattleCharacterEntity2D secondEntity = secondIsP1 ? playerEntity : opponentEntity;
                BattleCharacterEntity2D secondTargetEntity = secondIsP1 ? opponentEntity : playerEntity;
                BattleCombatantState secondCombatant = secondIsP1 ? ActivePlayerCombatant : ActiveOpponentCombatant;
                BattleCombatantState secondTargetCombatant = secondIsP1 ? ActiveOpponentCombatant : ActivePlayerCombatant;

                // Smoothly zoom toward Second Attacker and EXACTLY CENTER it on screen
                if (battleCamera != null)
                {
                    battleCamera.FocusOnCharacter(secondEntity, null, 0.8f);
                }
                yield return new WaitForSeconds(0.95f);

                // Play COMPLETE second ability animation
                bool secondDone = false;
                ExecuteSingleAbility(secondCombatant, secondTargetCombatant, secondEntity, secondTargetEntity, plan.SecondAbilityIndex, secondIsP1, () =>
                {
                    secondDone = true;
                });

                while (!secondDone)
                {
                    yield return null;
                }

                if (battleCamera != null) battleCamera.StopLiveFollow();
                serverAuthority.ConfirmSecondExecutionCompleted(plan.SecondExecutionId);
            }

            // =========================================================================
            // STEP 5: BOTH ABILITIES COMPLETELY FINISHED -> SHARED VIEW -> TURN COMPLETED
            // =========================================================================
            if (battleCamera != null)
            {
                battleCamera.ShowDuelOverview(null, 0.85f);
            }
            yield return new WaitForSeconds(0.95f);

            // Check battle-ending condition after second attack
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
            // STEP 6: ADVANCE TO NEXT TURN & RESET 60-SECOND SELECTION TIMER
            // =========================================================================
            AdvanceTurnResourcesAndCooldowns();
            _isExecutingTurn = false;

            // Smoothly re-focus & center the local player and begin Turn N+1!
            yield return StartCoroutine(FocusLocalPlayerAndStartTurnRoutine());
        }

        private void ExecuteSingleAbility(BattleCombatantState attacker, BattleCombatantState defender,
            BattleCharacterEntity2D attackerEntity, BattleCharacterEntity2D defenderEntity,
            int abilityIndex, bool isPlayer1, Action onComplete)
        {
            if (attacker == null || defender == null || attacker.IsDefeated)
            {
                onComplete?.Invoke();
                return;
            }

            bool isUltimate = (abilityIndex == 3);
            int baseDamage = CalculateAbilityDamage(attacker, abilityIndex, isUltimate);

            // Deduct small energy per special ability & trigger cooldown cleanly
            if (isPlayer1) _playerEnergy = Mathf.Max(0, _playerEnergy - (isUltimate ? 25 : 10));
            else _opponentEnergy = Mathf.Max(0, _opponentEnergy - (isUltimate ? 25 : 10));

            if (attackerEntity != null && defenderEntity != null)
            {
                attackerEntity.PlayAbilityAnimation(
                    abilityIndex,
                    defenderEntity.HomePosition,
                    onHit: () =>
                    {
                        int dealtDamage = defender.TakeDamage(baseDamage);
                        defenderEntity.PlayHitReaction();

                        if (battleUI != null)
                        {
                            battleUI.SpawnFloatingDamage(defenderEntity.GetVisualCenterWorldPos(), dealtDamage, isUltimate);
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
                    },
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
                defender.TakeDamage(baseDamage);
                RefreshUI();
                onComplete?.Invoke();
            }
        }

        private int CalculateAbilityDamage(BattleCombatantState attacker, int abilityIndex, bool isUltimate)
        {
            int atk = attacker.CharacterData != null ? attacker.CharacterData.BaseStats.Attack : 100;
            switch (abilityIndex)
            {
                case 0: return Mathf.RoundToInt(atk * 2.5f);
                case 1: return Mathf.RoundToInt(atk * 3.8f);
                case 2: return Mathf.RoundToInt(atk * 5.2f);
                case 3: return Mathf.RoundToInt(atk * 9.5f);
                default: return atk * 2;
            }
        }

        private void AdvanceTurnResourcesAndCooldowns()
        {
            _currentTurn++;
            _playerPips = Mathf.Min(16, _playerPips + 2);
            _playerEnergy = Mathf.Min(100, _playerEnergy + 15);
            _opponentEnergy = Mathf.Min(100, _opponentEnergy + 15);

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
                _playerActiveIndex = nextIndex;
                SpawnActiveHero(playerEntity, ActivePlayerCombatant, true, playerSpawnPos, true);
            }
            else
            {
                _opponentActiveIndex = nextIndex;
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
        }

        private void TriggerBattleEnd(int winnerSlot)
        {
            currentTurnState = BattleTurnState.BATTLE_ENDED;
            serverAuthority.MarkBattleEnded(winnerSlot);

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

        #region Character Swap

        public void ExecutePlayerSwap()
        {
            if (currentTurnState != BattleTurnState.ABILITY_SELECTION)
            {
                Debug.Log("[Battle] Characters can only swap during ABILITY_SELECTION before choosing an ability.");
                return;
            }

            int localSlot = isLocalPlayerOnLeft ? 1 : 2;
            if ((localSlot == 1 && serverAuthority.HasPlayer1Selected) || (localSlot == 2 && serverAuthority.HasPlayer2Selected))
            {
                return;
            }

            if (_isSwappingPlayer || _playerTeam.Count < 2) return;

            int nextIndex = FindNextAliveIndex(_playerTeam, _playerActiveIndex);
            if (nextIndex < 0) return;

            StartCoroutine(PlayerSwapRoutine(nextIndex));
        }

        private IEnumerator PlayerSwapRoutine(int nextIndex)
        {
            _isSwappingPlayer = true;

            if (playerEntity != null)
            {
                playerEntity.PlayExitAnimation();
            }

            yield return new WaitForSeconds(0.32f);

            _playerActiveIndex = nextIndex;
            SpawnActiveHero(playerEntity, ActivePlayerCombatant, true, playerSpawnPos, true);
            SetupBothNameplates();

            yield return new WaitForSeconds(0.22f);

            _isSwappingPlayer = false;
            RefreshUI();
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

            if (player != null)
            {
                string pChar = player.CharacterData != null ? $"{player.CharacterData.CharacterName} ({player.CharacterData.Role})" : "Hero";
                battleUI.UpdatePlayerHUD(_playerDisplayName, pChar, player.CurrentHp, player.MaxHp, _playerPoints, _playerEnergy);
            }

            if (opponent != null)
            {
                string oChar = opponent.CharacterData != null ? $"{opponent.CharacterData.CharacterName} ({opponent.CharacterData.Role})" : "Rival";
                battleUI.UpdateOpponentHUD(_opponentDisplayName, oChar, opponent.CurrentHp, opponent.MaxHp, _opponentPoints, _opponentEnergy);
            }

            int nextIdx = FindNextAliveIndex(_playerTeam, _playerActiveIndex);
            string nextName = (nextIdx >= 0 && _playerTeam[nextIdx].CharacterData != null)
                ? _playerTeam[nextIdx].CharacterData.CharacterName
                : "None";

            battleUI.UpdateAbilityDeck(player, _playerSuccessfulHits, _playerRageEnergy, nextName);
        }

        #endregion
    }
}
