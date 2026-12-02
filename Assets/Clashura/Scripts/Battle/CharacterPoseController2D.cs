using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using Clashura.Characters.Data;
using Clashura.Core;

namespace Clashura.Battle
{
    /// <summary>
    /// Complete 15-state automatic pose machine supported by every CLASHURA character prefab.
    /// </summary>
    public enum CharacterPoseState
    {
        ENTRY = 0,
        GAMEPLAY_IDLE = 1,
        ABILITY_1 = 2,
        ABILITY_2 = 3,
        ABILITY_3 = 4,
        ABILITY_4 = 5,
        DAMAGE_HEAD = 6,
        DAMAGE_BODY = 7,
        DAMAGE_PUNCH = 8,
        DAMAGE_KICK = 9,
        DAMAGE_ENERGY = 10,
        DAMAGE_HEAVY = 11,
        KNOCKBACK = 12,
        DEATH = 13,
        VICTORY = 14
    }

    /// <summary>
    /// Deterministic combat impact categories mapped from the attacker's actual AbilityDataSO
    /// so every attack triggers the appropriate defender damage reaction pose.
    /// </summary>
    public enum IncomingAttackImpactType
    {
        Head = 0,
        Body = 1,
        Punch = 2,
        Kick = 3,
        Energy = 4,
        Heavy = 5,
        Knockback = 6
    }

    [Serializable]
    public struct CharacterPoseEntry
    {
        public CharacterPoseState state;
        public GameObject poseObject;
        public SpriteRenderer spriteRenderer;
        public string animationReference;
    }

    /// <summary>
    /// Automatic Pose Controller attached to every character's main prefab (Character2D_<Name>.prefab).
    ///
    /// Strictly enforces:
    /// - Only ONE pose GameObject under Character_Visuals is active at any time.
    /// - Disables the previous pose before activating the new pose.
    /// - Never interrupts an active ABILITY_1..4 pose with an unrelated idle pose.
    /// - Restores GAMEPLAY_IDLE smoothly after completed attacks and timed damage reactions.
    /// - Locks on DEATH once defeated (never returns to idle after death).
    /// - Smooth DOTween micro-transitions for punchy, fluid 2D fighting feedback.
    /// </summary>
    public class CharacterPoseController2D : MonoBehaviour
    {
        [Header("Character Identity")]
        [SerializeField] private string characterId;
        [SerializeField] private string characterName;
        [SerializeField] private Transform visualsRoot;

        [Header("Organized Pose References (Inside Character_Visuals)")]
        [SerializeField] private GameObject entryPose;
        [SerializeField] private GameObject gameplayPose;

        [Header("Ability Poses")]
        [SerializeField] private GameObject ability1Pose;
        [SerializeField] private GameObject ability2Pose;
        [SerializeField] private GameObject ability3Pose;
        [SerializeField] private GameObject ability4Pose;

        [Header("Damage Reaction Poses")]
        [SerializeField] private GameObject headDamagePose;
        [SerializeField] private GameObject bodyDamagePose;
        [SerializeField] private GameObject punchDamagePose;
        [SerializeField] private GameObject kickDamagePose;
        [SerializeField] private GameObject energyDamagePose;
        [SerializeField] private GameObject heavyDamagePose;
        [SerializeField] private GameObject knockbackPose;

        [Header("End-State Poses")]
        [SerializeField] private GameObject deathPose;
        [SerializeField] private GameObject victoryPose;

        [Header("Ability-to-Impact Mapping (Configured per Character)")]
        [SerializeField] private IncomingAttackImpactType ability1Impact = IncomingAttackImpactType.Punch;
        [SerializeField] private IncomingAttackImpactType ability2Impact = IncomingAttackImpactType.Body;
        [SerializeField] private IncomingAttackImpactType ability3Impact = IncomingAttackImpactType.Energy;
        [SerializeField] private IncomingAttackImpactType ability4Impact = IncomingAttackImpactType.Knockback;

        [Header("Runtime State (Read-Only)")]
        [SerializeField] private CharacterPoseState currentPose = CharacterPoseState.ENTRY;

        private readonly Dictionary<CharacterPoseState, GameObject> _poseMap = new Dictionary<CharacterPoseState, GameObject>();
        private readonly Dictionary<CharacterPoseState, SpriteRenderer> _rendererMap = new Dictionary<CharacterPoseState, SpriteRenderer>();

        private bool _isInitialized = false;
        private bool _isDead = false;
        private bool _isVictoryLocked = false;
        private bool _isPerformingAttack = false;
        private Coroutine _damageRecoverRoutine;
        private Vector3 _visualsBaseScale = Vector3.one;
        private Vector3 _visualsBaseLocalPos = Vector3.zero;
        private Tween _transitionTween;
        private int _baseSortingOrder = 10;

        public string CharacterId => characterId;
        public string CharacterName => characterName;
        public CharacterPoseState CurrentPose => currentPose;
        public bool IsDead => _isDead;
        public bool IsPerformingAttack => _isPerformingAttack;
        public Transform VisualsRoot => visualsRoot;

        public SpriteRenderer ActiveSpriteRenderer
        {
            get
            {
                EnsureInitialized();
                if (_rendererMap.TryGetValue(currentPose, out var sr) && sr != null) return sr;
                if (_rendererMap.TryGetValue(CharacterPoseState.GAMEPLAY_IDLE, out var idleSr) && idleSr != null) return idleSr;
                if (_rendererMap.TryGetValue(CharacterPoseState.ENTRY, out var entrySr) && entrySr != null) return entrySr;
                return GetComponentInChildren<SpriteRenderer>(true);
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_transitionTween != null && _transitionTween.IsActive()) _transitionTween.Kill();
        }

        public void EnsureInitialized()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            if (visualsRoot == null)
            {
                visualsRoot = transform.Find("Character_Visuals");
            }

            if (visualsRoot != null)
            {
                _visualsBaseScale = visualsRoot.localScale;
                _visualsBaseLocalPos = visualsRoot.localPosition;
            }

            RegisterPose(CharacterPoseState.ENTRY, entryPose);
            RegisterPose(CharacterPoseState.GAMEPLAY_IDLE, gameplayPose);
            RegisterPose(CharacterPoseState.ABILITY_1, ability1Pose);
            RegisterPose(CharacterPoseState.ABILITY_2, ability2Pose);
            RegisterPose(CharacterPoseState.ABILITY_3, ability3Pose);
            RegisterPose(CharacterPoseState.ABILITY_4, ability4Pose);
            RegisterPose(CharacterPoseState.DAMAGE_HEAD, headDamagePose);
            RegisterPose(CharacterPoseState.DAMAGE_BODY, bodyDamagePose);
            RegisterPose(CharacterPoseState.DAMAGE_PUNCH, punchDamagePose);
            RegisterPose(CharacterPoseState.DAMAGE_KICK, kickDamagePose);
            RegisterPose(CharacterPoseState.DAMAGE_ENERGY, energyDamagePose);
            RegisterPose(CharacterPoseState.DAMAGE_HEAVY, heavyDamagePose);
            RegisterPose(CharacterPoseState.KNOCKBACK, knockbackPose);
            RegisterPose(CharacterPoseState.DEATH, deathPose);
            RegisterPose(CharacterPoseState.VICTORY, victoryPose);

            // Disable legacy root SpriteRenderer so ONLY Character_Visuals poses render
            var rootSr = GetComponent<SpriteRenderer>();
            if (rootSr != null && _poseMap.Count > 0)
            {
                rootSr.enabled = false;
            }
        }

        private void RegisterPose(CharacterPoseState state, GameObject poseGo)
        {
            if (poseGo == null) return;
            _poseMap[state] = poseGo;
            var sr = poseGo.GetComponent<SpriteRenderer>();
            if (sr != null) _rendererMap[state] = sr;
        }

        /// <summary>
        /// Resets all locks when a character spawns or enters the battlefield cleanly in ENTRY pose.
        /// </summary>
        public void ResetForBattleEntry(int sortingOrder = 10)
        {
            EnsureInitialized();
            _baseSortingOrder = sortingOrder;
            _isDead = false;
            _isVictoryLocked = false;
            _isPerformingAttack = false;
            if (_damageRecoverRoutine != null)
            {
                StopCoroutine(_damageRecoverRoutine);
                _damageRecoverRoutine = null;
            }

            ApplySortingOrder(sortingOrder);
            ForceActivatePoseInternal(CharacterPoseState.ENTRY, playPunchTween: false);
        }

        public void ApplySortingOrder(int sortingOrder)
        {
            EnsureInitialized();
            _baseSortingOrder = sortingOrder;
            foreach (var kvp in _rendererMap)
            {
                if (kvp.Value != null) kvp.Value.sortingOrder = sortingOrder;
            }
        }

        public void SetAllRenderersVisible(bool visible)
        {
            EnsureInitialized();
            if (visualsRoot != null)
            {
                visualsRoot.gameObject.SetActive(visible);
            }
        }

        public void SetTintColor(Color color)
        {
            EnsureInitialized();
            var sr = ActiveSpriteRenderer;
            if (sr != null) sr.color = color;
        }

        public void SetAllAlpha(float alpha)
        {
            EnsureInitialized();
            foreach (var kvp in _rendererMap)
            {
                if (kvp.Value != null)
                {
                    var c = kvp.Value.color;
                    c.a = alpha;
                    kvp.Value.color = c;
                }
            }
        }

        public void ResetAllTints()
        {
            EnsureInitialized();
            foreach (var kvp in _rendererMap)
            {
                if (kvp.Value != null) kvp.Value.color = Color.white;
            }
        }

        /// <summary>
        /// Transitions smoothly from ENTRY pose into permanent aggressive GAMEPLAY_IDLE fighting stance
        /// when the battle camera zooms in or after an action completes.
        /// </summary>
        public void EnterGameplayIdle(bool forceFromAttackComplete = false)
        {
            EnsureInitialized();
            if (_isDead || _isVictoryLocked) return; // Never override DEATH or VICTORY
            if (_isPerformingAttack && !forceFromAttackComplete) return; // Never interrupt active attack

            if (forceFromAttackComplete) _isPerformingAttack = false;
            ForceActivatePoseInternal(CharacterPoseState.GAMEPLAY_IDLE, playPunchTween: true);
        }

        /// <summary>
        /// Activates the exact pose for Ability 1..4 (0-based index 0..3) and locks against idle interruption.
        /// </summary>
        public void PlayAbilityPose(int abilityIndex)
        {
            EnsureInitialized();
            if (_isDead || _isVictoryLocked) return;

            if (_damageRecoverRoutine != null)
            {
                StopCoroutine(_damageRecoverRoutine);
                _damageRecoverRoutine = null;
            }

            _isPerformingAttack = true;
            CharacterPoseState targetState = abilityIndex switch
            {
                0 => CharacterPoseState.ABILITY_1,
                1 => CharacterPoseState.ABILITY_2,
                2 => CharacterPoseState.ABILITY_3,
                3 => CharacterPoseState.ABILITY_4,
                _ => CharacterPoseState.ABILITY_1
            };

            ForceActivatePoseInternal(targetState, playPunchTween: true);
        }

        /// <summary>
        /// Called by the attack animation completion callback to restore GAMEPLAY_IDLE cleanly.
        /// </summary>
        public void CompleteAbilityPose()
        {
            _isPerformingAttack = false;
            if (!_isDead && !_isVictoryLocked)
            {
                ForceActivatePoseInternal(CharacterPoseState.GAMEPLAY_IDLE, playPunchTween: false);
            }
        }

        /// <summary>
        /// Activates the exact damage reaction pose matching the incoming attack impact type,
        /// then automatically restores GAMEPLAY_IDLE unless the character dies.
        /// </summary>
        public void PlayDamagePose(IncomingAttackImpactType impactType, float recoverSeconds = 0.48f, bool isFatal = false)
        {
            EnsureInitialized();
            if (_isDead) return;

            if (_damageRecoverRoutine != null)
            {
                StopCoroutine(_damageRecoverRoutine);
                _damageRecoverRoutine = null;
            }

            CharacterPoseState dmgState = MapImpactToDamagePose(impactType);
            ForceActivatePoseInternal(dmgState, playPunchTween: true);

            if (isFatal)
            {
                _damageRecoverRoutine = StartCoroutine(TransitionToDeathAfterHitRoutine(0.24f));
            }
            else
            {
                _damageRecoverRoutine = StartCoroutine(RecoverToIdleAfterDamageRoutine(recoverSeconds));
            }
        }

        /// <summary>
        /// Permanently switches to DEATH pose and locks out idle/attack transitions until respawn.
        /// </summary>
        public void PlayDeathPose()
        {
            EnsureInitialized();
            if (_damageRecoverRoutine != null)
            {
                StopCoroutine(_damageRecoverRoutine);
                _damageRecoverRoutine = null;
            }
            _isDead = true;
            _isPerformingAttack = false;
            ForceActivatePoseInternal(CharacterPoseState.DEATH, playPunchTween: true);
        }

        /// <summary>
        /// Switches to VICTORY celebration pose when the battle system confirms victory.
        /// </summary>
        public void PlayVictoryPose()
        {
            EnsureInitialized();
            if (_isDead) return;
            if (_damageRecoverRoutine != null)
            {
                StopCoroutine(_damageRecoverRoutine);
                _damageRecoverRoutine = null;
            }
            _isVictoryLocked = true;
            _isPerformingAttack = false;
            ForceActivatePoseInternal(CharacterPoseState.VICTORY, playPunchTween: true);
        }

        /// <summary>
        /// Generic safe state setter respecting Death Lock and Attack Lock rules.
        /// </summary>
        public bool SetPose(CharacterPoseState targetState)
        {
            EnsureInitialized();
            if (_isDead && targetState != CharacterPoseState.DEATH) return false;
            if (_isPerformingAttack && targetState == CharacterPoseState.GAMEPLAY_IDLE) return false;

            if (targetState == CharacterPoseState.DEATH)
            {
                PlayDeathPose();
                return true;
            }
            if (targetState == CharacterPoseState.VICTORY)
            {
                PlayVictoryPose();
                return true;
            }

            ForceActivatePoseInternal(targetState, playPunchTween: true);
            return true;
        }

        /// <summary>
        /// Returns the configured impact type for one of this character's 4 abilities,
        /// or deterministically derives it from AbilityDataSO (AnimationReference, ColorIdentity, Ultimate, Damage).
        /// </summary>
        public IncomingAttackImpactType GetImpactTypeForAbility(int abilityIndex, AbilityDataSO abilityData, bool isHeavyOrCrit)
        {
            if (abilityIndex == 3)
            {
                return isHeavyOrCrit ? IncomingAttackImpactType.Knockback : IncomingAttackImpactType.Heavy;
            }

            if (abilityData != null)
            {
                string anim = abilityData.AnimationReference ?? string.Empty;
                string lowerAnim = anim.ToLowerInvariant();
                if (lowerAnim.Contains("ranged_") || lowerAnim.Contains("beam") || lowerAnim.Contains("bolt") ||
                    lowerAnim.Contains("flare") || lowerAnim.Contains("lightning") || lowerAnim.Contains("frost") ||
                    lowerAnim.Contains("hex") || lowerAnim.Contains("ray") || lowerAnim.Contains("pulse") ||
                    lowerAnim.Contains("aura") || lowerAnim.Contains("moon"))
                {
                    return IncomingAttackImpactType.Energy;
                }
                if (lowerAnim.Contains("kick") || lowerAnim.Contains("dash") || lowerAnim.Contains("sweep") || lowerAnim.Contains("gore"))
                {
                    return IncomingAttackImpactType.Kick;
                }
                if (lowerAnim.Contains("hammer") || lowerAnim.Contains("meteor") || lowerAnim.Contains("quake") ||
                    lowerAnim.Contains("titan") || lowerAnim.Contains("slam") || isHeavyOrCrit)
                {
                    return IncomingAttackImpactType.Heavy;
                }
                if (lowerAnim.Contains("draw") || lowerAnim.Contains("cut") || lowerAnim.Contains("fang") || lowerAnim.Contains("head"))
                {
                    return IncomingAttackImpactType.Head;
                }
                if (lowerAnim.Contains("bash") || lowerAnim.Contains("cleave") || lowerAnim.Contains("rend") || lowerAnim.Contains("flurry"))
                {
                    return IncomingAttackImpactType.Punch;
                }
            }

            return abilityIndex switch
            {
                0 => ability1Impact,
                1 => ability2Impact,
                2 => ability3Impact,
                3 => ability4Impact,
                _ => IncomingAttackImpactType.Body
            };
        }

        public static CharacterPoseState MapImpactToDamagePose(IncomingAttackImpactType impact)
        {
            return impact switch
            {
                IncomingAttackImpactType.Head => CharacterPoseState.DAMAGE_HEAD,
                IncomingAttackImpactType.Body => CharacterPoseState.DAMAGE_BODY,
                IncomingAttackImpactType.Punch => CharacterPoseState.DAMAGE_PUNCH,
                IncomingAttackImpactType.Kick => CharacterPoseState.DAMAGE_KICK,
                IncomingAttackImpactType.Energy => CharacterPoseState.DAMAGE_ENERGY,
                IncomingAttackImpactType.Heavy => CharacterPoseState.DAMAGE_HEAVY,
                IncomingAttackImpactType.Knockback => CharacterPoseState.KNOCKBACK,
                _ => CharacterPoseState.DAMAGE_BODY
            };
        }

        /// <summary>
        /// Disables EVERY pose GameObject first, then enables ONLY the single target pose GameObject.
        /// Guarantees zero conflicting simultaneous poses!
        /// </summary>
        private void ForceActivatePoseInternal(CharacterPoseState targetState, bool playPunchTween)
        {
            // Step 1: Strictly disable ALL registered pose GameObjects first
            foreach (var kvp in _poseMap)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.SetActive(false);
                }
            }

            // Step 2: Activate ONLY the requested pose (fallback cleanly to GAMEPLAY_IDLE / ENTRY if ever unassigned)
            GameObject targetGo = null;
            CharacterPoseState resolvedState = targetState;
            if (!_poseMap.TryGetValue(targetState, out targetGo) || targetGo == null)
            {
                if (_poseMap.TryGetValue(CharacterPoseState.GAMEPLAY_IDLE, out targetGo) && targetGo != null)
                    resolvedState = CharacterPoseState.GAMEPLAY_IDLE;
                else if (_poseMap.TryGetValue(CharacterPoseState.ENTRY, out targetGo) && targetGo != null)
                    resolvedState = CharacterPoseState.ENTRY;
            }

            if (targetGo != null)
            {
                targetGo.SetActive(true);
            }

            currentPose = resolvedState;

            if (playPunchTween && visualsRoot != null && gameObject.activeInHierarchy)
            {
                PlaySmoothPoseTransition(resolvedState);
            }
        }

        private void PlaySmoothPoseTransition(CharacterPoseState state)
        {
            if (_transitionTween != null && _transitionTween.IsActive()) _transitionTween.Kill();

            visualsRoot.localScale = _visualsBaseScale;
            visualsRoot.localPosition = _visualsBaseLocalPos;

            switch (state)
            {
                case CharacterPoseState.GAMEPLAY_IDLE:
                    visualsRoot.localScale = new Vector3(_visualsBaseScale.x * 1.05f, _visualsBaseScale.y * 0.95f, 1f);
                    _transitionTween = visualsRoot.DOScale(_visualsBaseScale, 0.24f).SetEase(Ease.OutBack);
                    break;

                case CharacterPoseState.ABILITY_1:
                case CharacterPoseState.ABILITY_2:
                case CharacterPoseState.ABILITY_3:
                    visualsRoot.localScale = new Vector3(_visualsBaseScale.x * 1.09f, _visualsBaseScale.y * 0.94f, 1f);
                    _transitionTween = visualsRoot.DOScale(_visualsBaseScale, 0.20f).SetEase(Ease.OutBack);
                    break;

                case CharacterPoseState.ABILITY_4:
                    visualsRoot.localScale = _visualsBaseScale * 1.14f;
                    _transitionTween = visualsRoot.DOScale(_visualsBaseScale, 0.28f).SetEase(Ease.OutBack);
                    break;

                case CharacterPoseState.DAMAGE_HEAD:
                case CharacterPoseState.DAMAGE_BODY:
                case CharacterPoseState.DAMAGE_PUNCH:
                case CharacterPoseState.DAMAGE_KICK:
                case CharacterPoseState.DAMAGE_ENERGY:
                case CharacterPoseState.DAMAGE_HEAVY:
                case CharacterPoseState.KNOCKBACK:
                    float squish = (state == CharacterPoseState.DAMAGE_HEAVY || state == CharacterPoseState.KNOCKBACK) ? 0.88f : 0.93f;
                    visualsRoot.localScale = new Vector3(_visualsBaseScale.x * (2f - squish), _visualsBaseScale.y * squish, 1f);
                    _transitionTween = visualsRoot.DOScale(_visualsBaseScale, 0.22f).SetEase(Ease.OutElastic);
                    break;

                case CharacterPoseState.DEATH:
                    visualsRoot.localScale = new Vector3(_visualsBaseScale.x * 1.06f, _visualsBaseScale.y * 0.86f, 1f);
                    _transitionTween = visualsRoot.DOScale(_visualsBaseScale, 0.30f).SetEase(Ease.OutQuad);
                    break;

                case CharacterPoseState.VICTORY:
                    visualsRoot.localScale = _visualsBaseScale * 1.10f;
                    _transitionTween = visualsRoot.DOScale(_visualsBaseScale, 0.34f).SetEase(Ease.OutBack);
                    break;
            }
        }

        private IEnumerator RecoverToIdleAfterDamageRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            _damageRecoverRoutine = null;
            if (!_isDead && !_isVictoryLocked && !_isPerformingAttack)
            {
                ForceActivatePoseInternal(CharacterPoseState.GAMEPLAY_IDLE, playPunchTween: false);
            }
        }

        private IEnumerator TransitionToDeathAfterHitRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            _damageRecoverRoutine = null;
            PlayDeathPose();
        }

        /// <summary>
        /// Used by the Editor Prefab Builder to wire all 15 pose GameObjects and per-character metadata cleanly.
        /// </summary>
        public void ConfigurePrefabReferences(
            string charId,
            string charName,
            Transform visuals,
            GameObject entry,
            GameObject gameplay,
            GameObject ab1,
            GameObject ab2,
            GameObject ab3,
            GameObject ab4,
            GameObject dmgHead,
            GameObject dmgBody,
            GameObject dmgPunch,
            GameObject dmgKick,
            GameObject dmgEnergy,
            GameObject dmgHeavy,
            GameObject knockback,
            GameObject death,
            GameObject victory,
            IncomingAttackImpactType imp1,
            IncomingAttackImpactType imp2,
            IncomingAttackImpactType imp3,
            IncomingAttackImpactType imp4)
        {
            characterId = charId;
            characterName = charName;
            visualsRoot = visuals;
            entryPose = entry;
            gameplayPose = gameplay;
            ability1Pose = ab1;
            ability2Pose = ab2;
            ability3Pose = ab3;
            ability4Pose = ab4;
            headDamagePose = dmgHead;
            bodyDamagePose = dmgBody;
            punchDamagePose = dmgPunch;
            kickDamagePose = dmgKick;
            energyDamagePose = dmgEnergy;
            heavyDamagePose = dmgHeavy;
            knockbackPose = knockback;
            deathPose = death;
            victoryPose = victory;
            ability1Impact = imp1;
            ability2Impact = imp2;
            ability3Impact = imp3;
            ability4Impact = imp4;
            currentPose = CharacterPoseState.ENTRY;
        }

        /// <summary>
        /// QA Verification helper: returns count of valid assigned pose GameObjects + Sprites (must be 15/15).
        /// </summary>
        public int CountValidConfiguredPoses(out int activeCount)
        {
            EnsureInitialized();
            int valid = 0;
            activeCount = 0;
            foreach (CharacterPoseState state in Enum.GetValues(typeof(CharacterPoseState)))
            {
                if (_poseMap.TryGetValue(state, out var go) && go != null)
                {
                    if (go.activeSelf) activeCount++;
                    if (_rendererMap.TryGetValue(state, out var sr) && sr != null && sr.sprite != null)
                    {
                        valid++;
                    }
                }
            }
            return valid;
        }
    }
}
