using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Clashura.Core;
using Clashura.Characters.Data;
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

    public enum TurnActionType
    {
        None = 0,
        Ability = 1,
        Swap = 2,
        Defence = 3
    }

    /// <summary>
    /// Server-tracked active status effect with automatic turn-duration expiry.
    /// Owned exclusively by ClashuraBattleServerAuthority so clients never decide or duplicate effects.
    /// </summary>
    [Serializable]
    public class ActiveStatusEffectInstance
    {
        public string SourceExecutionId;
        public AbilitySpecialEffect EffectType;
        public string DisplayLabel;
        public int RemainingTurns;
        public float Magnitude;
        public int LockedAbilitySlot = -1; // 0..2 for AbilityLock, 3 for UltravioletLock
        public AbilityColor SourceColor;

        public string GetHudBadgeText()
        {
            switch (EffectType)
            {
                case AbilitySpecialEffect.Shield:
                    return $"SHIELD {Mathf.RoundToInt(Magnitude)} ({RemainingTurns}T)";
                case AbilitySpecialEffect.DefenseBreak:
                case AbilitySpecialEffect.ArmorBreak:
                    return $"DEF -{Mathf.RoundToInt(Magnitude * 100f)}% ({RemainingTurns}T)";
                case AbilitySpecialEffect.AbilityLock:
                    return $"LOCK AB{LockedAbilitySlot + 1} ({RemainingTurns}T)";
                case AbilitySpecialEffect.UltravioletLock:
                    return $"UV LOCK ({RemainingTurns}T)";
                case AbilitySpecialEffect.SwapLock:
                    return $"SWAP LOCK ({RemainingTurns}T)";
                case AbilitySpecialEffect.TurnDisruption:
                case AbilitySpecialEffect.Stun:
                    return $"DISRUPTED ({RemainingTurns}T)";
                case AbilitySpecialEffect.EnergyReduction:
                    return $"EN {Mathf.RoundToInt(Magnitude)}/T ({RemainingTurns}T)";
                case AbilitySpecialEffect.DamageOverTime:
                case AbilitySpecialEffect.Burn:
                    return $"DoT -{Mathf.RoundToInt(Magnitude)} ({RemainingTurns}T)";
                default:
                    return $"{DisplayLabel} ({RemainingTurns}T)";
            }
        }
    }

    /// <summary>
    /// Authoritative combat resolution report returned by ClashuraBattleServerAuthority when an ability hits.
    /// </summary>
    [Serializable]
    public class AuthoritativeImpactResult
    {
        public string ExecutionId;
        public bool WasDuplicateIgnored;
        public AbilityColor AbilityColor;
        public string AbilityName;
        public int FinalDamageDealt;
        public int PreDefenceDamage;
        public bool WasDefended;
        public int DefenderGuardScoreBonus;
        public int ShieldAbsorbed;
        public int BonusDrainDamage;
        public int SelfHealAmount;
        public int OpponentEnergyDrained;
        public int ScoreAwarded;
        public bool IsCritical;
        public bool HadColorCounterAdvantage;
        public float AppliedCounterMultiplier = 1f;
        public bool WasColorResisted;
        public float AppliedResistancePercent;
        public string AppliedStatusTag;
        public string SummaryTag;
    }

    /// <summary>
    /// End-of-turn server status tick summary (DoT damage + energy gains + expired effects).
    /// </summary>
    [Serializable]
    public class EndOfTurnStatusSummary
    {
        public int Player1DotDamage;
        public int Player2DotDamage;
        public int Player1EnergyGain;
        public int Player2EnergyGain;
        public bool Player1EnergyReduced;
        public bool Player2EnergyReduced;
        public List<string> ExpiredNotices = new List<string>();
    }

    /// <summary>
    /// Server-validated action submission for a single player in the active turn.
    /// Captures either an offensive Ability (0..3) with its complete AbilityDataSO SOP
    /// OR a SWAP action to rotate to the next alive hero.
    /// </summary>
    [Serializable]
    public class TurnActionSubmission
    {
        public int PlayerSlot;               // 1 = Left (Player 1), 2 = Right (Player 2 / AI)
        public TurnActionType ActionType;    // Ability or Swap
        public int AbilityIndex = -1;        // 0..3 when ActionType == Ability, -1 when Swap
        public string AbilityId;
        public string AbilityName;
        public AbilityColor ColorIdentity = AbilityColor.Yellow;
        public string CharacterId;
        public int ConfiguredBaseDamage;
        public int ConfiguredAbilityPower;
        public int ConfiguredAttackPriority;
        public int ConfiguredEnergyCost;

        public bool IsSubmitted => ActionType != TurnActionType.None;
    }

    /// <summary>
    /// A single authoritative step in the server's ordered turn execution sequence.
    /// Protected by a unique ExecutionId to prevent duplicate swaps, attacks, damage, or status effects.
    /// </summary>
    [Serializable]
    public class PlannedTurnStep
    {
        public string ExecutionId;
        public int ActorSlot;                // 1 = Player 1, 2 = Player 2 / AI
        public TurnActionType ActionType;    // Swap or Ability
        public int AbilityIndex = -1;        // 0..3 if Ability, -1 if Swap
        public string AbilityId;
        public string AbilityName;
        public AbilityColor ColorIdentity = AbilityColor.Yellow;
        public int ConfiguredBaseDamage;
        public int ConfiguredAbilityPower;
        public int ConfiguredAttackPriority;
        public int ConfiguredEnergyCost;
    }

    /// <summary>
    /// Authoritative execution plan decided by the server once both players have submitted actions
    /// (or after the 60s timeout resolves).
    ///
    /// Strict Priority Order:
    /// 1. ALL selected SWAP actions first (Player 1 first, then Player 2 if both swap).
    /// 2. Selected offensive abilities second (higher configured AbilityPower/AttackPriority first).
    /// </summary>
    [Serializable]
    public class TurnExecutionPlan
    {
        public int TurnId;
        public PlannedTurnStep Step1;
        public PlannedTurnStep Step2;
        public string PriorityReason;

        // Backward-compatible accessors
        public string FirstExecutionId => Step1 != null ? Step1.ExecutionId : string.Empty;
        public string SecondExecutionId => Step2 != null ? Step2.ExecutionId : string.Empty;
        public int FirstAttackerSlot => Step1 != null ? Step1.ActorSlot : 1;
        public int SecondAttackerSlot => Step2 != null ? Step2.ActorSlot : 2;
        public int FirstAbilityIndex => Step1 != null ? Step1.AbilityIndex : -1;
        public int SecondAbilityIndex => Step2 != null ? Step2.AbilityIndex : -1;
    }

    /// <summary>
    /// Cross-process / network synchronization payload persisted into the active PhotonFusionManager session
    /// so both Host and Client in Player vs Player / Random Match receive identical server decisions,
    /// color counters, scores, energy, and active status effects.
    /// </summary>
    [Serializable]
    public class NetworkTurnSyncPacket
    {
        public string sessionName;
        public int turnId;
        public int phase;
        public float selectionTimerRemaining;

        public int p1ActionType = 0;
        public int p1AbilityIndex = -1;
        public int p1Color = 0;
        public int p1Power = 0;
        public int p1Priority = 0;
        public int p1BaseDamage = 0;
        public string p1AbilityName;

        public int p2ActionType = 0;
        public int p2AbilityIndex = -1;
        public int p2Color = 0;
        public int p2Power = 0;
        public int p2Priority = 0;
        public int p2BaseDamage = 0;
        public string p2AbilityName;

        public int step1ActorSlot = 1;
        public int step1ActionType = 0;
        public int step1AbilityIndex = -1;
        public int step1Color = 0;
        public int step1Power = 0;
        public int step1Priority = 0;
        public int step1BaseDamage = 0;
        public string step1AbilityName;
        public string step1ExecutionId;

        public int step2ActorSlot = 2;
        public int step2ActionType = 0;
        public int step2AbilityIndex = -1;
        public int step2Color = 0;
        public int step2Power = 0;
        public int step2Priority = 0;
        public int step2BaseDamage = 0;
        public string step2AbilityName;
        public string step2ExecutionId;

        public string p1StatusSerialized;
        public string p2StatusSerialized;
        public string priorityReason;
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
    /// Authoritative Responsibilities:
    /// - Validates ability & SWAP selections against SOP rules, cooldowns, energy costs,
    ///   Ability Lock, Swap Lock, and Ultraviolet Lock.
    /// - Reads character-specific AbilityDataSO SOPs for Color Identity, Base Damage, Ability Power,
    ///   Counter Colors, Counter Multipliers, Resistance Values, and Special Effects.
    /// - Resolves color-counter damage + existing combat rules + all 12 Special Effects (A-L)
    ///   with duplicate-application guards via unique Execution IDs.
    /// - Tracks status effect durations across turns, executes DoT ticks, and applies normal (+125)
    ///   or reduced (e.g. +25) turn energy gains automatically.
    /// - Preserves strict SWAP-first and Ability-Power priority execution order.
    /// </summary>
    public class ClashuraBattleServerAuthority : MonoBehaviour
    {
        public const int NormalTurnEnergyGain = 125;
        public const int MaxBattleEnergy = 500;

        [Header("Server Configuration")]
        [SerializeField] private float turnSelectionDuration = 60f;

        [Header("Live Server State (Read-Only)")]
        [SerializeField] private int currentTurnId = 0;
        [SerializeField] private ServerBattlePhase currentPhase = ServerBattlePhase.Intro;
        [SerializeField] private float selectionTimerRemaining = 60f;
        [SerializeField] private TurnActionSubmission player1Submission = new TurnActionSubmission { PlayerSlot = 1 };
        [SerializeField] private TurnActionSubmission player2Submission = new TurnActionSubmission { PlayerSlot = 2 };

        // Server-Authoritative Status Effects (Player 1 and Player 2)
        private readonly List<ActiveStatusEffectInstance> _p1Statuses = new List<ActiveStatusEffectInstance>();
        private readonly List<ActiveStatusEffectInstance> _p2Statuses = new List<ActiveStatusEffectInstance>();
        private readonly HashSet<string> _resolvedImpactExecutionIds = new HashSet<string>();

        // Server-Authoritative Defence Stance (reduces NEXT incoming attack of ANY type to 25% damage, then auto-deactivates)
        private bool _p1DefenceActive = false;
        private bool _p2DefenceActive = false;

        private bool _timerActive = false;
        private TurnExecutionPlan _currentPlan;
        private bool _firstExecutionConfirmed = false;
        private bool _secondExecutionConfirmed = false;
        private BattleCombatantState _p1ActiveCombatant;
        private BattleCombatantState _p2ActiveCombatant;
        private int _p1Speed = 50;
        private int _p2Speed = 50;
        private bool _isNetworkAuthority = true;
        private string _activeSessionName = string.Empty;
        private float _syncPollTimer = 0f;

        public int CurrentTurnId => currentTurnId;
        public ServerBattlePhase CurrentPhase => currentPhase;
        public float SelectionTimerRemaining => selectionTimerRemaining;
        public bool IsSelectionTimerActive => _timerActive;
        public bool HasPlayer1Selected => player1Submission != null && player1Submission.IsSubmitted;
        public bool HasPlayer2Selected => player2Submission != null && player2Submission.IsSubmitted;
        public TurnActionSubmission Player1Submission => player1Submission;
        public TurnActionSubmission Player2Submission => player2Submission;
        public TurnExecutionPlan CurrentPlan => _currentPlan;
        public IReadOnlyList<ActiveStatusEffectInstance> Player1Statuses => _p1Statuses;
        public IReadOnlyList<ActiveStatusEffectInstance> Player2Statuses => _p2Statuses;
        public bool IsPlayer1DefenceActive => _p1DefenceActive;
        public bool IsPlayer2DefenceActive => _p2DefenceActive;
        public bool IsDefenceActive(int playerSlot) => playerSlot == 1 ? _p1DefenceActive : _p2DefenceActive;

        // Authoritative Server Broadcast Events
        public event Action<int, float> OnTurnSelectionStarted;                         // (turnId, durationSeconds)
        public event Action<float> OnSelectionTimerTick;                                // (remainingSeconds)
        public event Action<int, int, TurnActionType> OnPlayerSelectionConfirmed;       // (turnId, playerSlot 1 or 2, actionType)
        public event Action<TurnExecutionPlan> OnBothSelectionsLocked;                  // (executionPlan)
        public event Action<int, string> OnTurnCompletedConfirmed;                      // (turnId, summary)
        public event Action<string> OnSelectionRejected;                                // (reason)

        public void InitializeBattleSession(BattleMode mode)
        {
            currentTurnId = 0;
            currentPhase = ServerBattlePhase.Intro;
            _timerActive = false;
            selectionTimerRemaining = turnSelectionDuration;
            player1Submission = new TurnActionSubmission { PlayerSlot = 1, ActionType = TurnActionType.None };
            player2Submission = new TurnActionSubmission { PlayerSlot = 2, ActionType = TurnActionType.None };
            _currentPlan = null;
            _firstExecutionConfirmed = false;
            _secondExecutionConfirmed = false;
            _p1Statuses.Clear();
            _p2Statuses.Clear();
            _resolvedImpactExecutionIds.Clear();
            _p1DefenceActive = false;
            _p2DefenceActive = false;

            if (PhotonFusionManager.Instance != null && PhotonFusionManager.Instance.IsConnected &&
                (mode == BattleMode.PlayerVsPlayer || mode == BattleMode.RandomMatch))
            {
                _isNetworkAuthority = PhotonFusionManager.Instance.IsHost;
                _activeSessionName = PhotonFusionManager.Instance.CurrentSessionName;
            }
            else
            {
                _isNetworkAuthority = true;
                _activeSessionName = string.Empty;
            }
        }

        public void BeginNewTurn(int turnNumber, BattleCombatantState p1Combatant, BattleCombatantState p2Combatant)
        {
            if (currentPhase == ServerBattlePhase.BattleEnded) return;

            currentTurnId = turnNumber;
            _p1ActiveCombatant = p1Combatant;
            _p2ActiveCombatant = p2Combatant;
            _p1Speed = p1Combatant?.CharacterData != null ? p1Combatant.CharacterData.BaseStats.Speed : 50;
            _p2Speed = p2Combatant?.CharacterData != null ? p2Combatant.CharacterData.BaseStats.Speed : 50;

            player1Submission = new TurnActionSubmission { PlayerSlot = 1, ActionType = TurnActionType.None };
            player2Submission = new TurnActionSubmission { PlayerSlot = 2, ActionType = TurnActionType.None };
            _currentPlan = null;
            _firstExecutionConfirmed = false;
            _secondExecutionConfirmed = false;

            currentPhase = ServerBattlePhase.Selection;
            selectionTimerRemaining = turnSelectionDuration;
            _timerActive = true;

            Debug.Log($"[BattleServer] === TURN {currentTurnId} SELECTION STARTED (Timer: {turnSelectionDuration:0}s | P1 Statuses: {_p1Statuses.Count} | P2 Statuses: {_p2Statuses.Count}) ===");
            WriteNetworkSyncIfHost();
            OnTurnSelectionStarted?.Invoke(currentTurnId, selectionTimerRemaining);
        }

        public void BeginNewTurn(int turnNumber, int player1Speed, int player2Speed)
        {
            if (currentPhase == ServerBattlePhase.BattleEnded) return;
            _p1Speed = player1Speed;
            _p2Speed = player2Speed;
            BeginNewTurn(turnNumber, _p1ActiveCombatant, _p2ActiveCombatant);
        }

        private void Update()
        {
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

        #region Status Effect Queries (Used by Server Validation & UI Readout)

        private List<ActiveStatusEffectInstance> GetStatusList(int playerSlot) => playerSlot == 1 ? _p1Statuses : _p2Statuses;

        public IReadOnlyList<ActiveStatusEffectInstance> GetPlayerStatuses(int playerSlot) => GetStatusList(playerSlot);

        public bool IsAbilitySlotLocked(int playerSlot, int abilityIndex, out int turnsRemaining)
        {
            turnsRemaining = 0;
            var list = GetStatusList(playerSlot);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].EffectType == AbilitySpecialEffect.AbilityLock && list[i].LockedAbilitySlot == abilityIndex && list[i].RemainingTurns > 0)
                {
                    turnsRemaining = list[i].RemainingTurns;
                    return true;
                }
            }
            return false;
        }

        public bool IsUltravioletLocked(int playerSlot, out int turnsRemaining)
        {
            turnsRemaining = 0;
            var list = GetStatusList(playerSlot);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].EffectType == AbilitySpecialEffect.UltravioletLock && list[i].RemainingTurns > 0)
                {
                    turnsRemaining = list[i].RemainingTurns;
                    return true;
                }
            }
            return false;
        }

        public bool IsSwapLocked(int playerSlot, out int turnsRemaining)
        {
            turnsRemaining = 0;
            var list = GetStatusList(playerSlot);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].EffectType == AbilitySpecialEffect.SwapLock && list[i].RemainingTurns > 0)
                {
                    turnsRemaining = list[i].RemainingTurns;
                    return true;
                }
            }
            return false;
        }

        public float GetActiveDefenseBreakPercent(int playerSlot)
        {
            float maxBreak = 0f;
            var list = GetStatusList(playerSlot);
            for (int i = 0; i < list.Count; i++)
            {
                if ((list[i].EffectType == AbilitySpecialEffect.DefenseBreak || list[i].EffectType == AbilitySpecialEffect.ArmorBreak) && list[i].RemainingTurns > 0)
                {
                    maxBreak = Mathf.Max(maxBreak, list[i].Magnitude);
                }
            }
            return Mathf.Clamp(maxBreak, 0f, 0.70f);
        }

        public int GetActiveShieldAmount(int playerSlot)
        {
            int total = 0;
            var list = GetStatusList(playerSlot);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].EffectType == AbilitySpecialEffect.Shield && list[i].RemainingTurns > 0 && list[i].Magnitude > 0f)
                {
                    total += Mathf.RoundToInt(list[i].Magnitude);
                }
            }
            return total;
        }

        public int GetTurnEnergyGainForPlayer(int playerSlot, out bool isReduced)
        {
            isReduced = false;
            int gain = NormalTurnEnergyGain;
            var list = GetStatusList(playerSlot);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].EffectType == AbilitySpecialEffect.EnergyReduction && list[i].RemainingTurns > 0)
                {
                    int reduced = Mathf.Clamp(Mathf.RoundToInt(list[i].Magnitude), 10, NormalTurnEnergyGain - 10);
                    if (reduced < gain)
                    {
                        gain = reduced;
                        isReduced = true;
                    }
                }
            }
            return gain;
        }

        /// <summary>
        /// Checks and consumes an active Turn Disruption (skip next action) effect right before a player's step executes.
        /// </summary>
        public bool ConsumeTurnDisruption(int playerSlot, out string label)
        {
            label = string.Empty;
            var list = GetStatusList(playerSlot);
            for (int i = 0; i < list.Count; i++)
            {
                if ((list[i].EffectType == AbilitySpecialEffect.TurnDisruption || list[i].EffectType == AbilitySpecialEffect.Stun) && list[i].RemainingTurns > 0)
                {
                    label = string.IsNullOrEmpty(list[i].DisplayLabel) ? "TURN DISRUPTED" : list[i].DisplayLabel;
                    list[i].RemainingTurns--;
                    if (list[i].RemainingTurns <= 0) list.RemoveAt(i);
                    Debug.Log($"[BattleServer] Turn {currentTurnId}: Player {playerSlot} action SKIPPED due to {label}!");
                    return true;
                }
            }
            return false;
        }

        #endregion

        #region Selection Validation & Authoritative Plan Builder

        public bool SubmitAbilitySelection(int playerSlot, int abilityIndex, BattleCombatantState activeCombatant, int successfulHits, float rageEnergy, int currentEnergy = 500)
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

            if ((playerSlot == 1 && HasPlayer1Selected) || (playerSlot == 2 && HasPlayer2Selected))
            {
                Debug.LogWarning($"[BattleServer] Duplicate action rejected for Player {playerSlot} on Turn {currentTurnId}.");
                return false;
            }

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

            // Server validation: Ability Lock
            if (IsAbilitySlotLocked(playerSlot, abilityIndex, out int lockTurns))
            {
                OnSelectionRejected?.Invoke($"Ability {abilityIndex + 1} is LOCKED for {lockTurns} turn(s)!");
                return false;
            }

            // Server validation: Ultraviolet Lock (blocks Ability 4 even at 100% Rage/Energy!)
            if (abilityIndex == 3 && IsUltravioletLocked(playerSlot, out int uvLockTurns))
            {
                OnSelectionRejected?.Invoke($"ULTRAVIOLET Ability 4 is LOCKED for {uvLockTurns} turn(s)!");
                return false;
            }

            if (!activeCombatant.IsAbilityReady(abilityIndex))
            {
                OnSelectionRejected?.Invoke("Ability is on cooldown.");
                return false;
            }

            if (abilityIndex == 3 && (rageEnergy < 100f || successfulHits < 4))
            {
                OnSelectionRejected?.Invoke("ULTRAVIOLET RAGE BURST requires 100% Rage and 4 hits.");
                return false;
            }

            // Server validation: Energy Cost (unless no ready basic ability is affordable — allows cheapest ready basic so match never deadlocks)
            AbilityDataSO ab = (activeCombatant.Abilities != null && abilityIndex < activeCombatant.Abilities.Length) ? activeCombatant.Abilities[abilityIndex] : null;
            int cost = ab != null ? ab.EnergyCost : (abilityIndex == 3 ? 160 : 45);
            if (currentEnergy < cost)
            {
                bool anyBasicAffordable = false;
                for (int i = 0; i < 3; i++)
                {
                    if (activeCombatant.IsAbilityReady(i) && !IsAbilitySlotLocked(playerSlot, i, out _))
                    {
                        int c = activeCombatant.Abilities[i] != null ? activeCombatant.Abilities[i].EnergyCost : 45;
                        if (currentEnergy >= c) { anyBasicAffordable = true; break; }
                    }
                }
                if (abilityIndex == 3 || anyBasicAffordable)
                {
                    OnSelectionRejected?.Invoke($"Not enough Energy! Need {cost} EN (have {currentEnergy}).");
                    return false;
                }
            }

            TurnActionSubmission sub = BuildAbilitySubmission(playerSlot, abilityIndex, activeCombatant);
            StoreSubmissionAndCheckLock(sub);
            return true;
        }

        public bool SubmitSwapSelection(int playerSlot, BattleCombatantState activeCombatant, bool hasAliveReserve)
        {
            if (currentPhase != ServerBattlePhase.Selection)
            {
                OnSelectionRejected?.Invoke("Cannot SWAP while actions are locked or executing.");
                return false;
            }

            if (playerSlot != 1 && playerSlot != 2)
            {
                OnSelectionRejected?.Invoke("Invalid player slot.");
                return false;
            }

            if ((playerSlot == 1 && HasPlayer1Selected) || (playerSlot == 2 && HasPlayer2Selected))
            {
                Debug.LogWarning($"[BattleServer] Duplicate SWAP rejected for Player {playerSlot} on Turn {currentTurnId}.");
                return false;
            }

            // Server validation: Swap Lock
            if (IsSwapLocked(playerSlot, out int swapLockTurns))
            {
                OnSelectionRejected?.Invoke($"SWAP is LOCKED for {swapLockTurns} turn(s)!");
                return false;
            }

            if (!hasAliveReserve)
            {
                OnSelectionRejected?.Invoke("No reserve hero available to SWAP!");
                return false;
            }

            var sub = new TurnActionSubmission
            {
                PlayerSlot = playerSlot,
                ActionType = TurnActionType.Swap,
                AbilityIndex = -1,
                AbilityId = "ACTION_SWAP",
                AbilityName = "SWAP HERO",
                ColorIdentity = AbilityColor.Ultraviolet,
                CharacterId = activeCombatant != null ? activeCombatant.CharacterId : string.Empty,
                ConfiguredBaseDamage = 0,
                ConfiguredAbilityPower = 9999,
                ConfiguredAttackPriority = 9999,
                ConfiguredEnergyCost = 0
            };

            StoreSubmissionAndCheckLock(sub);
            return true;
        }

        /// <summary>
        /// Validates and stores a server-controlled DEFENCE action for playerSlot (1 or 2).
        /// Defence activates BEFORE offensive abilities in the turn, reduces the NEXT incoming attack
        /// of ANY type to 25% damage (75% reduction) while softening punishment, and automatically deactivates on hit.
        /// </summary>
        public bool SubmitDefenceSelection(int playerSlot, BattleCombatantState activeCombatant)
        {
            if (currentPhase != ServerBattlePhase.Selection)
            {
                OnSelectionRejected?.Invoke("Cannot activate DEFENCE while actions are locked.");
                return false;
            }

            if (playerSlot != 1 && playerSlot != 2)
            {
                OnSelectionRejected?.Invoke("Invalid player slot.");
                return false;
            }

            if ((playerSlot == 1 && HasPlayer1Selected) || (playerSlot == 2 && HasPlayer2Selected))
            {
                Debug.LogWarning($"[BattleServer] Duplicate DEFENCE rejected for Player {playerSlot} on Turn {currentTurnId}.");
                return false;
            }

            if (activeCombatant == null || activeCombatant.IsDefeated)
            {
                OnSelectionRejected?.Invoke("Active character cannot defend.");
                return false;
            }

            if (IsDefenceActive(playerSlot))
            {
                OnSelectionRejected?.Invoke("DEFENCE is already active for the next incoming attack!");
                return false;
            }

            var sub = new TurnActionSubmission
            {
                PlayerSlot = playerSlot,
                ActionType = TurnActionType.Defence,
                AbilityIndex = -1,
                AbilityId = "ACTION_DEFENCE",
                AbilityName = "DEFENCE STANCE",
                ColorIdentity = AbilityColor.Blue,
                CharacterId = activeCombatant.CharacterId,
                ConfiguredBaseDamage = 0,
                ConfiguredAbilityPower = 8888, // Executes after SWAP (9999) and strictly BEFORE any offensive ability!
                ConfiguredAttackPriority = 8888,
                ConfiguredEnergyCost = 0
            };

            StoreSubmissionAndCheckLock(sub);
            return true;
        }

        /// <summary>
        /// Activates the server-authoritative Defence stance for playerSlot (reduces next incoming attack to 25% damage).
        /// </summary>
        public void ActivateDefenceStance(int playerSlot, string executionId)
        {
            if (playerSlot == 1) _p1DefenceActive = true;
            else _p2DefenceActive = true;

            Debug.Log($"[BattleServer] Turn {currentTurnId} ({executionId}): Player {playerSlot} DEFENCE ACTIVATED (Next incoming attack reduced by 75% -> 25% damage!).");
            WriteNetworkSyncIfHost();
        }

        /// <summary>
        /// Automatically deactivates Defence stance immediately after it absorbs an incoming attack.
        /// </summary>
        private void DeactivateDefenceStance(int playerSlot)
        {
            if (playerSlot == 1) _p1DefenceActive = false;
            else _p2DefenceActive = false;
        }

        private TurnActionSubmission BuildAbilitySubmission(int playerSlot, int abilityIndex, BattleCombatantState activeCombatant)
        {
            AbilityDataSO ab = (activeCombatant != null && activeCombatant.Abilities != null && abilityIndex >= 0 && abilityIndex < activeCombatant.Abilities.Length)
                ? activeCombatant.Abilities[abilityIndex]
                : null;

            AbilityColor col = ab != null
                ? ab.ColorIdentity
                : (abilityIndex == 0 ? AbilityColor.Yellow : abilityIndex == 1 ? AbilityColor.Red : abilityIndex == 2 ? AbilityColor.Green : AbilityColor.Ultraviolet);
            if (abilityIndex == 3) col = AbilityColor.Ultraviolet;

            int cfgDmg = ab != null ? ab.BaseDamage : (abilityIndex == 3 ? 260 : 100 + abilityIndex * 20);
            int cfgPwr = ab != null ? ab.AbilityPower : (abilityIndex == 3 ? 280 : 105 + abilityIndex * 20);
            int cfgPri = ab != null ? ab.AttackPriority : (abilityIndex == 3 ? 30 : 12 + abilityIndex * 2);
            int cfgCost = ab != null ? ab.EnergyCost : (abilityIndex == 3 ? 160 : 45 + abilityIndex * 15);
            string abId = ab != null && !string.IsNullOrEmpty(ab.AbilityId) ? ab.AbilityId : $"ab_slot_{abilityIndex + 1}";
            string abName = ab != null && !string.IsNullOrEmpty(ab.AbilityName) ? ab.AbilityName : $"Ability {abilityIndex + 1}";

            if (abilityIndex == 3 && activeCombatant != null && activeCombatant.Abilities != null)
            {
                int maxBasicDmg = 0;
                int maxBasicPwr = 0;
                for (int i = 0; i < 3; i++)
                {
                    if (activeCombatant.Abilities[i] != null)
                    {
                        maxBasicDmg = Mathf.Max(maxBasicDmg, activeCombatant.Abilities[i].BaseDamage);
                        maxBasicPwr = Mathf.Max(maxBasicPwr, activeCombatant.Abilities[i].AbilityPower);
                    }
                }
                if (cfgDmg <= maxBasicDmg) cfgDmg = maxBasicDmg + 80;
                if (cfgPwr <= maxBasicPwr) cfgPwr = maxBasicPwr + 90;
            }

            return new TurnActionSubmission
            {
                PlayerSlot = playerSlot,
                ActionType = TurnActionType.Ability,
                AbilityIndex = abilityIndex,
                AbilityId = abId,
                AbilityName = abName,
                ColorIdentity = col,
                CharacterId = activeCombatant != null ? activeCombatant.CharacterId : string.Empty,
                ConfiguredBaseDamage = cfgDmg,
                ConfiguredAbilityPower = cfgPwr,
                ConfiguredAttackPriority = cfgPri,
                ConfiguredEnergyCost = cfgCost
            };
        }

        private void StoreSubmissionAndCheckLock(TurnActionSubmission sub)
        {
            if (sub.PlayerSlot == 1) player1Submission = sub;
            else player2Submission = sub;

            string actionDesc = sub.ActionType == TurnActionType.Swap
                ? "SWAP HERO"
                : sub.ActionType == TurnActionType.Defence
                    ? "DEFENCE STANCE (-75% Next Incoming Attack)"
                    : $"Ability {sub.AbilityIndex + 1} [{sub.AbilityName} | {sub.ColorIdentity}] (Pwr={sub.ConfiguredAbilityPower}, Pri={sub.ConfiguredAttackPriority}, BaseDmg={sub.ConfiguredBaseDamage}, Cost={sub.ConfiguredEnergyCost})";

            Debug.Log($"[BattleServer] Turn {currentTurnId}: Player {sub.PlayerSlot} action VALIDATED & STORED -> {actionDesc}");

            WriteNetworkSyncIfHost();
            OnPlayerSelectionConfirmed?.Invoke(currentTurnId, sub.PlayerSlot, sub.ActionType);

            if (HasPlayer1Selected && HasPlayer2Selected)
            {
                LockSelectionsAndBuildExecutionPlan();
            }
        }

        private void HandleAuthoritativeTimeout()
        {
            if (currentPhase != ServerBattlePhase.Selection) return;

            _timerActive = false;
            Debug.Log($"[BattleServer] Turn {currentTurnId}: 60s timer expired! Applying server timeout auto-selection.");

            if (!HasPlayer1Selected)
            {
                int autoSlot = PickReadyUnlockedBasicAbility(1, _p1ActiveCombatant);
                player1Submission = BuildAbilitySubmission(1, autoSlot, _p1ActiveCombatant);
                OnPlayerSelectionConfirmed?.Invoke(currentTurnId, 1, TurnActionType.Ability);
            }

            if (!HasPlayer2Selected)
            {
                int autoSlot = PickReadyUnlockedBasicAbility(2, _p2ActiveCombatant);
                player2Submission = BuildAbilitySubmission(2, autoSlot, _p2ActiveCombatant);
                OnPlayerSelectionConfirmed?.Invoke(currentTurnId, 2, TurnActionType.Ability);
            }

            LockSelectionsAndBuildExecutionPlan();
        }

        private int PickReadyUnlockedBasicAbility(int playerSlot, BattleCombatantState combatant)
        {
            List<int> candidates = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                if (!IsAbilitySlotLocked(playerSlot, i, out _) && (combatant == null || combatant.IsAbilityReady(i)))
                {
                    candidates.Add(i);
                }
            }
            if (candidates.Count == 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (!IsAbilitySlotLocked(playerSlot, i, out _)) candidates.Add(i);
                }
            }
            return candidates.Count > 0 ? candidates[UnityEngine.Random.Range(0, candidates.Count)] : 0;
        }

        private void LockSelectionsAndBuildExecutionPlan()
        {
            if (currentPhase != ServerBattlePhase.Selection) return;

            _timerActive = false;
            currentPhase = ServerBattlePhase.BothSelected;

            bool p1Swap = player1Submission.ActionType == TurnActionType.Swap;
            bool p2Swap = player2Submission.ActionType == TurnActionType.Swap;
            bool p1Def = player1Submission.ActionType == TurnActionType.Defence;
            bool p2Def = player2Submission.ActionType == TurnActionType.Defence;

            TurnActionSubmission firstSub;
            TurnActionSubmission secondSub;
            string reason;

            if (p1Swap && p2Swap)
            {
                firstSub = player1Submission;
                secondSub = player2Submission;
                reason = "CASE C (BOTH SWAP): Player 1 swaps first, then Player 2 swaps second.";
            }
            else if (p1Swap)
            {
                firstSub = player1Submission;
                secondSub = player2Submission;
                reason = $"CASE A (P1 SWAP FIRST): Player 1 swaps before Player 2's {player2Submission.AbilityName}.";
            }
            else if (p2Swap)
            {
                firstSub = player2Submission;
                secondSub = player1Submission;
                reason = $"CASE B (P2 SWAP FIRST): Player 2 swaps before Player 1's {player1Submission.AbilityName}.";
            }
            else if (p1Def && p2Def)
            {
                firstSub = player1Submission;
                secondSub = player2Submission;
                reason = "BOTH DEFENCE: Player 1 activates Defence first, then Player 2 activates Defence.";
            }
            else if (p1Def)
            {
                firstSub = player1Submission;
                secondSub = player2Submission;
                reason = $"DEFENCE FIRST: Player 1 activates Defence (-75% DMG) before Player 2's {player2Submission.AbilityName}.";
            }
            else if (p2Def)
            {
                firstSub = player2Submission;
                secondSub = player1Submission;
                reason = $"DEFENCE FIRST: Player 2 activates Defence (-75% DMG) before Player 1's {player1Submission.AbilityName}.";
            }
            else
            {
                int winnerSlot = DecideHigherPriorityAbility(player1Submission, player2Submission, out reason);
                firstSub = winnerSlot == 1 ? player1Submission : player2Submission;
                secondSub = winnerSlot == 1 ? player2Submission : player1Submission;
            }

            _currentPlan = new TurnExecutionPlan
            {
                TurnId = currentTurnId,
                PriorityReason = reason,
                Step1 = CreatePlannedStep(firstSub, 1),
                Step2 = CreatePlannedStep(secondSub, 2)
            };

            Debug.Log($"[BattleServer] Turn {currentTurnId} PLAN LOCKED | {reason}\n" +
                      $"  -> STEP 1 ({_currentPlan.Step1.ExecutionId}): P{_currentPlan.Step1.ActorSlot} {_currentPlan.Step1.ActionType} [{_currentPlan.Step1.AbilityName} | {_currentPlan.Step1.ColorIdentity}] (Pwr={_currentPlan.Step1.ConfiguredAbilityPower})\n" +
                      $"  -> STEP 2 ({_currentPlan.Step2.ExecutionId}): P{_currentPlan.Step2.ActorSlot} {_currentPlan.Step2.ActionType} [{_currentPlan.Step2.AbilityName} | {_currentPlan.Step2.ColorIdentity}] (Pwr={_currentPlan.Step2.ConfiguredAbilityPower})");

            WriteNetworkSyncIfHost();
            OnBothSelectionsLocked?.Invoke(_currentPlan);
        }

        private PlannedTurnStep CreatePlannedStep(TurnActionSubmission sub, int stepOrder)
        {
            string tag = sub.ActionType == TurnActionType.Swap ? "SWAP"
                : sub.ActionType == TurnActionType.Defence ? "DEF"
                : "AB";
            return new PlannedTurnStep
            {
                ExecutionId = $"T{currentTurnId}_S{stepOrder}_{tag}_P{sub.PlayerSlot}_{Guid.NewGuid().ToString("N").Substring(0, 8)}",
                ActorSlot = sub.PlayerSlot,
                ActionType = sub.ActionType,
                AbilityIndex = sub.AbilityIndex,
                AbilityId = sub.AbilityId,
                AbilityName = sub.AbilityName,
                ColorIdentity = sub.ColorIdentity,
                ConfiguredBaseDamage = sub.ConfiguredBaseDamage,
                ConfiguredAbilityPower = sub.ConfiguredAbilityPower,
                ConfiguredAttackPriority = sub.ConfiguredAttackPriority,
                ConfiguredEnergyCost = sub.ConfiguredEnergyCost
            };
        }

        private int DecideHigherPriorityAbility(TurnActionSubmission p1, TurnActionSubmission p2, out string reason)
        {
            if (p1.ConfiguredAbilityPower != p2.ConfiguredAbilityPower)
            {
                int first = p1.ConfiguredAbilityPower > p2.ConfiguredAbilityPower ? 1 : 2;
                reason = $"CASE D (POWER PRIORITY): Player {first} has higher Ability Power (P1={p1.ConfiguredAbilityPower} vs P2={p2.ConfiguredAbilityPower}).";
                return first;
            }
            if (p1.ConfiguredAttackPriority != p2.ConfiguredAttackPriority)
            {
                int first = p1.ConfiguredAttackPriority > p2.ConfiguredAttackPriority ? 1 : 2;
                reason = $"CASE D (ATTACK PRIORITY): Player {first} wins priority tie (P1 Pri={p1.ConfiguredAttackPriority} vs P2 Pri={p2.ConfiguredAttackPriority}).";
                return first;
            }
            if (p1.ConfiguredBaseDamage != p2.ConfiguredBaseDamage)
            {
                int first = p1.ConfiguredBaseDamage > p2.ConfiguredBaseDamage ? 1 : 2;
                reason = $"CASE D (BASE DAMAGE TIE-BREAK): Player {first} wins (P1 Dmg={p1.ConfiguredBaseDamage} vs P2 Dmg={p2.ConfiguredBaseDamage}).";
                return first;
            }
            if (_p1Speed != _p2Speed)
            {
                int first = _p1Speed > _p2Speed ? 1 : 2;
                reason = $"CASE D (SPEED TIE-BREAK): Player {first} wins (P1 Spd={_p1Speed} vs P2 Spd={_p2Speed}).";
                return first;
            }
            int coin = UnityEngine.Random.value < 0.5f ? 1 : 2;
            reason = $"CASE D (SERVER TIE-BREAK): Equal power & speed -> Server selected Player {coin} first.";
            return coin;
        }

        #endregion

        #region Server-Authoritative Counter, Damage & Special Effect Resolution

        /// <summary>
        /// Authoritatively calculates final damage using the character's AbilityDataSO SOP:
        ///   Base Damage + Character Ability Power + Color Counter Modifier - Color Resistance + Existing Combat Modifiers (Atk, Crit, Defense, Defense Break, Shield)
        /// Applies all configured Special Effects (A-L) with duplicate-application protection via ExecutionId.
        /// </summary>
        public AuthoritativeImpactResult ResolveAuthoritativeImpact(
            string executionId,
            int attackerSlot,
            int defenderSlot,
            BattleCombatantState attacker,
            BattleCombatantState defender,
            int abilityIndex,
            ref int defenderEnergy)
        {
            var result = new AuthoritativeImpactResult { ExecutionId = executionId };

            // Prevent duplicate damage or effect application if the same ExecutionId is received twice!
            if (string.IsNullOrEmpty(executionId) || !_resolvedImpactExecutionIds.Add(executionId))
            {
                result.WasDuplicateIgnored = true;
                Debug.LogWarning($"[BattleServer] Duplicate impact ignored for ExecutionId: {executionId}");
                return result;
            }

            if (attacker == null || defender == null) return result;

            AbilityDataSO ab = (attacker.Abilities != null && abilityIndex >= 0 && abilityIndex < attacker.Abilities.Length)
                ? attacker.Abilities[abilityIndex]
                : null;

            bool isUltimate = (abilityIndex == 3);
            AbilityColor attackColor = ab != null ? ab.ColorIdentity
                : (abilityIndex == 0 ? AbilityColor.Yellow : abilityIndex == 1 ? AbilityColor.Red : abilityIndex == 2 ? AbilityColor.Green : AbilityColor.Ultraviolet);
            if (isUltimate) attackColor = AbilityColor.Ultraviolet;

            result.AbilityColor = attackColor;
            result.AbilityName = ab != null ? ab.AbilityName : $"Ability {abilityIndex + 1}";

            // Determine opposing color for Color Counter comparison:
            // Compare against defender's selected ability color this turn (if defender chose an ability),
            // or against defender's active signature color (slot 2 if swapped/no ability selected).
            TurnActionSubmission defSub = defenderSlot == 1 ? player1Submission : player2Submission;
            AbilityColor opposingColor = (defSub != null && defSub.ActionType == TurnActionType.Ability)
                ? defSub.ColorIdentity
                : (defender.Abilities != null && defender.Abilities.Length > 2 && defender.Abilities[2] != null
                    ? defender.Abilities[2].ColorIdentity
                    : AbilityColor.Red);

            // 1. Base Damage + Character Ability Power component from SOP
            int baseDmg = ab != null ? ab.BaseDamage : (isUltimate ? 260 : 100 + abilityIndex * 20);
            int abPower = ab != null ? ab.AbilityPower : baseDmg;
            int atk = attacker.CharacterData != null ? attacker.CharacterData.BaseStats.Attack : 100;
            float atkMod = Mathf.Clamp(1.0f + (atk - 100f) * 0.004f, 0.78f, 1.85f);

            float combinedRaw = (baseDmg + abPower * 0.45f) * atkMod * 1.45f;

            // 2. Configurable Color Counter Modifier (from Attacker's SOP CounterColors & CounterDamageMultiplier)
            if (ab != null && ab.CountersColor(opposingColor))
            {
                result.HadColorCounterAdvantage = true;
                result.AppliedCounterMultiplier = ab.CounterDamageMultiplier;
                combinedRaw *= ab.CounterDamageMultiplier;
            }

            // 3. Configurable Color Resistance Reduction (from Defender's active SOP ResistanceColor & ResistanceValue)
            AbilityDataSO defAb = (defender.Abilities != null && defSub != null && defSub.AbilityIndex >= 0 && defSub.AbilityIndex < defender.Abilities.Length)
                ? defender.Abilities[defSub.AbilityIndex]
                : (defender.Abilities != null && defender.Abilities.Length > 0 ? defender.Abilities[0] : null);

            if (defAb != null && defAb.ResistanceColor == attackColor && defAb.ResistanceValue > 0f)
            {
                result.WasColorResisted = true;
                result.AppliedResistancePercent = defAb.ResistanceValue;
                combinedRaw *= (1f - defAb.ResistanceValue);
            }

            // 4. Critical Hit Modifier (from SOP CriticalChance & CriticalMultiplier)
            float critChance = ab != null ? ab.CriticalChance : (isUltimate ? 0.30f : 0.15f);
            float critMult = ab != null ? ab.CriticalMultiplier : (isUltimate ? 1.80f : 1.45f);
            result.IsCritical = isUltimate || UnityEngine.Random.value < critChance;
            if (result.IsCritical)
            {
                combinedRaw *= critMult;
            }

            int preDefenseDamage = Mathf.Max(25, Mathf.RoundToInt(combinedRaw));

            // 5. Check Server-Authoritative DEFENCE Stance (works against EVERY attack type: Ability 1/2/3/4 Ultraviolet!)
            // Reduces incoming damage to ONLY 25% of original damage (75% reduction), softens punishment, then auto-deactivates!
            bool defendedThisHit = IsDefenceActive(defenderSlot);
            result.WasDefended = defendedThisHit;
            result.PreDefenceDamage = preDefenseDamage;

            if (defendedThisHit)
            {
                preDefenseDamage = Mathf.Max(1, Mathf.RoundToInt(preDefenseDamage * 0.25f));
                DeactivateDefenceStance(defenderSlot);
                result.DefenderGuardScoreBonus = 30;
            }

            // 6. Apply Active Shield Absorption on Defender BEFORE Health Reduction
            int absorbed = AbsorbDamageWithShield(defenderSlot, preDefenseDamage);
            result.ShieldAbsorbed = absorbed;
            int remainingRaw = Mathf.Max(0, preDefenseDamage - absorbed);

            // 7. Existing Defense Curve + Active Defense Break Modifier
            float defBreakPct = GetActiveDefenseBreakPercent(defenderSlot);
            int dealtToHp = remainingRaw > 0 ? defender.TakeDamageWithDefenseModifier(remainingRaw, defBreakPct) : 0;
            result.FinalDamageDealt = dealtToHp;

            // 8. Apply Unique Character Special Effect (A-L) from SOP!
            // If player successfully used Defence, reduce the punishment received (quarter bonus drain, halve energy drain, soften debuffs)!
            if (ab != null && ab.SpecialEffect != AbilitySpecialEffect.None)
            {
                ApplyConfiguredSpecialEffect(executionId, attackerSlot, defenderSlot, attacker, defender, ab, defendedThisHit, ref defenderEnergy, result);
            }

            // 9. Calculate Server-Authoritative Score Award (successful Defence also reduces attacker's punishment score!)
            int baseScore = ab != null ? ab.AbilityScoreValue : 65;
            int counterBonus = result.HadColorCounterAdvantage ? 35 : 0;
            int critBonus = result.IsCritical ? 25 : 0;
            int rawScore = baseScore + counterBonus + critBonus + Mathf.RoundToInt(result.FinalDamageDealt * 0.15f);
            result.ScoreAwarded = defendedThisHit ? Mathf.Max(15, Mathf.RoundToInt(rawScore * 0.45f)) : rawScore;

            // Build concise impact summary tag for visual feedback
            List<string> tags = new List<string>();
            if (defendedThisHit) tags.Add("DEFENDED -75% DMG!");
            if (result.HadColorCounterAdvantage) tags.Add($"COUNTER x{result.AppliedCounterMultiplier:0.00}!");
            if (result.WasColorResisted) tags.Add($"RESIST -{Mathf.RoundToInt(result.AppliedResistancePercent * 100f)}%");
            if (result.ShieldAbsorbed > 0) tags.Add($"SHIELDED {result.ShieldAbsorbed}");
            if (!string.IsNullOrEmpty(result.AppliedStatusTag)) tags.Add(result.AppliedStatusTag);
            result.SummaryTag = string.Join(" · ", tags);

            Debug.Log($"[BattleServer] Impact Resolved ({executionId}) | P{attackerSlot} [{result.AbilityName} | {result.AbilityColor}] vs {opposingColor} -> " +
                      $"Dmg={result.FinalDamageDealt} (Defended={defendedThisHit}, PreDef={result.PreDefenceDamage}, ShieldAbs={result.ShieldAbsorbed}, Counter={result.HadColorCounterAdvantage}, Score=+{result.ScoreAwarded}, GuardBonus=+{result.DefenderGuardScoreBonus}, FX={result.AppliedStatusTag})");

            WriteNetworkSyncIfHost();
            return result;
        }

        private int AbsorbDamageWithShield(int defenderSlot, int incomingRaw)
        {
            int remaining = incomingRaw;
            int absorbedTotal = 0;
            var list = GetStatusList(defenderSlot);

            for (int i = list.Count - 1; i >= 0 && remaining > 0; i--)
            {
                if (list[i].EffectType == AbilitySpecialEffect.Shield && list[i].RemainingTurns > 0 && list[i].Magnitude > 0f)
                {
                    int shieldHp = Mathf.RoundToInt(list[i].Magnitude);
                    int take = Mathf.Min(shieldHp, remaining);
                    list[i].Magnitude -= take;
                    remaining -= take;
                    absorbedTotal += take;

                    if (list[i].Magnitude <= 0.5f)
                    {
                        list.RemoveAt(i);
                    }
                }
            }
            return absorbedTotal;
        }

        private void ApplyConfiguredSpecialEffect(
            string executionId,
            int attackerSlot,
            int defenderSlot,
            BattleCombatantState attacker,
            BattleCombatantState defender,
            AbilityDataSO ab,
            bool wasDefended,
            ref int defenderEnergy,
            AuthoritativeImpactResult result)
        {
            int rawDur = Mathf.Max(1, ab.EffectDuration);
            // Successful Defence reduces debuff punishment duration by 1 turn (min 1T) and softens offensive drains!
            int debuffDur = wasDefended ? Mathf.Max(1, rawDur - 1) : rawDur;
            string label = !string.IsNullOrWhiteSpace(ab.StatusEffectConfig.statusLabel)
                ? ab.StatusEffectConfig.statusLabel
                : ab.SpecialEffect.ToString().ToUpperInvariant();

            switch (ab.SpecialEffect)
            {
                // A. Ability Lock (default 2 turns; softened to 1T if defended)
                case AbilitySpecialEffect.AbilityLock:
                    int lockSlot = ab.StatusEffectConfig.targetAbilitySlot;
                    if (lockSlot < 0 || lockSlot > 2) lockSlot = UnityEngine.Random.Range(0, 3);
                    int lockDur = wasDefended ? 1 : Mathf.Max(2, ab.EffectDuration);
                    AddOrRefreshStatus(defenderSlot, new ActiveStatusEffectInstance
                    {
                        SourceExecutionId = executionId,
                        EffectType = AbilitySpecialEffect.AbilityLock,
                        DisplayLabel = label,
                        RemainingTurns = lockDur,
                        Magnitude = 1f,
                        LockedAbilitySlot = lockSlot,
                        SourceColor = ab.ColorIdentity
                    });
                    result.AppliedStatusTag = $"LOCKED AB{lockSlot + 1} ({lockDur}T)";
                    break;

                // B. Turn Disruption (negated if the player successfully defended!)
                case AbilitySpecialEffect.TurnDisruption:
                case AbilitySpecialEffect.Stun:
                    if (wasDefended)
                    {
                        result.AppliedStatusTag = "DISRUPTION BLOCKED";
                        break;
                    }
                    AddOrRefreshStatus(defenderSlot, new ActiveStatusEffectInstance
                    {
                        SourceExecutionId = executionId,
                        EffectType = AbilitySpecialEffect.TurnDisruption,
                        DisplayLabel = label,
                        RemainingTurns = rawDur,
                        Magnitude = 1f,
                        SourceColor = ab.ColorIdentity
                    });
                    result.AppliedStatusTag = $"{label} ({rawDur}T)";
                    break;

                // C. Swap Lock
                case AbilitySpecialEffect.SwapLock:
                    AddOrRefreshStatus(defenderSlot, new ActiveStatusEffectInstance
                    {
                        SourceExecutionId = executionId,
                        EffectType = AbilitySpecialEffect.SwapLock,
                        DisplayLabel = label,
                        RemainingTurns = debuffDur,
                        Magnitude = 1f,
                        SourceColor = ab.ColorIdentity
                    });
                    result.AppliedStatusTag = $"SWAP LOCK ({debuffDur}T)";
                    break;

                // D. Health Drain (reduced to 25% if defended!)
                case AbilitySpecialEffect.HealthDrain:
                case AbilitySpecialEffect.Lifesteal:
                    int drainAmt = ab.StatusEffectConfig.isPercentageValue || ab.SpecialEffectValue <= 1.0f
                        ? Mathf.Max(30, Mathf.RoundToInt(defender.MaxHealth * Mathf.Clamp(ab.SpecialEffectValue, 0.05f, 0.35f)))
                        : Mathf.Max(30, Mathf.RoundToInt(ab.SpecialEffectValue));
                    if (wasDefended) drainAmt = Mathf.Max(1, Mathf.RoundToInt(drainAmt * 0.25f));
                    int actualDrain = defender.ApplyDirectDamage(drainAmt);
                    result.BonusDrainDamage = actualDrain;
                    result.FinalDamageDealt += actualDrain;
                    if (ab.SpecialEffect == AbilitySpecialEffect.Lifesteal)
                    {
                        int selfHeal = Mathf.RoundToInt(actualDrain * 0.6f);
                        attacker.Heal(selfHeal);
                        result.SelfHealAmount = selfHeal;
                    }
                    result.AppliedStatusTag = $"HP DRAIN -{actualDrain}";
                    break;

                // E. Energy / Power Drain (halved if defended!)
                case AbilitySpecialEffect.EnergyDrain:
                    int enDrain = Mathf.Max(15, Mathf.RoundToInt(ab.SpecialEffectValue));
                    if (wasDefended) enDrain = Mathf.Max(5, Mathf.RoundToInt(enDrain * 0.5f));
                    int actualEnDrain = Mathf.Min(defenderEnergy, enDrain);
                    defenderEnergy = Mathf.Max(0, defenderEnergy - enDrain);
                    result.OpponentEnergyDrained = actualEnDrain;
                    result.AppliedStatusTag = $"EN DRAIN -{actualEnDrain}";
                    break;

                // F. Ultraviolet Lock (blocks Ability 4 even with full energy/rage)
                case AbilitySpecialEffect.UltravioletLock:
                    AddOrRefreshStatus(defenderSlot, new ActiveStatusEffectInstance
                    {
                        SourceExecutionId = executionId,
                        EffectType = AbilitySpecialEffect.UltravioletLock,
                        DisplayLabel = label,
                        RemainingTurns = debuffDur,
                        Magnitude = 1f,
                        LockedAbilitySlot = 3,
                        SourceColor = ab.ColorIdentity
                    });
                    result.AppliedStatusTag = $"UV LOCK ({debuffDur}T)";
                    break;

                // G. Energy Reduction (reduces normal 125/turn gain down to configured amount e.g. 25)
                case AbilitySpecialEffect.EnergyReduction:
                    int reducedGain = ab.StatusEffectConfig.reducedTurnEnergyGain > 0
                        ? ab.StatusEffectConfig.reducedTurnEnergyGain
                        : Mathf.Clamp(Mathf.RoundToInt(ab.SpecialEffectValue), 15, 75);
                    if (wasDefended) reducedGain = Mathf.Min(NormalTurnEnergyGain - 25, reducedGain + 25);
                    AddOrRefreshStatus(defenderSlot, new ActiveStatusEffectInstance
                    {
                        SourceExecutionId = executionId,
                        EffectType = AbilitySpecialEffect.EnergyReduction,
                        DisplayLabel = label,
                        RemainingTurns = debuffDur,
                        Magnitude = reducedGain,
                        SourceColor = ab.ColorIdentity
                    });
                    result.AppliedStatusTag = $"EN GAIN -> {reducedGain}/T ({debuffDur}T)";
                    break;

                // H. Damage Over Time (reduced if defended)
                case AbilitySpecialEffect.DamageOverTime:
                case AbilitySpecialEffect.Burn:
                    int dotDmg = Mathf.Max(30, Mathf.RoundToInt(ab.SpecialEffectValue > 1f ? ab.SpecialEffectValue : 75f));
                    if (wasDefended) dotDmg = Mathf.Max(15, Mathf.RoundToInt(dotDmg * 0.5f));
                    AddOrRefreshStatus(defenderSlot, new ActiveStatusEffectInstance
                    {
                        SourceExecutionId = executionId,
                        EffectType = AbilitySpecialEffect.DamageOverTime,
                        DisplayLabel = label,
                        RemainingTurns = debuffDur,
                        Magnitude = dotDmg,
                        SourceColor = ab.ColorIdentity
                    });
                    result.AppliedStatusTag = $"{label} -{dotDmg}/T ({debuffDur}T)";
                    break;

                // I. Defense Break
                case AbilitySpecialEffect.DefenseBreak:
                case AbilitySpecialEffect.ArmorBreak:
                    float breakPct = Mathf.Clamp(ab.SpecialEffectValue, 0.10f, 0.60f);
                    if (wasDefended) breakPct *= 0.5f;
                    AddOrRefreshStatus(defenderSlot, new ActiveStatusEffectInstance
                    {
                        SourceExecutionId = executionId,
                        EffectType = AbilitySpecialEffect.DefenseBreak,
                        DisplayLabel = label,
                        RemainingTurns = debuffDur,
                        Magnitude = breakPct,
                        SourceColor = ab.ColorIdentity
                    });
                    result.AppliedStatusTag = $"DEF -{Mathf.RoundToInt(breakPct * 100f)}% ({debuffDur}T)";
                    break;

                // J. Healing (self — unaffected by opponent defence)
                case AbilitySpecialEffect.Healing:
                    int healAmt = Mathf.Max(50, Mathf.RoundToInt(ab.SpecialEffectValue));
                    attacker.Heal(healAmt);
                    result.SelfHealAmount = healAmt;
                    result.AppliedStatusTag = $"HEAL +{healAmt}";
                    break;

                // K. Shield (self — unaffected by opponent defence)
                case AbilitySpecialEffect.Shield:
                    int shieldAmt = Mathf.Max(80, Mathf.RoundToInt(ab.SpecialEffectValue > 10f ? ab.SpecialEffectValue : 240f));
                    AddOrRefreshStatus(attackerSlot, new ActiveStatusEffectInstance
                    {
                        SourceExecutionId = executionId,
                        EffectType = AbilitySpecialEffect.Shield,
                        DisplayLabel = label,
                        RemainingTurns = rawDur,
                        Magnitude = shieldAmt,
                        SourceColor = ab.ColorIdentity
                    });
                    result.AppliedStatusTag = $"SHIELD +{shieldAmt} ({rawDur}T)";
                    break;

                // L. Ability Cooldown Increase (halved if defended)
                case AbilitySpecialEffect.CooldownIncrease:
                case AbilitySpecialEffect.FrostSlow:
                    float cdAdd = Mathf.Max(1.5f, ab.SpecialEffectValue > 0.5f ? ab.SpecialEffectValue : 2f);
                    if (wasDefended) cdAdd *= 0.5f;
                    defender.AddCooldownPenalty(cdAdd);
                    result.AppliedStatusTag = $"CD +{cdAdd:0.#}s";
                    break;
            }
        }

        private void AddOrRefreshStatus(int targetSlot, ActiveStatusEffectInstance status)
        {
            var list = GetStatusList(targetSlot);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].SourceExecutionId == status.SourceExecutionId) return; // Strict duplicate guard

                bool sameTypeAndSlot = list[i].EffectType == status.EffectType && list[i].LockedAbilitySlot == status.LockedAbilitySlot;
                if (sameTypeAndSlot)
                {
                    list[i].RemainingTurns = Mathf.Max(list[i].RemainingTurns, status.RemainingTurns);
                    list[i].Magnitude = Mathf.Max(list[i].Magnitude, status.Magnitude);
                    list[i].DisplayLabel = status.DisplayLabel;
                    return;
                }
            }
            list.Add(status);
        }

        /// <summary>
        /// Processes end-of-turn Damage Over Time ticks, calculates normal (+125) vs EnergyReduction (e.g. +25)
        /// energy gains, and decrements/expires temporary status effect durations automatically!
        /// </summary>
        public EndOfTurnStatusSummary ProcessEndOfTurnStatusEffects(BattleCombatantState p1Active, BattleCombatantState p2Active)
        {
            var summary = new EndOfTurnStatusSummary();

            // 1. Apply DoT ticks
            summary.Player1DotDamage = ApplyDotTicksForPlayer(1, p1Active);
            summary.Player2DotDamage = ApplyDotTicksForPlayer(2, p2Active);

            // 2. Calculate turn energy gain BEFORE expiring EnergyReduction so it applies cleanly for its configured turns
            summary.Player1EnergyGain = GetTurnEnergyGainForPlayer(1, out summary.Player1EnergyReduced);
            summary.Player2EnergyGain = GetTurnEnergyGainForPlayer(2, out summary.Player2EnergyReduced);

            // 3. Decrement durations and expire finished effects
            TickAndExpireStatuses(1, summary.ExpiredNotices);
            TickAndExpireStatuses(2, summary.ExpiredNotices);

            WriteNetworkSyncIfHost();
            Debug.Log($"[BattleServer] Turn {currentTurnId} End-of-Turn Statuses -> P1(DoT={summary.Player1DotDamage}, EN=+{summary.Player1EnergyGain}, Active={_p1Statuses.Count}) | P2(DoT={summary.Player2DotDamage}, EN=+{summary.Player2EnergyGain}, Active={_p2Statuses.Count})");
            return summary;
        }

        private int ApplyDotTicksForPlayer(int slot, BattleCombatantState combatant)
        {
            if (combatant == null || combatant.IsDefeated) return 0;
            int total = 0;
            var list = GetStatusList(slot);
            for (int i = 0; i < list.Count; i++)
            {
                if ((list[i].EffectType == AbilitySpecialEffect.DamageOverTime || list[i].EffectType == AbilitySpecialEffect.Burn) && list[i].RemainingTurns > 0)
                {
                    int dmg = Mathf.Max(20, Mathf.RoundToInt(list[i].Magnitude));
                    total += combatant.ApplyDirectDamage(dmg);
                }
            }
            return total;
        }

        private void TickAndExpireStatuses(int slot, List<string> expiredNotices)
        {
            var list = GetStatusList(slot);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                list[i].RemainingTurns--;
                if (list[i].RemainingTurns <= 0)
                {
                    expiredNotices.Add($"P{slot} {list[i].DisplayLabel} expired");
                    list.RemoveAt(i);
                }
            }
        }

        #endregion

        #region Step Execution Confirmation & Battle End

        public bool BeginFirstExecution(string executionId)
        {
            if (_currentPlan == null || _currentPlan.Step1 == null || _currentPlan.Step1.ExecutionId != executionId) return false;
            if (_firstExecutionConfirmed) return false;

            currentPhase = ServerBattlePhase.ExecutingFirst;
            WriteNetworkSyncIfHost();
            return true;
        }

        public bool ConfirmFirstExecutionCompleted(string executionId)
        {
            if (_currentPlan == null || _currentPlan.Step1 == null || _currentPlan.Step1.ExecutionId != executionId) return false;
            if (_firstExecutionConfirmed) return false;

            _firstExecutionConfirmed = true;
            currentPhase = ServerBattlePhase.BetweenExecutions;
            Debug.Log($"[BattleServer] Turn {currentTurnId}: Step 1 ({executionId}) CONFIRMED COMPLETE.");
            WriteNetworkSyncIfHost();
            return true;
        }

        public bool BeginSecondExecution(string executionId)
        {
            if (_currentPlan == null || _currentPlan.Step2 == null || _currentPlan.Step2.ExecutionId != executionId) return false;
            if (!_firstExecutionConfirmed || _secondExecutionConfirmed) return false;

            currentPhase = ServerBattlePhase.ExecutingSecond;
            WriteNetworkSyncIfHost();
            return true;
        }

        public bool ConfirmSecondExecutionCompleted(string executionId)
        {
            if (_currentPlan == null || _currentPlan.Step2 == null || _currentPlan.Step2.ExecutionId != executionId) return false;
            if (_secondExecutionConfirmed) return false;

            _secondExecutionConfirmed = true;
            currentPhase = ServerBattlePhase.TurnCompleted;
            Debug.Log($"[BattleServer] Turn {currentTurnId}: Step 2 ({executionId}) CONFIRMED COMPLETE -> TURN COMPLETED.");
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

        #endregion

        #region Cross-Process PhotonFusionManager Session Sync

        private string GetSyncFilePath()
        {
            if (string.IsNullOrWhiteSpace(_activeSessionName)) return null;
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clashura", "BattleSync");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string safe = string.Join("_", _activeSessionName.Split(Path.GetInvalidFileNameChars())).Trim().ToLowerInvariant();
            return Path.Combine(dir, $"{safe}_turnsync.json");
        }

        private string SerializeStatusList(List<ActiveStatusEffectInstance> list)
        {
            if (list == null || list.Count == 0) return string.Empty;
            List<string> parts = new List<string>(list.Count);
            foreach (var s in list)
            {
                parts.Add($"{(int)s.EffectType}:{s.RemainingTurns}:{Mathf.RoundToInt(s.Magnitude)}:{s.LockedAbilitySlot}:{s.DisplayLabel}");
            }
            return string.Join("|", parts);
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

                    p1ActionType = (int)(player1Submission != null ? player1Submission.ActionType : TurnActionType.None),
                    p1AbilityIndex = player1Submission != null ? player1Submission.AbilityIndex : -1,
                    p1Color = (int)(player1Submission != null ? player1Submission.ColorIdentity : AbilityColor.Yellow),
                    p1Power = player1Submission != null ? player1Submission.ConfiguredAbilityPower : 0,
                    p1Priority = player1Submission != null ? player1Submission.ConfiguredAttackPriority : 0,
                    p1BaseDamage = player1Submission != null ? player1Submission.ConfiguredBaseDamage : 0,
                    p1AbilityName = player1Submission != null ? player1Submission.AbilityName : string.Empty,

                    p2ActionType = (int)(player2Submission != null ? player2Submission.ActionType : TurnActionType.None),
                    p2AbilityIndex = player2Submission != null ? player2Submission.AbilityIndex : -1,
                    p2Color = (int)(player2Submission != null ? player2Submission.ColorIdentity : AbilityColor.Yellow),
                    p2Power = player2Submission != null ? player2Submission.ConfiguredAbilityPower : 0,
                    p2Priority = player2Submission != null ? player2Submission.ConfiguredAttackPriority : 0,
                    p2BaseDamage = player2Submission != null ? player2Submission.ConfiguredBaseDamage : 0,
                    p2AbilityName = player2Submission != null ? player2Submission.AbilityName : string.Empty,

                    step1ActorSlot = _currentPlan?.Step1 != null ? _currentPlan.Step1.ActorSlot : 1,
                    step1ActionType = _currentPlan?.Step1 != null ? (int)_currentPlan.Step1.ActionType : 0,
                    step1AbilityIndex = _currentPlan?.Step1 != null ? _currentPlan.Step1.AbilityIndex : -1,
                    step1Color = _currentPlan?.Step1 != null ? (int)_currentPlan.Step1.ColorIdentity : 0,
                    step1Power = _currentPlan?.Step1 != null ? _currentPlan.Step1.ConfiguredAbilityPower : 0,
                    step1Priority = _currentPlan?.Step1 != null ? _currentPlan.Step1.ConfiguredAttackPriority : 0,
                    step1BaseDamage = _currentPlan?.Step1 != null ? _currentPlan.Step1.ConfiguredBaseDamage : 0,
                    step1AbilityName = _currentPlan?.Step1 != null ? _currentPlan.Step1.AbilityName : string.Empty,
                    step1ExecutionId = _currentPlan?.Step1 != null ? _currentPlan.Step1.ExecutionId : string.Empty,

                    step2ActorSlot = _currentPlan?.Step2 != null ? _currentPlan.Step2.ActorSlot : 2,
                    step2ActionType = _currentPlan?.Step2 != null ? (int)_currentPlan.Step2.ActionType : 0,
                    step2AbilityIndex = _currentPlan?.Step2 != null ? _currentPlan.Step2.AbilityIndex : -1,
                    step2Color = _currentPlan?.Step2 != null ? (int)_currentPlan.Step2.ColorIdentity : 0,
                    step2Power = _currentPlan?.Step2 != null ? _currentPlan.Step2.ConfiguredAbilityPower : 0,
                    step2Priority = _currentPlan?.Step2 != null ? _currentPlan.Step2.ConfiguredAttackPriority : 0,
                    step2BaseDamage = _currentPlan?.Step2 != null ? _currentPlan.Step2.ConfiguredBaseDamage : 0,
                    step2AbilityName = _currentPlan?.Step2 != null ? _currentPlan.Step2.AbilityName : string.Empty,
                    step2ExecutionId = _currentPlan?.Step2 != null ? _currentPlan.Step2.ExecutionId : string.Empty,

                    p1StatusSerialized = SerializeStatusList(_p1Statuses),
                    p2StatusSerialized = SerializeStatusList(_p2Statuses),
                    priorityReason = _currentPlan != null ? _currentPlan.PriorityReason : string.Empty,
                    firstCompleted = _firstExecutionConfirmed,
                    secondCompleted = _secondExecutionConfirmed,
                    timestampTicks = DateTime.UtcNow.Ticks
                };
                File.WriteAllText(path, JsonUtility.ToJson(pkt));
            }
            catch (Exception) { }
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

                    if (currentPhase == ServerBattlePhase.Selection)
                    {
                        if (!HasPlayer1Selected && pkt.p1ActionType != (int)TurnActionType.None)
                        {
                            player1Submission = new TurnActionSubmission
                            {
                                PlayerSlot = 1,
                                ActionType = (TurnActionType)pkt.p1ActionType,
                                AbilityIndex = pkt.p1AbilityIndex,
                                ColorIdentity = (AbilityColor)pkt.p1Color,
                                AbilityName = pkt.p1AbilityName,
                                ConfiguredAbilityPower = pkt.p1Power,
                                ConfiguredAttackPriority = pkt.p1Priority,
                                ConfiguredBaseDamage = pkt.p1BaseDamage
                            };
                            OnPlayerSelectionConfirmed?.Invoke(currentTurnId, 1, player1Submission.ActionType);
                        }

                        if (!HasPlayer2Selected && pkt.p2ActionType != (int)TurnActionType.None)
                        {
                            player2Submission = new TurnActionSubmission
                            {
                                PlayerSlot = 2,
                                ActionType = (TurnActionType)pkt.p2ActionType,
                                AbilityIndex = pkt.p2AbilityIndex,
                                ColorIdentity = (AbilityColor)pkt.p2Color,
                                AbilityName = pkt.p2AbilityName,
                                ConfiguredAbilityPower = pkt.p2Power,
                                ConfiguredAttackPriority = pkt.p2Priority,
                                ConfiguredBaseDamage = pkt.p2BaseDamage
                            };
                            OnPlayerSelectionConfirmed?.Invoke(currentTurnId, 2, player2Submission.ActionType);
                        }

                        if (!_isNetworkAuthority && !string.IsNullOrEmpty(pkt.step1ExecutionId) &&
                            HasPlayer1Selected && HasPlayer2Selected)
                        {
                            _timerActive = false;
                            currentPhase = ServerBattlePhase.BothSelected;
                            _currentPlan = new TurnExecutionPlan
                            {
                                TurnId = pkt.turnId,
                                PriorityReason = pkt.priorityReason,
                                Step1 = new PlannedTurnStep
                                {
                                    ExecutionId = pkt.step1ExecutionId,
                                    ActorSlot = pkt.step1ActorSlot,
                                    ActionType = (TurnActionType)pkt.step1ActionType,
                                    AbilityIndex = pkt.step1AbilityIndex,
                                    ColorIdentity = (AbilityColor)pkt.step1Color,
                                    AbilityName = pkt.step1AbilityName,
                                    ConfiguredAbilityPower = pkt.step1Power,
                                    ConfiguredAttackPriority = pkt.step1Priority,
                                    ConfiguredBaseDamage = pkt.step1BaseDamage
                                },
                                Step2 = new PlannedTurnStep
                                {
                                    ExecutionId = pkt.step2ExecutionId,
                                    ActorSlot = pkt.step2ActorSlot,
                                    ActionType = (TurnActionType)pkt.step2ActionType,
                                    AbilityIndex = pkt.step2AbilityIndex,
                                    ColorIdentity = (AbilityColor)pkt.step2Color,
                                    AbilityName = pkt.step2AbilityName,
                                    ConfiguredAbilityPower = pkt.step2Power,
                                    ConfiguredAttackPriority = pkt.step2Priority,
                                    ConfiguredBaseDamage = pkt.step2BaseDamage
                                }
                            };
                            OnBothSelectionsLocked?.Invoke(_currentPlan);
                        }
                    }
                }
            }
            catch (Exception) { }
        }

        #endregion
    }
}
