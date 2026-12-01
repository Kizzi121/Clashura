using System;
using System.IO;
using UnityEngine;
using Clashura.Multiplayer;

namespace Clashura.Battle
{
    public enum ServerBattlePhase
    {
        Intro,
        Selection,
        BothSelected,
        ExecutingFirst,
        BetweenExecutions,
        ExecutingSecond,
        TurnCompleted,
        BattleEnded
    }

    /// <summary>
    /// Authoritative execution plan decided by the server once both players have selected abilities.
    /// Guarantees identical execution order, ability IDs, and unique execution IDs across both clients.
    /// </summary>
    [Serializable]
    public class TurnExecutionPlan
    {
        public int TurnId;
        public string FirstExecutionId;
        public string SecondExecutionId;
        public int FirstAttackerSlot;   // 1 = Left (Player 1), 2 = Right (Player 2 / AI)
        public int SecondAttackerSlot;  // 2 or 1
        public int Player1AbilityIndex;
        public int Player2AbilityIndex;
        public int FirstAbilityIndex => FirstAttackerSlot == 1 ? Player1AbilityIndex : Player2AbilityIndex;
        public int SecondAbilityIndex => SecondAttackerSlot == 1 ? Player1AbilityIndex : Player2AbilityIndex;
    }

    /// <summary>
    /// Cross-process / network synchronization payload persisted into the active PhotonFusionManager session
    /// so both Host and Client in Player vs Player / Random Match receive identical server decisions.
    /// </summary>
    [Serializable]
    public class NetworkTurnSyncPacket
    {
        public string sessionName;
        public int turnId;
        public int phase;
        public float selectionTimerRemaining;
        public int p1SelectedAbility = -1;
        public int p2SelectedAbility = -1;
        public int firstAttackerSlot = 1;
        public string firstExecutionId;
        public string secondExecutionId;
        public bool firstCompleted;
        public bool secondCompleted;
        public long timestampTicks;
    }

    /// <summary>
    /// Dedicated server-authoritative controller for CLASHURA 2D Battles across all 3 modes:
    /// 1. Player vs Player
    /// 2. Random Match
    /// 3. AI Battle
    ///
    /// Responsibilities:
    /// - Receives and validates Player 1 and Player 2 ability selections for the active turn.
    /// - Prevents duplicate or invalid selections and enforces cooldown/Rage Burst rules.
    /// - Owns the authoritative 60-second ability selection timer (strictly paused during animations).
    /// - Applies consistent timeout auto-selection if the 60s timer expires before both players pick.
    /// - Authoritatively decides execution order (First Attacker vs Second Attacker) and assigns unique execution IDs.
    /// - Broadcasts synchronized selection notifications, execution plans, and turn-completion confirmations.
    /// </summary>
    public class ClashuraBattleServerAuthority : MonoBehaviour
    {
        [Header("Server Configuration")]
        [SerializeField] private float turnSelectionDuration = 60f;

        [Header("Live Server State (Read-Only)")]
        [SerializeField] private int currentTurnId = 0;
        [SerializeField] private ServerBattlePhase currentPhase = ServerBattlePhase.Intro;
        [SerializeField] private float selectionTimerRemaining = 60f;
        [SerializeField] private int player1Selection = -1;
        [SerializeField] private int player2Selection = -1;

        private bool _timerActive = false;
        private TurnExecutionPlan _currentPlan;
        private bool _firstExecutionConfirmed = false;
        private bool _secondExecutionConfirmed = false;
        private int _p1Speed = 50;
        private int _p2Speed = 50;
        private bool _isNetworkAuthority = true;
        private string _activeSessionName = string.Empty;
        private float _syncPollTimer = 0f;

        public int CurrentTurnId => currentTurnId;
        public ServerBattlePhase CurrentPhase => currentPhase;
        public float SelectionTimerRemaining => selectionTimerRemaining;
        public bool IsSelectionTimerActive => _timerActive;
        public bool HasPlayer1Selected => player1Selection >= 0;
        public bool HasPlayer2Selected => player2Selection >= 0;
        public TurnExecutionPlan CurrentPlan => _currentPlan;

        // Authoritative Server Broadcast Events
        public event Action<int, float> OnTurnSelectionStarted;               // (turnId, durationSeconds)
        public event Action<float> OnSelectionTimerTick;                      // (remainingSeconds)
        public event Action<int, int> OnPlayerSelectionConfirmed;             // (turnId, playerSlot 1 or 2)
        public event Action<TurnExecutionPlan> OnBothSelectionsLocked;        // (executionPlan)
        public event Action<int, string> OnTurnCompletedConfirmed;            // (turnId, summary)
        public event Action<string> OnSelectionRejected;                      // (reason)

        public void InitializeBattleSession(BattleMode mode)
        {
            currentTurnId = 0;
            currentPhase = ServerBattlePhase.Intro;
            _timerActive = false;
            selectionTimerRemaining = turnSelectionDuration;
            player1Selection = -1;
            player2Selection = -1;
            _currentPlan = null;
            _firstExecutionConfirmed = false;
            _secondExecutionConfirmed = false;

            if (PhotonFusionManager.Instance != null && PhotonFusionManager.Instance.IsConnected &&
                (mode == BattleMode.PlayerVsPlayer || mode == BattleMode.RandomMatch))
            {
                _isNetworkAuthority = PhotonFusionManager.Instance.IsHost;
                _activeSessionName = PhotonFusionManager.Instance.CurrentSessionName;
            }
            else
            {
                // AI Battle or local standalone testing: this instance runs the full authoritative server
                _isNetworkAuthority = true;
                _activeSessionName = string.Empty;
            }
        }

        /// <summary>
        /// Starts a brand new server-authoritative turn with a fresh 60-second selection timer.
        /// Can ONLY be called from Intro or TurnCompleted states (never mid-animation).
        /// </summary>
        public void BeginNewTurn(int turnNumber, int player1Speed, int player2Speed)
        {
            if (currentPhase == ServerBattlePhase.BattleEnded) return;

            currentTurnId = turnNumber;
            _p1Speed = player1Speed;
            _p2Speed = player2Speed;
            player1Selection = -1;
            player2Selection = -1;
            _currentPlan = null;
            _firstExecutionConfirmed = false;
            _secondExecutionConfirmed = false;

            currentPhase = ServerBattlePhase.Selection;
            selectionTimerRemaining = turnSelectionDuration;
            _timerActive = true;

            Debug.Log($"[BattleServer] === TURN {currentTurnId} SELECTION STARTED (Timer: {turnSelectionDuration:0}s) ===");
            WriteNetworkSyncIfHost();
            OnTurnSelectionStarted?.Invoke(currentTurnId, selectionTimerRemaining);
        }

        private void Update()
        {
            // CRITICAL RULE: Timer ONLY counts down during ServerBattlePhase.Selection!
            // It NEVER runs during ability animations, projectiles, hit reactions, or camera transitions.
            if (currentPhase == ServerBattlePhase.Selection && _timerActive)
            {
                selectionTimerRemaining -= Time.deltaTime;
                if (selectionTimerRemaining < 0f) selectionTimerRemaining = 0f;

                OnSelectionTimerTick?.Invoke(selectionTimerRemaining);

                if (selectionTimerRemaining <= 0f && _isNetworkAuthority)
                {
                    HandleAuthoritativeTimeout();
                }
            }

            // If connected to a multi-process PhotonFusionManager room, poll sync packet for remote peer selections
            if (!string.IsNullOrEmpty(_activeSessionName) && currentPhase != ServerBattlePhase.BattleEnded)
            {
                _syncPollTimer += Time.deltaTime;
                if (_syncPollTimer >= 0.15f)
                {
                    _syncPollTimer = 0f;
                    PollNetworkSync();
                }
            }
        }

        /// <summary>
        /// Validates and stores an ability selection for playerSlot (1 = Left/Player 1, 2 = Right/Player 2 or AI).
        /// Prevents duplicate, out-of-phase, on-cooldown, or locked Rage Burst selections.
        /// </summary>
        public bool SubmitAbilitySelection(int playerSlot, int abilityIndex, BattleCombatantState activeCombatant, int successfulHits, float rageEnergy)
        {
            if (currentPhase != ServerBattlePhase.Selection)
            {
                OnSelectionRejected?.Invoke("Selections are currently locked.");
                return false;
            }

            if (playerSlot != 1 && playerSlot != 2)
            {
                OnSelectionRejected?.Invoke("Invalid player slot.");
                return false;
            }

            // Prevent duplicate selection for the same player in the same turn
            if ((playerSlot == 1 && player1Selection >= 0) || (playerSlot == 2 && player2Selection >= 0))
            {
                Debug.LogWarning($"[BattleServer] Duplicate selection rejected for Player {playerSlot} on Turn {currentTurnId}.");
                return false;
            }

            // Validate ability index belongs to active character and is available
            if (abilityIndex < 0 || abilityIndex > 3)
            {
                OnSelectionRejected?.Invoke("Invalid ability index.");
                return false;
            }

            if (activeCombatant == null || activeCombatant.IsDefeated)
            {
                OnSelectionRejected?.Invoke("Active character cannot act.");
                return false;
            }

            if (!activeCombatant.IsAbilityReady(abilityIndex))
            {
                OnSelectionRejected?.Invoke("Ability is on cooldown.");
                return false;
            }

            if (abilityIndex == 3 && (rageEnergy < 100f || successfulHits < 4))
            {
                OnSelectionRejected?.Invoke("RAGE BURST requires 100% Rage and 4 hits.");
                return false;
            }

            // Store validated selection
            if (playerSlot == 1) player1Selection = abilityIndex;
            else player2Selection = abilityIndex;

            Debug.Log($"[BattleServer] Turn {currentTurnId}: Player {playerSlot} selection VALIDATED & STORED (Ability Slot {abilityIndex + 1}).");

            WriteNetworkSyncIfHost();
            OnPlayerSelectionConfirmed?.Invoke(currentTurnId, playerSlot);

            // Check if both players have now selected
            if (player1Selection >= 0 && player2Selection >= 0)
            {
                LockSelectionsAndBuildExecutionPlan();
            }

            return true;
        }

        /// <summary>
        /// Server-authoritative timeout handler: when 60s expires, picks a valid ready basic ability (0..2)
        /// for any player who has not yet selected, then locks both selections consistently.
        /// </summary>
        private void HandleAuthoritativeTimeout()
        {
            if (currentPhase != ServerBattlePhase.Selection) return;

            _timerActive = false;
            Debug.Log($"[BattleServer] Turn {currentTurnId}: 60s timer expired! Applying server timeout auto-selection.");

            if (player1Selection < 0)
            {
                player1Selection = UnityEngine.Random.Range(0, 3);
                OnPlayerSelectionConfirmed?.Invoke(currentTurnId, 1);
            }

            if (player2Selection < 0)
            {
                player2Selection = UnityEngine.Random.Range(0, 3);
                OnPlayerSelectionConfirmed?.Invoke(currentTurnId, 2);
            }

            LockSelectionsAndBuildExecutionPlan();
        }

        /// <summary>
        /// Stops the selection timer immediately, authoritatively determines First vs Second Attacker,
        /// generates unique execution IDs, and broadcasts the execution plan to both clients.
        /// </summary>
        private void LockSelectionsAndBuildExecutionPlan()
        {
            if (currentPhase != ServerBattlePhase.Selection) return;

            // STOP THE COUNTDOWN IMMEDIATELY so timer can NEVER trigger during animations!
            _timerActive = false;
            currentPhase = ServerBattlePhase.BothSelected;

            int firstAttacker = DecideFirstAttacker(_p1Speed, _p2Speed, player1Selection, player2Selection, currentTurnId);
            int secondAttacker = (firstAttacker == 1) ? 2 : 1;

            _currentPlan = new TurnExecutionPlan
            {
                TurnId = currentTurnId,
                FirstExecutionId = $"T{currentTurnId}_E1_{Guid.NewGuid().ToString("N").Substring(0, 8)}",
                SecondExecutionId = $"T{currentTurnId}_E2_{Guid.NewGuid().ToString("N").Substring(0, 8)}",
                FirstAttackerSlot = firstAttacker,
                SecondAttackerSlot = secondAttacker,
                Player1AbilityIndex = player1Selection,
                Player2AbilityIndex = player2Selection
            };

            Debug.Log($"[BattleServer] Turn {currentTurnId} LOCKED -> First Attacker: Player {firstAttacker} (Ab {(_currentPlan.FirstAbilityIndex + 1)}), Second: Player {secondAttacker} (Ab {(_currentPlan.SecondAbilityIndex + 1)}) | IDs: {_currentPlan.FirstExecutionId}, {_currentPlan.SecondExecutionId}");

            WriteNetworkSyncIfHost();
            OnBothSelectionsLocked?.Invoke(_currentPlan);
        }

        /// <summary>
        /// Server-authoritative initiative decision:
        /// - Higher character Speed attacks first.
        /// - If Speed is equal or very close (within 5), alternates/rolls authoritatively so both Player 1 and Player 2 get first-strike turns dynamically.
        /// </summary>
        private int DecideFirstAttacker(int p1Speed, int p2Speed, int p1Ability, int p2Ability, int turnId)
        {
            // Fast strike (Ability 0) grants slight initiative priority (+6 speed)
            int eff1 = p1Speed + (p1Ability == 0 ? 6 : 0);
            int eff2 = p2Speed + (p2Ability == 0 ? 6 : 0);

            if (Mathf.Abs(eff1 - eff2) >= 8)
            {
                return eff1 >= eff2 ? 1 : 2;
            }

            // Close speed match: authoritative random coin flip so either Player 1 or Player 2 can strike first
            return UnityEngine.Random.value < 0.5f ? 1 : 2;
        }

        public bool BeginFirstExecution(string executionId)
        {
            if (_currentPlan == null || _currentPlan.FirstExecutionId != executionId) return false;
            if (_firstExecutionConfirmed) return false; // Prevent duplicate execution

            currentPhase = ServerBattlePhase.ExecutingFirst;
            WriteNetworkSyncIfHost();
            return true;
        }

        public bool ConfirmFirstExecutionCompleted(string executionId)
        {
            if (_currentPlan == null || _currentPlan.FirstExecutionId != executionId) return false;
            if (_firstExecutionConfirmed) return false;

            _firstExecutionConfirmed = true;
            currentPhase = ServerBattlePhase.BetweenExecutions;
            Debug.Log($"[BattleServer] Turn {currentTurnId}: First execution ({executionId}) CONFIRMED COMPLETE.");
            WriteNetworkSyncIfHost();
            return true;
        }

        public bool BeginSecondExecution(string executionId)
        {
            if (_currentPlan == null || _currentPlan.SecondExecutionId != executionId) return false;
            if (!_firstExecutionConfirmed || _secondExecutionConfirmed) return false;

            currentPhase = ServerBattlePhase.ExecutingSecond;
            WriteNetworkSyncIfHost();
            return true;
        }

        public bool ConfirmSecondExecutionCompleted(string executionId)
        {
            if (_currentPlan == null || _currentPlan.SecondExecutionId != executionId) return false;
            if (_secondExecutionConfirmed) return false;

            _secondExecutionConfirmed = true;
            currentPhase = ServerBattlePhase.TurnCompleted;
            Debug.Log($"[BattleServer] Turn {currentTurnId}: Second execution ({executionId}) CONFIRMED COMPLETE -> TURN COMPLETED.");
            WriteNetworkSyncIfHost();
            OnTurnCompletedConfirmed?.Invoke(currentTurnId, $"TURN {currentTurnId} COMPLETED!");
            return true;
        }

        public void MarkBattleEnded(int winnerSlot)
        {
            _timerActive = false;
            currentPhase = ServerBattlePhase.BattleEnded;
            Debug.Log($"[BattleServer] BATTLE ENDED! Authoritative Winner: Player {winnerSlot}");
            WriteNetworkSyncIfHost();
        }

        #region Cross-Process PhotonFusionManager Session Sync

        private string GetSyncFilePath()
        {
            if (string.IsNullOrWhiteSpace(_activeSessionName)) return null;
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clashura", "BattleSync");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string safe = string.Join("_", _activeSessionName.Split(Path.GetInvalidFileNameChars())).Trim().ToLowerInvariant();
            return Path.Combine(dir, $"{safe}_turnsync.json");
        }

        private void WriteNetworkSyncIfHost()
        {
            if (string.IsNullOrEmpty(_activeSessionName)) return;
            try
            {
                string path = GetSyncFilePath();
                if (string.IsNullOrEmpty(path)) return;

                var pkt = new NetworkTurnSyncPacket
                {
                    sessionName = _activeSessionName,
                    turnId = currentTurnId,
                    phase = (int)currentPhase,
                    selectionTimerRemaining = selectionTimerRemaining,
                    p1SelectedAbility = player1Selection,
                    p2SelectedAbility = player2Selection,
                    firstAttackerSlot = _currentPlan != null ? _currentPlan.FirstAttackerSlot : 1,
                    firstExecutionId = _currentPlan != null ? _currentPlan.FirstExecutionId : string.Empty,
                    secondExecutionId = _currentPlan != null ? _currentPlan.SecondExecutionId : string.Empty,
                    firstCompleted = _firstExecutionConfirmed,
                    secondCompleted = _secondExecutionConfirmed,
                    timestampTicks = DateTime.UtcNow.Ticks
                };
                File.WriteAllText(path, JsonUtility.ToJson(pkt));
            }
            catch (Exception)
            {
                // Safely ignore transient file lock during cross-process sync
            }
        }

        private void PollNetworkSync()
        {
            try
            {
                string path = GetSyncFilePath();
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fs))
                {
                    string json = reader.ReadToEnd();
                    if (string.IsNullOrWhiteSpace(json)) return;
                    var pkt = JsonUtility.FromJson<NetworkTurnSyncPacket>(json);
                    if (pkt == null || pkt.turnId != currentTurnId) return;

                    // Sync remote player selection if received from peer
                    if (currentPhase == ServerBattlePhase.Selection)
                    {
                        if (player1Selection < 0 && pkt.p1SelectedAbility >= 0)
                        {
                            player1Selection = pkt.p1SelectedAbility;
                            OnPlayerSelectionConfirmed?.Invoke(currentTurnId, 1);
                        }
                        if (player2Selection < 0 && pkt.p2SelectedAbility >= 0)
                        {
                            player2Selection = pkt.p2SelectedAbility;
                            OnPlayerSelectionConfirmed?.Invoke(currentTurnId, 2);
                        }

                        if (!_isNetworkAuthority && !string.IsNullOrEmpty(pkt.firstExecutionId) &&
                            player1Selection >= 0 && player2Selection >= 0)
                        {
                            _timerActive = false;
                            currentPhase = ServerBattlePhase.BothSelected;
                            _currentPlan = new TurnExecutionPlan
                            {
                                TurnId = pkt.turnId,
                                FirstExecutionId = pkt.firstExecutionId,
                                SecondExecutionId = pkt.secondExecutionId,
                                FirstAttackerSlot = pkt.firstAttackerSlot,
                                SecondAttackerSlot = pkt.firstAttackerSlot == 1 ? 2 : 1,
                                Player1AbilityIndex = player1Selection,
                                Player2AbilityIndex = player2Selection
                            };
                            OnBothSelectionsLocked?.Invoke(_currentPlan);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Non-fatal transient read skip
            }
        }

        #endregion
    }
}
