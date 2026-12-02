using UnityEngine;

namespace ArcaneTowers
{
    public enum UnitCombatStyle
    {
        KnightSlash,
        GolemSlam,
        ArcherBow,
        MusketeerRifle,
        MinionSpit
    }

    /// <summary>
    /// Scans for valid enemy targets (respecting Ground/Air/Building TargetMask),
    /// closes distance with attack-range hysteresis (zero walk/stop jitter),
    /// and executes windup-synced melee or ranged attacks with distinct per-unit VFX.
    /// </summary>
    public class UnitCombat : MonoBehaviour
    {
        private Unit unit;
        private UnitMovement movement;
        private UnitAnimator animator;
        private UnitCombatStyle combatStyle;

        private Health currentTarget;
        private Health windupTarget;
        private Vector3 windupDirection;
        private float cooldownTimer;
        private float windupTimer;
        private bool isWindingUp;
        private bool isEngagedInRange;

        public void Initialize(Unit owner)
        {
            unit = owner;
            movement = GetComponent<UnitMovement>();
            animator = GetComponent<UnitAnimator>();
            combatStyle = ResolveCombatStyle(owner != null ? owner.Data : null);
            cooldownTimer = 0.14f;
            isWindingUp = false;
            isEngagedInRange = false;
        }

        private static UnitCombatStyle ResolveCombatStyle(UnitData data)
        {
            if (data == null)
                return UnitCombatStyle.KnightSlash;
            if (data.validTargets == TargetMask.Buildings)
                return UnitCombatStyle.GolemSlam;
            if (data.domain == EntityDomain.AirUnit)
                return UnitCombatStyle.MinionSpit;
            if (data.isRanged)
                return data.attackRange >= 1.62f ? UnitCombatStyle.MusketeerRifle : UnitCombatStyle.ArcherBow;
            return UnitCombatStyle.KnightSlash;
        }

        private float GetWindupDuration()
        {
            return combatStyle switch
            {
                UnitCombatStyle.GolemSlam => 0.26f,
                UnitCombatStyle.MusketeerRifle => 0.15f,
                UnitCombatStyle.KnightSlash => 0.14f,
                UnitCombatStyle.ArcherBow => 0.13f,
                UnitCombatStyle.MinionSpit => 0.12f,
                _ => 0.14f
            };
        }

        private void Update()
        {
            if (unit == null || unit.Data == null || !unit.Health.IsAlive)
                return;

            if (GameManager.Instance != null && GameManager.Instance.IsMatchEnded)
            {
                isWindingUp = false;
                movement?.StopMoving();
                return;
            }

            if (cooldownTimer > 0f)
                cooldownTimer -= Time.deltaTime;

            // Complete active attack windup -> strike on the exact impact frame
            if (isWindingUp)
            {
                movement?.StopMoving();
                windupTimer -= Time.deltaTime;
                if (windupTimer <= 0f)
                {
                    isWindingUp = false;
                    ExecuteStrikeImpact();
                }
                return;
            }

            RefreshTarget();

            if (currentTarget == null)
            {
                isEngagedInRange = false;
                movement?.AdvanceAlongLane();
                return;
            }

            float edgeDistance = Vector2.Distance(transform.position, currentTarget.transform.position) - currentTarget.HitRadius;
            float activeThreshold = isEngagedInRange
                ? unit.Data.attackRange + 0.24f
                : unit.Data.attackRange;

            if (edgeDistance <= activeThreshold)
            {
                isEngagedInRange = true;
                movement?.StopMoving();

                if (cooldownTimer <= 0f)
                {
                    BeginAttackWindup(currentTarget);
                }
            }
            else
            {
                isEngagedInRange = false;
                movement?.MoveTowardPoint(currentTarget.transform.position);
            }
        }

        private void BeginAttackWindup(Health target)
        {
            if (target == null || !target.IsAlive)
                return;

            windupTarget = target;
            windupDirection = target.transform.position - transform.position;
            windupDirection.z = 0f;
            if (windupDirection.sqrMagnitude < 0.0001f)
                windupDirection = unit.Team == Team.Player ? Vector3.up : Vector3.down;

            float windupDuration = GetWindupDuration();
            windupTimer = windupDuration;
            isWindingUp = true;

            animator?.StartAttackWindup(windupDirection, combatStyle, windupDuration);
        }

        private void ExecuteStrikeImpact()
        {
            Health target = windupTarget;

            // If original target died mid-swing, smoothly redirect to another enemy still within range
            if (target == null || !target.IsAlive)
            {
                target = FindNearestValidTarget();
                if (target != null)
                {
                    float dist = Vector2.Distance(transform.position, target.transform.position) - target.HitRadius;
                    if (dist > unit.Data.attackRange + 0.25f)
                        target = null;
                }
            }

            if (target == null || !target.IsAlive)
            {
                animator?.CancelAttack();
                cooldownTimer = 0.16f;
                return;
            }

            Vector3 dir = target.transform.position - transform.position;
            dir.z = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = windupDirection;

            animator?.TriggerAttackStrike(dir, combatStyle);
            cooldownTimer = Mathf.Max(0.25f, unit.Data.attackCooldown - GetWindupDuration());

            if (unit.Data.isRanged && unit.Data.projectilePrefab != null)
            {
                FireRangedAttack(target, dir);
            }
            else
            {
                ExecuteMeleeAttack(target, dir);
            }
        }

        private void FireRangedAttack(Health target, Vector3 dir)
        {
            Vector3 dirNorm = dir.normalized;
            float muzzleHeight = combatStyle == UnitCombatStyle.MinionSpit ? 0.42f : 0.24f;
            float forwardOffset = combatStyle == UnitCombatStyle.MusketeerRifle ? 0.26f : 0.16f;
            Vector3 muzzlePos = transform.position + new Vector3(dirNorm.x * forwardOffset, muzzleHeight + dirNorm.y * 0.12f, 0f);

            GameObject projObj = Instantiate(unit.Data.projectilePrefab, muzzlePos, Quaternion.identity);
            Projectile proj = projObj.GetComponent<Projectile>();
            if (proj != null)
            {
                Color tint = combatStyle switch
                {
                    UnitCombatStyle.MusketeerRifle => unit.Team == Team.Player
                        ? new Color(0.75f, 0.94f, 1f)
                        : new Color(1f, 0.72f, 0.36f),
                    UnitCombatStyle.ArcherBow => unit.Team == Team.Player
                        ? new Color(0.48f, 0.92f, 1f)
                        : new Color(1f, 0.46f, 0.36f),
                    _ => unit.Team == Team.Player
                        ? new Color(0.42f, 0.86f, 1f)
                        : new Color(1f, 0.38f, 0.32f)
                };

                float dist = Vector2.Distance(transform.position, target.transform.position);
                float arcHeight = combatStyle switch
                {
                    UnitCombatStyle.ArcherBow => Mathf.Clamp(dist * 0.20f, 0.22f, 0.62f),
                    UnitCombatStyle.MinionSpit => Mathf.Clamp(dist * 0.08f, 0.08f, 0.22f),
                    _ => 0.03f // Musketeer fires fast crisp flat tracer shot
                };

                proj.Launch(target, unit.Data.damage, unit.Data.projectileSpeed, tint, arcHeight);
            }

            if (combatStyle == UnitCombatStyle.MusketeerRifle)
            {
                VFXManager.Instance?.SpawnMuzzleFlash(muzzlePos, dirNorm);
            }
            else if (combatStyle == UnitCombatStyle.MinionSpit)
            {
                VFXManager.Instance?.SpawnHitSpark(muzzlePos, unit.Team == Team.Player ? new Color(0.45f, 0.88f, 1f) : new Color(1f, 0.42f, 0.34f));
            }
            AudioManager.Instance?.PlayUnitAttack(combatStyle);
        }

        private void ExecuteMeleeAttack(Health target, Vector3 dir)
        {
            target.TakeDamage(unit.Data.damage);
            Vector3 hitPos = Vector3.Lerp(transform.position, target.transform.position, 0.72f) + new Vector3(0f, 0.14f, 0f);
            Color dmgCol = unit.Team == Team.Player ? new Color(1f, 0.92f, 0.46f) : new Color(1f, 0.56f, 0.42f);
            FloatingText.Spawn(hitPos, $"-{Mathf.RoundToInt(unit.Data.damage)}", dmgCol, combatStyle == UnitCombatStyle.GolemSlam ? 30 : 24);

            if (combatStyle == UnitCombatStyle.GolemSlam)
            {
                VFXManager.Instance?.SpawnGolemSlam(hitPos, unit.Team);
                AudioManager.Instance?.PlayUnitAttack(UnitCombatStyle.GolemSlam);
                CameraShake.Instance?.Shake(0.11f, 0.055f);
            }
            else
            {
                VFXManager.Instance?.SpawnSlashArc(hitPos, dir, unit.Team);
                VFXManager.Instance?.SpawnHitSpark(hitPos, new Color(1f, 0.90f, 0.52f));
                AudioManager.Instance?.PlayUnitAttack(UnitCombatStyle.KnightSlash);
            }
        }

        private void RefreshTarget()
        {
            if (currentTarget != null && currentTarget.IsAlive)
            {
                float dist = Vector2.Distance(transform.position, currentTarget.transform.position) - currentTarget.HitRadius;
                if (dist <= unit.Data.attackRange + 0.24f)
                    return;

                if (currentTarget.Domain != EntityDomain.Building && dist <= unit.Data.detectionRange * 1.15f)
                {
                    Health closerTroop = FindNearestValidTarget();
                    if (closerTroop != null && closerTroop != currentTarget)
                    {
                        float closerDist = Vector2.Distance(transform.position, closerTroop.transform.position) - closerTroop.HitRadius;
                        if (closerDist + 0.35f < dist)
                            currentTarget = closerTroop;
                    }
                    return;
                }
            }

            currentTarget = FindNearestValidTarget();
        }

        private Health FindNearestValidTarget()
        {
            Health bestTroop = null;
            float bestTroopDist = float.MaxValue;
            Health bestBuilding = null;
            float bestBuildingDist = float.MaxValue;

            TargetMask mask = unit.Data.validTargets;
            float detectRange = unit.Data.detectionRange;

            for (int i = 0; i < Health.ActiveEntities.Count; i++)
            {
                Health candidate = Health.ActiveEntities[i];
                if (candidate == null || !candidate.IsAlive || candidate.Team == unit.Team)
                    continue;

                if (!candidate.MatchesMask(mask))
                    continue;

                float dist = Vector2.Distance(transform.position, candidate.transform.position) - candidate.HitRadius;

                if (candidate.Domain == EntityDomain.Building)
                {
                    if (dist <= detectRange * 1.35f && dist < bestBuildingDist)
                    {
                        bestBuildingDist = dist;
                        bestBuilding = candidate;
                    }
                }
                else
                {
                    if (dist <= detectRange && dist < bestTroopDist)
                    {
                        bestTroopDist = dist;
                        bestTroop = candidate;
                    }
                }
            }

            if (bestTroop != null)
            {
                if (bestBuilding != null && bestBuildingDist <= unit.Data.attackRange && bestBuildingDist + 0.35f < bestTroopDist)
                    return bestBuilding;
                return bestTroop;
            }

            return bestBuilding;
        }
    }
}
