using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Clashura.Core;
using Clashura.Characters.Data;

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
        [SerializeField] private RectTransform playerPanelRoot;
        [SerializeField] private Image playerAvatarImage;
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI playerPointsText;
        [SerializeField] private TextMeshProUGUI playerCharNameText;
        [SerializeField] private Slider playerHpSlider;
        [SerializeField] private TextMeshProUGUI playerHpText;
        [SerializeField] private Slider playerEnergySlider;
        [SerializeField] private TextMeshProUGUI playerEnergyText;

        [Header("Top HUD: Opponent (Right)")]
        [SerializeField] private RectTransform opponentPanelRoot;
        [SerializeField] private Image opponentAvatarImage;
        [SerializeField] private TextMeshProUGUI opponentNameText;
        [SerializeField] private TextMeshProUGUI opponentPointsText;
        [SerializeField] private TextMeshProUGUI opponentCharNameText;
        [SerializeField] private Slider opponentHpSlider;
        [SerializeField] private TextMeshProUGUI opponentHpText;
        [SerializeField] private Slider opponentEnergySlider;
        [SerializeField] private TextMeshProUGUI opponentEnergyText;

        [Header("Top HUD: Center & Ornate Circular Timer")]
        [SerializeField] private RectTransform timerMedallionRoot;
        [SerializeField] private Image timerRingFillImage;
        [SerializeField] private Image timerRingGlowImage;
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private TextMeshProUGUI modeBadgeText;
        [SerializeField] private TextMeshProUGUI battleStatusBannerText;
        [SerializeField] private GameObject statusBannerRoot;

        [Header("Top HUD: Telemetry & Status")]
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

        [Header("Bottom Combat Dock & 5 Premium Buttons")]
        [SerializeField] private RectTransform bottomDeckRoot;
        [SerializeField] private Button btnAbility1;
        [SerializeField] private Image ab1IconImage;
        [SerializeField] private TextMeshProUGUI ab1NameText;
        [SerializeField] private Image ab1CdOverlay;
        [SerializeField] private TextMeshProUGUI ab1CdText;
        [SerializeField] private GameObject ab1SelectedHighlight;

        [SerializeField] private Button btnAbility2;
        [SerializeField] private Image ab2IconImage;
        [SerializeField] private TextMeshProUGUI ab2NameText;
        [SerializeField] private Image ab2CdOverlay;
        [SerializeField] private TextMeshProUGUI ab2CdText;
        [SerializeField] private GameObject ab2SelectedHighlight;

        [SerializeField] private Button btnAbility3;
        [SerializeField] private Image ab3IconImage;
        [SerializeField] private TextMeshProUGUI ab3NameText;
        [SerializeField] private Image ab3CdOverlay;
        [SerializeField] private TextMeshProUGUI ab3CdText;
        [SerializeField] private GameObject ab3SelectedHighlight;

        [SerializeField] private Button btnAbility4; // RAGE BURST
        [SerializeField] private Image ab4IconImage;
        [SerializeField] private TextMeshProUGUI ab4NameText;
        [SerializeField] private GameObject ab4LockOverlay;
        [SerializeField] private TextMeshProUGUI ab4LockText;
        [SerializeField] private GameObject ab4GlowEffect;
        [SerializeField] private Image ab4CdOverlay;
        [SerializeField] private TextMeshProUGUI ab4CdText;
        [SerializeField] private GameObject ab4SelectedHighlight;

        [SerializeField] private Button btnSwap; // SWAP
        [SerializeField] private Image swapNextPortraitImage;
        [SerializeField] private TextMeshProUGUI swapLabelText;
        [SerializeField] private TextMeshProUGUI swapNextHeroText;
        [SerializeField] private GameObject swapSelectedHighlight;

        [SerializeField] private Button btnDefence; // DEFENCE (-75% Next Incoming Attack)
        [SerializeField] private Image defenceBgImage;
        [SerializeField] private Image defencePillImage;
        [SerializeField] private TextMeshProUGUI defencePillText;
        [SerializeField] private TextMeshProUGUI defenceLabelText;
        [SerializeField] private TextMeshProUGUI defenceStatusText;
        [SerializeField] private GameObject defenceActiveHighlight;

        // Smooth bar animation tweens
        private Tween _playerHpTween;
        private Tween _opponentHpTween;
        private Tween _playerEnTween;
        private Tween _opponentEnTween;
        private Tween _rageTween;
        private bool _hasPlayedEntrance = false;
        private bool _buttonsUnlocked = false;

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

        // Compact Status Effect Badge Strips beneath Player 1 & Player 2 Top HUD Panels
        private RectTransform _p1StatusStrip;
        private RectTransform _p2StatusStrip;

        public Button BtnAbility1 => btnAbility1;
        public Button BtnAbility2 => btnAbility2;
        public Button BtnAbility3 => btnAbility3;
        public Button BtnAbility4 => btnAbility4;
        public Button BtnSwap => btnSwap;
        public Button BtnDefence => btnDefence;
        public Button ResultContinueButton => resultContinueButton;
        public Button ResultRematchButton => resultRematchButton;

        private void Awake()
        {
            if (resultModalRoot != null) resultModalRoot.SetActive(false);
            if (ab4GlowEffect != null) ab4GlowEffect.SetActive(false);
            EnsureDefenceButton();
            ClearAbilityHighlights();
            EnsureAnimatedNotificationBanner();
            AttachTouchPressFeedback();
        }

        private void Start()
        {
            PlayBattleUIEntrance();
        }

        private void OnDestroy()
        {
            if (_notifSequence != null && _notifSequence.IsActive()) _notifSequence.Kill();
            if (_playerHpTween != null && _playerHpTween.IsActive()) _playerHpTween.Kill();
            if (_opponentHpTween != null && _opponentHpTween.IsActive()) _opponentHpTween.Kill();
            if (_playerEnTween != null && _playerEnTween.IsActive()) _playerEnTween.Kill();
            if (_opponentEnTween != null && _opponentEnTween.IsActive()) _opponentEnTween.Kill();
            if (_rageTween != null && _rageTween.IsActive()) _rageTween.Kill();
        }

        private void AttachTouchPressFeedback()
        {
            Button[] allBtns = { btnAbility1, btnAbility2, btnAbility3, btnAbility4, btnSwap, btnDefence };
            foreach (var b in allBtns)
            {
                if (b == null) continue;
                var captured = b;
                captured.onClick.AddListener(() => PlayButtonPressPulse(captured));
            }
        }

        private void PlayButtonPressPulse(Button btn)
        {
            if (btn == null) return;
            var t = btn.transform;
            t.DOKill();
            var seq = DOTween.Sequence();
            seq.Append(t.DOScale(new Vector3(0.94f, 0.94f, 1f), 0.07f).SetEase(Ease.OutQuad));
            seq.Append(t.DOScale(Vector3.one, 0.14f).SetEase(Ease.OutBack));
        }

        /// <summary>
        /// Smoothly slides in Player 1 panel, Player 2 panel, Center Timer Medallion, and Bottom Command Dock on battle entry.
        /// </summary>
        public void PlayBattleUIEntrance()
        {
            if (_hasPlayedEntrance) return;
            _hasPlayedEntrance = true;

            if (playerPanelRoot != null)
            {
                Vector2 target = playerPanelRoot.anchoredPosition;
                playerPanelRoot.anchoredPosition = target + new Vector2(-220f, 0f);
                DOTween.To(() => playerPanelRoot.anchoredPosition, p => playerPanelRoot.anchoredPosition = p, target, 0.55f).SetEase(Ease.OutCubic);
            }
            if (opponentPanelRoot != null)
            {
                Vector2 target = opponentPanelRoot.anchoredPosition;
                opponentPanelRoot.anchoredPosition = target + new Vector2(220f, 0f);
                DOTween.To(() => opponentPanelRoot.anchoredPosition, p => opponentPanelRoot.anchoredPosition = p, target, 0.55f).SetEase(Ease.OutCubic);
            }
            if (timerMedallionRoot != null)
            {
                timerMedallionRoot.localScale = Vector3.one * 0.6f;
                timerMedallionRoot.DOScale(Vector3.one, 0.50f).SetEase(Ease.OutBack);
            }
            if (bottomDeckRoot != null)
            {
                Vector2 target = bottomDeckRoot.anchoredPosition;
                bottomDeckRoot.anchoredPosition = target + new Vector2(0f, -180f);
                DOTween.To(() => bottomDeckRoot.anchoredPosition, p => bottomDeckRoot.anchoredPosition = p, target, 0.55f).SetEase(Ease.OutCubic);
            }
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

        public void UpdatePlayerHUD(string playerName, string charName, int currentHp, int maxHp, int points = 12, int energy = 100, int maxEnergy = 100, Sprite avatarSprite = null)
        {
            if (playerNameText != null) playerNameText.text = playerName;
            if (playerPointsText != null) playerPointsText.text = $"{points:N0} PTS";
            if (playerCharNameText != null) playerCharNameText.text = charName;
            if (playerAvatarImage != null && avatarSprite != null)
            {
                playerAvatarImage.sprite = avatarSprite;
                playerAvatarImage.color = Color.white;
            }

            if (playerHpSlider != null)
            {
                playerHpSlider.maxValue = maxHp;
                if (_playerHpTween != null && _playerHpTween.IsActive()) _playerHpTween.Kill();
                _playerHpTween = DOTween.To(() => playerHpSlider.value, v => playerHpSlider.value = v, currentHp, 0.35f).SetEase(Ease.OutCubic);
            }
            if (playerHpText != null) playerHpText.text = $"HP  {currentHp} / {maxHp}";

            if (playerEnergySlider != null)
            {
                playerEnergySlider.maxValue = maxEnergy;
                if (_playerEnTween != null && _playerEnTween.IsActive()) _playerEnTween.Kill();
                _playerEnTween = DOTween.To(() => playerEnergySlider.value, v => playerEnergySlider.value = v, energy, 0.30f).SetEase(Ease.OutCubic);
            }
            if (playerEnergyText != null) playerEnergyText.text = $"EN  {energy} / {maxEnergy}";
        }

        public void UpdateOpponentHUD(string opponentName, string charName, int currentHp, int maxHp, int points = 12, int energy = 100, int maxEnergy = 100, Sprite avatarSprite = null)
        {
            if (opponentNameText != null) opponentNameText.text = opponentName;
            if (opponentPointsText != null) opponentPointsText.text = $"{points:N0} PTS";
            if (opponentCharNameText != null) opponentCharNameText.text = charName;
            if (opponentAvatarImage != null && avatarSprite != null)
            {
                opponentAvatarImage.sprite = avatarSprite;
                opponentAvatarImage.color = Color.white;
            }

            if (opponentHpSlider != null)
            {
                opponentHpSlider.maxValue = maxHp;
                if (_opponentHpTween != null && _opponentHpTween.IsActive()) _opponentHpTween.Kill();
                _opponentHpTween = DOTween.To(() => opponentHpSlider.value, v => opponentHpSlider.value = v, currentHp, 0.35f).SetEase(Ease.OutCubic);
            }
            if (opponentHpText != null) opponentHpText.text = $"HP  {currentHp} / {maxHp}";

            if (opponentEnergySlider != null)
            {
                opponentEnergySlider.maxValue = maxEnergy;
                if (_opponentEnTween != null && _opponentEnTween.IsActive()) _opponentEnTween.Kill();
                _opponentEnTween = DOTween.To(() => opponentEnergySlider.value, v => opponentEnergySlider.value = v, energy, 0.30f).SetEase(Ease.OutCubic);
            }
            if (opponentEnergyText != null) opponentEnergyText.text = $"EN  {energy} / {maxEnergy}";
        }

        /// <summary>
        /// Updates the ornate 60-second countdown timer, circular radial progress ring, and low-time danger pulse.
        /// </summary>
        public void UpdateTimer(float remainingSeconds)
        {
            float clamped = Mathf.Clamp(remainingSeconds, 0f, 60f);
            float ratio = clamped / 60f;
            bool isUrgent = clamped > 0f && clamped <= 15f;

            if (timerBarSlider != null)
            {
                timerBarSlider.maxValue = 60f;
                timerBarSlider.value = clamped;
            }

            if (timerRingFillImage != null)
            {
                timerRingFillImage.fillAmount = ratio;
                timerRingFillImage.color = isUrgent
                    ? new Color(1.0f, 0.25f, 0.28f, 0.98f)
                    : Color.Lerp(new Color(0.98f, 0.78f, 0.24f, 0.98f), new Color(0.28f, 0.90f, 1.0f, 0.98f), ratio);
            }

            if (timerRingGlowImage != null)
            {
                float pulse = isUrgent ? (0.45f + Mathf.Abs(Mathf.Sin(Time.time * 7f)) * 0.45f) : (0.20f + Mathf.Sin(Time.time * 2.2f) * 0.08f);
                timerRingGlowImage.color = isUrgent
                    ? new Color(1.0f, 0.22f, 0.25f, pulse)
                    : new Color(0.95f, 0.78f, 0.28f, pulse);
            }

            if (timerMedallionRoot != null)
            {
                float sc = isUrgent ? (1f + Mathf.Abs(Mathf.Sin(Time.time * 6.5f)) * 0.06f) : 1f;
                timerMedallionRoot.localScale = new Vector3(sc, sc, 1f);
            }

            if (timerText == null) return;
            int mins = Mathf.FloorToInt(clamped / 60f);
            int secs = Mathf.FloorToInt(clamped % 60f);
            timerText.text = $"{mins:00}:{secs:00}";
            timerText.color = isUrgent ? new Color(1f, 0.34f, 0.34f) : new Color(1f, 0.92f, 0.56f);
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

        /// <summary>
        /// Highlights the SWAP button when the player queues SWAP as their server-controlled turn action.
        /// </summary>
        public void SetSwapSelectedHighlight()
        {
            ClearAbilityHighlights();
            EnsureSwapSelectedHighlight();
            if (swapSelectedHighlight != null) swapSelectedHighlight.SetActive(true);
        }

        private void EnsureSwapSelectedHighlight()
        {
            if (swapSelectedHighlight != null || btnSwap == null) return;
            var existing = btnSwap.transform.Find("SwapSelectedHighlight");
            if (existing != null)
            {
                swapSelectedHighlight = existing.gameObject;
                return;
            }

            var hl = new GameObject("SwapSelectedHighlight", typeof(RectTransform), typeof(Image), typeof(Outline));
            hl.transform.SetParent(btnSwap.transform, false);
            var rt = hl.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-4f, -4f);
            rt.offsetMax = new Vector2(4f, 4f);
            var img = hl.GetComponent<Image>();
            img.color = new Color(0.20f, 0.96f, 0.65f, 0.22f);
            img.raycastTarget = false;
            var ol = hl.GetComponent<Outline>();
            ol.effectColor = new Color(0.28f, 1.0f, 0.70f, 0.98f);
            ol.effectDistance = new Vector2(3.5f, -3.5f);
            swapSelectedHighlight = hl;
        }

        public void ClearAbilityHighlights()
        {
            if (ab1SelectedHighlight != null) ab1SelectedHighlight.SetActive(false);
            if (ab2SelectedHighlight != null) ab2SelectedHighlight.SetActive(false);
            if (ab3SelectedHighlight != null) ab3SelectedHighlight.SetActive(false);
            if (ab4SelectedHighlight != null) ab4SelectedHighlight.SetActive(false);
            if (swapSelectedHighlight != null) swapSelectedHighlight.SetActive(false);
        }

        /// <summary>
        /// Updates the DEFENCE button's clear visual active state so the player always knows when
        /// Defence Mode is enabled (75% damage reduction on next incoming attack) vs ready.
        /// </summary>
        public void SetDefenceActiveVisual(bool isActive)
        {
            EnsureDefenceButton();
            if (defenceActiveHighlight != null) defenceActiveHighlight.SetActive(isActive);

            if (defenceBgImage != null)
            {
                defenceBgImage.color = isActive
                    ? new Color(0.10f, 0.56f, 0.62f, 0.98f)
                    : new Color(0.08f, 0.24f, 0.42f, 0.96f);
            }
            if (defencePillImage != null)
            {
                defencePillImage.color = isActive
                    ? new Color(0.14f, 0.92f, 0.72f, 0.98f)
                    : new Color(0.18f, 0.66f, 0.94f, 0.96f);
            }
            if (defencePillText != null)
            {
                defencePillText.text = isActive ? "ACTIVE" : "GUARD";
                defencePillText.color = isActive ? new Color(0.02f, 0.12f, 0.10f, 1f) : Color.white;
            }
            if (defenceLabelText != null)
            {
                defenceLabelText.text = isActive ? "DEFENCE ON" : "DEFENCE";
                defenceLabelText.color = isActive ? new Color(0.68f, 1.0f, 0.94f, 1f) : Color.white;
            }
            if (defenceStatusText != null)
            {
                defenceStatusText.text = isActive ? "NEXT HIT: 25% DMG" : "-75% NEXT HIT";
                defenceStatusText.color = isActive ? new Color(1.0f, 0.92f, 0.48f, 1f) : new Color(0.65f, 0.90f, 1.0f, 1f);
            }
        }

        private void EnsureDefenceButton()
        {
            if (btnDefence != null) return;
            Transform buttonsRow = btnSwap != null ? btnSwap.transform.parent : (btnAbility1 != null ? btnAbility1.transform.parent : null);
            if (buttonsRow == null) return;

            var existing = buttonsRow.Find("BtnDefence");
            if (existing != null)
            {
                btnDefence = existing.GetComponent<Button>();
                defenceBgImage = existing.GetComponent<Image>();
                var hl = existing.Find("DefenceActiveHighlight");
                if (hl != null) defenceActiveHighlight = hl.gameObject;
                return;
            }

            // Slightly tighten horizontal spacing so all 6 buttons fit cleanly with crisp proportions on 16:9 and Android screens
            var hlg = buttonsRow.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null) hlg.spacing = 14f;

            var btnGo = new GameObject("BtnDefence", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(Shadow));
            btnGo.transform.SetParent(buttonsRow, false);

            defenceBgImage = btnGo.GetComponent<Image>();
            defenceBgImage.color = new Color(0.08f, 0.24f, 0.42f, 0.96f);

            var outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.96f, 0.80f, 0.28f, 0.92f);
            outline.effectDistance = new Vector2(2.2f, -2.2f);

            var shadow = btnGo.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(0f, -5f);

            btnDefence = btnGo.GetComponent<Button>();
            var cols = btnDefence.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(1.12f, 1.15f, 1.18f, 1f);
            cols.pressedColor = new Color(0.84f, 0.90f, 0.96f, 1f);
            cols.disabledColor = new Color(0.55f, 0.58f, 0.64f, 0.85f);
            btnDefence.colors = cols;

            // Top luminous cyan-steel accent strip
            var strip = new GameObject("AccentStrip", typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(btnGo.transform, false);
            var sRt = strip.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.06f, 1f);
            sRt.anchorMax = new Vector2(0.94f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.anchoredPosition = new Vector2(0f, -2f);
            sRt.sizeDelta = new Vector2(0f, 4f);
            var sImg = strip.GetComponent<Image>();
            sImg.color = new Color(0.26f, 0.92f, 1.0f, 1f);
            sImg.raycastTarget = false;

            // Top GUARD / ACTIVE Status Pill
            var pill = new GameObject("DefenceTag", typeof(RectTransform), typeof(Image));
            pill.transform.SetParent(btnGo.transform, false);
            var pRt = pill.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 1f);
            pRt.anchorMax = new Vector2(0.5f, 1f);
            pRt.pivot = new Vector2(0.5f, 1f);
            pRt.anchoredPosition = new Vector2(0f, -10f);
            pRt.sizeDelta = new Vector2(118f, 24f);
            defencePillImage = pill.GetComponent<Image>();
            defencePillImage.color = new Color(0.18f, 0.66f, 0.94f, 0.96f);
            defencePillImage.raycastTarget = false;

            var pillTxtGo = new GameObject("TagText", typeof(RectTransform), typeof(TextMeshProUGUI));
            pillTxtGo.transform.SetParent(pill.transform, false);
            var ptRt = pillTxtGo.GetComponent<RectTransform>();
            ptRt.anchorMin = Vector2.zero;
            ptRt.anchorMax = Vector2.one;
            ptRt.sizeDelta = Vector2.zero;
            defencePillText = pillTxtGo.GetComponent<TextMeshProUGUI>();
            defencePillText.text = "GUARD";
            defencePillText.fontSize = 12;
            defencePillText.fontStyle = FontStyles.Bold;
            defencePillText.characterSpacing = 1.6f;
            defencePillText.alignment = TextAlignmentOptions.Center;
            defencePillText.color = Color.white;
            defencePillText.raycastTarget = false;

            // Gold-Framed Heraldic Shield Medallion
            var iconFrame = new GameObject("IconFrame", typeof(RectTransform), typeof(Image), typeof(Outline));
            iconFrame.transform.SetParent(btnGo.transform, false);
            var ifRt = iconFrame.GetComponent<RectTransform>();
            ifRt.anchorMin = new Vector2(0.5f, 0.60f);
            ifRt.anchorMax = new Vector2(0.5f, 0.60f);
            ifRt.pivot = new Vector2(0.5f, 0.5f);
            ifRt.sizeDelta = new Vector2(64f, 64f);
            var ifImg = iconFrame.GetComponent<Image>();
            ifImg.color = new Color(0.05f, 0.12f, 0.24f, 0.96f);
            ifImg.raycastTarget = false;
            var ifOl = iconFrame.GetComponent<Outline>();
            ifOl.effectColor = new Color(0.28f, 0.92f, 1.0f, 0.95f);
            ifOl.effectDistance = new Vector2(1.8f, -1.8f);

            var shieldIconGo = new GameObject("ShieldEmblem", typeof(RectTransform), typeof(Image));
            shieldIconGo.transform.SetParent(iconFrame.transform, false);
            var siRt = shieldIconGo.GetComponent<RectTransform>();
            siRt.anchorMin = Vector2.zero;
            siRt.anchorMax = Vector2.one;
            siRt.sizeDelta = new Vector2(-10f, -10f);
            var siImg = shieldIconGo.GetComponent<Image>();
            siImg.sprite = CreateShieldEmblemSprite();
            siImg.preserveAspect = true;
            siImg.color = Color.white;
            siImg.raycastTarget = false;

            // Primary Title: DEFENCE
            var lblGo = new GameObject("DefenceLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(btnGo.transform, false);
            var lRt = lblGo.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0.05f, 0.17f);
            lRt.anchorMax = new Vector2(0.95f, 0.36f);
            lRt.sizeDelta = Vector2.zero;
            defenceLabelText = lblGo.GetComponent<TextMeshProUGUI>();
            defenceLabelText.text = "DEFENCE";
            defenceLabelText.fontSize = 20;
            defenceLabelText.fontStyle = FontStyles.Bold;
            defenceLabelText.alignment = TextAlignmentOptions.Center;
            defenceLabelText.color = Color.white;
            defenceLabelText.enableAutoSizing = true;
            defenceLabelText.fontSizeMin = 14;
            defenceLabelText.fontSizeMax = 21;
            defenceLabelText.raycastTarget = false;

            // Subtitle: -75% NEXT HIT / NEXT HIT: 25% DMG
            var subGo = new GameObject("DefenceSub", typeof(RectTransform), typeof(TextMeshProUGUI));
            subGo.transform.SetParent(btnGo.transform, false);
            var subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.04f, 0.04f);
            subRt.anchorMax = new Vector2(0.96f, 0.18f);
            subRt.sizeDelta = Vector2.zero;
            defenceStatusText = subGo.GetComponent<TextMeshProUGUI>();
            defenceStatusText.text = "-75% NEXT HIT";
            defenceStatusText.fontSize = 13;
            defenceStatusText.fontStyle = FontStyles.Bold;
            defenceStatusText.alignment = TextAlignmentOptions.Center;
            defenceStatusText.color = new Color(0.65f, 0.90f, 1.0f, 1f);
            defenceStatusText.enableAutoSizing = true;
            defenceStatusText.fontSizeMin = 10;
            defenceStatusText.fontSizeMax = 14;
            defenceStatusText.raycastTarget = false;

            // Clear Visual Active State Glow Rim (glows bright cyan-emerald when Defence Mode is enabled!)
            var activeHl = new GameObject("DefenceActiveHighlight", typeof(RectTransform), typeof(Image), typeof(Outline));
            activeHl.transform.SetParent(btnGo.transform, false);
            var hlRt = activeHl.GetComponent<RectTransform>();
            hlRt.anchorMin = Vector2.zero;
            hlRt.anchorMax = Vector2.one;
            hlRt.offsetMin = new Vector2(-4f, -4f);
            hlRt.offsetMax = new Vector2(4f, 4f);
            var hlImg = activeHl.GetComponent<Image>();
            hlImg.color = new Color(0.18f, 0.98f, 0.82f, 0.22f);
            hlImg.raycastTarget = false;
            var hlOl = activeHl.GetComponent<Outline>();
            hlOl.effectColor = new Color(0.24f, 1.0f, 0.84f, 1f);
            hlOl.effectDistance = new Vector2(4.5f, -4.5f);
            activeHl.SetActive(false);
            defenceActiveHighlight = activeHl;
        }

        private Sprite CreateShieldEmblemSprite()
        {
            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color clear = new Color(0, 0, 0, 0);
            Color gold = new Color(0.98f, 0.84f, 0.34f, 1f);
            Color cyan = new Color(0.28f, 0.88f, 1.0f, 1f);
            Color deep = new Color(0.08f, 0.28f, 0.56f, 1f);

            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / (size - 1); // 0 = bottom point, 1 = top crest
                for (int x = 0; x < size; x++)
                {
                    float nx = ((float)x / (size - 1)) * 2f - 1f; // -1..1
                    float ax = Mathf.Abs(nx);

                    // Classic heater shield silhouette
                    float maxW = ny > 0.52f ? 0.78f : Mathf.Lerp(0.0f, 0.78f, Mathf.Pow(ny / 0.52f, 0.65f));
                    bool inside = ny >= 0.08f && ny <= 0.92f && ax <= maxW;
                    if (!inside)
                    {
                        tex.SetPixel(x, y, clear);
                        continue;
                    }

                    bool isRim = ny > 0.84f || ny < 0.14f || ax > maxW - 0.11f;
                    bool isCross = (ax < 0.10f && ny > 0.22f && ny < 0.82f) || (Mathf.Abs(ny - 0.58f) < 0.07f && ax < maxW - 0.16f);
                    if (isRim) tex.SetPixel(x, y, gold);
                    else if (isCross) tex.SetPixel(x, y, cyan);
                    else tex.SetPixel(x, y, Color.Lerp(deep, cyan, ny * 0.45f));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public void SetButtonsInteractable(bool interactable, bool allowSwap = true, bool allowDefence = true)
        {
            _buttonsUnlocked = interactable;
            if (btnAbility1 != null) btnAbility1.interactable = interactable;
            if (btnAbility2 != null) btnAbility2.interactable = interactable;
            if (btnAbility3 != null) btnAbility3.interactable = interactable;
            if (btnAbility4 != null) btnAbility4.interactable = interactable;
            if (btnSwap != null) btnSwap.interactable = allowSwap && interactable;
            if (btnDefence != null) btnDefence.interactable = allowDefence && interactable;
        }

        /// <summary>
        /// Updates the 4 ability buttons (SOP Color Identity tags, icons, names, PWR, EN cost, locks, cooldowns, Rage Burst meter)
        /// and SWAP next-hero portrait / Swap Lock state. All colors are read strictly from AbilityDataSO (never hardcoded).
        /// </summary>
        public void UpdateAbilityDeck(
            BattleCombatantState combatant,
            int successfulHits,
            float rageEnergy,
            string nextHeroName,
            Sprite nextHeroPortrait = null,
            ClashuraBattleServerAuthority serverAuthority = null,
            int localSlot = 1,
            int localEnergy = 500)
        {
            if (combatant == null) return;

            // Abilities 1, 2, 3 (Yellow, Red, Green or Blue from SOP)
            UpdateSingleAbilityButtonUI(0, combatant, btnAbility1, ab1IconImage, ab1NameText, ab1CdOverlay, ab1CdText, serverAuthority, localSlot, localEnergy);
            UpdateSingleAbilityButtonUI(1, combatant, btnAbility2, ab2IconImage, ab2NameText, ab2CdOverlay, ab2CdText, serverAuthority, localSlot, localEnergy);
            UpdateSingleAbilityButtonUI(2, combatant, btnAbility3, ab3IconImage, ab3NameText, ab3CdOverlay, ab3CdText, serverAuthority, localSlot, localEnergy);

            // Ability 4 (ULTRAVIOLET RAGE BURST - Always Strongest!)
            var ab4 = combatant.Abilities[3];
            string name4 = ab4 != null ? ab4.AbilityName : "Rage Burst";
            int pwr4 = ab4 != null ? ab4.AbilityPower : 280;
            int cost4 = ab4 != null ? ab4.EnergyCost : 160;
            AbilityColor col4 = ab4 != null ? ab4.ColorIdentity : AbilityColor.Ultraviolet;
            ApplyAbilityColorTagToButton(btnAbility4, col4);

            if (ab4NameText != null)
            {
                string hex4 = AbilityColorPalette.GetHexTag(col4);
                ab4NameText.text = $"<color={hex4}>●</color> {name4}\n<size=64%><color=#FDE68A>PWR {pwr4} · {cost4} EN</color></size>";
            }
            if (ab4IconImage != null && ab4 != null && ab4.Icon != null)
            {
                ab4IconImage.sprite = ab4.Icon;
                ab4IconImage.color = Color.white;
            }

            // Rage Burst Meter (Smooth DOTween Fill)
            float targetRageNorm = Mathf.Clamp01(rageEnergy / 100f);
            if (rageBurstSlider != null)
            {
                if (_rageTween != null && _rageTween.IsActive()) _rageTween.Kill();
                _rageTween = DOTween.To(() => rageBurstSlider.value, v => rageBurstSlider.value = v, targetRageNorm, 0.35f).SetEase(Ease.OutCubic);
            }
            if (rageBurstPercentText != null)
            {
                rageBurstPercentText.text = $"ULTRAVIOLET RAGE  {Mathf.RoundToInt(rageEnergy)}%";
            }

            int uvLockTurns = 0;
            bool isUvLocked = serverAuthority != null && serverAuthority.IsUltravioletLocked(localSlot, out uvLockTurns);

            if (rageBurstStatusText != null)
            {
                bool ready = !isUvLocked && (rageEnergy >= 100f && successfulHits >= 4) && localEnergy >= cost4;
                if (isUvLocked)
                {
                    rageBurstStatusText.text = $"UV LOCKED ({uvLockTurns}T)";
                    rageBurstStatusText.color = new Color(1f, 0.38f, 0.44f);
                }
                else
                {
                    rageBurstStatusText.text = ready ? "ULTRAVIOLET READY!" : $"HITS: {successfulHits}/4";
                    rageBurstStatusText.color = ready ? new Color(0.80f, 0.52f, 1.0f) : new Color(1.0f, 0.85f, 0.42f);
                }
            }

            // Locked/Unlocked rules: Requires 100% Rage, 4 hits, enough Energy, AND NOT Ultraviolet Locked!
            bool isUnlocked = !isUvLocked && (rageEnergy >= 100f && successfulHits >= 4) && localEnergy >= cost4;
            bool isCdReady = combatant.CooldownTimers[3] <= 0f;

            if (ab4LockOverlay != null) ab4LockOverlay.SetActive(!isUnlocked);
            if (ab4GlowEffect != null) ab4GlowEffect.SetActive(isUnlocked && isCdReady);
            if (btnAbility4 != null) btnAbility4.interactable = _buttonsUnlocked && isUnlocked && isCdReady;

            if (ab4LockText != null)
            {
                if (isUvLocked)
                {
                    ab4LockText.text = $"UV LOCKED · {uvLockTurns}T";
                }
                else if (rageEnergy < 100f)
                {
                    ab4LockText.text = $"LOCKED · {Mathf.RoundToInt(rageEnergy)}%";
                }
                else if (successfulHits < 4)
                {
                    ab4LockText.text = $"NEED {4 - successfulHits} HITS";
                }
                else if (localEnergy < cost4)
                {
                    ab4LockText.text = $"NEED {cost4} EN";
                }
                else
                {
                    ab4LockText.text = "READY!";
                }
            }

            // SWAP Button Preview + Next Hero Portrait + Swap Lock State
            int swapLockTurns = 0;
            bool isSwapLocked = serverAuthority != null && serverAuthority.IsSwapLocked(localSlot, out swapLockTurns);

            if (swapNextHeroText != null)
            {
                if (isSwapLocked)
                {
                    swapNextHeroText.text = $"<color=#FCA5A5>SWAP LOCKED ({swapLockTurns}T)</color>";
                }
                else
                {
                    swapNextHeroText.text = $"NEXT: {nextHeroName}";
                }
            }
            if (btnSwap != null && isSwapLocked)
            {
                btnSwap.interactable = false;
            }
            if (swapNextPortraitImage != null)
            {
                if (nextHeroPortrait != null)
                {
                    swapNextPortraitImage.sprite = nextHeroPortrait;
                    swapNextPortraitImage.color = isSwapLocked ? new Color(0.55f, 0.35f, 0.35f, 0.85f) : Color.white;
                }
                else
                {
                    swapNextPortraitImage.color = new Color(1f, 1f, 1f, 0.25f);
                }
            }

            // DEFENCE Button Clear Active State (shows glowing ACTIVE state when enabled or queued!)
            bool localDefActive = serverAuthority != null && (serverAuthority.IsDefenceActive(localSlot) ||
                (localSlot == 1 && serverAuthority.Player1Submission != null && serverAuthority.Player1Submission.ActionType == TurnActionType.Defence) ||
                (localSlot == 2 && serverAuthority.Player2Submission != null && serverAuthority.Player2Submission.ActionType == TurnActionType.Defence));
            SetDefenceActiveVisual(localDefActive);
            if (btnDefence != null)
            {
                bool alreadyActive = serverAuthority != null && serverAuthority.IsDefenceActive(localSlot);
                btnDefence.interactable = _buttonsUnlocked && !alreadyActive;
            }
        }

        private void UpdateSingleAbilityButtonUI(
            int index,
            BattleCombatantState combatant,
            Button btn,
            Image iconImg,
            TextMeshProUGUI nameTxt,
            Image cdOverlay,
            TextMeshProUGUI cdTxt,
            ClashuraBattleServerAuthority serverAuthority,
            int localSlot,
            int localEnergy)
        {
            var ab = (combatant.Abilities != null && index < combatant.Abilities.Length) ? combatant.Abilities[index] : null;
            string abName = ab != null ? ab.AbilityName : $"Ability {index + 1}";
            int pwr = ab != null ? ab.AbilityPower : 100 + index * 20;
            int cost = ab != null ? ab.EnergyCost : 45 + index * 15;
            AbilityColor colorId = ab != null
                ? ab.ColorIdentity
                : (index == 0 ? AbilityColor.Yellow : index == 1 ? AbilityColor.Red : AbilityColor.Green);

            ApplyAbilityColorTagToButton(btn, colorId);

            if (nameTxt != null)
            {
                string hex = AbilityColorPalette.GetHexTag(colorId);
                string energyHex = localEnergy >= cost ? "#CBD5E1" : "#FCA5A5";
                nameTxt.text = $"<color={hex}>●</color> {abName}\n<size=64%><color=#7DD3FC>PWR {pwr}</color> · <color={energyHex}>{cost} EN</color></size>";
            }
            if (iconImg != null && ab != null && ab.Icon != null)
            {
                iconImg.sprite = ab.Icon;
                iconImg.color = Color.white;
            }

            int lockTurns = 0;
            bool isAbilityLocked = serverAuthority != null && serverAuthority.IsAbilitySlotLocked(localSlot, index, out lockTurns);
            if (isAbilityLocked)
            {
                if (cdOverlay != null)
                {
                    cdOverlay.gameObject.SetActive(true);
                    cdOverlay.fillAmount = 1f;
                }
                if (cdTxt != null)
                {
                    cdTxt.text = $"LOCKED\n{lockTurns}T";
                    cdTxt.color = new Color(1f, 0.42f, 0.46f);
                }
                if (btn != null) btn.interactable = false;
                return;
            }

            if (cdTxt != null) cdTxt.color = new Color(1f, 0.85f, 0.3f);
            UpdateCooldownUI(cdOverlay, cdTxt, btn, combatant.CooldownTimers[index], combatant.MaxCooldowns[index]);
        }

        /// <summary>
        /// Styles the ability button's existing TypeTag pill, top AccentStrip, and IconFrame outline
        /// directly from AbilityDataSO.ColorIdentity (zero hardcoded per-screen colors).
        /// </summary>
        private void ApplyAbilityColorTagToButton(Button btn, AbilityColor colorId)
        {
            if (btn == null) return;
            Color primary = AbilityColorPalette.GetPrimaryColor(colorId);
            Color badgeBg = AbilityColorPalette.GetBadgeBackgroundColor(colorId);
            Color contrastTxt = AbilityColorPalette.GetContrastTextColor(colorId);
            string colorLabel = AbilityColorPalette.GetDisplayName(colorId);

            var accent = btn.transform.Find("AccentStrip");
            if (accent != null)
            {
                var aImg = accent.GetComponent<Image>();
                if (aImg != null) aImg.color = primary;
            }

            var iconFrame = btn.transform.Find("IconFrame");
            if (iconFrame != null)
            {
                var ol = iconFrame.GetComponent<Outline>();
                if (ol != null) ol.effectColor = primary;
            }

            var typeTag = btn.transform.Find("TypeTag");
            if (typeTag != null)
            {
                var tagRt = typeTag.GetComponent<RectTransform>();
                if (tagRt != null)
                {
                    tagRt.sizeDelta = new Vector2(colorId == AbilityColor.Ultraviolet ? 152f : 118f, 24f);
                }
                var tagImg = typeTag.GetComponent<Image>();
                if (tagImg != null) tagImg.color = badgeBg;

                var tagTxt = typeTag.GetComponentInChildren<TextMeshProUGUI>();
                if (tagTxt != null)
                {
                    tagTxt.text = colorLabel;
                    tagTxt.color = contrastTxt;
                    tagTxt.fontSize = 12;
                }
            }
        }

        /// <summary>
        /// Renders active server-authoritative status effects (including DEFENCE -75% stance and remaining turns)
        /// cleanly beneath Player 1 and Player 2's top HUD panels.
        /// </summary>
        public void UpdateActiveStatusBadges(
            IReadOnlyList<ActiveStatusEffectInstance> p1Statuses,
            IReadOnlyList<ActiveStatusEffectInstance> p2Statuses,
            bool p1DefenceActive = false,
            bool p2DefenceActive = false)
        {
            EnsureStatusBadgeStrips();
            PopulateStatusStrip(_p1StatusStrip, p1Statuses, p1DefenceActive);
            PopulateStatusStrip(_p2StatusStrip, p2Statuses, p2DefenceActive);
        }

        private void EnsureStatusBadgeStrips()
        {
            if (_p1StatusStrip == null && playerPanelRoot != null)
            {
                _p1StatusStrip = CreateStatusStrip(playerPanelRoot, "P1StatusEffectStrip", alignRight: false);
            }
            if (_p2StatusStrip == null && opponentPanelRoot != null)
            {
                _p2StatusStrip = CreateStatusStrip(opponentPanelRoot, "P2StatusEffectStrip", alignRight: true);
            }
        }

        private RectTransform CreateStatusStrip(RectTransform parentPanel, string stripName, bool alignRight)
        {
            var go = new GameObject(stripName, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parentPanel, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -6f);
            rt.sizeDelta = new Vector2(0f, 26f);

            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            hlg.childAlignment = alignRight ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            return rt;
        }

        private void PopulateStatusStrip(RectTransform strip, IReadOnlyList<ActiveStatusEffectInstance> statuses, bool defenceActive)
        {
            if (strip == null) return;
            for (int i = strip.childCount - 1; i >= 0; i--)
            {
                Destroy(strip.GetChild(i).gameObject);
            }

            if (defenceActive)
            {
                CreateStatusBadgePill(strip, "Status_Defence", "DEFENCE -75%", new Color(0.06f, 0.36f, 0.48f, 0.98f), new Color(0.24f, 0.98f, 0.86f, 1f));
            }

            if (statuses == null || statuses.Count == 0) return;

            int count = Mathf.Min(statuses.Count, 4);
            for (int i = 0; i < count; i++)
            {
                var st = statuses[i];
                if (st == null || st.RemainingTurns <= 0) continue;

                bool isBuff = (st.EffectType == AbilitySpecialEffect.Shield || st.EffectType == AbilitySpecialEffect.Healing);
                Color bgCol = isBuff
                    ? new Color(0.08f, 0.36f, 0.24f, 0.94f)
                    : (st.EffectType == AbilitySpecialEffect.UltravioletLock
                        ? new Color(0.42f, 0.12f, 0.68f, 0.96f)
                        : new Color(0.44f, 0.10f, 0.16f, 0.95f));
                Color borderCol = isBuff
                    ? new Color(0.32f, 0.96f, 0.64f, 0.95f)
                    : AbilityColorPalette.GetPrimaryColor(st.SourceColor);

                CreateStatusBadgePill(strip, $"Status_{i}", st.GetHudBadgeText(), bgCol, borderCol);
            }
        }

        private void CreateStatusBadgePill(RectTransform strip, string objName, string label, Color bgCol, Color borderCol)
        {
            var badgeGo = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Outline));
            badgeGo.transform.SetParent(strip, false);
            var bRt = badgeGo.GetComponent<RectTransform>();
            bRt.sizeDelta = new Vector2(Mathf.Clamp(label.Length * 9.5f + 22f, 114f, 185f), 24f);

            var bImg = badgeGo.GetComponent<Image>();
            bImg.color = bgCol;
            bImg.raycastTarget = false;

            var bOl = badgeGo.GetComponent<Outline>();
            bOl.effectColor = borderCol;
            bOl.effectDistance = new Vector2(1.4f, -1.4f);

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(badgeGo.transform, false);
            var tRt = txtGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.sizeDelta = Vector2.zero;

            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 12;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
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
                if (btn != null) btn.interactable = _buttonsUnlocked;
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
            _notifRoot.anchoredPosition = new Vector2(0f, -196f);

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
            _notifRoot.anchoredPosition = new Vector2(0f, -164f);
            _notifRoot.localScale = new Vector3(0.88f, 0.88f, 1f);
            _notifCanvasGroup.alpha = 0f;

            _notifSequence = DOTween.Sequence();
            _notifSequence.Append(DOTween.To(() => _notifRoot.anchoredPosition.y, y => _notifRoot.anchoredPosition = new Vector2(0f, y), -198f, 0.28f).SetEase(Ease.OutBack));
            _notifSequence.Join(_notifRoot.DOScale(Vector3.one, 0.25f).SetEase(Ease.OutBack));
            _notifSequence.Join(DOTween.To(() => _notifCanvasGroup.alpha, a => _notifCanvasGroup.alpha = a, 1f, 0.22f));
            _notifSequence.AppendInterval(holdDuration);
            _notifSequence.Append(DOTween.To(() => _notifRoot.anchoredPosition.y, y => _notifRoot.anchoredPosition = new Vector2(0f, y), -170f, 0.24f).SetEase(Ease.InQuad));
            _notifSequence.Join(DOTween.To(() => _notifCanvasGroup.alpha, a => _notifCanvasGroup.alpha = a, 0f, 0.24f));
            _notifSequence.OnComplete(() =>
            {
                if (_notifRoot != null) _notifRoot.gameObject.SetActive(false);
            });
        }

        /// <summary>
        /// Displays a color-identity-tinted ability activation banner showing the assigned color tag,
        /// ability name, and configured power whenever an ability executes.
        /// </summary>
        public void ShowAbilityActivationNotification(string actorName, AbilityColor colorId, string abilityName, int power, bool isFirstStep, float holdDuration = 1.55f)
        {
            string colorTag = AbilityColorPalette.GetDisplayName(colorId);
            string order = isFirstStep ? "FIRST" : "NEXT";
            ShowBattleNotification($"[{colorTag}] {actorName}: {abilityName} ({order} · PWR {power})", BattleNotificationTheme.BothSelected, holdDuration);

            // Tint banner border & glow strip to the exact SOP Color Identity!
            Color primary = AbilityColorPalette.GetPrimaryColor(colorId);
            if (_notifBorderOutline != null) _notifBorderOutline.effectColor = primary;
            if (_notifAccentStrip != null) _notifAccentStrip.color = primary;
            if (_notifIconLeft != null) _notifIconLeft.color = primary;
            if (_notifIconRight != null) _notifIconRight.color = primary;
            if (_notifBgImage != null)
            {
                _notifBgImage.color = new Color(primary.r * 0.18f, primary.g * 0.16f, primary.b * 0.24f, 0.96f);
            }
        }

        #endregion

        public void SpawnFloatingDamage(Vector3 worldPos, int damage, bool isCrit = false, string extraTag = null, int scoreAwarded = 0)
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
                rt.sizeDelta = new Vector2(540f, 120f);

                var tmp = popupGo.GetComponent<TextMeshProUGUI>();
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = isCrit ? 46 : 38;
                tmp.fontStyle = FontStyles.Bold;
                string tagSuffix = !string.IsNullOrEmpty(extraTag) ? $"\n<size=46%><color=#7DD3FC>{extraTag}</color></size>" : string.Empty;
                string scoreSuffix = scoreAwarded > 0 ? $"  <size=44%><color=#FDE68A>+{scoreAwarded} PTS</color></size>" : string.Empty;
                string mainText = damage > 0
                    ? (isCrit ? $"-{damage} CRIT!" : $"-{damage}")
                    : "SHIELDED!";
                tmp.text = mainText + scoreSuffix + tagSuffix;
                tmp.color = isCrit ? new Color(1f, 0.88f, 0.2f, 1f) : (damage > 0 ? new Color(1f, 0.32f, 0.32f, 1f) : new Color(0.45f, 0.95f, 1f, 1f));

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
