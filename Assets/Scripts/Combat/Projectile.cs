using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Homing projectile with optional 2D parabolic arc trajectory and curved tangent alignment.
    /// Used by ranged units (Archers, Musketeer, Minions) and defensive towers.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        private Health target;
        private Vector3 startPos;
        private Vector3 lastTargetPos;
        private Vector3 prevVisualPos;
        private float damage;
        private float speed;
        private float arcHeight;
        private float flightDuration;
        private float elapsed;
        private Color impactColor = new Color(0.55f, 0.9f, 1f);
        private bool initialized;

        public void Launch(Health targetHealth, float projectileDamage, float projectileSpeed, Color tint, float parabolicArcHeight = 0f)
        {
            target = targetHealth;
            damage = projectileDamage;
            speed = Mathf.Max(2f, projectileSpeed);
            impactColor = tint;
            arcHeight = Mathf.Max(0f, parabolicArcHeight);

            startPos = transform.position;
            prevVisualPos = startPos;
            lastTargetPos = GetTargetAimPoint(targetHealth, startPos);

            float initialDist = Mathf.Max(0.25f, Vector2.Distance(startPos, lastTargetPos));
            flightDuration = Mathf.Max(0.22f, initialDist / speed);
            elapsed = 0f;
            initialized = true;

            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
                sr.color = Color.Lerp(Color.white, tint, 0.30f);

            TrailRenderer trail = GetComponentInChildren<TrailRenderer>();
            if (trail != null)
            {
                trail.startColor = new Color(tint.r, tint.g, tint.b, 0.68f);
                trail.endColor = new Color(tint.r, tint.g, tint.b, 0f);
            }

            Vector3 initDir = lastTargetPos - startPos;
            if (initDir.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(initDir.y + arcHeight * 2f, initDir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        private static Vector3 GetTargetAimPoint(Health h, Vector3 fallback)
        {
            if (h == null)
                return fallback;
            float aimY = h.Domain == EntityDomain.AirUnit ? 0.38f : 0.20f;
            return h.transform.position + new Vector3(0f, aimY, 0f);
        }

        private void Update()
        {
            if (!initialized)
                return;

            if (target != null && target.IsAlive)
                lastTargetPos = GetTargetAimPoint(target, lastTargetPos);

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flightDuration);

            // Smooth parabolic flight curve (4 * arc * t * (1 - t) peaks cleanly at t = 0.5)
            Vector3 groundPos = Vector3.Lerp(startPos, lastTargetPos, t);
            float heightOffset = 4f * arcHeight * t * (1f - t);
            Vector3 visualPos = groundPos + new Vector3(0f, heightOffset, 0f);

            Vector3 motionDir = visualPos - prevVisualPos;
            if (motionDir.sqrMagnitude > 0.00001f)
            {
                float angle = Mathf.Atan2(motionDir.y, motionDir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }

            transform.position = visualPos;
            prevVisualPos = visualPos;

            if (t >= 1f)
                OnHit();
        }

        private void OnHit()
        {
            if (target != null && target.IsAlive)
            {
                target.TakeDamage(damage);
                Color numCol = target.Team == Team.Enemy ? new Color(1f, 0.94f, 0.55f) : new Color(1f, 0.56f, 0.44f);
                int size = damage >= 70f ? 26 : 21;
                FloatingText.Spawn(lastTargetPos, $"-{Mathf.RoundToInt(damage)}", numCol, size);
            }

            VFXManager.Instance?.SpawnHitSpark(lastTargetPos, impactColor);
            Destroy(gameObject);
        }
    }
}
