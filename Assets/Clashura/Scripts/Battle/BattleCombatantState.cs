using System;
using System.Collections.Generic;
using UnityEngine;
using Clashura.Characters.Data;
using Clashura.Core;

namespace Clashura.Battle
{
    /// <summary>
    /// Runtime combat state for an individual character in a 3-hero battle team.
    /// Preserves individual HP across swaps and tracks individual ability cooldowns.
    /// </summary>
    [Serializable]
    public class BattleCombatantState
    {
        public CharacterDataSO CharacterData { get; private set; }
        public string CharacterId => CharacterData != null ? CharacterData.CharacterId : string.Empty;
        public string CharacterName => CharacterData != null ? CharacterData.CharacterName : "Hero";
        public Sprite CharacterSprite => CharacterData != null ? CharacterData.CharacterSprite : null;
        public CharacterRole Role => CharacterData != null ? CharacterData.Role : CharacterRole.Vanguard;

        public int CurrentHealth { get; set; }
        public int MaxHealth { get; private set; }
        public int CurrentHp => CurrentHealth;
        public int MaxHp => MaxHealth;
        public float HealthPercent => MaxHealth > 0 ? Mathf.Clamp01((float)CurrentHealth / MaxHealth) : 0f;
        public bool IsDefeated => CurrentHealth <= 0;

        // Ability definitions and live cooldowns (4 abilities)
        public AbilityDataSO[] Abilities { get; private set; } = new AbilityDataSO[4];
        public float[] CooldownTimers { get; private set; } = new float[4];
        public float[] MaxCooldowns { get; private set; } = new float[4];

        public BattleCombatantState(CharacterDataSO data)
        {
            CharacterData = data;
            if (data != null)
            {
                MaxHealth = Mathf.Max(500, data.BaseStats.MaxHealth);
            }
            else
            {
                MaxHealth = 1500;
            }
            CurrentHealth = MaxHealth;

            // Load 4 abilities from character data
            for (int i = 0; i < 4; i++)
            {
                if (data != null && data.Abilities != null && i < data.Abilities.Count && data.Abilities[i] != null)
                {
                    Abilities[i] = data.Abilities[i];
                    MaxCooldowns[i] = Mathf.Max(1.5f, data.Abilities[i].Cooldown);
                }
                else
                {
                    // Default fallback ability
                    MaxCooldowns[i] = 3f + i * 2f;
                }
                CooldownTimers[i] = 0f;
            }
        }

        public void UpdateCooldowns(float deltaTime)
        {
            for (int i = 0; i < 4; i++)
            {
                if (CooldownTimers[i] > 0f)
                {
                    CooldownTimers[i] = Mathf.Max(0f, CooldownTimers[i] - deltaTime);
                }
            }
        }

        public bool IsAbilityReady(int index)
        {
            if (index < 0 || index >= 4) return false;
            return CooldownTimers[index] <= 0f;
        }

        public void TriggerAbilityCooldown(int index)
        {
            if (index >= 0 && index < 4)
            {
                CooldownTimers[index] = MaxCooldowns[index];
            }
        }

        /// <summary>
        /// Applies an opponent Cooldown Increase special effect to ready or active abilities.
        /// </summary>
        public void AddCooldownPenalty(float extraSeconds)
        {
            if (extraSeconds <= 0f) return;
            for (int i = 0; i < 3; i++)
            {
                CooldownTimers[i] = Mathf.Min(MaxCooldowns[i] + extraSeconds, CooldownTimers[i] + extraSeconds);
            }
        }

        public int TakeDamage(int rawDamage)
        {
            return TakeDamageWithDefenseModifier(rawDamage, 0f);
        }

        /// <summary>
        /// Preserves the existing defense reduction curve while supporting server-authoritative Defense Break.
        /// </summary>
        public int TakeDamageWithDefenseModifier(int rawDamage, float defenseBreakPercent)
        {
            int baseDefense = CharacterData != null ? CharacterData.BaseStats.Defense : 50;
            float effectiveDefense = Mathf.Max(0f, baseDefense * (1f - Mathf.Clamp(defenseBreakPercent, 0f, 0.75f)));
            float reduction = Mathf.Clamp(effectiveDefense / (effectiveDefense + 100f), 0.05f, 0.6f);
            int finalDamage = Mathf.Max(10, Mathf.RoundToInt(rawDamage * (1f - reduction)));

            CurrentHealth = Mathf.Max(0, CurrentHealth - finalDamage);
            return finalDamage;
        }

        /// <summary>
        /// Direct HP reduction for server-authoritative Health Drain or Damage Over Time ticks.
        /// </summary>
        public int ApplyDirectDamage(int directDamage)
        {
            int dmg = Mathf.Max(1, directDamage);
            CurrentHealth = Mathf.Max(0, CurrentHealth - dmg);
            return dmg;
        }

        public void Heal(int amount)
        {
            CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        }
    }
}
