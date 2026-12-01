using System;
using System.Collections;
using UnityEngine;
using TMPro;
using Clashura.Characters.Data;

namespace Clashura.Battle
{
    /// <summary>
    /// Visual and animated entity representing the active 2D character inside the battle arena.
    /// STRICT REQUIREMENT:
    /// - Uses the COMPLETE original character sprite from existing game data (Sprite_<Name>.png).
    /// - Preserves proportions, appearance, and poses uncropped.
    /// - Displays world-space Nameplates above character during battle introduction and combat.
    /// - Features procedural 2D breathing, complete battlefield movement lunges, ranged flying projectiles,
    ///   impact bursts, and hit reactions.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class BattleCharacterEntity2D : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private SpriteRenderer shadowRenderer;
        [SerializeField] private GameObject hitEffectPrefab;

        [Header("State")]
        [SerializeField] private bool isPlayerSide = true;
        [SerializeField] private float baseScaleFactor = 3.6f;
        [SerializeField] private bool isVisualVisible = true;
        private Vector3 _homePosition;
        private Coroutine _actionRoutine;
        private Coroutine _flashRoutine;
        private Color _originalColor = Color.white;
        private bool _isAttacking = false;

        [Header("Procedural VFX (Color Rumble Alignment)")]
        private GameObject _sparksContainer;
        private SpriteRenderer[] _sparksRenderers;
        private GameObject _energyOrbContainer;
        private SpriteRenderer _energyOrbRenderer;
        private Coroutine _vfxRoutine;

        [Header("World Space Nameplate")]
        private GameObject _nameplateRoot;
        private TextMeshProUGUI _nameplatePlayerNameText;
        private TextMeshProUGUI _nameplateCharNameText;

        public bool IsPlayerSide => isPlayerSide;
        public bool IsVisualVisible => isVisualVisible;
        public SpriteRenderer MainRenderer => spriteRenderer;
        public Vector3 HomePosition => _homePosition;

        public void SetVisualVisibility(bool isVisible)
        {
            isVisualVisible = isVisible;
            if (spriteRenderer != null) spriteRenderer.enabled = isVisible;
            if (shadowRenderer != null) shadowRenderer.enabled = isVisible;
            if (_sparksContainer != null) _sparksContainer.SetActive(isVisible);
            if (_energyOrbContainer != null) _energyOrbContainer.SetActive(isVisible);
            if (_nameplateRoot != null) _nameplateRoot.SetActive(isVisible);
        }

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            _originalColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
            _homePosition = transform.position;

            EnsureShadow();
            EnsureProceduralVFX();
        }

        private void Update()
        {
            // Subtle 2D procedural breathing animation when idle
            if (!_isAttacking && spriteRenderer != null && spriteRenderer.sprite != null)
            {
                float breath = Mathf.Sin(Time.time * 2.8f) * 0.02f;
                transform.localScale = new Vector3(
                    (isPlayerSide ? 1f : -1f) * baseScaleFactor * (1f - breath * 0.5f),
                    baseScaleFactor * (1f + breath),
                    1f
                );
            }
        }

        private void EnsureShadow()
        {
            if (shadowRenderer == null)
            {
                var shadowGo = new GameObject("GroundShadow");
                shadowGo.transform.SetParent(transform);
                shadowGo.transform.localPosition = new Vector3(0f, -0.85f, 0.1f);
                shadowGo.transform.localScale = new Vector3(0.9f, 0.28f, 1f);

                shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
                shadowRenderer.color = new Color(0f, 0f, 0f, 0.38f);
                shadowRenderer.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 10) - 1;

                // Create a procedural soft elliptical shadow sprite
                shadowRenderer.sprite = CreateSoftShadowSprite();
            }
        }

        private Sprite CreateSoftShadowSprite()
        {
            int w = 64, h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float cx = w * 0.5f, cy = h * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - cx) / cx;
                    float dy = (y - cy) / cy;
                    float distSq = dx * dx + dy * dy;
                    float alpha = Mathf.Clamp01(1f - distSq);
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, alpha * alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private void EnsureProceduralVFX()
        {
            // 1. Electric Sparks Container (Fist/Hand sparks as seen in Color Rumble reference)
            if (_sparksContainer == null)
            {
                _sparksContainer = new GameObject("SparksContainer");
                _sparksContainer.transform.SetParent(transform);
                _sparksContainer.transform.localPosition = Vector3.zero;

                _sparksRenderers = new SpriteRenderer[4];
                Sprite sparkSprite = CreateElectricSparkSprite();
                Vector3[] offsets = new Vector3[]
                {
                    new Vector3(0.42f, 0.15f, -0.05f),
                    new Vector3(-0.38f, 0.22f, -0.05f),
                    new Vector3(0.55f, -0.1f, -0.05f),
                    new Vector3(-0.48f, -0.05f, -0.05f)
                };

                for (int i = 0; i < 4; i++)
                {
                    var spGo = new GameObject($"Spark_{i}");
                    spGo.transform.SetParent(_sparksContainer.transform);
                    spGo.transform.localPosition = offsets[i];
                    var sr = spGo.AddComponent<SpriteRenderer>();
                    sr.sprite = sparkSprite;
                    sr.color = new Color(0.35f, 0.85f, 1f, 0.95f);
                    sr.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 10) + 2;
                    _sparksRenderers[i] = sr;
                }
                _sparksContainer.SetActive(false);
            }

            // 2. Ultimate Luminous Energy Orb (Cyan sphere surrounding hero as seen in Color Rumble reference)
            if (_energyOrbContainer == null)
            {
                _energyOrbContainer = new GameObject("EnergyOrbContainer");
                _energyOrbContainer.transform.SetParent(transform);
                _energyOrbContainer.transform.localPosition = new Vector3(0f, 0.2f, -0.1f);
                _energyOrbContainer.transform.localScale = new Vector3(2.2f, 2.2f, 1f);

                _energyOrbRenderer = _energyOrbContainer.AddComponent<SpriteRenderer>();
                _energyOrbRenderer.sprite = CreateLuminousOrbSprite();
                _energyOrbRenderer.color = new Color(0.2f, 0.9f, 1f, 0.82f);
                _energyOrbRenderer.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 10) + 1;
                _energyOrbContainer.SetActive(false);
            }
        }

        private Sprite CreateElectricSparkSprite()
        {
            int size = 48;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float c = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - c) / c;
                    float dy = Mathf.Abs(y - c) / c;
                    // Diamond/Star shaped electric spark
                    float star = Mathf.Clamp01(1f - (dx + dy) * 1.3f);
                    float cross = Mathf.Clamp01(1f - Mathf.Min(dx * 4f + dy * 0.4f, dy * 4f + dx * 0.4f));
                    float alpha = Mathf.Max(star, cross * 0.85f);

                    // Bright electric cyan-white core with cyan fringe
                    Color col = Color.Lerp(new Color(0.25f, 0.8f, 1f, alpha), new Color(1f, 1f, 1f, alpha), alpha * alpha);
                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private Sprite CreateLuminousOrbSprite()
        {
            int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float c = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > 1f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                    else
                    {
                        // Spherical luminous falloff with bright edge and inner glow
                        float rim = Mathf.Sin(dist * Mathf.PI);
                        float inner = Mathf.Clamp01(1f - dist * 0.7f);
                        float intensity = Mathf.Clamp01(inner * 0.6f + rim * 0.8f);
                        Color col = Color.Lerp(new Color(0.15f, 0.75f, 1f, intensity * 0.9f), Color.white, Mathf.Pow(inner, 3f));
                        col.a = intensity * 0.85f;
                        tex.SetPixel(x, y, col);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public void StartChargingVFX(bool isUltimate)
        {
            StopChargingVFX();
            _vfxRoutine = StartCoroutine(ChargingVFXRoutine(isUltimate));
        }

        public void StopChargingVFX()
        {
            if (_vfxRoutine != null)
            {
                StopCoroutine(_vfxRoutine);
                _vfxRoutine = null;
            }
            if (_sparksContainer != null) _sparksContainer.SetActive(false);
            if (_energyOrbContainer != null) _energyOrbContainer.SetActive(false);
        }

        private IEnumerator ChargingVFXRoutine(bool isUltimate)
        {
            if (isUltimate && _energyOrbContainer != null)
            {
                _energyOrbContainer.SetActive(true);
            }
            if (_sparksContainer != null)
            {
                _sparksContainer.SetActive(true);
            }

            float timer = 0f;
            while (true)
            {
                timer += Time.deltaTime;
                // Animate electric sparks jitter and scale
                if (_sparksRenderers != null)
                {
                    for (int i = 0; i < _sparksRenderers.Length; i++)
                    {
                        if (_sparksRenderers[i] != null)
                        {
                            float s = UnityEngine.Random.Range(0.65f, 1.35f);
                            _sparksRenderers[i].transform.localScale = new Vector3(s, s, 1f);
                            _sparksRenderers[i].transform.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));
                            float a = UnityEngine.Random.Range(0.4f, 1f);
                            var c = _sparksRenderers[i].color;
                            c.a = a;
                            _sparksRenderers[i].color = c;
                        }
                    }
                }

                // Animate rotating and pulsating radiant energy orb
                if (isUltimate && _energyOrbContainer != null)
                {
                    float pulse = 2.1f + Mathf.Sin(timer * 12f) * 0.25f;
                    _energyOrbContainer.transform.localScale = new Vector3(pulse, pulse, 1f);
                    _energyOrbContainer.transform.Rotate(0, 0, 180f * Time.deltaTime);
                }

                yield return new WaitForSeconds(0.04f);
            }
        }

        /// <summary>
        /// Sets up the character sprite using the original complete sprite.
        /// </summary>
        public void SetupCharacter(CharacterDataSO data, bool isPlayer, Vector3 position, bool isVisible = true)
        {
            isPlayerSide = isPlayer;
            _homePosition = position;
            transform.position = position;

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

            // Prefer high-res original character artwork (Artwork_<Name>.png), fallback to CharacterSprite
            if (data != null && data.SelectionArtwork != null)
            {
                spriteRenderer.sprite = data.SelectionArtwork;
            }
            else if (data != null && data.CharacterSprite != null)
            {
                spriteRenderer.sprite = data.CharacterSprite;
            }

            // Target world-space height ~5.2 units so characters look larger, clearer, and impressive especially on Android
            // Maintains exact original sprite proportions without stretching or shrinking.
            float targetHeight = 5.2f;
            if (spriteRenderer.sprite != null && spriteRenderer.sprite.rect.height > 0)
            {
                float spriteWorldH = spriteRenderer.sprite.rect.height / spriteRenderer.sprite.pixelsPerUnit;
                baseScaleFactor = Mathf.Clamp(targetHeight / spriteWorldH, 0.25f, 6.0f);
            }
            else
            {
                baseScaleFactor = 3.6f;
            }

            // Facing: Player faces right (+X), Opponent faces left (-X)
            transform.localScale = new Vector3((isPlayerSide ? 1f : -1f) * baseScaleFactor, baseScaleFactor, 1f);
            spriteRenderer.color = _originalColor;

            // Adjust ground shadow for large character
            EnsureShadow();
            if (shadowRenderer != null && spriteRenderer.sprite != null)
            {
                float halfH = (spriteRenderer.sprite.rect.height / spriteRenderer.sprite.pixelsPerUnit * baseScaleFactor) * 0.48f;
                shadowRenderer.transform.localPosition = new Vector3(0f, -halfH, 0.1f);
                shadowRenderer.transform.localScale = new Vector3(baseScaleFactor * 0.55f, baseScaleFactor * 0.18f, 1f);
            }

            // Adjust World-Space Nameplate floating above character head
            EnsureNameplate();
            if (_nameplateRoot != null && spriteRenderer.sprite != null)
            {
                float halfH = (spriteRenderer.sprite.rect.height / spriteRenderer.sprite.pixelsPerUnit * baseScaleFactor) * 0.5f;
                float localY = (halfH / baseScaleFactor) + 0.22f;
                _nameplateRoot.transform.localPosition = new Vector3(0f, localY, -0.2f);
                float targetWorldScale = 0.008f;
                float s = targetWorldScale / (baseScaleFactor > 0.01f ? baseScaleFactor : 1f);
                _nameplateRoot.transform.localScale = new Vector3((isPlayerSide ? 1f : -1f) * s, s, 1f);
            }

            SetVisualVisibility(isVisible);
            gameObject.SetActive(true);
        }

        private void EnsureNameplate()
        {
            if (_nameplateRoot == null)
            {
                var existing = transform.Find("WorldNameplate");
                if (existing != null)
                {
                    _nameplateRoot = existing.gameObject;
                    var pText = _nameplateRoot.transform.Find("PlayerNameText");
                    if (pText != null) _nameplatePlayerNameText = pText.GetComponent<TextMeshProUGUI>();
                    var cText = _nameplateRoot.transform.Find("CharNameText");
                    if (cText != null) _nameplateCharNameText = cText.GetComponent<TextMeshProUGUI>();
                }
            }

            if (_nameplateRoot == null)
            {
                _nameplateRoot = new GameObject("WorldNameplate");
                _nameplateRoot.transform.SetParent(transform, false);

                var canvas = _nameplateRoot.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 10) + 20;

                var rectTransform = _nameplateRoot.GetComponent<RectTransform>();
                rectTransform.sizeDelta = new Vector2(280f, 65f);
                float targetWorldScale = 0.008f;
                float s = targetWorldScale / (baseScaleFactor > 0.01f ? baseScaleFactor : 1f);
                _nameplateRoot.transform.localScale = new Vector3((isPlayerSide ? 1f : -1f) * s, s, 1f);

                // Background container
                var bgGo = new GameObject("BgPanel");
                bgGo.transform.SetParent(_nameplateRoot.transform, false);
                var bgImg = bgGo.AddComponent<UnityEngine.UI.Image>();
                bgImg.color = new Color(0.02f, 0.06f, 0.12f, 0.92f);
                var bgOutline = bgGo.AddComponent<UnityEngine.UI.Outline>();
                bgOutline.effectColor = isPlayerSide ? new Color(0.3f, 0.85f, 1f, 0.85f) : new Color(1f, 0.4f, 0.35f, 0.85f);
                bgOutline.effectDistance = new Vector2(1.5f, -1.5f);

                var bgRect = bgGo.GetComponent<RectTransform>();
                bgRect.anchorMin = Vector2.zero;
                bgRect.anchorMax = Vector2.one;
                bgRect.sizeDelta = Vector2.zero;

                // Player Name
                var pNameGo = new GameObject("PlayerNameText");
                pNameGo.transform.SetParent(_nameplateRoot.transform, false);
                _nameplatePlayerNameText = pNameGo.AddComponent<TextMeshProUGUI>();
                _nameplatePlayerNameText.alignment = TextAlignmentOptions.Center;
                _nameplatePlayerNameText.fontSize = 28;
                _nameplatePlayerNameText.fontStyle = FontStyles.Bold;
                _nameplatePlayerNameText.color = isPlayerSide ? new Color(0.4f, 0.95f, 1f) : new Color(1f, 0.45f, 0.45f);
                var pRect = pNameGo.GetComponent<RectTransform>();
                pRect.anchorMin = new Vector2(0f, 0.45f);
                pRect.anchorMax = new Vector2(1f, 1f);
                pRect.sizeDelta = Vector2.zero;

                // Character Name
                var cNameGo = new GameObject("CharNameText");
                cNameGo.transform.SetParent(_nameplateRoot.transform, false);
                _nameplateCharNameText = cNameGo.AddComponent<TextMeshProUGUI>();
                _nameplateCharNameText.alignment = TextAlignmentOptions.Center;
                _nameplateCharNameText.fontSize = 20;
                _nameplateCharNameText.fontStyle = FontStyles.Normal;
                _nameplateCharNameText.color = new Color(0.85f, 0.9f, 0.95f, 0.9f);
                var cRect = cNameGo.GetComponent<RectTransform>();
                cRect.anchorMin = new Vector2(0f, 0f);
                cRect.anchorMax = new Vector2(1f, 0.45f);
                cRect.sizeDelta = Vector2.zero;
            }
        }

        public void SetupNameplate(string playerName, string characterName, bool isPlayer)
        {
            EnsureNameplate();
            if (_nameplatePlayerNameText != null)
            {
                _nameplatePlayerNameText.text = playerName;
                _nameplatePlayerNameText.color = isPlayer ? new Color(0.35f, 0.9f, 1f) : new Color(1f, 0.45f, 0.45f);
            }
            if (_nameplateCharNameText != null)
            {
                _nameplateCharNameText.text = characterName;
            }
            if (_nameplateRoot != null)
            {
                _nameplateRoot.SetActive(isVisualVisible);
            }
        }

        /// <summary>
        /// Smooth 2D entrance: Hero sky-drops onto the battlefield with a landing shockwave.
        /// </summary>
        public void PlayEntranceAnimation()
        {
            if (_actionRoutine != null) StopCoroutine(_actionRoutine);
            _actionRoutine = StartCoroutine(EntranceRoutine());
        }

        private IEnumerator EntranceRoutine()
        {
            if (!isVisualVisible)
            {
                transform.position = _homePosition;
                yield break;
            }

            Vector3 startPos = _homePosition + new Vector3(0f, 4.5f, 0f);
            transform.position = startPos;
            if (spriteRenderer != null)
            {
                var c = _originalColor;
                c.a = 0.2f;
                spriteRenderer.color = c;
            }

            float duration = 0.42f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                transform.position = Vector3.Lerp(startPos, _homePosition, Mathf.Clamp01(t * 1.2f));

                if (spriteRenderer != null)
                {
                    var c = _originalColor;
                    c.a = Mathf.Lerp(0.2f, 1f, t * 1.5f);
                    spriteRenderer.color = c;
                }
                yield return null;
            }

            transform.position = _homePosition;
            if (spriteRenderer != null) spriteRenderer.color = _originalColor;
        }

        /// <summary>
        /// Smooth 2D exit: Hero teleports / fades out when swapped to the bench.
        /// </summary>
        public void PlayExitAnimation(System.Action onComplete = null)
        {
            if (_actionRoutine != null) StopCoroutine(_actionRoutine);
            _actionRoutine = StartCoroutine(ExitRoutine(onComplete));
        }

        private IEnumerator ExitRoutine(System.Action onComplete)
        {
            if (!isVisualVisible)
            {
                gameObject.SetActive(false);
                onComplete?.Invoke();
                yield break;
            }

            float duration = 0.25f;
            float elapsed = 0f;
            Vector3 startPos = transform.position;
            Vector3 endPos = startPos + new Vector3(isPlayerSide ? -1.8f : 1.8f, 1.2f, 0f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                transform.position = Vector3.Lerp(startPos, endPos, t);
                if (spriteRenderer != null)
                {
                    var c = _originalColor;
                    c.a = Mathf.Lerp(1f, 0f, t);
                    spriteRenderer.color = c;
                }
                yield return null;
            }

            gameObject.SetActive(false);
            onComplete?.Invoke();
        }

        private Sprite CreateProjectileSprite(bool isPlayerSide)
        {
            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float c = size * 0.5f;

            Color coreCol = Color.white;
            Color auraCol = isPlayerSide ? new Color(0.2f, 0.85f, 1f) : new Color(1f, 0.4f, 0.15f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > 1f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                    else
                    {
                        float alpha = Mathf.Clamp01(1f - dist);
                        float core = Mathf.Clamp01(1f - dist * 2.2f);
                        Color pixel = Color.Lerp(auraCol, coreCol, core);
                        pixel.a = Mathf.Pow(alpha, 1.4f);
                        tex.SetPixel(x, y, pixel);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Executes full ability animation:
        /// - Melee (Ability 0, 1): Animate complete sprint across arena to target, strike hit, return to home.
        /// - Ranged (Ability 2): Cast at home, visibly animate flying projectile across arena to target, impact burst.
        /// - Ultimate (Ability 3): Intense charging VFX, meteor dash across arena, screen shake, colossal strike, return to home.
        /// </summary>
        public Vector3 GetVisualCenterWorldPos()
        {
            if (spriteRenderer != null && spriteRenderer.sprite != null)
            {
                return spriteRenderer.bounds.center;
            }
            return transform.position;
        }

        public void PlayAbilityAnimation(int abilityIndex, Vector3 targetPos, Action onHit, Action onComplete = null, Action<float> onTravelStart = null, Action<Vector3> onTrackWorldPos = null)
        {
            if (_actionRoutine != null) StopCoroutine(_actionRoutine);

            if (abilityIndex == 2)
            {
                // Ranged attack: visible fireball / solar energy projectile flying across battlefield
                _actionRoutine = StartCoroutine(RangedAttackRoutine(targetPos, onHit, onComplete, onTravelStart, onTrackWorldPos));
            }
            else if (abilityIndex == 3)
            {
                // Ultimate Rage Burst: luminous orb charging + high-speed meteor run across battlefield + colossal impact
                _actionRoutine = StartCoroutine(MeleeAttackRoutine(targetPos, onHit, true, onComplete, onTravelStart, onTrackWorldPos));
            }
            else
            {
                // Melee strike / slash / bash: complete physical run across battlefield toward opponent + strike + return
                _actionRoutine = StartCoroutine(MeleeAttackRoutine(targetPos, onHit, false, onComplete, onTravelStart, onTrackWorldPos));
            }
        }

        private IEnumerator MeleeAttackRoutine(Vector3 targetPos, Action onHit, bool isUltimate, Action onComplete, Action<float> onTravelStart = null, Action<Vector3> onTrackWorldPos = null)
        {
            if (!isVisualVisible)
            {
                yield return new WaitForSeconds(isUltimate ? 0.45f : 0.3f);
                onHit?.Invoke();
                yield return new WaitForSeconds(0.25f);
                onComplete?.Invoke();
                yield break;
            }

            _isAttacking = true;
            // Strike destination right in front of the opponent
            float offsetDistance = 1.9f;
            Vector3 strikeDestination = targetPos + (isPlayerSide ? Vector3.left : Vector3.right) * offsetDistance;

            // Step 1: Wind-up & Charge VFX at home position (attacker centered on screen)
            StartChargingVFX(isUltimate);
            Vector3 windupPos = _homePosition + (isPlayerSide ? Vector3.left : Vector3.right) * (isUltimate ? 0.4f : 0.25f);
            float windupTime = isUltimate ? 0.55f : 0.35f;
            float elapsed = 0f;

            while (elapsed < windupTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / windupTime);
                transform.position = Vector3.Lerp(_homePosition, windupPos, t);
                yield return null;
            }

            // Step 2: Complete visible run / sprint across the entire battlefield toward opponent
            float dashTime = isUltimate ? 0.62f : 0.56f;
            onTravelStart?.Invoke(dashTime);
            elapsed = 0f;
            Vector3 startDashPos = transform.position;

            while (elapsed < dashTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dashTime);
                float easeT = t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
                // Subtle running stride bob so movement feels energetic and alive
                float strideHop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * 0.28f;
                Vector3 nextPos = Vector3.Lerp(startDashPos, strikeDestination, easeT) + Vector3.up * strideHop;
                transform.position = nextPos;
                onTrackWorldPos?.Invoke(nextPos);
                yield return null;
            }
            transform.position = strikeDestination;
            onTrackWorldPos?.Invoke(targetPos);

            // Step 3: Contact strike snap forward & impact burst
            Vector3 strikeSnap = strikeDestination + (isPlayerSide ? Vector3.right : Vector3.left) * 0.45f;
            transform.position = strikeSnap;
            SpawnImpactBurst(targetPos, isUltimate);
            onHit?.Invoke();

            // Hold clearly so impact + defender hit reaction + damage popup are fully readable
            yield return new WaitForSeconds(isUltimate ? 0.42f : 0.30f);
            transform.position = strikeDestination;

            // Step 4: Turn off VFX and return cleanly to home position
            StopChargingVFX();
            float returnTime = isUltimate ? 0.48f : 0.42f;
            elapsed = 0f;
            Vector3 startReturnPos = transform.position;

            while (elapsed < returnTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / returnTime);
                float easeT = t * (2f - t);
                transform.position = Vector3.Lerp(startReturnPos, _homePosition, easeT);
                yield return null;
            }

            transform.position = _homePosition;
            _isAttacking = false;
            yield return new WaitForSeconds(0.18f);
            onComplete?.Invoke();
        }

        private IEnumerator RangedAttackRoutine(Vector3 targetPos, Action onHit, Action onComplete, Action<float> onTravelStart = null, Action<Vector3> onTrackWorldPos = null)
        {
            if (!isVisualVisible)
            {
                yield return new WaitForSeconds(0.5f);
                onHit?.Invoke();
                yield return new WaitForSeconds(0.2f);
                onComplete?.Invoke();
                yield break;
            }

            _isAttacking = true;
            StartChargingVFX(false);

            // Step 1: Prepare & charge projectile visibly at home position (caster centered on screen)
            float castWindup = 0.42f;
            float elapsed = 0f;
            Vector3 castHop = _homePosition + Vector3.up * 0.30f;
            while (elapsed < castWindup)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / castWindup);
                transform.position = Vector3.Lerp(_homePosition, castHop, Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
            transform.position = _homePosition;

            // Step 2: Spawn vibrant glowing fireball / energy projectile leaving the character
            GameObject projGo = new GameObject("RangedProjectile");
            projGo.transform.position = _homePosition + (isPlayerSide ? Vector3.right : Vector3.left) * 1.1f + Vector3.up * 0.35f;
            projGo.transform.localScale = new Vector3(2.0f, 2.0f, 1f);

            var projSr = projGo.AddComponent<SpriteRenderer>();
            projSr.sprite = CreateProjectileSprite(isPlayerSide);
            projSr.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 10) + 15;

            // Outer glowing trail halo behind the projectile
            GameObject trailGo = new GameObject("ProjectileTrail");
            trailGo.transform.SetParent(projGo.transform, false);
            trailGo.transform.localPosition = new Vector3(isPlayerSide ? -0.45f : 0.45f, 0f, 0.05f);
            trailGo.transform.localScale = new Vector3(1.6f, 0.85f, 1f);
            var trailSr = trailGo.AddComponent<SpriteRenderer>();
            trailSr.sprite = projSr.sprite;
            trailSr.color = isPlayerSide ? new Color(0.25f, 0.85f, 1f, 0.55f) : new Color(1f, 0.45f, 0.15f, 0.55f);
            trailSr.sortingOrder = projSr.sortingOrder - 1;

            Vector3 startFlightPos = projGo.transform.position;
            Vector3 endFlightPos = targetPos + Vector3.up * 0.25f;
            float flightDuration = 0.78f;
            onTravelStart?.Invoke(flightDuration);
            elapsed = 0f;

            while (elapsed < flightDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / flightDuration);
                float arcY = Mathf.Sin(t * Mathf.PI) * 0.9f;
                Vector3 currentFlightPos = Vector3.Lerp(startFlightPos, endFlightPos, t) + Vector3.up * arcY;
                projGo.transform.position = currentFlightPos;
                projGo.transform.Rotate(0f, 0f, (isPlayerSide ? -720f : 720f) * Time.deltaTime);

                // Smoothly track the flying projectile across the battlefield!
                onTrackWorldPos?.Invoke(currentFlightPos);
                yield return null;
            }

            // Step 3: Exact impact on opponent's character + explosion burst + hit reaction
            if (projGo != null)
            {
                projGo.transform.position = endFlightPos;
                projGo.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
            }
            onTrackWorldPos?.Invoke(targetPos);
            SpawnImpactBurst(targetPos, false);
            onHit?.Invoke();

            yield return new WaitForSeconds(0.16f);

            if (projGo != null)
            {
                Destroy(projGo);
            }

            StopChargingVFX();
            _isAttacking = false;
            yield return new WaitForSeconds(0.32f);
            onComplete?.Invoke();
        }

        private void SpawnImpactBurst(Vector3 targetPos, bool isUltimate)
        {
            StartCoroutine(ImpactBurstRoutine(targetPos, isUltimate));
        }

        private IEnumerator ImpactBurstRoutine(Vector3 targetPos, bool isUltimate)
        {
            GameObject burstGo = new GameObject("ImpactBurstVFX");
            burstGo.transform.position = targetPos + Vector3.up * 0.2f;
            var sr = burstGo.AddComponent<SpriteRenderer>();
            sr.sprite = CreateProjectileSprite(isPlayerSide);
            sr.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 10) + 18;
            sr.color = isUltimate ? new Color(1f, 0.88f, 0.25f, 0.95f) : (isPlayerSide ? new Color(0.35f, 0.95f, 1f, 0.92f) : new Color(1f, 0.45f, 0.2f, 0.92f));

            float duration = isUltimate ? 0.36f : 0.26f;
            float maxScale = isUltimate ? 4.8f : 3.2f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float sc = Mathf.Lerp(0.8f, maxScale, t);
                burstGo.transform.localScale = new Vector3(sc, sc, 1f);
                var c = sr.color;
                c.a = Mathf.Lerp(0.95f, 0f, t);
                sr.color = c;
                yield return null;
            }

            Destroy(burstGo);
        }

        /// <summary>
        /// Backwards compatible wrapper for simple attack animation.
        /// </summary>
        public void PlayAttackAnimation(Vector3 targetPos, System.Action onHit, bool isUltimate = false)
        {
            PlayAbilityAnimation(isUltimate ? 3 : 0, targetPos, onHit, null);
        }

        /// <summary>
        /// Hit flash and recoil upon receiving damage.
        /// </summary>
        public void PlayHitReaction()
        {
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            if (!isVisualVisible || spriteRenderer == null) yield break;

            Vector3 recoilPos = _homePosition + (isPlayerSide ? Vector3.left : Vector3.right) * 0.55f;
            transform.position = recoilPos;
            spriteRenderer.color = new Color(1f, 0.25f, 0.25f, 1f); // flash vibrant red

            yield return new WaitForSeconds(0.14f);

            // Elastic bounce recovery back to home
            float recoverTime = 0.2f;
            float elapsed = 0f;
            while (elapsed < recoverTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / recoverTime);
                transform.position = Vector3.Lerp(recoilPos, _homePosition, t);
                spriteRenderer.color = Color.Lerp(new Color(1f, 0.25f, 0.25f, 1f), _originalColor, t);
                yield return null;
            }

            spriteRenderer.color = _originalColor;
            transform.position = _homePosition;
        }
    }
}
