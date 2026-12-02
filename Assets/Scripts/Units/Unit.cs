using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Root component for a deployed combat unit (Knight, Archers, Golem, Minions, or Musketeer).
    /// Wires Health, Movement, Combat, Animator, and independent grounded shadow sorting.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(UnitMovement), typeof(UnitCombat))]
    public class Unit : MonoBehaviour
    {
        [SerializeField] private UnitData unitData;
        [SerializeField] private SpriteRenderer bodyRenderer = null;
        [SerializeField] private SpriteRenderer teamRingRenderer = null;
        [SerializeField] private SpriteRenderer shadowRenderer;

        public Team Team { get; private set; }
        public Lane Lane { get; private set; }
        public UnitData Data => unitData;
        public Health Health { get; private set; }
        public UnitMovement Movement => movement;
        public UnitAnimator Animator => animator;
        public SpriteRenderer BodyRenderer => bodyRenderer;
        public SpriteRenderer ShadowRenderer => shadowRenderer;

        private UnitMovement movement;
        private UnitCombat combat;
        private UnitAnimator animator;
        private float lastKnownHp = -1f;

        private void Awake()
        {
            Health = GetComponent<Health>();
            movement = GetComponent<UnitMovement>();
            combat = GetComponent<UnitCombat>();
            animator = GetComponent<UnitAnimator>();

            if (shadowRenderer == null)
            {
                Transform shadowTf = transform.Find("Shadow");
                if (shadowTf != null)
                    shadowRenderer = shadowTf.GetComponent<SpriteRenderer>();
            }
        }

        private void OnEnable()
        {
            if (Health != null)
            {
                Health.OnDied += HandleDeath;
                Health.OnHealthChanged += HandleHealthChanged;
            }
        }

        private void OnDisable()
        {
            if (Health != null)
            {
                Health.OnDied -= HandleDeath;
                Health.OnHealthChanged -= HandleHealthChanged;
            }
        }

        public void Initialize(Team team, Lane lane, UnitData dataOverride = null, Transform[] laneWaypoints = null)
        {
            Team = team;
            Lane = lane;
            if (dataOverride != null)
                unitData = dataOverride;

            if (Health == null) Health = GetComponent<Health>();
            if (movement == null) movement = GetComponent<UnitMovement>();
            if (combat == null) combat = GetComponent<UnitCombat>();
            if (animator == null) animator = GetComponent<UnitAnimator>();
            if (shadowRenderer == null)
            {
                Transform shadowTf = transform.Find("Shadow");
                if (shadowTf != null)
                    shadowRenderer = shadowTf.GetComponent<SpriteRenderer>();
            }

            if (unitData == null)
                return;

            lastKnownHp = unitData.maxHp;
            Health.Configure(team, unitData.domain, unitData.maxHp, unitData.collisionRadius);
            Health.SetHpBarColor(team == Team.Player
                ? new Color(0.24f, 0.72f, 1f)
                : new Color(1f, 0.32f, 0.32f));

            Color teamRingColor = team == Team.Player
                ? new Color(0.20f, 0.72f, 1f, 0.82f)
                : new Color(1f, 0.28f, 0.28f, 0.82f);

            if (teamRingRenderer != null)
                teamRingRenderer.color = teamRingColor;

            if (bodyRenderer != null)
            {
                bool hasTeamSprite = team == Team.Enemy && unitData.enemyWalkFrame0 != null;
                Color bodyTint = hasTeamSprite
                    ? Color.white
                    : (team == Team.Player ? new Color(0.95f, 0.98f, 1f, 1f) : new Color(1f, 0.86f, 0.86f, 1f));
                Health.SetBaseColor(bodyTint);
            }

            movement.Initialize(this, laneWaypoints);
            combat.Initialize(this);
            if (animator != null)
                animator.Initialize(unitData, bodyRenderer, shadowRenderer, team);

            UpdateDepthOrder();
        }

        private void LateUpdate()
        {
            UpdateDepthOrder();
        }

        private void UpdateDepthOrder()
        {
            if (bodyRenderer == null || unitData == null)
                return;

            int yDepth = Mathf.RoundToInt(-transform.position.y * 25f);
            bool isAir = unitData.domain == EntityDomain.AirUnit;

            // Air bodies fly high above structures and ground troops; their shadows remain grounded on the arena floor
            int bodyOrder = (isAir ? 1380 : 800) + yDepth;
            bodyRenderer.sortingOrder = bodyOrder;

            int groundOrder = 40 + Mathf.Clamp(yDepth / 4, -30, 30);
            if (shadowRenderer != null)
                shadowRenderer.sortingOrder = groundOrder;
            if (teamRingRenderer != null)
                teamRingRenderer.sortingOrder = groundOrder + 1;
        }

        private void HandleHealthChanged(Health _, float current, float max)
        {
            if (lastKnownHp >= 0f && current < lastKnownHp - 0.5f)
            {
                animator?.TriggerHitFlinch();
            }
            lastKnownHp = current;
        }

        private void HandleDeath(Health _)
        {
            // Clash Royale Golem Passive: Crystal Nova Death Explosion dealing AoE damage & knockback!
            if (unitData != null && unitData.validTargets == TargetMask.Buildings)
                TriggerGolemDeathNova();

            Sprite deathSprite = animator != null ? animator.CurrentSprite : (bodyRenderer != null ? bodyRenderer.sprite : null);
            Vector3 deathScale = bodyRenderer != null ? bodyRenderer.transform.localScale : Vector3.one * 0.7f;
            Vector3 deathPos = bodyRenderer != null ? bodyRenderer.transform.position : transform.position;
            bool flipX = bodyRenderer != null && bodyRenderer.flipX;
            VFXManager.Instance?.SpawnUnitDeath(deathPos, deathSprite, deathScale, flipX, Team);
            AudioManager.Instance?.PlayUnitDeath();
            Destroy(gameObject);
        }

        private void TriggerGolemDeathNova()
        {
            const float novaRadius = 1.75f;
            const float troopDamage = 135f;
            const float buildingDamage = 75f;
            Vector3 origin = transform.position;

            var snapshot = new System.Collections.Generic.List<Health>(Health.ActiveEntities);
            for (int i = 0; i < snapshot.Count; i++)
            {
                Health h = snapshot[i];
                if (h == null || !h.IsAlive || h.Team == Team)
                    continue;

                float dist = Vector2.Distance(origin, h.transform.position) - h.HitRadius * 0.4f;
                if (dist <= novaRadius)
                {
                    float dmg = h.Domain == EntityDomain.Building ? buildingDamage : troopDamage;
                    h.TakeDamage(dmg);
                    Color numCol = Team == Team.Player ? new Color(0.45f, 0.92f, 1f) : new Color(1f, 0.48f, 0.36f);
                    FloatingText.Spawn(h.transform.position, $"-{Mathf.RoundToInt(dmg)}", numCol, 30);

                    if (h.IsAlive && h.Domain != EntityDomain.Building)
                    {
                        UnitMovement move = h.GetComponent<UnitMovement>();
                        if (move != null)
                        {
                            Vector2 push = (Vector2)(h.transform.position - origin);
                            if (push.sqrMagnitude < 0.0025f)
                                push = Team == Team.Player ? Vector2.up : Vector2.down;
                            move.ApplyKnockback(push.normalized * 4.4f);
                        }
                    }
                }
            }

            VFXManager.Instance?.SpawnGolemDeathNova(origin, Team);
            AudioManager.Instance?.PlayGolemSmash(0.75f);
            CameraShake.Instance?.Shake(0.18f, 0.12f);
        }
    }
}
