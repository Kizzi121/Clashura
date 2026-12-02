using System;
using System.Collections.Generic;
using UnityEngine;
using Clashura.Core;

namespace Clashura.Characters.Data
{
    /// <summary>
    /// Data-driven palette helper for Clashura.Core.AbilityColor so UI screens read
    /// consistent, high-contrast color tokens directly from the SOP rather than hardcoding them.
    /// </summary>
    public static class AbilityColorPalette
    {
        public static string GetDisplayName(AbilityColor color)
        {
            switch (color)
            {
                case AbilityColor.Yellow: return "YELLOW";
                case AbilityColor.Red: return "RED";
                case AbilityColor.Green: return "GREEN";
                case AbilityColor.Blue: return "BLUE";
                case AbilityColor.Ultraviolet: return "ULTRAVIOLET";
                default: return "NEUTRAL";
            }
        }

        public static Color GetPrimaryColor(AbilityColor color)
        {
            switch (color)
            {
                case AbilityColor.Yellow: return new Color(0.98f, 0.80f, 0.14f, 1f);      // Radiant Amber-Yellow
                case AbilityColor.Red: return new Color(0.94f, 0.26f, 0.30f, 1f);         // Crimson Red
                case AbilityColor.Green: return new Color(0.18f, 0.84f, 0.48f, 1f);       // Emerald Green
                case AbilityColor.Blue: return new Color(0.22f, 0.76f, 0.98f, 1f);        // Sapphire Blue
                case AbilityColor.Ultraviolet: return new Color(0.72f, 0.32f, 1.00f, 1f); // Electric Ultraviolet
                default: return Color.white;
            }
        }

        public static Color GetBadgeBackgroundColor(AbilityColor color)
        {
            switch (color)
            {
                case AbilityColor.Yellow: return new Color(0.96f, 0.78f, 0.14f, 0.98f);
                case AbilityColor.Red: return new Color(0.86f, 0.18f, 0.24f, 0.98f);
                case AbilityColor.Green: return new Color(0.12f, 0.72f, 0.40f, 0.98f);
                case AbilityColor.Blue: return new Color(0.12f, 0.56f, 0.92f, 0.98f);
                case AbilityColor.Ultraviolet: return new Color(0.56f, 0.18f, 0.92f, 0.98f);
                default: return new Color(0.2f, 0.2f, 0.3f, 0.95f);
            }
        }

        public static Color GetContrastTextColor(AbilityColor color)
        {
            switch (color)
            {
                case AbilityColor.Yellow: return new Color(0.10f, 0.07f, 0.01f, 1f); // Dark ink on bright Yellow
                default: return Color.white;
            }
        }

        public static string GetHexTag(AbilityColor color)
        {
            switch (color)
            {
                case AbilityColor.Yellow: return "#FACC15";
                case AbilityColor.Red: return "#F87171";
                case AbilityColor.Green: return "#4ADE80";
                case AbilityColor.Blue: return "#38BDF8";
                case AbilityColor.Ultraviolet: return "#C084FC";
                default: return "#FFFFFF";
            }
        }
    }

    /// <summary>
    /// Complete catalogue of server-authoritative special effects supported across all 18 characters.
    /// Preserves original enum indices (0..8) and adds full A-L SOP effect coverage (9..19).
    /// </summary>
    public enum AbilitySpecialEffect
    {
        None = 0,
        Burn = 1,               // Damage Over Time (Fire)
        ArmorBreak = 2,         // Defense Break alias
        Stun = 3,               // Turn Disruption alias
        Shield = 4,             // K. Shield (absorbs incoming damage)
        Lifesteal = 5,          // Health Drain + Self Heal hybrid
        ArcaneSurge = 6,        // Bonus arcane burst
        FrostSlow = 7,          // Cooldown/tempo chill
        RageExecution = 8,      // Ultraviolet execution burst
        AbilityLock = 9,        // A. Prevent opponent from selecting a specific ability for N turns
        TurnDisruption = 10,    // B. Skip/disable opponent's next action
        SwapLock = 11,          // C. Prevent opponent from swapping characters for N turns
        HealthDrain = 12,       // D. Reduce opponent HP by configured amount or percentage
        EnergyDrain = 13,       // E. Reduce opponent's energy/power resource
        UltravioletLock = 14,   // F. Block opponent Ability 4 (Ultraviolet) even at full energy/rage
        EnergyReduction = 15,   // G. Reduce normal 125 energy gain per turn to configured amount (e.g. 25)
        DamageOverTime = 16,    // H. Apply recurring damage over multiple turns
        DefenseBreak = 17,      // I. Temporarily reduce opponent defense
        Healing = 18,           // J. Restore configured HP to the user
        CooldownIncrease = 19   // L. Increase opponent's ability cooldowns
    }

    /// <summary>
    /// Structured status effect configuration stored inside each AbilityDataSO.
    /// Allows tuning status durations, targets, and blocking behaviors purely via data.
    /// </summary>
    [Serializable]
    public struct AbilityStatusEffectConfig
    {
        [Tooltip("Short readable label shown in battle HUD and notifications.")]
        public string statusLabel;
        [Tooltip("Human-readable tactical summary of this status effect.")]
        public string statusDescription;
        [Tooltip("True for self-buffs (Healing, Shield); false for opponent debuffs.")]
        public bool targetSelf;
        [Tooltip("Specific ability slot (0..2) targeted by AbilityLock, or -1 for server-chosen ready basic slot.")]
        public int targetAbilitySlot;
        [Tooltip("Per-turn energy gain override when EnergyReduction is active (normal is 125, e.g., 25).")]
        public int reducedTurnEnergyGain;
        [Tooltip("True if HealthDrain value is a percentage of opponent Max HP (e.g. 0.14 = 14%), false if flat HP.")]
        public bool isPercentageValue;
    }

    /// <summary>
    /// Master ScriptableObject defining an individual character ability SOP (Standard Operating Profile).
    /// Located under Assets/Clashura/Data/Characters/AbilityData/.
    ///
    /// Stores complete per-character configuration:
    /// - Character ID & Name, Ability ID, Name, Number (1..4)
    /// - Color Identity (Yellow / Red / Green or Blue / Ultraviolet)
    /// - Base Damage, Ability Power, Ability Score, Attack Priority, Crit stats
    /// - Configurable Counter Colors, Counter Multipliers, Weakness Colors, and Resistance Values
    /// - Unique Special Effect Type, Value, Duration, and Status Effect Configuration
    /// - Energy Cost, Cooldown, Description, Animation Reference, and VFX Reference
    /// </summary>
    [CreateAssetMenu(fileName = "NewAbilityData", menuName = "Clashura/Characters/Ability Data")]
    public class AbilityDataSO : ScriptableObject
    {
        [Header("Character Ownership (SOP Identity)")]
        [SerializeField] private string characterId;
        [SerializeField] private string characterName;

        [Header("Ability Identity")]
        [SerializeField] private string abilityId;
        [SerializeField] private string abilityName;
        [Range(1, 4)]
        [SerializeField] private int abilityNumber = 1;
        [SerializeField] private AbilityColor colorIdentity = AbilityColor.Yellow;
        [SerializeField] private Sprite icon;
        [TextArea(2, 4)]
        [SerializeField] private string description;

        [Header("Parameters")]
        [SerializeField] private AbilityType abilityType = AbilityType.Skill;
        [SerializeField] private float cooldown = 5.0f;

        [Header("Combat Power, Score & Server Priority")]
        [Tooltip("Individual base damage configured for this character's ability.")]
        [SerializeField] private int baseDamage = 100;
        [Tooltip("Configured ability power rating compared by the authoritative server to determine execution order.")]
        [SerializeField] private int abilityPower = 100;
        [Tooltip("Base score/points awarded when this ability lands in battle.")]
        [SerializeField] private int abilityScoreValue = 65;
        [Tooltip("Additional attack priority weight for server-authoritative priority comparison.")]
        [SerializeField] private int attackPriority = 10;
        [Tooltip("Critical hit chance (0..1) applied during combat damage calculation.")]
        [Range(0f, 1f)]
        [SerializeField] private float criticalChance = 0.15f;
        [Tooltip("Critical damage multiplier applied when a critical hit triggers.")]
        [SerializeField] private float criticalMultiplier = 1.45f;
        [Tooltip("Energy cost consumed when executing this ability (against 125/turn normal gain).")]
        [SerializeField] private int energyCost = 45;

        [Header("Color Counter & Resistance SOP")]
        [Tooltip("Color identities that this ability counters for bonus damage.")]
        [SerializeField] private List<AbilityColor> counterColors = new List<AbilityColor>();
        [Tooltip("Damage multiplier applied when countering one of CounterColors (e.g. 1.28 = +28% damage).")]
        [SerializeField] private float counterDamageMultiplier = 1.25f;
        [Tooltip("Color identities this character/ability is weak against.")]
        [SerializeField] private List<AbilityColor> weaknessColors = new List<AbilityColor>();
        [Tooltip("Color identity this ability/hero naturally resists.")]
        [SerializeField] private AbilityColor resistanceColor = AbilityColor.Yellow;
        [Tooltip("Damage reduction percent (0..0.45) when defending against ResistanceColor.")]
        [Range(0f, 0.45f)]
        [SerializeField] private float resistanceValue = 0.12f;

        [Header("Special Effect & Status Configuration")]
        [Tooltip("Unique special effect triggered by this ability.")]
        [SerializeField] private AbilitySpecialEffect specialEffect = AbilitySpecialEffect.None;
        [Tooltip("Magnitude of the special effect (e.g. % drain, flat HP, energy drain, shield HP, DoT dmg).")]
        [SerializeField] private float specialEffectValue = 0f;
        [Tooltip("Duration in turns for temporary effects (e.g. 2 turns for Ability Lock, Swap Lock, UV Lock).")]
        [SerializeField] private int effectDuration = 0;
        [SerializeField] private AbilityStatusEffectConfig statusEffectConfig;

        [Header("Execution Visual References")]
        [Tooltip("Animation style/trigger identifier preserving character-specific attack motion.")]
        [SerializeField] private string animationReference;
        [Tooltip("VFX style identifier preserving character-specific color and impact effects.")]
        [SerializeField] private string vfxReference;

        // Public Read-Only Properties (Preserving all existing getters + new SOP getters)
        public string CharacterId => characterId;
        public string CharacterName => characterName;
        public string AbilityId => abilityId;
        public string AbilityName => abilityName;
        public int AbilityNumber => abilityNumber;
        public AbilityColor ColorIdentity => colorIdentity;
        public Sprite Icon => icon;
        public string Description => description;
        public AbilityType AbilityType => abilityType;
        public float Cooldown => cooldown;

        public int BaseDamage => baseDamage;
        public int AbilityPower => abilityPower;
        public int AbilityScoreValue => abilityScoreValue;
        public int AttackPriority => attackPriority;
        public float CriticalChance => criticalChance;
        public float CriticalMultiplier => criticalMultiplier;
        public int EnergyCost => energyCost;

        public IReadOnlyList<AbilityColor> CounterColors => counterColors;
        public float CounterDamageMultiplier => counterDamageMultiplier;
        public IReadOnlyList<AbilityColor> WeaknessColors => weaknessColors;
        public AbilityColor ResistanceColor => resistanceColor;
        public float ResistanceValue => resistanceValue;

        public AbilitySpecialEffect SpecialEffect => specialEffect;
        public float SpecialEffectValue => specialEffectValue;
        public int EffectDuration => effectDuration;
        public AbilityStatusEffectConfig StatusEffectConfig => statusEffectConfig;

        public string AnimationReference => animationReference;
        public string VfxReference => vfxReference;

        /// <summary>
        /// Effective priority score read by ClashuraBattleServerAuthority when comparing two abilities.
        /// Keeps priority strictly anchored to the character's configured AbilityPower and AttackPriority.
        /// </summary>
        public int EffectivePriorityScore => abilityPower * 10 + attackPriority;

        /// <summary>
        /// Checks whether this ability's SOP grants a color counter advantage against the target color.
        /// </summary>
        public bool CountersColor(AbilityColor defendingColor)
        {
            return counterColors != null && counterColors.Contains(defendingColor);
        }

        public bool IsWeakAgainst(AbilityColor incomingColor)
        {
            return weaknessColors != null && weaknessColors.Contains(incomingColor);
        }

        public void Initialize(string id, string name, string desc, AbilityType type, float cd, Sprite iconSprite = null)
        {
            abilityId = id;
            abilityName = name;
            description = desc;
            abilityType = type;
            cooldown = cd;
            icon = iconSprite;
        }

        public void ConfigureCombatStats(
            int dmg,
            int power,
            int priority,
            float critChance,
            float critMult,
            int cost,
            AbilitySpecialEffect effect,
            float effectValue)
        {
            baseDamage = Mathf.Max(10, dmg);
            abilityPower = Mathf.Max(10, power);
            attackPriority = priority;
            criticalChance = Mathf.Clamp01(critChance);
            criticalMultiplier = Mathf.Max(1.0f, critMult);
            energyCost = Mathf.Max(0, cost);
            specialEffect = effect;
            specialEffectValue = effectValue;
        }

        /// <summary>
        /// Configures the complete individual Character Ability SOP fields cleanly and persists them on the asset.
        /// </summary>
        public void ConfigureFullSOP(
            string ownerCharId,
            string ownerCharName,
            int slotNumber1To4,
            AbilityColor color,
            int dmg,
            int power,
            int scoreVal,
            int priority,
            float critChance,
            float critMult,
            int cost,
            float cd,
            List<AbilityColor> counters,
            float counterMult,
            List<AbilityColor> weaknesses,
            AbilityColor resistColor,
            float resistVal,
            AbilitySpecialEffect effect,
            float effectValue,
            int durationTurns,
            AbilityStatusEffectConfig statusCfg,
            string desc,
            string animRef,
            string vfxRef)
        {
            characterId = ownerCharId;
            characterName = ownerCharName;
            abilityNumber = Mathf.Clamp(slotNumber1To4, 1, 4);
            colorIdentity = (abilityNumber == 4) ? AbilityColor.Ultraviolet : color;

            baseDamage = Mathf.Max(10, dmg);
            abilityPower = Mathf.Max(10, power);
            abilityScoreValue = Mathf.Max(10, scoreVal);
            attackPriority = priority;
            criticalChance = Mathf.Clamp01(critChance);
            criticalMultiplier = Mathf.Max(1.0f, critMult);
            energyCost = Mathf.Max(0, cost);
            cooldown = Mathf.Max(0f, cd);

            counterColors = counters != null ? new List<AbilityColor>(counters) : new List<AbilityColor>();
            counterDamageMultiplier = Mathf.Clamp(counterMult, 1.05f, 1.75f);
            weaknessColors = weaknesses != null ? new List<AbilityColor>(weaknesses) : new List<AbilityColor>();
            resistanceColor = resistColor;
            resistanceValue = Mathf.Clamp(resistVal, 0f, 0.45f);

            specialEffect = effect;
            specialEffectValue = effectValue;
            effectDuration = Mathf.Max(0, durationTurns);
            statusEffectConfig = statusCfg;

            if (!string.IsNullOrWhiteSpace(desc)) description = desc;
            animationReference = animRef;
            vfxReference = vfxRef;
        }
    }
}
