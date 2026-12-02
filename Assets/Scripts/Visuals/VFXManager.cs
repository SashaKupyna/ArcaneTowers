using System.Collections;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Spawns particle bursts, directional slash arcs, Golem earth slams, muzzle flashes,
    /// footstep dust puffs, and expanding shockwaves for tactile 2D combat readability.
    /// </summary>
    public class VFXManager : MonoBehaviour
    {
        public static VFXManager Instance { get; private set; }

        [SerializeField] private Sprite glowSprite;
        [SerializeField] private Sprite ringSprite;
        [SerializeField] private Sprite fireballSprite;
        [SerializeField] private Sprite arrowSprite;
        [SerializeField] private Sprite slashArcSprite;
        [SerializeField] private Sprite dustPuffSprite;
        [SerializeField] private Sprite rubbleSprite;
        [SerializeField] private Sprite goldCrownSprite;
        [SerializeField] private Sprite deployRingSprite;

        public Sprite GlowSprite => glowSprite;
        public Sprite RingSprite => ringSprite;
        public Sprite FireballSprite => fireballSprite;
        public Sprite ArrowSprite => arrowSprite;

        private Material particleMaterial;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                particleMaterial = new Material(spriteShader);
                if (glowSprite != null)
                    particleMaterial.mainTexture = glowSprite.texture;
            }
        }

        public void ConfigureSprites(
            Sprite glow, Sprite ring, Sprite fireball, Sprite arrow = null,
            Sprite slashArc = null, Sprite dustPuff = null, Sprite rubble = null,
            Sprite goldCrown = null, Sprite deployRing = null)
        {
            glowSprite = glow;
            ringSprite = ring;
            fireballSprite = fireball;
            arrowSprite = arrow;
            slashArcSprite = slashArc;
            dustPuffSprite = dustPuff;
            rubbleSprite = rubble;
            goldCrownSprite = goldCrown;
            deployRingSprite = deployRing;
        }

        public void SpawnHitSpark(Vector3 pos, Color color)
        {
            SpawnBurstParticles(pos, color, 8, 1.8f, 0.26f, 0.15f);
        }

        public void SpawnSlashArc(Vector3 pos, Vector3 direction, Team team)
        {
            Sprite spr = slashArcSprite != null ? slashArcSprite : ringSprite;
            if (spr == null)
                return;

            Color tint = team == Team.Player
                ? new Color(0.76f, 0.94f, 1f, 0.95f)
                : new Color(1f, 0.72f, 0.56f, 0.95f);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            StartCoroutine(AnimateSlashArc(pos, angle, tint));
        }

        public void SpawnGolemSlam(Vector3 pos, Team team)
        {
            Color rock = new Color(0.72f, 0.66f, 0.56f, 0.92f);
            Color rune = team == Team.Player
                ? new Color(0.32f, 0.86f, 1f, 0.92f)
                : new Color(1f, 0.42f, 0.24f, 0.92f);

            SpawnBurstParticles(pos, rock, 14, 2.3f, 0.36f, 0.20f);
            SpawnBurstParticles(pos, rune, 10, 1.7f, 0.32f, 0.16f);
            StartCoroutine(AnimateShockwave(pos, 1.15f, rune, 0.24f));
            SpawnDustPuff(pos, 0.55f);
        }

        public void SpawnMuzzleFlash(Vector3 pos, Vector3 direction)
        {
            SpawnBurstParticles(pos, new Color(1f, 0.92f, 0.58f), 7, 2.2f, 0.14f, 0.16f);
            SpawnDustPuff(pos + direction.normalized * 0.08f, 0.24f);
        }

        public void SpawnDustPuff(Vector3 pos, float scale = 0.28f)
        {
            Sprite spr = dustPuffSprite != null ? dustPuffSprite : glowSprite;
            if (spr == null)
                return;

            StartCoroutine(AnimateDustPuff(pos, spr, scale));
        }

        public void SpawnSpawnBurst(Vector3 pos, Team team)
        {
            Color c = team == Team.Player ? new Color(0.32f, 0.78f, 1f) : new Color(1f, 0.40f, 0.36f);
            SpawnBurstParticles(pos, c, 12, 2.2f, 0.36f, 0.20f);
            StartCoroutine(AnimateShockwave(pos, 0.95f, new Color(c.r, c.g, c.b, 0.75f), 0.26f));
            StartCoroutine(AnimateDeployRing(pos + new Vector3(0f, -0.22f, 0f), c));
        }

        public void SpawnGolemDeathNova(Vector3 pos, Team team)
        {
            Color novaCol = team == Team.Player
                ? new Color(0.30f, 0.88f, 1f, 0.96f)
                : new Color(1f, 0.38f, 0.24f, 0.96f);
            SpawnBurstParticles(pos, novaCol, 28, 3.8f, 0.55f, 0.28f);
            SpawnBurstParticles(pos, new Color(0.75f, 0.74f, 0.78f), 18, 2.8f, 0.50f, 0.22f);
            StartCoroutine(AnimateShockwave(pos, 2.55f, novaCol, 0.38f));
            StartCoroutine(AnimateShockwave(pos, 1.60f, Color.white, 0.24f));
        }

        public void SpawnCrownPop(Vector3 pos)
        {
            AudioManager.Instance?.PlayCrown();
            FloatingText.Spawn(pos + Vector3.up * 0.45f, "+1 CROWN!", new Color(1f, 0.90f, 0.32f), 42);
            SpawnBurstParticles(pos, new Color(1f, 0.88f, 0.28f), 18, 2.8f, 0.65f, 0.20f);
            if (goldCrownSprite != null)
                StartCoroutine(AnimateCrownFly(pos));
        }

        private IEnumerator AnimateDeployRing(Vector3 pos, Color col)
        {
            Sprite spr = deployRingSprite != null ? deployRingSprite : ringSprite;
            if (spr == null)
                yield break;

            GameObject go = new GameObject("VFX_DeployClock");
            go.transform.position = pos;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingOrder = 52;
            sr.color = new Color(col.r, col.g, col.b, 0.90f);

            const float duration = 0.45f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float scale = Mathf.Lerp(1.05f, 0.52f, t);
                go.transform.localScale = new Vector3(scale, scale * 0.72f, 1f);
                go.transform.Rotate(0f, 0f, -240f * Time.deltaTime);
                sr.color = new Color(col.r, col.g, col.b, Mathf.Lerp(0.92f, 0f, t * t));
                yield return null;
            }
            Destroy(go);
        }

        private IEnumerator AnimateCrownFly(Vector3 startPos)
        {
            GameObject go = new GameObject("VFX_CrownFly");
            go.transform.position = startPos;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = goldCrownSprite;
            sr.sortingOrder = 2040;

            const float duration = 0.95f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float lift = Mathf.Sin(t * Mathf.PI * 0.72f) * 1.45f;
                go.transform.position = startPos + new Vector3(0f, lift, 0f);
                float sc = t < 0.22f ? Mathf.Lerp(0.25f, 1.15f, t / 0.22f) : Mathf.Lerp(1.15f, 0.85f, (t - 0.22f) / 0.78f);
                go.transform.localScale = Vector3.one * sc;
                go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 14f) * 10f * (1f - t));
                if (t > 0.65f)
                    sr.color = new Color(1f, 1f, 1f, 1f - (t - 0.65f) / 0.35f);
                yield return null;
            }
            Destroy(go);
        }

        public void SpawnUnitDeath(Vector3 pos, Sprite deathSprite, Vector3 deathScale, bool flipX, Team team)
        {
            Color puff = team == Team.Player ? new Color(0.45f, 0.82f, 1f) : new Color(1f, 0.45f, 0.42f);
            SpawnBurstParticles(pos, new Color(0.88f, 0.88f, 0.92f), 10, 1.9f, 0.40f, 0.22f);
            SpawnBurstParticles(pos + Vector3.up * 0.12f, puff, 8, 1.5f, 0.45f, 0.16f);
            if (deathSprite != null)
                StartCoroutine(AnimateDeathGhost(pos, deathSprite, deathScale, flipX, puff));
        }

        public void SpawnFireballTrail(Vector3 pos)
        {
            SpawnBurstParticles(pos, new Color(1f, 0.62f, 0.16f), 4, 0.9f, 0.24f, 0.22f);
        }

        public void SpawnDamagedSmoke(Vector3 pos)
        {
            SpawnBurstParticles(pos, new Color(0.35f, 0.32f, 0.34f, 0.7f), 2, 0.55f, 0.75f, 0.28f);
            SpawnBurstParticles(pos, new Color(1f, 0.52f, 0.14f, 0.8f), 1, 0.75f, 0.45f, 0.14f);
        }

        public void SpawnFireballExplosion(Vector3 pos, float radius)
        {
            SpawnBurstParticles(pos, new Color(1f, 0.55f, 0.12f), 32, radius * 2.4f, 0.58f, 0.36f);
            SpawnBurstParticles(pos, new Color(1f, 0.92f, 0.38f), 16, radius * 1.5f, 0.40f, 0.26f);
            StartCoroutine(AnimateShockwave(pos, radius * 1.72f, new Color(1f, 0.45f, 0.12f, 0.88f), 0.38f));
        }

        public void SpawnHealSparkles(Vector3 pos, float radius)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 offset = Random.insideUnitCircle * (radius * 0.75f);
                SpawnBurstParticles(pos + (Vector3)offset, new Color(0.35f, 1f, 0.55f), 3, 0.75f, 0.45f, 0.14f);
            }
        }

        public void SpawnTowerDestroy(Vector3 pos)
        {
            SpawnBurstParticles(pos, new Color(1f, 0.48f, 0.15f), 36, 4.0f, 0.80f, 0.38f);
            SpawnBurstParticles(pos, new Color(0.55f, 0.55f, 0.58f), 26, 3.0f, 0.90f, 0.30f);
            StartCoroutine(AnimateShockwave(pos, 2.75f, new Color(1f, 0.7f, 0.25f, 0.92f), 0.48f));
            StartCoroutine(AnimateShockwave(pos, 1.85f, new Color(1f, 0.42f, 0.22f, 0.75f), 0.30f));

            if (rubbleSprite != null)
            {
                for (int i = 0; i < 12; i++)
                    StartCoroutine(AnimateRubbleChunk(pos, i));
            }
        }

        private IEnumerator AnimateRubbleChunk(Vector3 origin, int seed)
        {
            GameObject chunk = new GameObject("VFX_Rubble");
            chunk.transform.position = origin + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(-0.10f, 0.25f), 0f);
            float baseScale = Random.Range(0.24f, 0.44f);
            chunk.transform.localScale = Vector3.one * baseScale;
            SpriteRenderer sr = chunk.AddComponent<SpriteRenderer>();
            sr.sprite = rubbleSprite;
            sr.sortingOrder = 1985;

            float angle = (seed * 30f + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
            float speed = Random.Range(1.8f, 3.6f);
            Vector2 vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed * 0.65f + Random.Range(1.6f, 3.0f));
            float spin = Random.Range(-420f, 420f);
            float duration = Random.Range(0.55f, 0.85f);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                vel.y -= 7.8f * dt;
                chunk.transform.position += new Vector3(vel.x * dt, vel.y * dt, 0f);
                chunk.transform.Rotate(0f, 0f, spin * dt);
                float t = Mathf.Clamp01(elapsed / duration);
                if (t > 0.65f)
                {
                    float fade = 1f - (t - 0.65f) / 0.35f;
                    sr.color = new Color(1f, 1f, 1f, fade);
                }
                yield return null;
            }

            Destroy(chunk);
        }

        public void SpawnTerritoryUnlockBurst(Vector3 center, Team owner)
        {
            Color col = owner == Team.Player ? new Color(0.30f, 0.92f, 1f, 0.90f) : new Color(1f, 0.36f, 0.30f, 0.90f);
            SpawnBurstParticles(center, col, 22, 3.2f, 0.70f, 0.28f);
            StartCoroutine(AnimateShockwave(center, 3.4f, col, 0.55f));
        }

        private void SpawnBurstParticles(Vector3 pos, Color color, int count, float speed, float lifetime, float size)
        {
            GameObject go = new GameObject("VFX_Particles");
            go.transform.position = pos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = lifetime;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.12f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null && particleMaterial != null)
            {
                renderer.material = particleMaterial;
                renderer.sortingOrder = 2000;
            }

            ps.Emit(count);
            Destroy(go, lifetime + 0.2f);
        }

        private IEnumerator AnimateSlashArc(Vector3 pos, float baseAngle, Color startColor)
        {
            GameObject slash = new GameObject("VFX_SlashArc");
            slash.transform.position = pos;
            SpriteRenderer sr = slash.AddComponent<SpriteRenderer>();
            sr.sprite = slashArcSprite != null ? slashArcSprite : ringSprite;
            sr.color = startColor;
            sr.sortingOrder = 1995;

            const float duration = 0.16f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 2.2f);
                slash.transform.localScale = Vector3.one * Mathf.Lerp(0.36f, 0.88f, eased);
                slash.transform.rotation = Quaternion.Euler(0f, 0f, baseAngle + Mathf.Lerp(-26f, 22f, eased));
                Color c = startColor;
                c.a = Mathf.Lerp(startColor.a, 0f, t * t);
                sr.color = c;
                yield return null;
            }

            Destroy(slash);
        }

        private IEnumerator AnimateDustPuff(Vector3 pos, Sprite spr, float baseScale)
        {
            GameObject puff = new GameObject("VFX_DustPuff");
            puff.transform.position = pos;
            puff.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            SpriteRenderer sr = puff.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            Color startColor = new Color(0.95f, 0.90f, 0.80f, 0.54f);
            sr.color = startColor;
            sr.sortingOrder = 48;

            const float duration = 0.28f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                puff.transform.position = pos + new Vector3(0f, 0.10f * eased, 0f);
                puff.transform.localScale = Vector3.one * (baseScale * Mathf.Lerp(0.55f, 1.35f, eased));
                Color c = startColor;
                c.a = Mathf.Lerp(startColor.a, 0f, t);
                sr.color = c;
                yield return null;
            }

            Destroy(puff);
        }

        private IEnumerator AnimateShockwave(Vector3 pos, float targetScale, Color startColor, float duration)
        {
            if (ringSprite == null)
                yield break;

            GameObject ring = new GameObject("VFX_Shockwave");
            ring.transform.position = pos;
            SpriteRenderer sr = ring.AddComponent<SpriteRenderer>();
            sr.sprite = ringSprite;
            sr.color = startColor;
            sr.sortingOrder = 1990;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                ring.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, targetScale, eased);
                Color c = startColor;
                c.a = Mathf.Lerp(startColor.a, 0f, t);
                sr.color = c;
                yield return null;
            }

            Destroy(ring);
        }

        private IEnumerator AnimateDeathGhost(Vector3 pos, Sprite sprite, Vector3 startScale, bool flipX, Color tint)
        {
            GameObject ghost = new GameObject("VFX_DeathGhost");
            ghost.transform.position = pos;
            ghost.transform.localScale = startScale;
            SpriteRenderer sr = ghost.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = flipX;
            sr.sortingOrder = 1850;
            sr.color = Color.Lerp(Color.white, tint, 0.45f);

            const float duration = 0.24f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                ghost.transform.position = pos + new Vector3(0f, 0.32f * t, 0f);
                ghost.transform.localScale = startScale * Mathf.Lerp(1f, 0.55f, t);
                Color c = sr.color;
                c.a = Mathf.Lerp(0.85f, 0f, t * t);
                sr.color = c;
                yield return null;
            }

            Destroy(ghost);
        }
    }
}
