using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Clashura.Characters.Data;
using Clashura.Characters.Managers;
using Clashura.Multiplayer;

namespace Clashura.AI.Career
{
    /// <summary>
    /// Master Controller for an AI Gameplay Arena Panel (Easy, Medium, or Hard case).
    /// Features:
    /// - 3v3 Combat Stage (3 Player Heroes vs 3 NOVA AI Heroes)
    /// - Dynamic HP sliders, numeric health readouts, and round countdown clock
    /// - Interactive Action Deck: Attack, Tactical Skill, Ultimate Burst, and Auto-Fight
    /// - Real-time Combat Simulation Log with color-coded fighting telemetry
    /// - AI Behavioral Tuning display (Easy Recruit, Medium Warrior, Hard Champion)
    /// - Victory / Defeat Match Result overlay with career progression persistence
    /// </summary>
    public class AIGameplayPanelController : MonoBehaviour
    {
        [Header("Difficulty Case")]
        [SerializeField] private AIDifficulty difficultyTier = AIDifficulty.Easy;
        public AIDifficulty DifficultyTier => difficultyTier;

        [Header("Databases")]
        [SerializeField] private CharacterDatabaseSO masterDatabase;
        [SerializeField] private AICharacterDatabase aiDatabase;

        [Header("Top HUD Elements")]
        [SerializeField] private TextMeshProUGUI tierBadgeText;
        [SerializeField] private TextMeshProUGUI roundTimerText;
        [SerializeField] private TextMeshProUGUI matchStatusText;
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI aiNameText;
        [SerializeField] private Slider playerTeamHpSlider;
        [SerializeField] private Slider aiTeamHpSlider;
        [SerializeField] private TextMeshProUGUI playerHpText;
        [SerializeField] private TextMeshProUGUI aiHpText;

        [Header("Dynamic Difficulty Visual Elements")]
        [SerializeField] private TextMeshProUGUI matrixReadoutText;
        [SerializeField] private Image raysImage;
        [SerializeField] private Image glowImage;
        [SerializeField] private Image aiShieldIcon;
        [SerializeField] private Image resultMedallionImage;
        [SerializeField] private Sprite easyBadgeSprite;
        [SerializeField] private Sprite mediumBadgeSprite;
        [SerializeField] private Sprite hardBadgeSprite;

        [Header("3v3 Player Team Combatants (Left Side)")]
        [SerializeField] private Image[] playerHeroPortraits = new Image[3];
        [SerializeField] private TextMeshProUGUI[] playerHeroNames = new TextMeshProUGUI[3];
        [SerializeField] private TextMeshProUGUI[] playerHeroRoles = new TextMeshProUGUI[3];
        [SerializeField] private Slider[] playerHeroHpSliders = new Slider[3];

        [Header("3v3 AI NOVA Combatants (Right Side)")]
        [SerializeField] private Image[] aiHeroPortraits = new Image[3];
        [SerializeField] private TextMeshProUGUI[] aiHeroNames = new TextMeshProUGUI[3];
        [SerializeField] private TextMeshProUGUI[] aiHeroRoles = new TextMeshProUGUI[3];
        [SerializeField] private Slider[] aiHeroHpSliders = new Slider[3];

        [Header("Combat Actions & Simulation")]
        [SerializeField] private Button attackButton;
        [SerializeField] private Button skillButton;
        [SerializeField] private Button ultimateButton;
        [SerializeField] private Button autoFightButton;
        [SerializeField] private Button victoryTriggerButton;
        [SerializeField] private Button defeatTriggerButton;
        [SerializeField] private TextMeshProUGUI combatLogText;

        [Header("Navigation Buttons")]
        [SerializeField] private Button backToVersusButton;
        [SerializeField] private Button backToMenuButton;
        [SerializeField] private Button surrenderButton;

        [Header("Match Result Modal")]
        [SerializeField] private GameObject resultModalRoot;
        [SerializeField] private TextMeshProUGUI resultTitleText;
        [SerializeField] private TextMeshProUGUI resultSubtitleText;
        [SerializeField] private TextMeshProUGUI resultXpText;
        [SerializeField] private Button resultContinueButton;
        [SerializeField] private Button resultRematchButton;

        // Combat Simulation State
        private const int MaxTeamHp = 3000;
        private int _playerHp = MaxTeamHp;
        private int _aiHp = MaxTeamHp;
        private float _matchTimer = 99f;
        private bool _isMatchActive = false;
        private List<string> _combatLogLines = new List<string>();

        private List<string> _playerTeamIds = new List<string>();
        private List<string> _aiTeamIds = new List<string>();

        public int PlayerHp => _playerHp;
        public int AIHp => _aiHp;
        public bool IsMatchActive => _isMatchActive;
        public TextMeshProUGUI MatrixReadoutText => matrixReadoutText;
        public Image RaysImage => raysImage;
        public Image GlowImage => glowImage;
        public Image AIShieldIcon => aiShieldIcon;
        public Image ResultMedallionImage => resultMedallionImage;
        public Image[] PlayerHeroPortraits => playerHeroPortraits;
        public Image[] AIHeroPortraits => aiHeroPortraits;
        public TextMeshProUGUI[] AIHeroRoles => aiHeroRoles;
        public TextMeshProUGUI TierBadgeText => tierBadgeText;
        public Button AttackButton => attackButton;
        public Button VictoryTriggerButton => victoryTriggerButton;
        public Button DefeatTriggerButton => defeatTriggerButton;
        public Button BackToVersusButton => backToVersusButton;
        public Button BackToMenuButton => backToMenuButton;
        public GameObject ResultModalRoot => resultModalRoot;

        private void Awake()
        {
            HookButtons();
        }

        private void OnDestroy()
        {
            UnhookButtons();
        }

        private void Update()
        {
            if (_isMatchActive && _matchTimer > 0f)
            {
                _matchTimer -= Time.deltaTime;
                if (roundTimerText != null)
                {
                    roundTimerText.text = Mathf.CeilToInt(_matchTimer).ToString("D2");
                }

                if (_matchTimer <= 0f)
                {
                    // Time limit reached -> judge winner by highest remaining HP
                    if (_playerHp >= _aiHp)
                    {
                        DeclareVictory("TIME EXPIRED — VICTORY BY HEALTH ADVANTAGE");
                    }
                    else
                    {
                        DeclareDefeat("TIME EXPIRED — DEFEAT BY HEALTH DEFICIT");
                    }
                }
            }
        }

        private void HookButtons()
        {
            if (attackButton != null) attackButton.onClick.AddListener(OnAttackClicked);
            if (skillButton != null) skillButton.onClick.AddListener(OnSkillClicked);
            if (ultimateButton != null) ultimateButton.onClick.AddListener(OnUltimateClicked);
            if (autoFightButton != null) autoFightButton.onClick.AddListener(OnAutoFightClicked);
            if (victoryTriggerButton != null) victoryTriggerButton.onClick.AddListener(() => DeclareVictory("AUTHORITATIVE VICTORY TRIGGERED"));
            if (defeatTriggerButton != null) defeatTriggerButton.onClick.AddListener(() => DeclareDefeat("TACTICAL SURRENDER / DEFEAT"));

            if (backToVersusButton != null) backToVersusButton.onClick.AddListener(OnBackToVersusClicked);
            if (backToMenuButton != null) backToMenuButton.onClick.AddListener(OnBackToMenuClicked);
            if (surrenderButton != null) surrenderButton.onClick.AddListener(() => DeclareDefeat("PLAYER FORFEIT"));

            if (resultContinueButton != null) resultContinueButton.onClick.AddListener(OnResultContinueClicked);
            if (resultRematchButton != null) resultRematchButton.onClick.AddListener(OnResultRematchClicked);
        }

        private void UnhookButtons()
        {
            if (attackButton != null) attackButton.onClick.RemoveListener(OnAttackClicked);
            if (skillButton != null) skillButton.onClick.RemoveListener(OnSkillClicked);
            if (ultimateButton != null) ultimateButton.onClick.RemoveListener(OnUltimateClicked);
            if (autoFightButton != null) autoFightButton.onClick.RemoveListener(OnAutoFightClicked);

            if (backToVersusButton != null) backToVersusButton.onClick.RemoveListener(OnBackToVersusClicked);
            if (backToMenuButton != null) backToMenuButton.onClick.RemoveListener(OnBackToMenuClicked);

            if (resultContinueButton != null) resultContinueButton.onClick.RemoveListener(OnResultContinueClicked);
            if (resultRematchButton != null) resultRematchButton.onClick.RemoveListener(OnResultRematchClicked);
        }

        /// <summary>
        /// Reads the selected difficulty directly from PlayerPrefs and configures this single gameplay panel.
        /// </summary>
        public void InitializeGameplayFromPlayerPrefs()
        {
            int diffInt = PlayerPrefs.GetInt(BetterWithAIState.SelectedDifficultyPrefKey, (int)AIDifficulty.Medium);
            AIDifficulty diff = (AIDifficulty)Mathf.Clamp(diffInt, (int)AIDifficulty.Easy, (int)AIDifficulty.Hard);
            InitializeGameplay(diff);
        }

        /// <summary>
        /// Initializes the single gameplay arena panel for the specified difficulty tier:
        /// - Synchronizes PlayerPrefs
        /// - Dynamically configures theme styling (Easy Cyan, Medium Gold, Hard Crimson)
        /// - Populates 3v3 team rosters (AI team sampled strictly for this difficulty)
        /// - Resets HP sliders, combat timer, action deck, and combat ticker
        /// </summary>
        public void InitializeGameplay(AIDifficulty difficulty)
        {
            difficultyTier = difficulty;
            BetterWithAIState.SelectedDifficulty = difficulty;

            _playerHp = MaxTeamHp;
            _aiHp = MaxTeamHp;
            _matchTimer = 99f;
            _isMatchActive = true;
            _combatLogLines.Clear();

            // Dynamic Difficulty Theme Configuration
            Color tierAccentColor;
            string matrixReadout;
            Sprite badgeSprite = null;

            switch (difficulty)
            {
                case AIDifficulty.Easy:
                    tierAccentColor = new Color(0.22f, 0.74f, 0.97f); // Sky Blue #38BDF8
                    matrixReadout = "⚡ NOVA TACTICAL MATRIX v1.2 (RECRUIT) ⚡";
                    badgeSprite = easyBadgeSprite;
                    break;
                case AIDifficulty.Medium:
                    tierAccentColor = new Color(0.98f, 0.80f, 0.08f); // Celestial Gold #FACC15
                    matrixReadout = "⚔ NOVA COMBAT NEXUS v2.5 (WARRIOR) ⚔";
                    badgeSprite = mediumBadgeSprite;
                    break;
                default:
                    tierAccentColor = new Color(0.94f, 0.27f, 0.27f); // Fiery Crimson #EF4444
                    matrixReadout = "☠ NOVA APEX CORE v3.8 (CHAMPION) ☠";
                    badgeSprite = hardBadgeSprite;
                    break;
            }

            if (matrixReadoutText != null)
            {
                matrixReadoutText.text = matrixReadout;
                matrixReadoutText.color = tierAccentColor;
            }

            if (raysImage != null)
            {
                raysImage.color = new Color(tierAccentColor.r, tierAccentColor.g, tierAccentColor.b, 0.35f);
            }

            if (glowImage != null)
            {
                glowImage.color = new Color(tierAccentColor.r, tierAccentColor.g, tierAccentColor.b, 0.50f);
            }

            if (aiShieldIcon != null)
            {
                aiShieldIcon.color = tierAccentColor;
            }

            if (aiNameText != null)
            {
                aiNameText.color = tierAccentColor;
            }

            if (resultMedallionImage != null && badgeSprite != null)
            {
                resultMedallionImage.sprite = badgeSprite;
            }

            InitializeDatabases();
            ResolveTeamRosters();
            PopulateRosterUI();
            UpdateHpDisplay();

            if (tierBadgeText != null)
            {
                string diffName = AIDifficultyManager.GetDifficultyName(difficulty).ToUpper();
                string diffTag = AIDifficultyManager.GetDifficultyTierTag(difficulty);
                tierBadgeText.text = $"[ {diffName} · {diffTag} ]";
                tierBadgeText.color = tierAccentColor;
            }

            if (matchStatusText != null)
            {
                matchStatusText.text = "ROUND 1 / 3 · BATTLE IN PROGRESS";
            }

            if (roundTimerText != null)
            {
                roundTimerText.text = "99";
            }

            if (resultModalRoot != null)
            {
                resultModalRoot.SetActive(false);
            }

            LogCombatEvent($"<color=#FFD700>★ BATTLE COMMENCED ★</color> · ARENA: CELESTIAL STADIUM");
            LogCombatEvent($"<color=#38BDF8>Player Squad</color> VS <color=#F87171>{AIOpponentController.FixedAIDisplayName} Core ({difficulty.ToString().ToUpper()})</color>");
        }

        private void InitializeDatabases()
        {
            if (masterDatabase == null)
            {
                masterDatabase = Resources.Load<CharacterDatabaseSO>("CharacterDatabase");
                if (masterDatabase == null)
                {
#if UNITY_EDITOR
                    masterDatabase = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterDatabaseSO>("Assets/Clashura/Data/Characters/ScriptableObjects/CharacterDatabase.asset");
#endif
                }
            }

            if (aiDatabase == null)
            {
                aiDatabase = AICharacterDatabase.Instance ?? FindFirstObjectByType<AICharacterDatabase>();
            }
        }

        private void ResolveTeamRosters()
        {
            var career = AICareerSaveManager.LoadCareer();

            // 1. Player Team (3 Heroes)
            if (career.hasActiveCareer && career.playerCharacterIds != null && career.playerCharacterIds.Count == 3)
            {
                _playerTeamIds = new List<string>(career.playerCharacterIds);
            }
            else
            {
                _playerTeamIds = AITeamManager.GetPlayerTeamIds(masterDatabase);
            }

            // 2. AI Team (3 Heroes)
            if (career.hasActiveCareer && career.aiCharacterIds != null && career.aiCharacterIds.Count == 3)
            {
                _aiTeamIds = new List<string>(career.aiCharacterIds);
            }
            else
            {
                var randomAI = AIRandomSelector.SelectRandomAITeam(difficultyTier, aiDatabase);
                _aiTeamIds = new List<string>();
                foreach (var entry in randomAI) _aiTeamIds.Add(entry.characterId);
            }
        }

        private void PopulateRosterUI()
        {
            // Player Profile Header
            var localProfile = PlayerMatchProfile.CreateLocalProfile(isHost: true);
            if (playerNameText != null)
            {
                playerNameText.text = $"{localProfile.playerName.ToUpper()} (LVL {localProfile.playerLevel})";
            }

            // AI Profile Header - Always NOVA
            Color aiColor = AIDifficultyManager.GetDifficultyColor(difficultyTier);
            if (aiNameText != null)
            {
                aiNameText.text = $"{AIOpponentController.FixedAIDisplayName} (CORE)";
                aiNameText.color = aiColor;
            }

            // Populate 3 Player Hero Slots
            for (int i = 0; i < 3; i++)
            {
                if (i < _playerTeamIds.Count && masterDatabase != null)
                {
                    var charData = masterDatabase.GetCharacterById(_playerTeamIds[i]);
                    if (playerHeroNames[i] != null) playerHeroNames[i].text = charData != null ? charData.CharacterName.ToUpper() : $"HERO {i + 1}";
                    if (playerHeroRoles[i] != null) playerHeroRoles[i].text = charData != null ? charData.Role.ToString().ToUpper() : "VANGUARD";
                    if (playerHeroPortraits[i] != null && charData != null && charData.Portrait != null)
                    {
                        playerHeroPortraits[i].sprite = charData.Portrait;
                        playerHeroPortraits[i].color = Color.white;
                    }
                }
            }

            // Populate 3 AI Hero Slots
            for (int i = 0; i < 3; i++)
            {
                if (i < _aiTeamIds.Count && masterDatabase != null)
                {
                    var charData = masterDatabase.GetCharacterById(_aiTeamIds[i]);
                    if (aiHeroNames[i] != null) aiHeroNames[i].text = charData != null ? charData.CharacterName.ToUpper() : $"AI COMBATANT {i + 1}";
                    if (aiHeroRoles[i] != null)
                    {
                        aiHeroRoles[i].text = charData != null ? charData.Role.ToString().ToUpper() : "TACTICAL";
                        aiHeroRoles[i].color = aiColor;
                    }
                    if (aiHeroPortraits[i] != null && charData != null && charData.Portrait != null)
                    {
                        aiHeroPortraits[i].sprite = charData.Portrait;
                        aiHeroPortraits[i].color = Color.white;
                    }
                }
            }
        }

        private void UpdateHpDisplay()
        {
            float playerFrac = Mathf.Clamp01((float)_playerHp / MaxTeamHp);
            float aiFrac = Mathf.Clamp01((float)_aiHp / MaxTeamHp);

            if (playerTeamHpSlider != null) playerTeamHpSlider.value = playerFrac;
            if (aiTeamHpSlider != null) aiTeamHpSlider.value = aiFrac;

            if (playerHpText != null) playerHpText.text = $"{_playerHp} / {MaxTeamHp} HP";
            if (aiHpText != null) aiHpText.text = $"{_aiHp} / {MaxTeamHp} HP";

            // Update individual hero sliders proportionally
            for (int i = 0; i < 3; i++)
            {
                if (playerHeroHpSliders[i] != null) playerHeroHpSliders[i].value = playerFrac;
                if (aiHeroHpSliders[i] != null) aiHeroHpSliders[i].value = aiFrac;
            }
        }

        #region Combat Actions

        public void OnAttackClicked()
        {
            if (!_isMatchActive) return;

            int playerDmg = UnityEngine.Random.Range(200, 320);
            int aiDmg = GetAICounterDamage(100, 180, 260);

            ApplyDamage(playerDmg, aiDmg, "Standard Strike", "Counter Bash");
        }

        public void OnSkillClicked()
        {
            if (!_isMatchActive) return;

            int playerDmg = UnityEngine.Random.Range(420, 580);
            int aiDmg = GetAICounterDamage(180, 280, 420);

            ApplyDamage(playerDmg, aiDmg, "Tactical Surge", "Adaptive Counter-Burst");
        }

        public void OnUltimateClicked()
        {
            if (!_isMatchActive) return;

            int playerDmg = UnityEngine.Random.Range(850, 1150);
            int aiDmg = GetAICounterDamage(220, 360, 550);

            ApplyDamage(playerDmg, aiDmg, "★ CELESTIAL OVERDRIVE ★", "Apex Shield Protocol");
        }

        public void OnAutoFightClicked()
        {
            if (!_isMatchActive) return;

            int playerDmg = UnityEngine.Random.Range(300, 450);
            int aiDmg = GetAICounterDamage(150, 240, 350);

            ApplyDamage(playerDmg, aiDmg, "Coordinated Team Volley", "Synchronized Counter-Fire");
        }

        private int GetAICounterDamage(int easyBase, int medBase, int hardBase)
        {
            int baseVal = (difficultyTier == AIDifficulty.Easy) ? easyBase :
                          (difficultyTier == AIDifficulty.Medium) ? medBase : hardBase;

            return UnityEngine.Random.Range(baseVal - 30, baseVal + 50);
        }

        private void ApplyDamage(int toAi, int toPlayer, string playerMove, string aiMove)
        {
            _aiHp = Mathf.Max(0, _aiHp - toAi);
            LogCombatEvent($"<color=#38BDF8>Player</color> executed <b>{playerMove}</b>! Dealt <color=#EF4444>-{toAi} DMG</color> to NOVA.");

            if (_aiHp <= 0)
            {
                UpdateHpDisplay();
                DeclareVictory("ALL ENEMY COMBATANTS DOWNED");
                return;
            }

            _playerHp = Mathf.Max(0, _playerHp - toPlayer);
            LogCombatEvent($"<color=#F87171>NOVA ({difficultyTier.ToString().ToUpper()})</color> returned <b>{aiMove}</b>! Dealt <color=#F59E0B>-{toPlayer} DMG</color>.");

            UpdateHpDisplay();

            if (_playerHp <= 0)
            {
                DeclareDefeat("PLAYER SQUAD WIPED OUT");
            }
        }

        private void LogCombatEvent(string text)
        {
            string timestamp = $"[{Mathf.CeilToInt(_matchTimer).ToString("D2")}s]";
            string fullLine = $"{timestamp} {text}";
            _combatLogLines.Add(fullLine);

            if (_combatLogLines.Count > 3)
            {
                _combatLogLines.RemoveAt(0);
            }

            if (combatLogText != null)
            {
                combatLogText.text = string.Join("\n", _combatLogLines);
            }
        }

        #endregion

        #region Victory & Defeat Flow

        public void DeclareVictory(string reason)
        {
            _isMatchActive = false;
            _aiHp = 0;
            UpdateHpDisplay();

            LogCombatEvent($"<color=#10B981><b>★ VICTORY ACHIEVED ★</b> — {reason}</color>");

            // Update Career Save
            var career = AICareerSaveManager.LoadCareer();
            career.hasActiveCareer = true;
            career.completedMatches++;
            career.careerLevel = Mathf.Max(career.careerLevel, 1 + career.completedMatches);
            career.saveTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            AICareerSaveManager.SaveCareer(career);

            if (resultModalRoot != null)
            {
                resultModalRoot.SetActive(true);
                if (resultTitleText != null)
                {
                    resultTitleText.text = "VICTORY";
                    resultTitleText.color = new Color(0.2f, 0.95f, 0.45f);
                }
                if (resultSubtitleText != null)
                {
                    resultSubtitleText.text = $"NOVA ({difficultyTier.ToString().ToUpper()} TIER) DEFEATED · ARENA CLEARED";
                }
                if (resultXpText != null)
                {
                    resultXpText.text = $"+350 CAREER XP · CAREER LEVEL {career.careerLevel} REACHED!";
                }
            }

            if (matchStatusText != null)
            {
                matchStatusText.text = "MATCH CONCLUDED · VICTORY ACHIEVED";
            }
        }

        public void DeclareDefeat(string reason)
        {
            _isMatchActive = false;
            _playerHp = 0;
            UpdateHpDisplay();

            LogCombatEvent($"<color=#EF4444><b>DEFEAT</b> — {reason}</color>");

            if (resultModalRoot != null)
            {
                resultModalRoot.SetActive(true);
                if (resultTitleText != null)
                {
                    resultTitleText.text = "DEFEAT";
                    resultTitleText.color = new Color(0.95f, 0.25f, 0.25f);
                }
                if (resultSubtitleText != null)
                {
                    resultSubtitleText.text = $"SQUAD OVERWHELMED BY NOVA ({difficultyTier.ToString().ToUpper()})";
                }
                if (resultXpText != null)
                {
                    resultXpText.text = "+75 CONSOLATION XP · RETRY TO ADVANCE CAREER";
                }
            }

            if (matchStatusText != null)
            {
                matchStatusText.text = "MATCH CONCLUDED · DEFEAT";
            }
        }

        public void OnResultContinueClicked()
        {
            if (resultModalRoot != null) resultModalRoot.SetActive(false);
            if (AICareerMasterUI.Instance != null)
            {
                AICareerMasterUI.Instance.ShowCareerMenu();
            }
        }

        public void OnResultRematchClicked()
        {
            if (resultModalRoot != null) resultModalRoot.SetActive(false);
            InitializeGameplay(difficultyTier);
        }

        public void OnBackToVersusClicked()
        {
            _isMatchActive = false;
            if (AICareerMasterUI.Instance != null)
            {
                AICareerMasterUI.Instance.ShowVersusScreen(difficultyTier);
            }
        }

        public void OnBackToMenuClicked()
        {
            _isMatchActive = false;
            if (AICareerMasterUI.Instance != null)
            {
                AICareerMasterUI.Instance.ShowCareerMenu();
            }
        }

        #endregion
    }
}
