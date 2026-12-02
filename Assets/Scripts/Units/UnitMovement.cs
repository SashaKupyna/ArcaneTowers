using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Smooth velocity-damped steering, mass-weighted continuous depenetration (even while attacking),
    /// snag-free bridge funneling, and physical spell knockback for all ground and air units.
    /// </summary>
    public class UnitMovement : MonoBehaviour
    {
        private const float ArenaMaxX = 4.02f;
        private const float ArenaMaxY = 5.38f;
        private const float RiverHalfBand = 0.50f;
        private const float BridgeHalfWidth = 0.48f;

        private Unit unit;
        private Transform[] waypoints;
        private int waypointIndex;
        private UnitAnimator animator;

        private Vector2 desiredVelocity;
        private Vector2 currentVelocity;
        private Vector2 knockbackVelocity;
        private float laneSpreadOffset;
        private bool wantMoveThisFrame;

        public bool IsMoving { get; private set; }
        public float Mass { get; private set; } = 1f;
        public Vector2 CurrentVelocity => currentVelocity;

        public void Initialize(Unit owner, Transform[] laneWaypoints)
        {
            unit = owner;
            waypoints = laneWaypoints;
            animator = GetComponent<UnitAnimator>();
            waypointIndex = FindStartingWaypointIndex();
            currentVelocity = Vector2.zero;
            desiredVelocity = Vector2.zero;
            knockbackVelocity = Vector2.zero;
            Mass = ComputeMass(owner != null ? owner.Data : null);

            // Small deterministic per-unit lateral spread prevents identical bridge/lane overlap
            int hash = Mathf.Abs(GetInstanceID()) % 5;
            laneSpreadOffset = (hash - 2) * 0.075f;
        }

        private static float ComputeMass(UnitData data)
        {
            if (data == null)
                return 1f;
            if (data.validTargets == TargetMask.Buildings)
                return 5.0f; // Heavy Siege Golem: parts crowds smoothly and resists knockback
            if (data.domain == EntityDomain.AirUnit)
                return 0.72f; // Light nimble flying Minions
            if (!data.isRanged)
                return 1.85f; // Sturdy melee Knight
            return data.maxHp >= 250f ? 1.15f : 0.82f; // Musketeer vs light Archers
        }

        private int FindStartingWaypointIndex()
        {
            if (waypoints == null || waypoints.Length == 0)
                return 0;

            float dirSign = unit.Team == Team.Player ? 1f : -1f;
            float myY = transform.position.y;
            int minIndex = (unit.Data != null && unit.Data.domain == EntityDomain.AirUnit && waypoints.Length >= 3) ? 2 : 0;

            for (int i = minIndex; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null) continue;
                if ((waypoints[i].position.y - myY) * dirSign > 0.25f)
                    return i;
            }

            return waypoints.Length - 1;
        }

        public void ApplyKnockback(Vector2 impulse)
        {
            if (unit == null || unit.Data == null)
                return;

            float resistance = unit.Data.validTargets == TargetMask.Buildings
                ? 0.20f
                : (1f / Mathf.Sqrt(Mathf.Max(0.5f, Mass)));
            Vector2 scaled = impulse * resistance;
            knockbackVelocity += scaled;
            if (knockbackVelocity.magnitude > 6.5f)
                knockbackVelocity = knockbackVelocity.normalized * 6.5f;

            animator?.TriggerKnockbackTilt(scaled);
        }

        public void MoveTowardPoint(Vector3 destination)
        {
            if (unit == null || unit.Data == null)
                return;

            Vector2 pos = transform.position;
            Vector2 targetPos = destination;

            // Ground units funnel smoothly through their lane bridge instead of colliding with water rails
            if (unit.Data.domain == EntityDomain.GroundUnit)
            {
                float bridgeX = (unit.Lane == Lane.Left ? -2.35f : 2.35f) + laneSpreadOffset;
                bool crossesRiver = (pos.y < -0.35f && targetPos.y > 0.35f) ||
                                    (pos.y > 0.35f && targetPos.y < -0.35f);
                if (crossesRiver)
                {
                    if (Mathf.Abs(pos.x - bridgeX) > 0.34f && Mathf.Abs(pos.y) > 0.35f)
                    {
                        float approachY = pos.y < 0f ? -0.58f : 0.58f;
                        targetPos = new Vector2(bridgeX, approachY);
                    }
                    else if (Mathf.Abs(pos.y) <= 0.72f)
                    {
                        float exitY = targetPos.y > 0f ? 0.68f : -0.68f;
                        targetPos = new Vector2(bridgeX, exitY);
                    }
                }
            }

            Vector2 toTarget = targetPos - pos;
            if (toTarget.sqrMagnitude < 0.0025f)
            {
                StopMoving();
                return;
            }

            Vector2 steerDir = toTarget.normalized;
            Vector2 avoidance = ComputeSteeringAvoidance(pos, targetPos);
            Vector2 combined = steerDir + avoidance;
            if (combined.sqrMagnitude > 0.0001f)
                combined.Normalize();
            else
                combined = steerDir;

            desiredVelocity = combined * unit.Data.moveSpeed;
            wantMoveThisFrame = true;
            IsMoving = true;
        }

        public void AdvanceAlongLane()
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                StopMoving();
                return;
            }

            while (waypointIndex < waypoints.Length - 1 && waypoints[waypointIndex] != null)
            {
                float dist = Vector2.Distance(transform.position, waypoints[waypointIndex].position);
                if (dist <= 0.42f)
                    waypointIndex++;
                else
                    break;
            }

            Transform wp = waypoints[Mathf.Clamp(waypointIndex, 0, waypoints.Length - 1)];
            if (wp != null)
            {
                Vector3 goal = wp.position;
                if (waypointIndex < waypoints.Length - 1)
                    goal.x += laneSpreadOffset;
                MoveTowardPoint(goal);
            }
        }

        public void StopMoving()
        {
            desiredVelocity = Vector2.zero;
            wantMoveThisFrame = false;
            IsMoving = false;
        }

        private void Update()
        {
            if (unit == null || unit.Data == null || !unit.Health.IsAlive)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            if (!wantMoveThisFrame)
                desiredVelocity = Vector2.zero;

            // Smooth acceleration and crisp stopping without frame-to-frame direction snaps
            float accelRate = wantMoveThisFrame ? 11.5f : 18.5f;
            float lerpFactor = 1f - Mathf.Exp(-accelRate * dt);
            currentVelocity = Vector2.Lerp(currentVelocity, desiredVelocity, lerpFactor);
            if (!wantMoveThisFrame && currentVelocity.sqrMagnitude < 0.002f)
                currentVelocity = Vector2.zero;

            // Exponentially damped knockback velocity
            if (knockbackVelocity.sqrMagnitude > 0.0004f)
                knockbackVelocity *= Mathf.Exp(-8.5f * dt);
            else
                knockbackVelocity = Vector2.zero;

            Vector2 totalVel = currentVelocity + knockbackVelocity;
            if (totalVel.sqrMagnitude > 0.00001f)
            {
                Vector3 nextPos = transform.position + new Vector3(totalVel.x, totalVel.y, 0f) * dt;
                transform.position = ConstrainToArena(nextPos);
            }

            if (animator != null)
                animator.UpdateLocomotion(currentVelocity, unit.Data.moveSpeed, IsMoving);
        }

        private void LateUpdate()
        {
            if (unit == null || unit.Data == null || !unit.Health.IsAlive)
                return;

            // Continuous mass-weighted soft depenetration keeps units cleanly spaced even while attacking!
            ResolveSoftCollisions(Time.deltaTime);
        }

        private Vector2 ComputeSteeringAvoidance(Vector2 myPos, Vector2 destination)
        {
            Vector2 steer = Vector2.zero;
            float myRadius = unit.Data.collisionRadius;
            bool isGround = unit.Data.domain == EntityDomain.GroundUnit;

            for (int i = 0; i < Health.ActiveEntities.Count; i++)
            {
                Health other = Health.ActiveEntities[i];
                if (other == null || !other.IsAlive || other == unit.Health)
                    continue;

                if (other.Domain == EntityDomain.Building)
                {
                    if (!isGround)
                        continue;

                    // Do not steer away from the enemy building we are directly approaching to strike
                    bool headingToThisBuilding = other.Team != unit.Team &&
                                                 Vector2.Distance(destination, other.transform.position) < other.HitRadius + 0.45f;
                    if (headingToThisBuilding)
                        continue;

                    Vector2 diff = myPos - (Vector2)other.transform.position;
                    float avoidDist = myRadius + other.HitRadius + 0.32f;
                    float dist = diff.magnitude;
                    if (dist > 0.001f && dist < avoidDist)
                    {
                        Vector2 radial = diff / dist;
                        Vector2 tangent = new Vector2(-radial.y, radial.x);
                        if (Vector2.Dot(tangent, destination - myPos) < 0f)
                            tangent = -tangent;
                        float weight = (avoidDist - dist) / avoidDist;
                        steer += (radial * 0.9f + tangent * 1.15f) * weight;
                    }
                    continue;
                }

                if (other.Domain != unit.Data.domain)
                    continue;

                Vector2 uDiff = myPos - (Vector2)other.transform.position;
                float personalSpace = (myRadius + other.HitRadius) * 1.32f;
                float sqrMag = uDiff.sqrMagnitude;
                if (sqrMag > 0.0004f && sqrMag < personalSpace * personalSpace)
                {
                    float dist = Mathf.Sqrt(sqrMag);
                    float otherMass = 1f;
                    UnitMovement otherMove = other.GetComponent<UnitMovement>();
                    if (otherMove != null)
                        otherMass = otherMove.Mass;

                    float massFactor = Mathf.Clamp(otherMass / (Mass + otherMass), 0.14f, 0.86f);
                    steer += (uDiff / dist) * ((personalSpace - dist) / personalSpace) * (1.05f * massFactor);
                }
            }

            if (steer.magnitude > 1.35f)
                steer = steer.normalized * 1.35f;
            return steer;
        }

        private void ResolveSoftCollisions(float dt)
        {
            if (dt <= 0f)
                return;

            Vector2 pos = transform.position;
            Vector2 correction = Vector2.zero;
            float myRadius = unit.Data.collisionRadius;
            bool isGround = unit.Data.domain == EntityDomain.GroundUnit;

            for (int i = 0; i < Health.ActiveEntities.Count; i++)
            {
                Health other = Health.ActiveEntities[i];
                if (other == null || !other.IsAlive || other == unit.Health)
                    continue;

                if (other.Domain == EntityDomain.Building)
                {
                    if (!isGround)
                        continue;

                    Vector2 diff = pos - (Vector2)other.transform.position;
                    float minDist = myRadius + other.HitRadius * 0.92f;
                    float sqrMag = diff.sqrMagnitude;
                    if (sqrMag < minDist * minDist)
                    {
                        float dist = Mathf.Sqrt(Mathf.Max(0.0001f, sqrMag));
                        Vector2 dir = dist > 0.001f ? diff / dist : Vector2.up;
                        correction += dir * (minDist - dist) * 0.85f;
                    }
                    continue;
                }

                if (other.Domain != unit.Data.domain)
                    continue;

                Vector2 uDiff = pos - (Vector2)other.transform.position;
                float minUnitDist = (myRadius + other.HitRadius) * 0.96f;
                float uSqr = uDiff.sqrMagnitude;
                if (uSqr < minUnitDist * minUnitDist)
                {
                    Vector2 pushDir;
                    float overlap;
                    if (uSqr < 0.0004f)
                    {
                        float angle = (GetInstanceID() % 12) * (Mathf.PI * 2f / 12f);
                        pushDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        overlap = minUnitDist * 0.5f;
                    }
                    else
                    {
                        float dist = Mathf.Sqrt(uSqr);
                        pushDir = uDiff / dist;
                        overlap = minUnitDist - dist;
                    }

                    float otherMass = 1f;
                    UnitMovement otherMove = other.GetComponent<UnitMovement>();
                    if (otherMove != null)
                        otherMass = otherMove.Mass;

                    // Heavier units (Golem) stay rock-steady while lighter units yield smoothly around them
                    float yieldShare = Mathf.Clamp(otherMass / (Mass + otherMass), 0.12f, 0.88f);
                    correction += pushDir * (overlap * yieldShare);
                }
            }

            if (correction.sqrMagnitude > 0.000001f)
            {
                // Smooth damped push-out prevents frame-to-frame vibration in tight melee crowds
                float maxStep = Mathf.Min(correction.magnitude, 2.8f * dt);
                Vector3 nextPos = transform.position + (Vector3)(correction.normalized * maxStep);
                transform.position = ConstrainToArena(nextPos);
            }
        }

        private Vector3 ConstrainToArena(Vector3 pos)
        {
            if (unit != null && unit.Data != null && unit.Data.domain == EntityDomain.GroundUnit)
            {
                if (Mathf.Abs(pos.y) < RiverHalfBand)
                {
                    float leftBridgeDist = Mathf.Abs(pos.x - (-2.35f));
                    float rightBridgeDist = Mathf.Abs(pos.x - 2.35f);
                    float nearestBridgeX = leftBridgeDist <= rightBridgeDist ? -2.35f : 2.35f;

                    if (Mathf.Abs(pos.x - nearestBridgeX) <= BridgeHalfWidth + 0.32f)
                    {
                        pos.x = Mathf.Clamp(pos.x, nearestBridgeX - BridgeHalfWidth, nearestBridgeX + BridgeHalfWidth);
                    }
                    else
                    {
                        // Keep knocked-back ground units out of open water by pushing cleanly onto nearest riverbank
                        pos.y = pos.y >= 0f ? RiverHalfBand : -RiverHalfBand;
                    }
                }
            }

            pos.x = Mathf.Clamp(pos.x, -ArenaMaxX, ArenaMaxX);
            pos.y = Mathf.Clamp(pos.y, -ArenaMaxY, ArenaMaxY);
            pos.z = 0f;
            return pos;
        }
    }
}
