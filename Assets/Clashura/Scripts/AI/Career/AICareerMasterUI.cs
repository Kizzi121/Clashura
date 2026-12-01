using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

namespace Clashura.AI.Career
{
    /// <summary>
    /// Master coordinator for the Unified AI Career Mode screen.
    /// Manages all modular panels inside ONE single scene without scene reloads:
    /// - Panel 1: AI Career Menu (New Game, Continue, Confirmation Dialog)
    /// - Panel 2: Difficulty Selection (Better With AI: Easy, Medium, Hard)
    /// - Panel 3: 3v3 Versus Screen (Player Team vs permanent NOVA AI Team)
    /// - Panel 4: 3v3 Gameplay Arena (Single unified panel dynamically configured from PlayerPrefs)
    /// </summary>
    public class AICareerMasterUI : MonoBehaviour
    {
        public enum PanelType
        {
            CareerMenu = 0,
            DifficultySelect = 1,
            AIVersus = 2,
            Gameplay = 3
        }

        private static AICareerMasterUI _instance;
        public static AICareerMasterUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<AICareerMasterUI>();
                }
                return _instance;
            }
        }

        [Header("Master Panels")]
        [SerializeField] private GameObject careerMenuPanel;
        [SerializeField] private GameObject difficultySelectPanel;
        [SerializeField] private GameObject versusScreenPanel;
        [SerializeField] private GameObject confirmationModalPanel;
        [SerializeField] private GameObject gameplayPanel;

        [Header("Sub-Controllers")]
        [SerializeField] private AICareerUI careerUI;
        [SerializeField] private BetterWithAIController difficultyUI;
        [SerializeField] private AIVSScreenController versusUI;
        [SerializeField] private AIGameplayPanelController gameplayController;

        [Header("Header / Mode Badge")]
        [SerializeField] private TextMeshProUGUI masterModeBadge;

        private PanelType _currentPanel = PanelType.CareerMenu;
        public PanelType CurrentPanel => _currentPanel;

        public GameObject CareerMenuPanel => careerMenuPanel;
        public GameObject DifficultySelectPanel => difficultySelectPanel;
        public GameObject VersusScreenPanel => versusScreenPanel;
        public GameObject ConfirmationModalPanel => confirmationModalPanel;
        public GameObject GameplayPanel => gameplayPanel;

        public AICareerUI CareerUI => careerUI;
        public BetterWithAIController DifficultyUI => difficultyUI;
        public AIVSScreenController VersusUI => versusUI;
        public AIGameplayPanelController GameplayController => gameplayController;

        // Backward compatibility accessors for existing tests/references
        public GameObject GameplayEasyPanel => gameplayPanel;
        public GameObject GameplayMediumPanel => gameplayPanel;
        public GameObject GameplayHardPanel => gameplayPanel;
        public AIGameplayPanelController GameplayEasyController => gameplayController;
        public AIGameplayPanelController GameplayMediumController => gameplayController;
        public AIGameplayPanelController GameplayHardController => gameplayController;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Start()
        {
            // Default to starting on Career Menu panel
            ShowCareerMenu();
        }

        private void SetAllPanelsInactive()
        {
            if (careerMenuPanel != null) careerMenuPanel.SetActive(false);
            if (difficultySelectPanel != null) difficultySelectPanel.SetActive(false);
            if (versusScreenPanel != null) versusScreenPanel.SetActive(false);
            if (confirmationModalPanel != null) confirmationModalPanel.SetActive(false);
            if (gameplayPanel != null) gameplayPanel.SetActive(false);
        }

        /// <summary>
        /// Activates Panel 1: AI Career Menu (New Game / Continue / Confirmation Dialog).
        /// </summary>
        public void ShowCareerMenu()
        {
            _currentPanel = PanelType.CareerMenu;
            SetAllPanelsInactive();

            if (careerMenuPanel != null) careerMenuPanel.SetActive(true);

            if (careerUI != null)
            {
                careerUI.RefreshCareerStatus();
            }

            if (masterModeBadge != null)
            {
                masterModeBadge.transform.parent.gameObject.SetActive(true);
                masterModeBadge.text = "AI CAREER · CAMPAIGN";
            }

            Debug.Log("[AICareerMasterUI] Seamlessly switched to Panel 1: AI Career Menu");
        }

        /// <summary>
        /// Activates Panel 2: Difficulty Selection (Better With AI: Easy, Medium, Hard).
        /// </summary>
        public void ShowDifficultySelection()
        {
            _currentPanel = PanelType.DifficultySelect;
            SetAllPanelsInactive();

            if (difficultySelectPanel != null) difficultySelectPanel.SetActive(true);

            if (difficultyUI != null)
            {
                difficultyUI.ApplyDifficultySelection(BetterWithAIState.SelectedDifficulty, logMessage: false);
            }

            if (masterModeBadge != null)
            {
                masterModeBadge.transform.parent.gameObject.SetActive(true);
                masterModeBadge.text = "AI CAREER · DIFFICULTY";
            }

            Debug.Log("[AICareerMasterUI] Seamlessly switched to Panel 2: Difficulty Selection");
        }

        /// <summary>
        /// Activates Panel 3: 3v3 Versus Screen (Player Team vs NOVA AI Team).
        /// </summary>
        public void ShowVersusScreen(AIDifficulty? difficulty = null)
        {
            _currentPanel = PanelType.AIVersus;
            SetAllPanelsInactive();

            if (versusScreenPanel != null) versusScreenPanel.SetActive(true);

            if (difficulty.HasValue)
            {
                BetterWithAIState.SelectedDifficulty = difficulty.Value;
            }

            if (versusUI != null)
            {
                versusUI.LoadAndDisplayMatchup();
            }

            if (masterModeBadge != null)
            {
                masterModeBadge.transform.parent.gameObject.SetActive(true);
                masterModeBadge.text = "3v3 AI ARENA · SHOWDOWN";
            }

            Debug.Log($"[AICareerMasterUI] Seamlessly switched to Panel 3: 3v3 Versus Screen (Difficulty: {BetterWithAIState.SelectedDifficulty})");
        }

        /// <summary>
        /// Activates the SINGLE dedicated 3v3 Gameplay Arena Panel,
        /// dynamically checking which difficulty was selected with the help of PlayerPrefs!
        /// </summary>
        public void ShowGameplay(AIDifficulty? difficulty = null)
        {
            _currentPanel = PanelType.Gameplay;
            SetAllPanelsInactive();

            if (gameplayPanel != null) gameplayPanel.SetActive(true);

            AIDifficulty selectedDiff;
            if (difficulty.HasValue)
            {
                selectedDiff = difficulty.Value;
                PlayerPrefs.SetInt(BetterWithAIState.SelectedDifficultyPrefKey, (int)selectedDiff);
                PlayerPrefs.Save();
            }
            else
            {
                // Authoritative requirement: check which one is selected with the help of PlayerPrefs!
                int diffInt = PlayerPrefs.GetInt(BetterWithAIState.SelectedDifficultyPrefKey, (int)AIDifficulty.Medium);
                selectedDiff = (AIDifficulty)Mathf.Clamp(diffInt, (int)AIDifficulty.Easy, (int)AIDifficulty.Hard);
            }

            if (gameplayController != null)
            {
                gameplayController.InitializeGameplay(selectedDiff);
            }

            if (masterModeBadge != null)
            {
                masterModeBadge.transform.parent.gameObject.SetActive(false);
            }

            Debug.Log($"[AICareerMasterUI] Seamlessly switched to Single Gameplay Arena Panel (Difficulty from PlayerPrefs: {selectedDiff})");
        }

        public void ShowGameplayEasy() => ShowGameplay(AIDifficulty.Easy);
        public void ShowGameplayMedium() => ShowGameplay(AIDifficulty.Medium);
        public void ShowGameplayHard() => ShowGameplay(AIDifficulty.Hard);

        /// <summary>
        /// Returns to Main Menu scene.
        /// </summary>
        public void ReturnToMainMenu()
        {
            Debug.Log("[AICareerMasterUI] Returning to Main Menu...");
            SceneManager.LoadScene(AICareerManager.SceneMainMenu);
        }
    }
}
