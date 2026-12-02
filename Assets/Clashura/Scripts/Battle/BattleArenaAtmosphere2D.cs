using UnityEngine;

namespace Clashura.Battle
{
    /// <summary>
    /// Lightweight, Android-optimized 2D atmospheric VFX controller for the CLASHURA Royal Fantasy Battle Arena.
    /// Renders strictly 2D layered environmental decorations that never obstruct characters or attacks:
    /// - Gently swaying volumetric light shafts streaming from above.
    /// - Drifting low-lying ethereal mist/fog clouds across the stone floor.
    /// - Rising magical cyan motes & warm golden embers.
    /// - Rotating arcane floor rune circles beneath Player 1, Player 2, and arena center.
    /// - Soft pulsing warm brazier edge glows on the far left and right flanks.
    /// </summary>
    public class BattleArenaAtmosphere2D : MonoBehaviour
    {
        [Header("Pedestal Rune Positions")]
        [SerializeField] private Vector3 leftRunePos = new Vector3(-9.2f, -2.02f, 0.2f);
        [SerializeField] private Vector3 rightRunePos = new Vector3(9.2f, -2.02f, 0.2f);
        [SerializeField] private Vector3 centerRunePos = new Vector3(0f, -2.05f, 0.2f);

        private Transform _leftRune;
        private Transform _rightRune;
        private Transform _centerRune;
        private SpriteRenderer[] _lightRays;
        private Transform[] _fogLayers;
        private float[] _fogSpeeds;
        private Transform[] _magicMotes;
        private SpriteRenderer[] _moteRenderers;
        private float[] _moteSpeeds;
        private float[] _motePhases;
        private SpriteRenderer _leftTorchGlow;
        private SpriteRenderer _rightTorchGlow;

        private void Start()
        {
            BuildAtmosphere();
        }

        private void BuildAtmosphere()
        {
            Sprite softDisc = CreateSoftRadialSprite(64);
            Sprite runeRing = CreateArcaneRuneSprite(128);
            Sprite lightRaySprite = CreateLightRaySprite(64, 128);

            // 1. Subtle Glowing Arcane Ground Rune Circles (Far-Left, Center, Far-Right)
            _leftRune = CreateFloorRune("ArcaneRune_Left", runeRing, leftRunePos, new Vector3(4.6f, 1.35f, 1f), new Color(0.22f, 0.85f, 1f, 0.42f));
            _rightRune = CreateFloorRune("ArcaneRune_Right", runeRing, rightRunePos, new Vector3(4.6f, 1.35f, 1f), new Color(1f, 0.36f, 0.42f, 0.42f));
            _centerRune = CreateFloorRune("ArcaneRune_Center", runeRing, centerRunePos, new Vector3(6.8f, 1.9f, 1f), new Color(0.85f, 0.68f, 0.25f, 0.28f));

            // 2. Volumetric Atmospheric Light Shafts (3 gentle royal rays from upper center)
            _lightRays = new SpriteRenderer[3];
            float[] rayX = { -4.5f, 0f, 4.5f };
            float[] rayRot = { -14f, 0f, 14f };
            Color[] rayCols =
            {
                new Color(0.55f, 0.40f, 0.95f, 0.11f),
                new Color(0.95f, 0.82f, 0.42f, 0.13f),
                new Color(0.32f, 0.78f, 1.00f, 0.11f)
            };

            for (int i = 0; i < 3; i++)
            {
                var rayGo = new GameObject($"VolumetricRay_{i}");
                rayGo.transform.SetParent(transform, false);
                rayGo.transform.position = new Vector3(rayX[i], 3.2f, 0.5f);
                rayGo.transform.localRotation = Quaternion.Euler(0f, 0f, rayRot[i]);
                rayGo.transform.localScale = new Vector3(4.8f, 11.5f, 1f);

                var sr = rayGo.AddComponent<SpriteRenderer>();
                sr.sprite = lightRaySprite;
                sr.color = rayCols[i];
                sr.sortingOrder = -6;
                _lightRays[i] = sr;
            }

            // 3. Drifting Low-Lying Mist / Ethereal Fog (6 lightweight translucent layers)
            int fogCount = 6;
            _fogLayers = new Transform[fogCount];
            _fogSpeeds = new float[fogCount];
            for (int i = 0; i < fogCount; i++)
            {
                var fogGo = new GameObject($"MistLayer_{i}");
                fogGo.transform.SetParent(transform, false);
                float x = Mathf.Lerp(-16f, 16f, (float)i / fogCount);
                float y = -2.4f + (i % 2) * 0.65f;
                fogGo.transform.position = new Vector3(x, y, 0.3f);
                fogGo.transform.localScale = new Vector3(11.5f + (i % 3) * 2.5f, 3.0f, 1f);

                var sr = fogGo.AddComponent<SpriteRenderer>();
                sr.sprite = softDisc;
                sr.color = (i % 2 == 0)
                    ? new Color(0.30f, 0.20f, 0.58f, 0.16f) // royal purple mist
                    : new Color(0.18f, 0.55f, 0.82f, 0.13f); // magical cyan mist
                sr.sortingOrder = -5;

                _fogLayers[i] = fogGo.transform;
                _fogSpeeds[i] = 0.45f + (i % 3) * 0.22f;
            }

            // 4. Floating Magical Particles (18 lightweight motes — cyan magic & warm gold embers)
            int moteCount = 18;
            _magicMotes = new Transform[moteCount];
            _moteRenderers = new SpriteRenderer[moteCount];
            _moteSpeeds = new float[moteCount];
            _motePhases = new float[moteCount];

            for (int i = 0; i < moteCount; i++)
            {
                var moteGo = new GameObject($"MagicMote_{i}");
                moteGo.transform.SetParent(transform, false);
                float x = Random.Range(-15f, 15f);
                float y = Random.Range(-2.5f, 5.5f);
                float sz = Random.Range(0.16f, 0.36f);
                moteGo.transform.position = new Vector3(x, y, -0.1f);
                moteGo.transform.localScale = new Vector3(sz, sz, 1f);

                var sr = moteGo.AddComponent<SpriteRenderer>();
                sr.sprite = softDisc;
                sr.color = (i % 3 == 0)
                    ? new Color(1.0f, 0.84f, 0.32f, 0.68f) // warm gold ember
                    : (i % 3 == 1)
                        ? new Color(0.32f, 0.90f, 1.0f, 0.62f) // magical cyan mote
                        : new Color(0.76f, 0.52f, 1.0f, 0.55f); // royal violet spark
                sr.sortingOrder = 4;

                _magicMotes[i] = moteGo.transform;
                _moteRenderers[i] = sr;
                _moteSpeeds[i] = Random.Range(0.35f, 0.85f);
                _motePhases[i] = Random.Range(0f, Mathf.PI * 2f);
            }

            // 5. Warm Ambient Torchlight / Brazier Glows on Far-Left & Far-Right Edges
            _leftTorchGlow = CreateTorchGlow("BrazierGlow_Left", softDisc, new Vector3(-13.8f, 1.4f, 0.4f), new Color(1f, 0.62f, 0.20f, 0.24f));
            _rightTorchGlow = CreateTorchGlow("BrazierGlow_Right", softDisc, new Vector3(13.8f, 1.4f, 0.4f), new Color(1f, 0.48f, 0.22f, 0.24f));
        }

        private Transform CreateFloorRune(string name, Sprite sprite, Vector3 pos, Vector3 scale, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = -7;
            return go.transform;
        }

        private SpriteRenderer CreateTorchGlow(string name, Sprite sprite, Vector3 pos, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(7.5f, 7.5f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = -6;
            return sr;
        }

        private void Update()
        {
            float t = Time.time;

            // Gently breathe arcane floor runes
            if (_leftRune != null)
            {
                float s = 1f + Mathf.Sin(t * 2.0f) * 0.03f;
                _leftRune.localScale = new Vector3(4.6f * s, 1.35f * s, 1f);
            }
            if (_rightRune != null)
            {
                float s = 1f + Mathf.Sin(t * 2.0f + 1.5f) * 0.03f;
                _rightRune.localScale = new Vector3(4.6f * s, 1.35f * s, 1f);
            }
            if (_centerRune != null)
            {
                float s = 1f + Mathf.Sin(t * 1.4f) * 0.025f;
                _centerRune.localScale = new Vector3(6.8f * s, 1.9f * s, 1f);
            }

            // Subtle breathing light shafts
            if (_lightRays != null)
            {
                for (int i = 0; i < _lightRays.Length; i++)
                {
                    if (_lightRays[i] != null)
                    {
                        var c = _lightRays[i].color;
                        c.a = (i == 1 ? 0.12f : 0.09f) + Mathf.Sin(t * 0.9f + i * 2.1f) * 0.035f;
                        _lightRays[i].color = c;
                    }
                }
            }

            // Drift ethereal fog smoothly across arena
            if (_fogLayers != null)
            {
                for (int i = 0; i < _fogLayers.Length; i++)
                {
                    if (_fogLayers[i] != null)
                    {
                        Vector3 p = _fogLayers[i].position;
                        p.x += _fogSpeeds[i] * Time.deltaTime;
                        if (p.x > 20f) p.x = -20f;
                        _fogLayers[i].position = p;
                    }
                }
            }

            // Float magical motes upward with gentle sine sway
            if (_magicMotes != null)
            {
                for (int i = 0; i < _magicMotes.Length; i++)
                {
                    if (_magicMotes[i] != null)
                    {
                        Vector3 p = _magicMotes[i].position;
                        p.y += _moteSpeeds[i] * Time.deltaTime;
                        p.x += Mathf.Sin(t * 1.2f + _motePhases[i]) * 0.28f * Time.deltaTime;
                        if (p.y > 5.8f)
                        {
                            p.y = -2.6f;
                            p.x = Random.Range(-15f, 15f);
                        }
                        _magicMotes[i].position = p;

                        if (_moteRenderers[i] != null)
                        {
                            var c = _moteRenderers[i].color;
                            c.a = 0.25f + Mathf.Abs(Mathf.Sin(t * 1.8f + _motePhases[i])) * 0.50f;
                            _moteRenderers[i].color = c;
                        }
                    }
                }
            }

            // Gentle brazier flame flicker
            if (_leftTorchGlow != null)
            {
                var c = _leftTorchGlow.color;
                c.a = 0.20f + Mathf.Sin(t * 5.2f) * 0.04f;
                _leftTorchGlow.color = c;
            }
            if (_rightTorchGlow != null)
            {
                var c = _rightTorchGlow.color;
                c.a = 0.20f + Mathf.Cos(t * 4.7f) * 0.04f;
                _rightTorchGlow.color = c;
            }
        }

        private Sprite CreateSoftRadialSprite(int size)
        {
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
                    float a = Mathf.Clamp01(1f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private Sprite CreateArcaneRuneSprite(int size)
        {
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
                    float angle = Mathf.Atan2(dy, dx);

                    float outerRing = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.88f) * 18f);
                    float innerRing = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.62f) * 22f);
                    float runeTicks = (dist > 0.65f && dist < 0.85f) ? Mathf.Clamp01(Mathf.Sin(angle * 12f) * 0.8f) * 0.55f : 0f;
                    float softGlow = Mathf.Clamp01(1f - dist) * 0.25f;

                    float alpha = Mathf.Clamp01(outerRing + innerRing * 0.85f + runeTicks + softGlow);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private Sprite CreateLightRaySprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1); // 0 bottom, 1 top
                float vertAlpha = Mathf.SmoothStep(0f, 1f, v) * Mathf.SmoothStep(1f, 0.85f, v);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs(((float)x / (w - 1)) * 2f - 1f);
                    float horizAlpha = Mathf.Clamp01(1f - u * u);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, vertAlpha * horizAlpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
