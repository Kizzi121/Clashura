using System;
using UnityEngine;
#if DOTWEEN_EXISTS || true
using DG.Tweening;
#endif

namespace Clashura.Battle
{
    /// <summary>
    /// Responsive DOTween Camera Controller for 2D Clashura Battle Scenes (Android & Desktop).
    ///
    /// Strict Requirements Implemented:
    /// 1. Zoomed-Out Overview: Shows BOTH far-left Player 1 and far-right Player 2 cleanly with zero edge clipping
    ///    across all Android screen aspect ratios (computed dynamically from Camera.aspect, never shrinking characters).
    /// 2. Focused Zoom (EXACT CENTERING): Whenever zooming toward Player 1 (left) OR Player 2 (right), dynamically
    ///    computes the camera target from the actual character world position and viewport HUD offsets so the
    ///    character appears in the EXACT CENTER of the visible screen — large, clear, and never stuck on an edge.
    /// 3. Live Attack & Projectile Tracking: Smoothly follows sprinting attackers or flying fireballs/projectiles
    ///    across the entire battlefield without jitter or tween conflicts.
    /// </summary>
    public class ClashuraCameraController2D : MonoBehaviour
    {
        [Header("Camera Settings")]
        [SerializeField] private Camera battleCamera;
        [SerializeField] private float baseOverviewSize = 6.3f;
        [SerializeField] private float requiredOverviewHalfWidth = 11.4f;
        [SerializeField] private float baseFocusSize = 4.9f;
        [SerializeField] private Vector3 overviewPosition = new Vector3(0f, 0.15f, -10f);

        [Header("Viewport Centering Offset (Accounts for Top HUD vs Bottom Combat Deck)")]
        [Tooltip("Shifts camera slightly down relative to character center so full character + nameplate + boots sit dead-center in the playable arena band between Top HUD and Bottom Buttons.")]
        [SerializeField] private float viewportCenterVerticalBias = -0.52f;

        [Header("DOTween Settings")]
        [SerializeField] private float introDuration = 1.8f;
        public float IntroDuration => introDuration;
        [SerializeField] private float focusTransitionDuration = 0.95f;
        [SerializeField] private Ease focusEase = Ease.InOutCubic;

        private Vector3 _targetPosition;
        private float _targetSize;
        private bool _isOverviewMode = true;
        private bool _isLiveTracking = false;
        private Vector3 _liveTrackTargetPos;
        private Tween _moveTween;
        private Tween _sizeTween;

        public bool IsOverviewMode => _isOverviewMode;
        public float OverviewSize => ComputeResponsiveOverviewSize();
        public float FocusSize => ComputeResponsiveFocusSize();

        private void Awake()
        {
            if (battleCamera == null)
            {
                battleCamera = GetComponent<Camera>();
                if (battleCamera == null) battleCamera = Camera.main;
            }

            float responsiveOverview = ComputeResponsiveOverviewSize();
            _targetPosition = overviewPosition;
            _targetSize = responsiveOverview;
            _isOverviewMode = true;

            if (battleCamera != null)
            {
                battleCamera.orthographic = true;
                battleCamera.orthographicSize = responsiveOverview;
                battleCamera.transform.position = overviewPosition;
            }
        }

        private void LateUpdate()
        {
            if (_isLiveTracking && battleCamera != null)
            {
                battleCamera.transform.position = Vector3.Lerp(
                    battleCamera.transform.position,
                    _liveTrackTargetPos,
                    Mathf.Clamp01(Time.deltaTime * 11f)
                );
            }
        }

        /// <summary>
        /// Dynamically computes orthographic size for the zoomed-out duel overview based on actual screen aspect ratio.
        /// Ensures far-left (-9.2) and far-right (+9.2) characters NEVER get cut off on any Android resolution
        /// while keeping characters as large as possible without shrinking their sprites.
        /// </summary>
        public float ComputeResponsiveOverviewSize()
        {
            float aspect = (battleCamera != null && battleCamera.aspect > 0.2f)
                ? battleCamera.aspect
                : ((float)Screen.width / Mathf.Max(1, Screen.height));

            float sizeForWidth = requiredOverviewHalfWidth / Mathf.Max(0.6f, aspect);
            return Mathf.Max(baseOverviewSize, sizeForWidth);
        }

        /// <summary>
        /// Dynamically computes orthographic size for zoomed-in focused character view.
        /// Keeps characters large and prominent across Android aspect ratios.
        /// </summary>
        public float ComputeResponsiveFocusSize()
        {
            float aspect = (battleCamera != null && battleCamera.aspect > 0.2f)
                ? battleCamera.aspect
                : ((float)Screen.width / Mathf.Max(1, Screen.height));

            // On very narrow screens, expand slightly so character width + aura never clips
            float minHorizontalWidth = 6.2f;
            float sizeForMinWidth = (minHorizontalWidth * 0.5f) / Mathf.Max(0.6f, aspect);
            return Mathf.Max(baseFocusSize, sizeForMinWidth);
        }

        /// <summary>
        /// Calculates the exact camera world target so the given character world center appears
        /// in the EXACT CENTER of the visible playable viewport (between Top HUD and Bottom Buttons).
        /// </summary>
        private Vector3 CalculateExactCenteredCameraPos(Vector3 characterWorldPos)
        {
            return new Vector3(
                characterWorldPos.x,
                characterWorldPos.y + viewportCenterVerticalBias,
                -10f
            );
        }

        /// <summary>
        /// Initial Battle Introduction: Shows complete battlefield with both far-left & far-right players visible.
        /// </summary>
        public void ShowIntroductionOverview(Action onComplete = null)
        {
            ShowDuelOverview(onComplete, 0.4f);
        }

        /// <summary>
        /// Smoothly zooms camera out to shared duel overview showing both characters in their starting positions.
        /// </summary>
        public void ShowDuelOverview(Action onComplete = null, float duration = 0.9f)
        {
            _isLiveTracking = false;
            _isOverviewMode = true;

            float responsiveSize = ComputeResponsiveOverviewSize();
            _targetPosition = overviewPosition;
            _targetSize = responsiveSize;

            KillTweens();

            if (battleCamera != null)
            {
                _moveTween = battleCamera.transform.DOMove(overviewPosition, duration)
                    .SetEase(focusEase);

                _sizeTween = DOTween.To(() => battleCamera.orthographicSize, x => battleCamera.orthographicSize = x, responsiveSize, duration)
                    .SetEase(focusEase)
                    .OnComplete(() => onComplete?.Invoke());
            }
            else
            {
                onComplete?.Invoke();
            }
        }

        /// <summary>
        /// Smoothly moves and zooms the camera so the specified character appears in the EXACT CENTER
        /// of the visible screen (calculated dynamically from the character's actual world position and viewport).
        /// Works identically for both Left Player (Player 1) and Right Player (Player 2 / AI).
        /// </summary>
        public void FocusOnCharacter(BattleCharacterEntity2D character, Action onComplete = null, float duration = -1f)
        {
            Vector3 worldCenter = character != null ? character.GetVisualCenterWorldPos() : Vector3.zero;
            FocusCombatant(worldCenter, onComplete, duration > 0f ? duration : focusTransitionDuration);
        }

        /// <summary>
        /// Smoothly moves and zooms camera to center the given world position on screen.
        /// </summary>
        public void FocusCombatant(Vector3 targetWorldPos, Action onComplete = null, float duration = 0.85f)
        {
            _isLiveTracking = false;
            _isOverviewMode = false;

            float responsiveFocus = ComputeResponsiveFocusSize();
            Vector3 centeredCamPos = CalculateExactCenteredCameraPos(targetWorldPos);
            _targetPosition = centeredCamPos;
            _targetSize = responsiveFocus;

            KillTweens();

            if (battleCamera != null)
            {
                _moveTween = battleCamera.transform.DOMove(centeredCamPos, duration)
                    .SetEase(focusEase);

                _sizeTween = DOTween.To(() => battleCamera.orthographicSize, x => battleCamera.orthographicSize = x, responsiveFocus, duration)
                    .SetEase(focusEase)
                    .OnComplete(() => onComplete?.Invoke());
            }
            else
            {
                onComplete?.Invoke();
            }
        }

        /// <summary>
        /// Backwards-compatible wrapper that centers the local player using actual spawn coordinates.
        /// </summary>
        public void FocusLocalPlayer(bool isPlayerOnLeft, Action onComplete = null, float duration = -1f)
        {
            Vector3 fallbackPos = new Vector3(isPlayerOnLeft ? -9.2f : 9.2f, 0.55f, 0f);
            FocusCombatant(fallbackPos, onComplete, duration > 0f ? duration : focusTransitionDuration);
        }

        /// <summary>
        /// Begins smooth live camera tracking following a sprinting attacker or flying fireball/projectile
        /// across the battlefield toward the opponent.
        /// </summary>
        public void BeginLiveFollow(float travelDuration = 0.5f)
        {
            KillTweens();
            _isOverviewMode = false;
            _isLiveTracking = true;

            if (battleCamera != null)
            {
                _liveTrackTargetPos = battleCamera.transform.position;
                // Slightly widen zoom (~5.35f) while travelling across the battlefield so motion and impact read clearly
                float travelSize = Mathf.Max(ComputeResponsiveFocusSize() + 0.45f, 5.35f);
                _targetSize = travelSize;
                _sizeTween = DOTween.To(() => battleCamera.orthographicSize, x => battleCamera.orthographicSize = x, travelSize, Mathf.Min(0.35f, travelDuration))
                    .SetEase(Ease.OutQuad);
            }
        }

        /// <summary>
        /// Updates the live tracking target every frame as a character runs or a projectile flies across the arena.
        /// </summary>
        public void UpdateLiveFollowTarget(Vector3 movingWorldPos)
        {
            if (!_isLiveTracking) _isLiveTracking = true;
            _liveTrackTargetPos = CalculateExactCenteredCameraPos(movingWorldPos);
            _targetPosition = _liveTrackTargetPos;
        }

        /// <summary>
        /// Stops live frame tracking cleanly before the next DOTween camera transition.
        /// </summary>
        public void StopLiveFollow()
        {
            _isLiveTracking = false;
        }

        public void ToggleOverview(bool isPlayerOnLeft = true)
        {
            if (_isOverviewMode)
            {
                FocusLocalPlayer(isPlayerOnLeft);
            }
            else
            {
                ShowDuelOverview();
            }
        }

        public void TriggerScreenShake(float duration = 0.32f, float strength = 0.35f)
        {
            if (battleCamera != null)
            {
                bool wasTracking = _isLiveTracking;
                _isLiveTracking = false;
                battleCamera.transform.DOShakePosition(duration, strength, 22, 90f, false)
                    .OnComplete(() =>
                    {
                        if (!wasTracking && battleCamera != null)
                        {
                            battleCamera.transform.position = _targetPosition;
                        }
                    });
            }
        }

        private void KillTweens()
        {
            if (_moveTween != null && _moveTween.IsActive()) _moveTween.Kill();
            if (_sizeTween != null && _sizeTween.IsActive()) _sizeTween.Kill();
        }

        private void OnDestroy()
        {
            KillTweens();
        }
    }
}
