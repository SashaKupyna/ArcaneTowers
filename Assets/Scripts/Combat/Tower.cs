using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Automatic defensive structure (Defense Tower or Main Fortress).
    /// Attacks the nearest enemy Ground or Air unit within range.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Tower : MonoBehaviour
    {
        [Header("Tower Setup")]
        [SerializeField] private Team team = Team.Player;
        [SerializeField] private bool isMainFortress = false;
        [SerializeField] private Lane lane = Lane.Left;
        [SerializeField] private float attackRange = 3.3f;
        [SerializeField] private float attackDamage = 75f;
        [SerializeField] private float attackCooldown = 0.9f;
        [SerializeField] private float projectileSpeed = 5.6f;

        [Header("References")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private Sprite intactSprite;
        [SerializeField] private Sprite activatedSprite;
        [SerializeField] private Sprite ruinsSprite;
        [SerializeField] private SpriteRenderer crackOverlay;

        public Team Team => team;
        public bool IsMainFortress => isMainFortress;
        public bool IsActivated { get; private set; }
        public Lane Lane => lane;
        public Health Health { get; private set; }

        public event System.Action<Tower> OnFortressActivated;

        private float cooldownTimer;
        private float recoilTimer;
        private float damageSmokeTimer;
        private bool isCollapsing;
        private Health lockedTarget;
        private SpriteRenderer spriteRenderer;
        private Vector3 baseVisualScale = Vector3.one;

        private void Awake()
        {
            Health = GetComponent<Health>();
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
                baseVisualScale = spriteRenderer.transform.localScale;
            if (crackOverlay == null)
            {
                Transform cr = transform.Find("Visual/CrackOverlay");
                if (cr != null) crackOverlay = cr.GetComponent<SpriteRenderer>();
            }
            UpdateCrackOverlay(1f);
            IsActivated = !isMainFortress;
        }

        private void OnEnable()
        {
            if (Health != null)
            {
                Health.OnDied += HandleDestroyed;
                Health.OnHealthChanged += HandleHealthChanged;
            }
        }

        private void OnDisable()
        {
            if (Health != null)
            {
                Health.OnDied -= HandleDestroyed;
                Health.OnHealthChanged -= HandleHealthChanged;
            }
        }

        public void Configure(
            Team towerTeam,
            bool fortress,
            Lane towerLane,
            float maxHp,
            float range,
            float damage,
            float cooldown,
            GameObject projPrefab,
            Sprite intact,
            Sprite ruins,
            Sprite activeFortress = null)
        {
            team = towerTeam;
            isMainFortress = fortress;
            IsActivated = !fortress;
            lane = towerLane;
            attackRange = range;
            attackDamage = damage;
            attackCooldown = cooldown;
            projectilePrefab = projPrefab;
            intactSprite = intact;
            activatedSprite = activeFortress != null ? activeFortress : intact;
            ruinsSprite = ruins;

            if (Health == null)
                Health = GetComponent<Health>();
            if (spriteRenderer == null)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();

            if (spriteRenderer != null && intactSprite != null)
            {
                spriteRenderer.sprite = intactSprite;
                spriteRenderer.sortingOrder = 800 + Mathf.RoundToInt(-transform.position.y * 25f);
                if (crackOverlay != null)
                    crackOverlay.sortingOrder = spriteRenderer.sortingOrder + 2;
            }
            UpdateCrackOverlay(1f);

            float hitRad = fortress ? 0.72f : 0.55f;
            Health.Configure(team, EntityDomain.Building, maxHp, hitRad);
        }

        public void ActivateFortress()
        {
            if (!isMainFortress || IsActivated || Health == null || !Health.IsAlive)
                return;

            IsActivated = true;
            cooldownTimer = 0.25f;

            if (spriteRenderer != null && activatedSprite != null)
                spriteRenderer.sprite = activatedSprite;

            CreateActivationAura();

            recoilTimer = 0.22f;
            Color burstColor = team == Team.Player
                ? new Color(0.28f, 0.78f, 1f)
                : new Color(1f, 0.34f, 0.28f);
            VFXManager.Instance?.SpawnSpawnBurst(transform.position + Vector3.up * 0.25f, team);
            FloatingText.Spawn(transform.position + Vector3.up * 1.15f, "ACTIVATED!", burstColor, 44);
            AudioManager.Instance?.PlayFortressActivate();
            CameraShake.Instance?.Shake(0.16f, 0.10f);

            OnFortressActivated?.Invoke(this);
            GameManager.Instance?.NotifyFortressActivated(this);
        }

        private void HandleHealthChanged(Health h, float current, float max)
        {
            if (h != null && max > 0f)
                UpdateCrackOverlay(h.IsAlive ? current / max : 0f);

            if (isMainFortress && !IsActivated && h != null && h.IsAlive && current < max)
                ActivateFortress();
        }

        private void UpdateCrackOverlay(float hpRatio)
        {
            if (crackOverlay == null)
                return;

            if (hpRatio <= 0.001f || hpRatio >= 0.68f)
            {
                crackOverlay.enabled = false;
                return;
            }

            crackOverlay.enabled = true;
            float severity = hpRatio < 0.35f ? 0.92f : Mathf.Lerp(0.32f, 0.72f, (0.68f - hpRatio) / 0.33f);
            crackOverlay.color = new Color(1f, 1f, 1f, severity);
        }

        private SpriteRenderer auraRenderer;

        private void CreateActivationAura()
        {
            if (auraRenderer != null || VFXManager.Instance == null || VFXManager.Instance.GlowSprite == null)
                return;

            GameObject aura = new GameObject("ActivationAura");
            aura.transform.SetParent(transform, false);
            aura.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            aura.transform.localScale = Vector3.one * 2.3f;
            auraRenderer = aura.AddComponent<SpriteRenderer>();
            auraRenderer.sprite = VFXManager.Instance.GlowSprite;
            auraRenderer.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 5) - 1;
            auraRenderer.color = team == Team.Player
                ? new Color(0.30f, 0.72f, 1f, 0.0f)
                : new Color(1f, 0.34f, 0.28f, 0.0f);
        }

        private void UpdateActivationAura()
        {
            if (auraRenderer == null)
                return;

            if (!IsActivated || Health == null || !Health.IsAlive)
            {
                Destroy(auraRenderer.gameObject);
                auraRenderer = null;
                return;
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.6f);
            Color c = auraRenderer.color;
            c.a = 0.16f + 0.14f * pulse;
            auraRenderer.color = c;
            auraRenderer.transform.localScale = Vector3.one * (2.2f + 0.18f * pulse);
        }

        private void Update()
        {
            UpdateActivationAura();

            if (recoilTimer > 0f && spriteRenderer != null)
            {
                recoilTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(recoilTimer / 0.10f);
                spriteRenderer.transform.localScale = baseVisualScale * (1f + 0.06f * t);
                if (recoilTimer <= 0f)
                    spriteRenderer.transform.localScale = baseVisualScale;
            }

            if (Health == null || !Health.IsAlive)
            {
                if (!isCollapsing)
                {
                    damageSmokeTimer -= Time.deltaTime;
                    if (damageSmokeTimer <= 0f)
                    {
                        damageSmokeTimer = 1.6f;
                        VFXManager.Instance?.SpawnDamagedSmoke(transform.position + new Vector3(Random.Range(-0.24f, 0.24f), 0.15f, 0f));
                    }
                }
                return;
            }

            if (Health.CurrentHp < Health.MaxHp * 0.5f)
            {
                damageSmokeTimer -= Time.deltaTime;
                if (damageSmokeTimer <= 0f)
                {
                    damageSmokeTimer = 0.42f;
                    VFXManager.Instance?.SpawnDamagedSmoke(transform.position + new Vector3(Random.Range(-0.22f, 0.22f), 0.25f, 0f));
                }
            }

            if (GameManager.Instance != null && GameManager.Instance.IsMatchEnded)
                return;

            // Clash Royale rule: Main Fortress stays dormant until damaged or a friendly defense tower falls
            if (!IsActivated)
                return;

            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer > 0f)
                return;

            // Like Clash Royale: keep locked on current target until it dies or exits effective range
            if (lockedTarget == null || !lockedTarget.IsAlive || !IsTargetInRange(lockedTarget))
            {
                lockedTarget = FindNearestTarget();
            }

            if (lockedTarget != null)
            {
                FireAt(lockedTarget);
                cooldownTimer = attackCooldown;
            }
        }

        private bool IsTargetInRange(Health candidate)
        {
            if (candidate == null || !candidate.IsAlive)
                return false;

            float dist = Vector2.Distance(transform.position, candidate.transform.position) - candidate.HitRadius;
            return dist <= GetEffectiveRangeFor(candidate);
        }

        private float GetEffectiveRangeFor(Health candidate)
        {
            if (isMainFortress || candidate == null || GameManager.Instance == null)
                return attackRange;

            // Surviving defense tower helps defend its own Main Fortress against troops attacking from the destroyed lane
            Tower ownFortress = team == Team.Player
                ? GameManager.Instance.PlayerFortress
                : GameManager.Instance.EnemyFortress;
            if (ownFortress != null && ownFortress.Health != null && ownFortress.Health.IsAlive)
            {
                float distToFortress = Vector2.Distance(candidate.transform.position, ownFortress.transform.position) - candidate.HitRadius;
                if (distToFortress <= 2.45f)
                    return attackRange + 1.15f;
            }

            return attackRange;
        }

        private Health FindNearestTarget()
        {
            Health best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < Health.ActiveEntities.Count; i++)
            {
                Health candidate = Health.ActiveEntities[i];
                if (candidate == null || !candidate.IsAlive || candidate.Team == team)
                    continue;

                if (!candidate.MatchesMask(TargetMask.AllUnits))
                    continue;

                float dist = Vector2.Distance(transform.position, candidate.transform.position) - candidate.HitRadius;
                float effectiveRange = GetEffectiveRangeFor(candidate);
                if (dist <= effectiveRange && dist < bestDist)
                {
                    bestDist = dist;
                    best = candidate;
                }
            }

            return best;
        }

        private void FireAt(Health target)
        {
            recoilTimer = 0.10f;
            Color boltColor = team == Team.Player
                ? new Color(0.45f, 0.88f, 1f)
                : new Color(1f, 0.45f, 0.35f);

            if (projectilePrefab != null)
            {
                Vector3 muzzlePos = transform.position + new Vector3(0f, isMainFortress ? 0.36f : 0.30f, 0f);
                GameObject go = Instantiate(projectilePrefab, muzzlePos, Quaternion.identity);
                Projectile proj = go.GetComponent<Projectile>();
                if (proj != null)
                {
                    float dist = Vector2.Distance(muzzlePos, target.transform.position);
                    float arc = isMainFortress ? Mathf.Clamp(dist * 0.14f, 0.16f, 0.48f) : Mathf.Clamp(dist * 0.18f, 0.18f, 0.52f);
                    proj.Launch(target, attackDamage, projectileSpeed, boltColor, arc);
                }
                VFXManager.Instance?.SpawnHitSpark(muzzlePos, boltColor);
            }
            else
            {
                target.TakeDamage(attackDamage);
            }

            if (isMainFortress)
                AudioManager.Instance?.PlayFortressCannon();
            else
                AudioManager.Instance?.PlayUnitAttack(UnitCombatStyle.ArcherBow);
        }

        private void HandleDestroyed(Health _)
        {
            IsActivated = false;
            lockedTarget = null;
            UpdateCrackOverlay(0f);
            VFXManager.Instance?.SpawnTowerDestroy(transform.position);
            VFXManager.Instance?.SpawnCrownPop(transform.position + Vector3.up * 0.40f);
            if (isMainFortress)
                AudioManager.Instance?.PlayFortressDestroy();
            else
                AudioManager.Instance?.PlayTowerDestroy();
            CameraShake.Instance?.Shake(isMainFortress ? 0.38f : 0.24f, isMainFortress ? 0.30f : 0.18f);

            StartCoroutine(CollapseSequence());
            GameManager.Instance?.NotifyStructureDestroyed(this);
        }

        private System.Collections.IEnumerator CollapseSequence()
        {
            isCollapsing = true;
            if (spriteRenderer != null)
            {
                Vector3 basePos = spriteRenderer.transform.localPosition;
                const float downDur = 0.24f;
                float elapsed = 0f;
                while (elapsed < downDur)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / downDur);
                    float shakeX = Mathf.Sin(t * 48f) * 0.06f * (1f - t);
                    spriteRenderer.transform.localPosition = basePos + new Vector3(shakeX, -0.14f * t, 0f);
                    spriteRenderer.transform.localScale = Vector3.Scale(baseVisualScale, new Vector3(1f + 0.15f * t, 1f - 0.32f * t, 1f));
                    yield return null;
                }

                if (ruinsSprite != null)
                    spriteRenderer.sprite = ruinsSprite;

                spriteRenderer.transform.localPosition = basePos;
                const float settleDur = 0.12f;
                elapsed = 0f;
                while (elapsed < settleDur)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / settleDur);
                    spriteRenderer.transform.localScale = Vector3.Lerp(baseVisualScale * 1.12f, baseVisualScale, t);
                    yield return null;
                }
                spriteRenderer.transform.localScale = baseVisualScale;
            }
            isCollapsing = false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = team == Team.Player ? Color.cyan : Color.red;
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
