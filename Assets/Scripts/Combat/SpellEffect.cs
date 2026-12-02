using System.Collections;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Area spells. Fireball is a slow visible lob from the caster's side with a red landing warning ring;
    /// Arrows rain down in three clearly visible volleys. Heal pulses over time.
    /// </summary>
    public class SpellEffect : MonoBehaviour
    {
        public static void CastSpell(CardData card, Team casterTeam, Vector3 targetPos)
        {
            if (card == null)
                return;

            string objName = card.cardKind switch
            {
                CardKind.Fireball => "Spell_Fireball",
                CardKind.Arrows => "Spell_Arrows",
                _ => "Spell_HealAura"
            };

            GameObject obj = new GameObject(objName);
            obj.transform.position = targetPos;
            SpellEffect fx = obj.AddComponent<SpellEffect>();

            if (card.cardKind == CardKind.Fireball)
                fx.StartCoroutine(fx.RunFireball(card, casterTeam, targetPos));
            else if (card.cardKind == CardKind.Arrows)
                fx.StartCoroutine(fx.RunArrows(card, casterTeam, targetPos));
            else if (card.cardKind == CardKind.Heal)
                fx.StartCoroutine(fx.RunHealAura(card, casterTeam, targetPos));
            else
                Destroy(obj);
        }

        private static Vector3 GetCasterOrigin(Team casterTeam, Vector3 targetPos)
        {
            float y = casterTeam == Team.Player ? -4.6f : 4.6f;
            float x = Mathf.Lerp(0f, targetPos.x, 0.3f);
            return new Vector3(x, y, 0f);
        }

        // ------------------------------------------------------------------ FIREBALL
        private IEnumerator RunFireball(CardData card, Team casterTeam, Vector3 targetPos)
        {
            Vector3 startPos = GetCasterOrigin(casterTeam, targetPos);
            float dist = Vector2.Distance(startPos, targetPos);
            float travelTime = Mathf.Clamp(dist / 4.6f, 0.95f, 1.6f);
            float arcHeight = Mathf.Clamp(dist * 0.24f, 0.9f, 1.9f);
            float ringScale = card.spellRadius * 1.74f;
            Sprite glow = VFXManager.Instance != null ? VFXManager.Instance.GlowSprite : null;
            Sprite ringSpr = VFXManager.Instance != null ? VFXManager.Instance.RingSprite : null;

            AudioManager.Instance?.PlayFireballLaunch();

            // Red landing warning ring on the ground
            GameObject warn = new GameObject("FireballWarning");
            warn.transform.position = targetPos;
            SpriteRenderer warnSr = warn.AddComponent<SpriteRenderer>();
            warnSr.sprite = ringSpr;
            warnSr.sortingOrder = 3;
            warnSr.color = new Color(1f, 0.30f, 0.16f, 0.0f);

            // Ground shadow that follows the meteor along the floor
            GameObject shadow = new GameObject("FireballShadow");
            SpriteRenderer shSr = shadow.AddComponent<SpriteRenderer>();
            shSr.sprite = glow;
            shSr.sortingOrder = 4;
            shSr.color = new Color(0f, 0f, 0f, 0.35f);

            GameObject meteor = new GameObject("FireballMeteor");
            SpriteRenderer sr = meteor.AddComponent<SpriteRenderer>();
            sr.sprite = VFXManager.Instance != null ? VFXManager.Instance.FireballSprite : null;
            sr.sortingOrder = 1980;

            float elapsed = 0f;
            float trailTimer = 0f;
            while (elapsed < travelTime)
            {
                elapsed += Time.deltaTime;
                trailTimer += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / travelTime);

                Vector3 ground = Vector3.Lerp(startPos, targetPos, t);
                float h = 4f * arcHeight * t * (1f - t);
                meteor.transform.position = ground + new Vector3(0f, h, 0f);
                meteor.transform.Rotate(0f, 0f, 300f * Time.deltaTime);
                meteor.transform.localScale = Vector3.one * Mathf.Lerp(0.55f, 0.95f, t);

                shadow.transform.position = ground + new Vector3(0f, -0.04f, 0f);
                float shScale = Mathf.Lerp(0.35f, 0.75f, t) / (1f + h * 0.35f);
                shadow.transform.localScale = new Vector3(shScale, shScale * 0.6f, 1f);

                float pulse = 1f + 0.05f * Mathf.Sin(elapsed * 14f);
                warn.transform.localScale = Vector3.one * (ringScale * Mathf.Lerp(1.12f, 1.0f, t) * pulse);
                warnSr.color = new Color(1f, 0.30f, 0.16f, Mathf.Lerp(0.15f, 0.72f, t));

                if (trailTimer >= 0.035f)
                {
                    trailTimer = 0f;
                    VFXManager.Instance?.SpawnFireballTrail(meteor.transform.position);
                }
                yield return null;
            }

            Destroy(meteor);
            Destroy(shadow);
            Destroy(warn);

            ApplyAreaDamage(card, casterTeam, targetPos, new Color(1f, 0.52f, 0.18f), false, 5.0f, 1f);

            VFXManager.Instance?.SpawnFireballExplosion(targetPos, card.spellRadius);
            AudioManager.Instance?.PlayFireball();
            CameraShake.Instance?.Shake(0.18f, 0.12f);

            Destroy(gameObject, 0.1f);
        }

        // ------------------------------------------------------------------ ARROWS
        private struct VolleyArrow
        {
            public GameObject go;
            public SpriteRenderer sr;
            public Vector3 start;
            public Vector3 end;
            public float delay;
            public int wave;
            public bool landed;
        }

        private IEnumerator RunArrows(CardData card, Team casterTeam, Vector3 targetPos)
        {
            // Target ring stays on the ground for the whole volley
            SpriteRenderer ringSr = gameObject.AddComponent<SpriteRenderer>();
            ringSr.sprite = VFXManager.Instance != null ? VFXManager.Instance.RingSprite : null;
            ringSr.color = new Color(0.9f, 0.95f, 1f, 0.45f);
            ringSr.sortingOrder = 1;
            transform.localScale = Vector3.one * (card.spellRadius * 1.74f);

            const int waves = 3;
            const int perWave = 5;
            const float waveGap = 0.34f;
            const float flight = 0.78f;
            const float arc = 0.85f;

            Sprite arrowSpr = VFXManager.Instance != null ? VFXManager.Instance.ArrowSprite : null;
            Vector3 origin = GetCasterOrigin(casterTeam, targetPos);
            var arrows = new VolleyArrow[waves * perWave];

            for (int w = 0; w < waves; w++)
            {
                for (int k = 0; k < perWave; k++)
                {
                    int idx = w * perWave + k;
                    Vector2 off = Random.insideUnitCircle * (card.spellRadius * 0.85f);
                    Vector3 end = targetPos + new Vector3(off.x, off.y, 0f);
                    Vector3 start = Vector3.Lerp(origin, end, 0.15f);

                    GameObject a = new GameObject("VolleyArrow");
                    a.transform.position = start;
                    a.transform.localScale = Vector3.one * 0.62f;
                    SpriteRenderer sr = a.AddComponent<SpriteRenderer>();
                    sr.sprite = arrowSpr;
                    sr.sortingOrder = 1980;
                    a.SetActive(false);

                    arrows[idx] = new VolleyArrow
                    {
                        go = a, sr = sr, start = start, end = end,
                        delay = w * waveGap + Random.Range(0f, 0.12f),
                        wave = w, landed = false
                    };
                }
            }

            AudioManager.Instance?.PlayArrowsVolley();

            bool[] waveDamaged = new bool[waves];
            float elapsed = 0f;
            float total = (waves - 1) * waveGap + 0.12f + flight + 0.05f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                for (int i = 0; i < arrows.Length; i++)
                {
                    VolleyArrow ar = arrows[i];
                    if (ar.go == null || ar.landed)
                        continue;

                    float t = (elapsed - ar.delay) / flight;
                    if (t < 0f)
                        continue;
                    if (!ar.go.activeSelf)
                        ar.go.SetActive(true);

                    if (t >= 1f)
                    {
                        VFXManager.Instance?.SpawnHitSpark(ar.end, new Color(0.85f, 0.95f, 1f));
                        Destroy(ar.go);
                        arrows[i].landed = true;
                        continue;
                    }

                    Vector3 pos = Vector3.Lerp(ar.start, ar.end, t) + new Vector3(0f, 4f * arc * t * (1f - t), 0f);
                    Vector3 prev = ar.go.transform.position;
                    ar.go.transform.position = pos;
                    Vector3 dir = pos - prev;
                    if (dir.sqrMagnitude > 0.00001f)
                        ar.go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                }

                // Each volley deals a third of the damage the moment it lands
                for (int w = 0; w < waves; w++)
                {
                    if (!waveDamaged[w] && elapsed >= w * waveGap + 0.06f + flight)
                    {
                        waveDamaged[w] = true;
                        ApplyAreaDamage(card, casterTeam, targetPos, new Color(0.82f, 0.95f, 1f), true, 0.7f, 1f / waves);
                    }
                }
                yield return null;
            }

            for (int i = 0; i < arrows.Length; i++)
                if (arrows[i].go != null)
                    Destroy(arrows[i].go);

            Destroy(gameObject, 0.08f);
        }

        // ------------------------------------------------------------------ SHARED
        private static void ApplyAreaDamage(
            CardData card, Team casterTeam, Vector3 targetPos, Color textColor, bool spawnHitSpark,
            float knockbackForce, float damageScale)
        {
            var snapshot = new System.Collections.Generic.List<Health>(Health.ActiveEntities);
            for (int i = 0; i < snapshot.Count; i++)
            {
                Health h = snapshot[i];
                if (h == null || !h.IsAlive || h.Team == casterTeam)
                    continue;

                float dist = Vector2.Distance(targetPos, h.transform.position) - h.HitRadius * 0.4f;
                if (dist > card.spellRadius)
                    continue;

                float dmg = (h.Domain == EntityDomain.Building
                    ? card.spellPower * card.buildingDamageMultiplier
                    : card.spellPower) * damageScale;
                h.TakeDamage(dmg);
                FloatingText.Spawn(h.transform.position, $"-{Mathf.RoundToInt(dmg)}", textColor, 32);
                if (spawnHitSpark)
                    VFXManager.Instance?.SpawnHitSpark(h.transform.position, textColor);

                if (knockbackForce > 0.01f && h.IsAlive && h.Domain != EntityDomain.Building)
                {
                    UnitMovement move = h.GetComponent<UnitMovement>();
                    if (move != null)
                    {
                        Vector2 push = (Vector2)(h.transform.position - targetPos);
                        if (push.sqrMagnitude < 0.0025f)
                            push = casterTeam == Team.Player ? Vector2.up : Vector2.down;
                        float falloff = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(dist / Mathf.Max(0.25f, card.spellRadius)));
                        move.ApplyKnockback(push.normalized * (knockbackForce * falloff));
                    }
                }
            }
        }

        private IEnumerator RunHealAura(CardData card, Team casterTeam, Vector3 centerPos)
        {
            AudioManager.Instance?.PlayHeal();

            SpriteRenderer ringSr = gameObject.AddComponent<SpriteRenderer>();
            ringSr.sprite = VFXManager.Instance != null ? VFXManager.Instance.RingSprite : null;
            ringSr.color = new Color(0.28f, 0.95f, 0.45f, 0.48f);
            ringSr.sortingOrder = 1;
            transform.localScale = Vector3.one * (card.spellRadius * 1.74f);

            float duration = Mathf.Max(1f, card.spellDuration);
            float tickInterval = 0.5f;
            float elapsed = 0f;
            float nextTick = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float pulse = 1f + Mathf.Sin(elapsed * 6f) * 0.04f;
                transform.localScale = Vector3.one * (card.spellRadius * 1.74f * pulse);

                if (elapsed >= nextTick)
                {
                    nextTick += tickInterval;
                    float healPerTick = card.spellPower * tickInterval;

                    for (int i = 0; i < Health.ActiveEntities.Count; i++)
                    {
                        Health h = Health.ActiveEntities[i];
                        if (h == null || !h.IsAlive || h.Team != casterTeam)
                            continue;
                        if (h.Domain == EntityDomain.Building)
                            continue;

                        float dist = Vector2.Distance(centerPos, h.transform.position) - h.HitRadius * 0.4f;
                        if (dist <= card.spellRadius)
                        {
                            h.Heal(healPerTick);
                            FloatingText.Spawn(h.transform.position, $"+{Mathf.RoundToInt(healPerTick)}", new Color(0.36f, 1f, 0.52f), 28);
                        }
                    }

                    VFXManager.Instance?.SpawnHealSparkles(centerPos, card.spellRadius);
                }

                yield return null;
            }

            Destroy(gameObject);
        }
    }
}
