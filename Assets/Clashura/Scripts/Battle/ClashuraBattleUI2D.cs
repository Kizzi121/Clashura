using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

namespace Clashura.Battle
{
    public enum BattleNotificationTheme
    {
        Player1,
        Player2,
        BothSelected,
        TurnCompleted,
        Warning
    }
    /// <summary>
    /// Master UI Controller for the 2D Battle Scene.
    /// Requirements:
    /// - TOP HUD:
    ///   - Player: Name, Score/Points, Energy Bar, Health Bar.
    ///   - Opponent: Name, Score/Points, Energy Bar, Health Bar.
    ///   - Center: 60-second countdown timer, Prominent Status Message.
    /// - EXACTLY FIVE LARGE BOTTOM BUTTONS:
    ///   1. Ability 1
    ///   2. Ability 2
    ///   3. Ability 3
    ///   4. Ability 4 (RAGE BURST)
    ///   5. SWAP
    /// - Clear visual status messages:
    ///   - "Choose Your Ability"
    ///   - "Opponent Has Selected"
    ///   - "Waiting For Opponent"
    ///   - "Both Abilities Selected"
    ///   - "Executing Abilities"
    ///   - "Actions Completed"
    /// </summary>
    public class ClashuraBattleUI2D : MonoBehaviour
    {
        [Header("Top HUD: Player (Left)")]
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI playerPointsText;
        [SerializeField] private TextMeshProUGUI playerCharNameText;
        [SerializeField] private Slider playerHpSlider;
        [SerializeField] private TextMeshProUGUI playerHpText;
        [SerializeField] private Slider playerEnergySlider;
        [SerializeField] private TextMeshProUGUI playerEnergyText;

        [Header("Top HUD: Opponent (Right)")]
        [SerializeField] private TextMeshProUGUI opponentNameText;
        [SerializeField] private TextMeshProUGUI opponentPointsText;
        [SerializeField] private TextMeshProUGUI opponentCharNameText;
        [SerializeField] private Slider opponentHpSlider;
        [SerializeField] private TextMeshProUGUI opponentHpText;
        [SerializeField] private Slider opponentEnergySlider;
        [SerializeField] private TextMeshProUGUI opponentEnergyText;

        [Header("Top HUD: Center")]
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private TextMeshProUGUI modeBadgeText;
        [SerializeField] private TextMeshProUGUI battleStatusBannerText;
        [SerializeField] private GameObject statusBannerRoot;

        [Header("Top HUD: Color Rumble Alignment")]
        [SerializeField] private TextMeshProUGUI turnText;
        [SerializeField] private TextMeshProUGUI pipsText;
        [SerializeField] private Slider timerBarSlider;
        [SerializeField] private GameObject activeStatusPanelRoot;
        [SerializeField] private TextMeshProUGUI activeStatusHeader;
        [SerializeField] private TextMeshProUGUI activeStatusText;

        [Header("RAGE BURST Ultimate Energy Meter")]
        [SerializeField] private Slider rageBurstSlider;
        [SerializeField] private TextMeshProUGUI rageBurstPercentText;
        [SerializeField] private TextMeshProUGUI rageBurstStatusText;

        [Header("Bottom Combat Buttons (EXACTLY 5 LARGE BUTTONS)")]
        [SerializeField] private Button btnAbility1;
        [SerializeField] private TextMeshProUGUI ab1NameText;
        [SerializeField] private Image ab1CdOverlay;
        [SerializeField] private TextMeshProUGUI ab1CdText;
        [SerializeField] private GameObject ab1SelectedHighlight;

        [SerializeField] private Button btnAbility2;
        [SerializeField] private TextMeshProUGUI ab2NameText;
        [SerializeField] private Image ab2CdOverlay;
        [SerializeField] private TextMeshProUGUI ab2CdText;
        [SerializeField] private GameObject ab2SelectedHighlight;

        [SerializeField] private Button btnAbility3;
        [SerializeField] private TextMeshProUGUI ab3NameText;
        [SerializeField] private Image ab3CdOverlay;
        [SerializeField] private TextMeshProUGUI ab3CdText;
        [SerializeField] private GameObject ab3SelectedHighlight;

        [SerializeField] private Button btnAbility4; // RAGE BURST
        [SerializeField] private TextMeshProUGUI ab4NameText;
        [SerializeField] private GameObject ab4LockOverlay;
        [SerializeField] private TextMeshProUGUI ab4LockText;
        [SerializeField] private GameObject ab4GlowEffect;
        [SerializeField] private Image ab4CdOverlay;
        [SerializeField] private TextMeshProUGUI ab4CdText;
        [SerializeField] private GameObject ab4SelectedHighlight;

        [SerializeField] private Button btnSwap; // SWAP
        [SerializeField] private TextMeshProUGUI swapLabelText;
        [SerializeField] private TextMeshProUGUI swapNextHeroText;

        [Header("Result Modal")]
        [SerializeField] private GameObject resultModalRoot;
        [SerializeField] private TextMeshProUGUI resultTitleText;
        [SerializeField] private TextMeshProUGUI resultSubtitleText;
        [SerializeField] private Button resultContinueButton;
        [SerializeField] private Button resultRematchButton;

        [Header("Floating Damage Container")]
        [SerializeField] private Canvas worldCanvas;
        [SerializeField] private GameObject floatingDamagePrefab;

        // Animated Fantasy Battle Notification Banner (constructed automatically on BattleCanvas below Top HUD)
        private RectTransform _notifRoot;
        private CanvasGroup _notifCanvasGroup;
        private Image _notifBgImage;
        private Image _notifAccentStrip;
        private Outline _notifBorderOutline;
        private TextMeshProUGUI _notifIconLeft;
        private TextMeshProUGUI _notifIconRight;
        private TextMeshProUGUI _notifMessageText;
        private Sequence _notifSequence;

        public Button BtnAbility1 => btnAbility1;
        public Button BtnAbility2 => btnAbility2;
        public Button BtnAbility3 => btnAbility3;
        public Button BtnAbility4 => btnAbility4;
        public Button BtnSwap => btnSwap;
        public Button ResultContinueButton => resultContinueButton;
        public Button ResultRematchButton => resultRematchButton;

        private void Awake()
        {
            if (resultModalRoot != null) resultModalRoot.SetActive(false);
            if (ab4GlowEffect != null) ab4GlowEffect.SetActive(false);
            ClearAbilityHighlights();
            EnsureAnimatedNotificationBanner();
        }

        private void OnDestroy()
        {
            if (_notifSequence != null && _notifSequence.IsActive()) _notifSequence.Kill();
        }

        public void SetModeBadge(string modeName)
        {
            if (modeBadgeText != null) modeBadgeText.text = modeName;
        }

        public void SetTurn(int turn)
        {
            if (turnText != null) turnText.text = $"Turn: {turn}";
        }

        public void SetPips(int pips)
        {
            if (pipsText != null) pipsText.text = $"Pip:{pips}";
        }

        public void SetActiveStatusEffect(string effect, string header = "Active Status Effect", Color? color = null)
        {
            if (activeStatusHeader != null) activeStatusHeader.text = header;
            if (activeStatusText != null)
            {
                activeStatusText.text = effect;
                activeStatusText.color = color ?? Color.white;
            }
            if (activeStatusPanelRoot != null) activeStatusPanelRoot.SetActive(!string.IsNullOrEmpty(effect));

            // Also mirror to legacy banner
            SetStatusMessage(effect, color);
        }

        /// <summary>
        /// Updates the prominent battle status message.
        /// Useful status messages:
        /// - "Choose Your Ability"
        /// - "Opponent Has Selected. Choose your ability."
        /// - "Waiting For Opponent"
        /// - "Both Abilities Selected - Locking Selections..."
        /// - "Executing Abilities"
        /// - "Actions Completed"
        /// </summary>
        public void SetStatusMessage(string message, Color? color = null)
        {
            if (battleStatusBannerText != null)
            {
                battleStatusBannerText.text = message;
                battleStatusBannerText.color = color ?? Color.white;
            }
            if (statusBannerRoot != null)
            {
                statusBannerRoot.SetActive(!string.IsNullOrEmpty(message));
            }
        }

        public void UpdatePlayerHUD(string playerName, string charName, int currentHp, int maxHp, int points = 12, int energy = 100, int maxEnergy = 100)
        {
            if (playerNameText != null) playerNameText.text = playerName;
            if (playerPointsText != null) playerPointsText.text = $"Tempo: {(points > 50 ? 12 : points)}";
            if (playerCharNameText != null) playerCharNameText.text = charName;
            
            if (playerHpSlider != null)
            {
                playerHpSlider.maxValue = maxHp;
                playerHpSlider.value = currentHp;
            }
            if (playerHpText != null) playerHpText.text = $"HP: {currentHp}";

            if (playerEnergySlider != null)
            {
                playerEnergySlider.maxValue = maxEnergy;
                playerEnergySlider.value = energy;
            }
            if (playerEnergyText != null) playerEnergyText.text = $"{energy} / {maxEnergy} EN";
        }

        public void UpdateOpponentHUD(string opponentName, string charName, int currentHp, int maxHp, int points = 12, int energy = 100, int maxEnergy = 100)
        {
            if (opponentNameText != null) opponentNameText.text = opponentName;
            if (opponentPointsText != null) opponentPointsText.text = $"Tempo: {(points > 50 ? 12 : points)}";
            if (opponentCharNameText != null) opponentCharNameText.text = charName;

            if (opponentHpSlider != null)
            {
                opponentHpSlider.maxValue = maxHp;
                opponentHpSlider.value = currentHp;
            }
            if (opponentHpText != null) opponentHpText.text = $"HP: {currentHp}";

            if (opponentEnergySlider != null)
            {
                opponentEnergySlider.maxValue = maxEnergy;
                opponentEnergySlider.value = energy;
            }
            if (opponentEnergyText != null) opponentEnergyText.text = $"{energy} / {maxEnergy} EN";
        }

        /// <summary>
        /// Updates the 60-second countdown timer.
        /// </summary>
        public void UpdateTimer(float remainingSeconds)
        {
            if (timerBarSlider != null)
            {
                timerBarSlider.maxValue = 60f;
                timerBarSlider.value = Mathf.Clamp(remainingSeconds, 0f, 60f);
            }

            if (timerText == null) return;
            int mins = Mathf.FloorToInt(Mathf.Max(0, remainingSeconds) / 60f);
            int secs = Mathf.FloorToInt(Mathf.Max(0, remainingSeconds) % 60f);
            timerText.text = $"{mins:00}:{secs:00}";

            // Warning color under 15 seconds
            if (remainingSeconds <= 15f)
            {
                timerText.color = new Color(1f, 0.25f, 0.25f);
            }
            else
            {
                timerText.color = new Color(1f, 0.85f, 0.3f);
            }
        }

        /// <summary>
        /// Highlights the player's selected ability during simultaneous selection.
        /// </summary>
        public void SetSelectedAbilityHighlight(int selectedIndex)
        {
            ClearAbilityHighlights();
            switch (selectedIndex)
            {
                case 0: if (ab1SelectedHighlight != null) ab1SelectedHighlight.SetActive(true); break;
                case 1: if (ab2SelectedHighlight != null) ab2SelectedHighlight.SetActive(true); break;
                case 2: if (ab3SelectedHighlight != null) ab3SelectedHighlight.SetActive(true); break;
                case 3: if (ab4SelectedHighlight != null) ab4SelectedHighlight.SetActive(true); break;
            }
        }

        public void ClearAbilityHighlights()
        {
            if (ab1SelectedHighlight != null) ab1SelectedHighlight.SetActive(false);
            if (ab2SelectedHighlight != null) ab2SelectedHighlight.SetActive(false);
            if (ab3SelectedHighlight != null) ab3SelectedHighlight.SetActive(false);
            if (ab4SelectedHighlight != null) ab4SelectedHighlight.SetActive(false);
        }

        public void SetButtonsInteractable(bool interactable, bool allowSwap = true)
        {
            if (btnAbility1 != null) btnAbility1.interactable = interactable;
            if (btnAbility2 != null) btnAbility2.interactable = interactable;
            if (btnAbility3 != null) btnAbility3.interactable = interactable;
            if (btnAbility4 != null) btnAbility4.interactable = interactable;
            if (btnSwap != null) btnSwap.interactable = allowSwap && interactable;
        }

        /// <summary>
        /// Updates the 4 ability button labels and cooldowns based on active character.
        /// </summary>
        public void UpdateAbilityDeck(BattleCombatantState combatant, int successfulHits, float rageEnergy, string nextHeroName)
        {
            if (combatant == null) return;

            // Ability 1
            string name1 = combatant.Abilities[0] != null ? combatant.Abilities[0].AbilityName : "Strike";
            if (ab1NameText != null) ab1NameText.text = name1;
            UpdateCooldownUI(ab1CdOverlay, ab1CdText, btnAbility1, combatant.CooldownTimers[0], combatant.MaxCooldowns[0]);

            // Ability 2
            string name2 = combatant.Abilities[1] != null ? combatant.Abilities[1].AbilityName : "Skill";
            if (ab2NameText != null) ab2NameText.text = name2;
            UpdateCooldownUI(ab2CdOverlay, ab2CdText, btnAbility2, combatant.CooldownTimers[1], combatant.MaxCooldowns[1]);

            // Ability 3
            string name3 = combatant.Abilities[2] != null ? combatant.Abilities[2].AbilityName : "Tactical";
            if (ab3NameText != null) ab3NameText.text = name3;
            UpdateCooldownUI(ab3CdOverlay, ab3CdText, btnAbility3, combatant.CooldownTimers[2], combatant.MaxCooldowns[2]);

            // Ability 4 (RAGE BURST)
            string name4 = combatant.Abilities[3] != null ? combatant.Abilities[3].AbilityName : "Rage Burst";
            if (ab4NameText != null) ab4NameText.text = $"RAGE BURST\n<size=70%>{name4}</size>";

            // Rage Burst Meter
            if (rageBurstSlider != null)
            {
                rageBurstSlider.value = Mathf.Clamp01(rageEnergy / 100f);
            }
            if (rageBurstPercentText != null)
            {
                rageBurstPercentText.text = $"{Mathf.RoundToInt(rageEnergy)}%";
            }

            // Locked/Unlocked rules: Requires 100% Rage Energy AND at least 4 successful hits
            bool isUnlocked = (rageEnergy >= 100f && successfulHits >= 4);
            bool isCdReady = combatant.CooldownTimers[3] <= 0f;

            if (ab4LockOverlay != null) ab4LockOverlay.SetActive(!isUnlocked);
            if (ab4GlowEffect != null) ab4GlowEffect.SetActive(isUnlocked && isCdReady);

            if (ab4LockText != null)
            {
                if (rageEnergy < 100f)
                {
                    ab4LockText.text = $"LOCKED ({Mathf.RoundToInt(rageEnergy)}/100%)";
                }
                else if (successfulHits < 4)
                {
                    ab4LockText.text = $"NEED {4 - successfulHits} HITS";
                }
                else
                {
                    ab4LockText.text = "READY!";
                }
            }

            // SWAP Button Preview
            if (swapNextHeroText != null)
            {
                swapNextHeroText.text = $"NEXT: {nextHeroName}";
            }
        }

        private void UpdateCooldownUI(Image overlay, TextMeshProUGUI text, Button btn, float currentCd, float maxCd)
        {
            if (overlay == null) return;
            if (currentCd > 0f)
            {
                overlay.gameObject.SetActive(true);
                if (maxCd > 0f) overlay.fillAmount = currentCd / maxCd;
                if (text != null) text.text = $"{currentCd:0.0}s";
                if (btn != null) btn.interactable = false;
            }
            else
            {
                overlay.gameObject.SetActive(false);
                if (text != null) text.text = string.Empty;
                if (btn != null) btn.interactable = true;
            }
        }

        #region Premium Animated Battle Notification System

        private void EnsureAnimatedNotificationBanner()
        {
            if (_notifRoot != null) return;

            var existing = transform.Find("BattleNotificationBanner");
            if (existing != null)
            {
                _notifRoot = existing.GetComponent<RectTransform>();
                _notifCanvasGroup = existing.GetComponent<CanvasGroup>();
                _notifBgImage = existing.GetComponent<Image>();
                _notifBorderOutline = existing.GetComponent<Outline>();
                var txt = existing.Find("MessageText");
                if (txt != null) _notifMessageText = txt.GetComponent<TextMeshProUGUI>();
                return;
            }

            // Positioned cleanly JUST BELOW the 150px Top HUD so it NEVER covers timer, player names, health bars, or energy bars
            var bannerGo = new GameObject("BattleNotificationBanner", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Outline), typeof(Shadow));
            bannerGo.transform.SetParent(transform, false);

            _notifRoot = bannerGo.GetComponent<RectTransform>();
            _notifRoot.anchorMin = new Vector2(0.5f, 1f);
            _notifRoot.anchorMax = new Vector2(0.5f, 1f);
            _notifRoot.pivot = new Vector2(0.5f, 1f);
            _notifRoot.sizeDelta = new Vector2(740f, 56f);
            _notifRoot.anchoredPosition = new Vector2(0f, -162f);

            _notifCanvasGroup = bannerGo.GetComponent<CanvasGroup>();
            _notifCanvasGroup.alpha = 0f;
            _notifCanvasGroup.blocksRaycasts = false;
            _notifCanvasGroup.interactable = false;

            _notifBgImage = bannerGo.GetComponent<Image>();
            _notifBgImage.sprite = CreateNotificationGradientSprite();
            _notifBgImage.color = new Color(0.05f, 0.11f, 0.22f, 0.96f);

            _notifBorderOutline = bannerGo.GetComponent<Outline>();
            _notifBorderOutline.effectColor = new Color(0.25f, 0.85f, 1f, 0.95f);
            _notifBorderOutline.effectDistance = new Vector2(2.5f, -2.5f);

            var dropShadow = bannerGo.GetComponent<Shadow>();
            dropShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            dropShadow.effectDistance = new Vector2(0f, -6f);

            // Subtle luminous top accent glow strip
            var stripGo = new GameObject("AccentGlowStrip", typeof(RectTransform), typeof(Image));
            stripGo.transform.SetParent(bannerGo.transform, false);
            var stripRt = stripGo.GetComponent<RectTransform>();
            stripRt.anchorMin = new Vector2(0.08f, 1f);
            stripRt.anchorMax = new Vector2(0.92f, 1f);
            stripRt.pivot = new Vector2(0.5f, 1f);
            stripRt.sizeDelta = new Vector2(0f, 3f);
            stripRt.anchoredPosition = new Vector2(0f, -1f);
            _notifAccentStrip = stripGo.GetComponent<Image>();
            _notifAccentStrip.color = new Color(0.35f, 0.92f, 1f, 0.9f);

            // Left Emblem Icon
            var leftIconGo = new GameObject("IconLeft", typeof(RectTransform), typeof(TextMeshProUGUI));
            leftIconGo.transform.SetParent(bannerGo.transform, false);
            var liRt = leftIconGo.GetComponent<RectTransform>();
            liRt.anchorMin = new Vector2(0f, 0f);
            liRt.anchorMax = new Vector2(0f, 1f);
            liRt.pivot = new Vector2(0f, 0.5f);
            liRt.sizeDelta = new Vector2(56f, 0f);
            liRt.anchoredPosition = new Vector2(12f, 0f);
            _notifIconLeft = leftIconGo.GetComponent<TextMeshProUGUI>();
            _notifIconLeft.alignment = TextAlignmentOptions.Center;
            _notifIconLeft.fontSize = 24;
            _notifIconLeft.fontStyle = FontStyles.Bold;
            _notifIconLeft.text = ">>";

            // Right Emblem Icon
            var rightIconGo = new GameObject("IconRight", typeof(RectTransform), typeof(TextMeshProUGUI));
            rightIconGo.transform.SetParent(bannerGo.transform, false);
            var riRt = rightIconGo.GetComponent<RectTransform>();
            riRt.anchorMin = new Vector2(1f, 0f);
            riRt.anchorMax = new Vector2(1f, 1f);
            riRt.pivot = new Vector2(1f, 0.5f);
            riRt.sizeDelta = new Vector2(56f, 0f);
            riRt.anchoredPosition = new Vector2(-12f, 0f);
            _notifIconRight = rightIconGo.GetComponent<TextMeshProUGUI>();
            _notifIconRight.alignment = TextAlignmentOptions.Center;
            _notifIconRight.fontSize = 24;
            _notifIconRight.fontStyle = FontStyles.Bold;
            _notifIconRight.text = "<<";

            // Message Typography
            var msgGo = new GameObject("MessageText", typeof(RectTransform), typeof(TextMeshProUGUI));
            msgGo.transform.SetParent(bannerGo.transform, false);
            var msgRt = msgGo.GetComponent<RectTransform>();
            msgRt.anchorMin = new Vector2(0.08f, 0f);
            msgRt.anchorMax = new Vector2(0.92f, 1f);
            msgRt.sizeDelta = Vector2.zero;

            _notifMessageText = msgGo.GetComponent<TextMeshProUGUI>();
            _notifMessageText.alignment = TextAlignmentOptions.Center;
            _notifMessageText.fontSize = 24;
            _notifMessageText.fontStyle = FontStyles.Bold;
            _notifMessageText.characterSpacing = 1.8f;
            _notifMessageText.color = Color.white;
            _notifMessageText.enableAutoSizing = true;
            _notifMessageText.fontSizeMin = 15;
            _notifMessageText.fontSizeMax = 25;

            bannerGo.SetActive(false);
        }

        private Sprite CreateNotificationGradientSprite()
        {
            int w = 64, h = 16;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                float verticalShade = Mathf.Lerp(0.75f, 1.15f, v);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs(((float)x / (w - 1)) * 2f - 1f);
                    float edgeFade = Mathf.Lerp(1f, 0.78f, u * u);
                    float lum = Mathf.Clamp01(verticalShade * edgeFade);
                    tex.SetPixel(x, y, new Color(lum, lum, lum, 1f));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Displays an animated fantasy battle notification sliding smoothly below the Top HUD.
        /// Never overlaps timer, player names, health bars, or energy bars.
        /// </summary>
        public void ShowBattleNotification(string message, BattleNotificationTheme theme, float holdDuration = 1.6f)
        {
            EnsureAnimatedNotificationBanner();
            if (_notifRoot == null) return;

            if (_notifSequence != null && _notifSequence.IsActive()) _notifSequence.Kill();

            Color bgCol, borderCol, textCol;
            string leftSym, rightSym;

            switch (theme)
            {
                case BattleNotificationTheme.Player1:
                    bgCol = new Color(0.04f, 0.14f, 0.28f, 0.96f);
                    borderCol = new Color(0.22f, 0.85f, 1.0f, 0.98f);
                    textCol = new Color(0.88f, 0.97f, 1.0f, 1f);
                    leftSym = ">>"; rightSym = "<<";
                    break;
                case BattleNotificationTheme.Player2:
                    bgCol = new Color(0.26f, 0.05f, 0.10f, 0.96f);
                    borderCol = new Color(1.0f, 0.36f, 0.42f, 0.98f);
                    textCol = new Color(1.0f, 0.90f, 0.90f, 1f);
                    leftSym = ">>"; rightSym = "<<";
                    break;
                case BattleNotificationTheme.BothSelected:
                    bgCol = new Color(0.04f, 0.22f, 0.16f, 0.96f);
                    borderCol = new Color(0.24f, 0.95f, 0.62f, 0.98f);
                    textCol = new Color(0.90f, 1.0f, 0.94f, 1f);
                    leftSym = "*"; rightSym = "*";
                    break;
                case BattleNotificationTheme.TurnCompleted:
                    bgCol = new Color(0.22f, 0.16f, 0.04f, 0.96f);
                    borderCol = new Color(1.0f, 0.82f, 0.24f, 0.98f);
                    textCol = new Color(1.0f, 0.95f, 0.72f, 1f);
                    leftSym = "*"; rightSym = "*";
                    break;
                default:
                    bgCol = new Color(0.18f, 0.10f, 0.04f, 0.96f);
                    borderCol = new Color(1.0f, 0.62f, 0.20f, 0.98f);
                    textCol = Color.white;
                    leftSym = "!"; rightSym = "!";
                    break;
            }

            if (_notifBgImage != null) _notifBgImage.color = bgCol;
            if (_notifBorderOutline != null) _notifBorderOutline.effectColor = borderCol;
            if (_notifAccentStrip != null) _notifAccentStrip.color = borderCol;
            if (_notifIconLeft != null) { _notifIconLeft.text = leftSym; _notifIconLeft.color = borderCol; }
            if (_notifIconRight != null) { _notifIconRight.text = rightSym; _notifIconRight.color = borderCol; }
            if (_notifMessageText != null) { _notifMessageText.text = message.ToUpperInvariant(); _notifMessageText.color = textCol; }

            _notifRoot.gameObject.SetActive(true);
            _notifRoot.anchoredPosition = new Vector2(0f, -126f);
            _notifRoot.localScale = new Vector3(0.88f, 0.88f, 1f);
            _notifCanvasGroup.alpha = 0f;

            _notifSequence = DOTween.Sequence();
            _notifSequence.Append(DOTween.To(() => _notifRoot.anchoredPosition.y, y => _notifRoot.anchoredPosition = new Vector2(0f, y), -164f, 0.28f).SetEase(Ease.OutBack));
            _notifSequence.Join(_notifRoot.DOScale(Vector3.one, 0.25f).SetEase(Ease.OutBack));
            _notifSequence.Join(DOTween.To(() => _notifCanvasGroup.alpha, a => _notifCanvasGroup.alpha = a, 1f, 0.22f));
            _notifSequence.AppendInterval(holdDuration);
            _notifSequence.Append(DOTween.To(() => _notifRoot.anchoredPosition.y, y => _notifRoot.anchoredPosition = new Vector2(0f, y), -136f, 0.24f).SetEase(Ease.InQuad));
            _notifSequence.Join(DOTween.To(() => _notifCanvasGroup.alpha, a => _notifCanvasGroup.alpha = a, 0f, 0.24f));
            _notifSequence.OnComplete(() =>
            {
                if (_notifRoot != null) _notifRoot.gameObject.SetActive(false);
            });
        }

        #endregion

        public void SpawnFloatingDamage(Vector3 worldPos, int damage, bool isCrit = false)
        {
            // Preferred: Procedural DOTween popup directly on BattleCanvas so it ALWAYS renders cleanly across all aspect ratios
            Camera cam = Camera.main;
            if (cam == null) cam = FindFirstObjectByType<Camera>();

            if (cam != null)
            {
                Vector3 screenPos = cam.WorldToScreenPoint(worldPos + new Vector3(0f, 1.4f, 0f));
                var popupGo = new GameObject("FloatingDamagePopup", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Outline));
                popupGo.transform.SetParent(transform, false);

                var rt = popupGo.GetComponent<RectTransform>();
                rt.position = screenPos;
                rt.sizeDelta = new Vector2(360f, 80f);

                var tmp = popupGo.GetComponent<TextMeshProUGUI>();
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = isCrit ? 48 : 38;
                tmp.fontStyle = FontStyles.Bold;
                tmp.text = isCrit ? $"-{damage} CRIT!" : $"-{damage}";
                tmp.color = isCrit ? new Color(1f, 0.88f, 0.2f, 1f) : new Color(1f, 0.32f, 0.32f, 1f);

                var outline = popupGo.GetComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
                outline.effectDistance = new Vector2(2f, -2f);

                rt.localScale = Vector3.one * 0.55f;
                var seq = DOTween.Sequence();
                seq.Append(rt.DOScale(Vector3.one * (isCrit ? 1.3f : 1.1f), 0.18f).SetEase(Ease.OutBack));
                seq.Join(rt.DOMoveY(screenPos.y + 110f, 1.05f).SetEase(Ease.OutCubic));
                seq.Insert(0.55f, DOTween.To(() => tmp.alpha, a => tmp.alpha = a, 0f, 0.5f));
                seq.OnComplete(() => Destroy(popupGo));
                return;
            }

            if (floatingDamagePrefab == null || worldCanvas == null) return;
            GameObject go = Instantiate(floatingDamagePrefab, worldCanvas.transform);
            go.transform.position = worldPos + new Vector3(0f, 1.2f, 0f);
            var text = go.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
            {
                text.text = isCrit ? $"-{damage} CRIT!" : $"-{damage}";
                text.color = isCrit ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.35f, 0.35f);
                text.fontSize = isCrit ? 36 : 28;
            }
            Destroy(go, 1.2f);
        }

        public void ShowMatchResult(bool isVictory, string title, string subtitle, Action onRematch = null, Action onMainMenu = null)
        {
            if (resultModalRoot == null)
            {
                BuildProceduralResultModal(onRematch, onMainMenu);
            }

            if (resultModalRoot != null)
            {
                resultModalRoot.SetActive(true);
                resultModalRoot.transform.SetAsLastSibling();
                if (resultTitleText != null)
                {
                    resultTitleText.text = title;
                    resultTitleText.color = isVictory ? new Color(1f, 0.85f, 0.2f) : new Color(0.95f, 0.25f, 0.25f);
                }
                if (resultSubtitleText != null) resultSubtitleText.text = subtitle;

                if (resultRematchButton != null && onRematch != null)
                {
                    resultRematchButton.onClick.RemoveAllListeners();
                    resultRematchButton.onClick.AddListener(() => onRematch.Invoke());
                }
                if (resultContinueButton != null && onMainMenu != null)
                {
                    resultContinueButton.onClick.RemoveAllListeners();
                    resultContinueButton.onClick.AddListener(() => onMainMenu.Invoke());
                }
            }
        }

        private void BuildProceduralResultModal(Action onRematch, Action onMainMenu)
        {
            var modalOverlay = new GameObject("BattleResultModal", typeof(RectTransform), typeof(Image));
            modalOverlay.transform.SetParent(transform, false);
            var ovRt = modalOverlay.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero;
            ovRt.anchorMax = Vector2.one;
            ovRt.sizeDelta = Vector2.zero;
            modalOverlay.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.09f, 0.82f);

            var cardGo = new GameObject("ResultCard", typeof(RectTransform), typeof(Image), typeof(Outline));
            cardGo.transform.SetParent(modalOverlay.transform, false);
            var cRt = cardGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(680f, 360f);
            cardGo.GetComponent<Image>().color = new Color(0.06f, 0.11f, 0.20f, 0.98f);
            var ol = cardGo.GetComponent<Outline>();
            ol.effectColor = new Color(1f, 0.82f, 0.24f, 0.95f);
            ol.effectDistance = new Vector2(3f, -3f);

            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(cardGo.transform, false);
            var tRt = titleGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.05f, 0.62f);
            tRt.anchorMax = new Vector2(0.95f, 0.90f);
            tRt.sizeDelta = Vector2.zero;
            resultTitleText = titleGo.GetComponent<TextMeshProUGUI>();
            resultTitleText.alignment = TextAlignmentOptions.Center;
            resultTitleText.fontSize = 46;
            resultTitleText.fontStyle = FontStyles.Bold;

            var subGo = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            subGo.transform.SetParent(cardGo.transform, false);
            var sRt = subGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.08f, 0.36f);
            sRt.anchorMax = new Vector2(0.92f, 0.60f);
            sRt.sizeDelta = Vector2.zero;
            resultSubtitleText = subGo.GetComponent<TextMeshProUGUI>();
            resultSubtitleText.alignment = TextAlignmentOptions.Center;
            resultSubtitleText.fontSize = 22;
            resultSubtitleText.color = new Color(0.85f, 0.92f, 1f);

            // Rematch Button
            resultRematchButton = CreateModalButton(cardGo.transform, "RematchBtn", "PLAY AGAIN", new Vector2(-145f, -100f), new Color(0.14f, 0.65f, 0.40f));
            if (onRematch != null) resultRematchButton.onClick.AddListener(() => onRematch.Invoke());

            // Main Menu Button
            resultContinueButton = CreateModalButton(cardGo.transform, "MenuBtn", "MAIN MENU", new Vector2(145f, -100f), new Color(0.18f, 0.42f, 0.72f));
            if (onMainMenu != null) resultContinueButton.onClick.AddListener(() => onMainMenu.Invoke());

            resultModalRoot = modalOverlay;
        }

        private Button CreateModalButton(Transform parent, string name, string label, Vector2 pos, Color bgCol)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(240f, 64f);
            rt.anchoredPosition = pos;
            go.GetComponent<Image>().color = bgCol;

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.sizeDelta = Vector2.zero;
            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 22;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            return go.GetComponent<Button>();
        }
    }
}
