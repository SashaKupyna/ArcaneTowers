using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Animates river water shimmer, animated bridge/bank foam ripples, 3D corner flaming braziers,
    /// waving 3D royal team banners, side timber spectator stands, and sunlit motes / Overtime rising embers.
    /// </summary>
    public class ArenaAmbient : MonoBehaviour
    {
        [SerializeField] private Sprite shimmerSprite;
        [SerializeField] private Sprite glowSprite;
        [SerializeField] private Sprite blueBannerSprite;
        [SerializeField] private Sprite redBannerSprite;
        [SerializeField] private Sprite standsSprite;
        [SerializeField] private Sprite brazierSprite;
        [SerializeField] private Sprite waterFoamSprite;
        [SerializeField] private Sprite royalArenaSprite;
        [SerializeField] private Sprite frozenArenaSprite;
        [SerializeField] private SpriteRenderer outerBgRenderer;
        [SerializeField] private Sprite royalOuterSprite;
        [SerializeField] private Sprite frozenOuterSprite;

        private SpriteRenderer arenaBgRenderer;
        private ArenaTheme activeTheme = ArenaTheme.RoyalArena;

        private struct ShimmerDrop
        {
            public SpriteRenderer sr;
            public float speed;
            public float phase;
            public float minX;
            public float maxX;
        }

        private struct FoamRipple
        {
            public SpriteRenderer sr;
            public Vector3 basePos;
            public float phase;
            public Vector3 baseScale;
        }

        private struct TorchGlow
        {
            public SpriteRenderer sr;
            public float phase;
            public float baseScale;
        }

        private struct WavingBanner
        {
            public Transform tf;
            public float phase;
            public Vector3 baseScale;
        }

        private struct AtmosphericMote
        {
            public SpriteRenderer sr;
            public float speedY;
            public float driftFreq;
            public float driftAmp;
            public float phase;
            public float baseX;
            public float baseScale;
        }

        private ShimmerDrop[] drops;
        private FoamRipple[] foams;
        private TorchGlow[] torches;
        private WavingBanner[] banners;
        private AtmosphericMote[] motes;

        public void Initialize(
            Sprite sprite, Sprite torchGlow = null,
            Sprite blueBanner = null, Sprite redBanner = null, Sprite stands = null,
            Sprite brazier = null, Sprite waterFoam = null,
            Sprite royalBg = null, Sprite frozenBg = null,
            SpriteRenderer outerRenderer = null, Sprite royalOuter = null, Sprite frozenOuter = null)
        {
            shimmerSprite = sprite;
            glowSprite = torchGlow;
            blueBannerSprite = blueBanner;
            redBannerSprite = redBanner;
            standsSprite = stands;
            brazierSprite = brazier;
            waterFoamSprite = waterFoam;
            royalArenaSprite = royalBg;
            frozenArenaSprite = frozenBg;
            outerBgRenderer = outerRenderer;
            royalOuterSprite = royalOuter;
            frozenOuterSprite = frozenOuter;
        }

        private void Start()
        {
            arenaBgRenderer = GetComponent<SpriteRenderer>();
            if (GameManager.Instance != null)
                ApplyArenaTheme(GameManager.Instance.CurrentArenaTheme);

            SpawnRiverShimmer();
            SpawnWaterFoam();
            SpawnSideStands();
            SpawnCornerBraziers();
            SpawnRoyalBanners();
            SpawnTorchLights();
            SpawnAtmosphericMotes();
        }

        public void ApplyArenaTheme(ArenaTheme theme)
        {
            activeTheme = theme;
            if (arenaBgRenderer == null)
                arenaBgRenderer = GetComponent<SpriteRenderer>();
            if (arenaBgRenderer == null)
                return;

            Sprite chosen = theme == ArenaTheme.FrozenCitadel && frozenArenaSprite != null
                ? frozenArenaSprite
                : royalArenaSprite;
            if (chosen != null)
                arenaBgRenderer.sprite = chosen;

            if (outerBgRenderer != null)
            {
                Sprite outer = theme == ArenaTheme.FrozenCitadel && frozenOuterSprite != null
                    ? frozenOuterSprite
                    : royalOuterSprite;
                if (outer != null)
                    outerBgRenderer.sprite = outer;
            }
        }

        private void SpawnRiverShimmer()
        {
            if (shimmerSprite == null)
                return;

            (float minX, float maxX)[] bands =
            {
                (-4.2f, -3.05f),
                (-1.65f, 1.65f),
                (-1.65f, 1.65f),
                (3.05f, 4.2f),
                (-1.65f, 1.65f),
                (3.05f, 4.2f)
            };

            drops = new ShimmerDrop[bands.Length];
            for (int i = 0; i < bands.Length; i++)
            {
                GameObject go = new GameObject($"RiverShimmer_{i}");
                go.transform.SetParent(transform, false);
                float startX = Random.Range(bands[i].minX, bands[i].maxX);
                float y = Random.Range(-0.24f, 0.24f);
                go.transform.position = new Vector3(startX, y, 0f);
                go.transform.localScale = new Vector3(0.55f, 0.36f, 1f);

                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = shimmerSprite;
                sr.sortingOrder = -5;
                sr.color = new Color(0.82f, 0.96f, 1f, 0.3f);

                drops[i] = new ShimmerDrop
                {
                    sr = sr,
                    speed = Random.Range(0.28f, 0.48f),
                    phase = Random.Range(0f, Mathf.PI * 2f),
                    minX = bands[i].minX,
                    maxX = bands[i].maxX
                };
            }
        }

        private void SpawnWaterFoam()
        {
            if (waterFoamSprite == null)
                return;

            var spots = new (Vector3 pos, float rotZ, float scale)[]
            {
                // Left bridge edges & center riverbanks
                (new Vector3(-3.04f, 0.02f, 0f), 90f, 0.56f),
                (new Vector3(-1.66f, 0.02f, 0f), -90f, 0.56f),
                (new Vector3(1.66f, 0.02f, 0f), 90f, 0.56f),
                (new Vector3(3.04f, 0.02f, 0f), -90f, 0.56f),
                (new Vector3(-0.75f, 0.32f, 0f), 0f, 0.72f),
                (new Vector3(0.75f, -0.32f, 0f), 180f, 0.72f),
                (new Vector3(-3.62f, -0.30f, 0f), 180f, 0.52f),
                (new Vector3(3.62f, 0.30f, 0f), 0f, 0.52f),
            };

            foams = new FoamRipple[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                GameObject go = new GameObject($"WaterFoam_{i}");
                go.transform.SetParent(transform, false);
                go.transform.position = spots[i].pos;
                go.transform.rotation = Quaternion.Euler(0f, 0f, spots[i].rotZ);
                Vector3 sc = Vector3.one * spots[i].scale;
                go.transform.localScale = sc;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = waterFoamSprite;
                sr.sortingOrder = -5;
                sr.color = new Color(0.92f, 0.98f, 1f, 0.40f);
                foams[i] = new FoamRipple
                {
                    sr = sr,
                    basePos = spots[i].pos,
                    phase = i * 0.9f,
                    baseScale = sc
                };
            }
        }

        private void SpawnSideStands()
        {
            if (standsSprite == null)
                return;

            // Stylized 3D timber spectator stands flanking outer arena edges (completely outside playable [-4.1, 4.1])
            Vector3[] positions =
            {
                new Vector3(-4.52f, 3.05f, 0f),
                new Vector3(-4.52f, -3.05f, 0f),
                new Vector3(4.52f, 3.05f, 0f),
                new Vector3(4.52f, -3.05f, 0f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject go = new GameObject($"ArenaStand_{i}");
                go.transform.SetParent(transform, false);
                go.transform.position = positions[i];
                go.transform.localScale = new Vector3(0.66f, 1.48f, 1f);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = standsSprite;
                sr.flipX = positions[i].x > 0f;
                sr.sortingOrder = -8;
            }
        }

        private void SpawnCornerBraziers()
        {
            if (brazierSprite == null)
                return;

            Vector3[] corners =
            {
                new Vector3(-4.16f, 5.48f, 0f),
                new Vector3(4.16f, 5.48f, 0f),
                new Vector3(-4.16f, -5.42f, 0f),
                new Vector3(4.16f, -5.42f, 0f),
            };

            for (int i = 0; i < corners.Length; i++)
            {
                GameObject go = new GameObject($"CornerBrazier_{i}");
                go.transform.SetParent(transform, false);
                go.transform.position = corners[i];
                go.transform.localScale = Vector3.one * 0.62f;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = brazierSprite;
                sr.sortingOrder = -2;
            }
        }

        private void SpawnRoyalBanners()
        {
            if (blueBannerSprite == null && redBannerSprite == null)
                return;

            var specs = new (Vector3 pos, bool isBlue, bool flipX)[]
            {
                // Player (Blue) royal tournament banners
                (new Vector3(-4.26f, -1.60f, 0f), true, false),
                (new Vector3(4.26f, -1.60f, 0f), true, true),
                (new Vector3(-4.26f, -4.40f, 0f), true, false),
                (new Vector3(4.26f, -4.40f, 0f), true, true),
                // Enemy (Red) royal tournament banners
                (new Vector3(-4.26f, 1.60f, 0f), false, false),
                (new Vector3(4.26f, 1.60f, 0f), false, true),
                (new Vector3(-4.26f, 4.40f, 0f), false, false),
                (new Vector3(4.26f, 4.40f, 0f), false, true),
            };

            banners = new WavingBanner[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                Sprite spr = specs[i].isBlue ? blueBannerSprite : redBannerSprite;
                if (spr == null) continue;

                GameObject go = new GameObject($"RoyalBanner_{i}");
                go.transform.SetParent(transform, false);
                go.transform.position = specs[i].pos;
                Vector3 sc = Vector3.one * 0.68f;
                go.transform.localScale = sc;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = spr;
                sr.flipX = specs[i].flipX;
                sr.sortingOrder = -1;

                banners[i] = new WavingBanner
                {
                    tf = go.transform,
                    phase = i * 0.85f,
                    baseScale = sc
                };
            }
        }

        private void SpawnTorchLights()
        {
            if (glowSprite == null)
                return;

            var torchDefs = new (Vector3 pos, float scale)[]
            {
                // 8 bridge lantern braziers
                (new Vector3(-2.83f, 0.54f, 0f), 0.52f), (new Vector3(-1.87f, 0.54f, 0f), 0.52f),
                (new Vector3(-2.83f, -0.54f, 0f), 0.52f), (new Vector3(-1.87f, -0.54f, 0f), 0.52f),
                (new Vector3(1.87f, 0.54f, 0f), 0.52f), (new Vector3(2.83f, 0.54f, 0f), 0.52f),
                (new Vector3(1.87f, -0.54f, 0f), 0.52f), (new Vector3(2.83f, -0.54f, 0f), 0.52f),
                // 4 corner stone brazier flames
                (new Vector3(-4.16f, 5.60f, 0f), 0.96f), (new Vector3(4.16f, 5.60f, 0f), 0.96f),
                (new Vector3(-4.16f, -5.30f, 0f), 0.96f), (new Vector3(4.16f, -5.30f, 0f), 0.96f),
            };

            torches = new TorchGlow[torchDefs.Length];
            for (int i = 0; i < torchDefs.Length; i++)
            {
                GameObject go = new GameObject($"TorchGlow_{i}");
                go.transform.SetParent(transform, false);
                go.transform.position = torchDefs[i].pos;
                go.transform.localScale = Vector3.one * torchDefs[i].scale;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = glowSprite;
                sr.sortingOrder = -1;
                sr.color = new Color(1f, 0.68f, 0.25f, 0.35f);
                torches[i] = new TorchGlow
                {
                    sr = sr,
                    phase = Random.Range(0f, Mathf.PI * 2f),
                    baseScale = torchDefs[i].scale
                };
            }
        }

        private void SpawnAtmosphericMotes()
        {
            if (glowSprite == null)
                return;

            const int count = 18;
            motes = new AtmosphericMote[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"AmbientMote_{i}");
                go.transform.SetParent(transform, false);
                float bx = Random.Range(-4.1f, 4.1f);
                float by = Random.Range(-5.6f, 5.6f);
                go.transform.position = new Vector3(bx, by, 0f);
                float sc = Random.Range(0.08f, 0.16f);
                go.transform.localScale = Vector3.one * sc;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = glowSprite;
                sr.sortingOrder = 1650;
                sr.color = new Color(1f, 0.92f, 0.62f, 0.22f);

                motes[i] = new AtmosphericMote
                {
                    sr = sr,
                    speedY = Random.Range(0.18f, 0.42f),
                    driftFreq = Random.Range(0.8f, 1.7f),
                    driftAmp = Random.Range(0.18f, 0.45f),
                    phase = Random.Range(0f, Mathf.PI * 2f),
                    baseX = bx,
                    baseScale = sc
                };
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool intense = GameManager.Instance != null && GameManager.Instance.EnergyMultiplier >= 2;
            bool triple = GameManager.Instance != null && GameManager.Instance.EnergyMultiplier >= 3;

            if (drops != null)
            {
                for (int i = 0; i < drops.Length; i++)
                {
                    var d = drops[i];
                    if (d.sr == null) continue;

                    Vector3 p = d.sr.transform.position;
                    p.x += d.speed * dt;
                    if (p.x > d.maxX) p.x = d.minX;
                    d.sr.transform.position = p;

                    float alpha = 0.12f + 0.28f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f + d.phase));
                    float edge = Mathf.Min(p.x - d.minX, d.maxX - p.x);
                    alpha *= Mathf.Clamp01(edge / 0.35f);
                    d.sr.color = new Color(0.84f, 0.97f, 1f, alpha);
                }
            }

            if (foams != null)
            {
                for (int i = 0; i < foams.Length; i++)
                {
                    var f = foams[i];
                    if (f.sr == null) continue;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.8f + f.phase);
                    f.sr.transform.localScale = new Vector3(f.baseScale.x * (0.90f + 0.18f * pulse), f.baseScale.y * (0.85f + 0.25f * pulse), 1f);
                    f.sr.color = new Color(0.92f, 0.98f, 1f, 0.20f + 0.28f * pulse);
                }
            }

            if (banners != null)
            {
                for (int i = 0; i < banners.Length; i++)
                {
                    var b = banners[i];
                    if (b.tf == null) continue;
                    float sway = Mathf.Sin(Time.time * 2.7f + b.phase);
                    float ripple = Mathf.Cos(Time.time * 4.1f + b.phase);
                    b.tf.localRotation = Quaternion.Euler(0f, 0f, sway * 3.6f);
                    b.tf.localScale = new Vector3(b.baseScale.x * (1f + ripple * 0.035f), b.baseScale.y, 1f);
                }
            }

            if (torches != null)
            {
                Color torchCol = triple
                    ? new Color(1f, 0.42f, 0.28f)
                    : (intense ? new Color(1f, 0.56f, 0.22f) : new Color(1f, 0.68f, 0.26f));

                for (int i = 0; i < torches.Length; i++)
                {
                    var t = torches[i];
                    if (t.sr == null) continue;
                    float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 6.5f + t.phase) * Mathf.Cos(Time.time * 2.3f + t.phase);
                    float boost = triple ? 0.14f : (intense ? 0.07f : 0f);
                    float a = 0.26f + boost + 0.16f * wave;
                    t.sr.color = new Color(torchCol.r, torchCol.g, torchCol.b, a);
                    t.sr.transform.localScale = Vector3.one * (t.baseScale * (0.94f + 0.18f * wave + boost));
                }
            }

            if (motes != null)
            {
                float speedMult = triple ? 3.2f : (intense ? 2.1f : 1.0f);
                Color moteCol = triple
                    ? new Color(1f, 0.36f, 0.68f)
                    : (intense
                        ? new Color(1f, 0.58f, 0.20f)
                        : (activeTheme == ArenaTheme.FrozenCitadel
                            ? new Color(0.76f, 0.95f, 1f)
                            : new Color(1f, 0.94f, 0.68f)));
                float maxAlpha = triple ? 0.62f : (intense ? 0.48f : 0.24f);

                for (int i = 0; i < motes.Length; i++)
                {
                    var m = motes[i];
                    if (m.sr == null) continue;
                    Vector3 p = m.sr.transform.position;
                    p.y += m.speedY * speedMult * dt;
                    if (p.y > 5.8f) p.y = -5.8f;
                    p.x = m.baseX + Mathf.Sin(Time.time * m.driftFreq + m.phase) * m.driftAmp;
                    m.sr.transform.position = p;

                    float twinkle = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3.4f + m.phase));
                    m.sr.color = new Color(moteCol.r, moteCol.g, moteCol.b, maxAlpha * twinkle);
                    m.sr.transform.localScale = Vector3.one * (m.baseScale * (intense ? 1.25f : 1.0f));
                }
            }
        }
    }
}
