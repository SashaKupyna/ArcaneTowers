using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Plays genuine multi-frame 4-step walk/flight cycles and 4-frame attack cycles
    /// synchronized with velocity, windup/impact frames, grounded shadows, and dust/impact feedback.
    /// </summary>
    public class UnitAnimator : MonoBehaviour
    {
        private enum AnimPhase { Locomotion, Windup, StrikeRecovery }

        private UnitData data;
        private SpriteRenderer sr;
        private SpriteRenderer shadowSr;
        private Sprite[] walkSeq;
        private Sprite[] atkSeq;

        private bool isAir;
        private bool isGolem;
        private bool isMoving;
        private float normalizedSpeed;
        private Vector2 lastVelocity;

        private float walkFrameCursor;
        private int lastFootstepFrame = -1;
        private float idlePhase;
        private float walkBlend;

        private float spawnDropTimer;
        private float landBounceTimer;
        private bool hasLanded;

        private AnimPhase phase = AnimPhase.Locomotion;
        private UnitCombatStyle activeAttackStyle;
        private Vector3 attackDir = Vector3.up;
        private float phaseTimer;
        private float phaseDuration;

        private float hitFlinchTimer;
        private float knockbackTilt;
        private float flipCooldown;

        private Vector3 baseLocalPos;
        private Vector3 baseScale = Vector3.one;
        private Vector3 shadowBaseScale = Vector3.one;
        private Color shadowBaseColor = new Color(1f, 1f, 1f, 0.76f);

        private const float SpawnDropDuration = 0.24f;
        private const float LandBounceDuration = 0.14f;
        private const float AirHoverAltitude = 0.38f;

        public Sprite CurrentSprite => sr != null ? sr.sprite : (walkSeq != null && walkSeq.Length > 0 ? walkSeq[0] : null);

        public void Initialize(UnitData unitData, SpriteRenderer bodyRenderer, SpriteRenderer groundedShadowRenderer, Team team)
        {
            data = unitData;
            sr = bodyRenderer;
            shadowSr = groundedShadowRenderer;

            isAir = unitData != null && unitData.domain == EntityDomain.AirUnit;
            isGolem = unitData != null && unitData.validTargets == TargetMask.Buildings;

            spawnDropTimer = SpawnDropDuration;
            landBounceTimer = 0f;
            hasLanded = false;
            phase = AnimPhase.Locomotion;
            idlePhase = Random.Range(0f, Mathf.PI * 2f);
            walkFrameCursor = Random.Range(0f, 4f);
            lastFootstepFrame = -1;
            walkBlend = 0f;
            hitFlinchTimer = 0f;
            knockbackTilt = 0f;
            flipCooldown = 0f;

            ResolveSpriteCycles(unitData, team);

            if (sr != null)
            {
                baseLocalPos = sr.transform.localPosition;
                baseScale = Vector3.one * data.visualScale;
                sr.transform.localScale = baseScale * 1.14f;
                sr.transform.localPosition = baseLocalPos + new Vector3(0f, (isAir ? AirHoverAltitude : 0f) + 0.78f, 0f);
                sr.transform.localRotation = Quaternion.identity;
                if (walkSeq != null && walkSeq.Length > 0 && walkSeq[0] != null)
                    sr.sprite = walkSeq[0];
            }

            if (shadowSr != null)
            {
                shadowBaseScale = shadowSr.transform.localScale;
                shadowBaseColor = shadowSr.color;
                UpdateGroundedShadow((isAir ? AirHoverAltitude : 0f) + 0.78f);
            }
        }

        private void ResolveSpriteCycles(UnitData unitData, Team team)
        {
            bool isEnemy = team == Team.Enemy;

            Sprite[] chosenWalk = isEnemy && unitData.enemyWalkFrames != null && unitData.enemyWalkFrames.Length > 0
                ? unitData.enemyWalkFrames
                : unitData.walkFrames;

            if (chosenWalk == null || chosenWalk.Length == 0)
            {
                Sprite w0 = isEnemy && unitData.enemyWalkFrame0 != null ? unitData.enemyWalkFrame0 : unitData.walkFrame0;
                Sprite w1 = isEnemy && unitData.enemyWalkFrame1 != null ? unitData.enemyWalkFrame1 : unitData.walkFrame1;
                chosenWalk = w1 != null ? new[] { w0, w1 } : new[] { w0 };
            }

            Sprite[] chosenAtk = isEnemy && unitData.enemyAttackFrames != null && unitData.enemyAttackFrames.Length > 0
                ? unitData.enemyAttackFrames
                : unitData.attackFrames;

            if (chosenAtk == null || chosenAtk.Length == 0)
            {
                Sprite a = isEnemy && unitData.enemyAttackFrame != null ? unitData.enemyAttackFrame : unitData.attackFrame;
                Sprite fallback = chosenWalk.Length > 0 ? chosenWalk[0] : unitData.walkFrame0;
                chosenAtk = new[] { fallback, a != null ? a : fallback };
            }

            walkSeq = chosenWalk;
            atkSeq = chosenAtk;
        }

        public void UpdateLocomotion(Vector2 velocity, float maxSpeed, bool moving)
        {
            isMoving = moving;
            lastVelocity = velocity;
            normalizedSpeed = maxSpeed > 0.05f ? Mathf.Clamp01(velocity.magnitude / maxSpeed) : 0f;

            // Smooth facing hysteresis prevents left/right flipX jitter in vertical lanes
            if (phase == AnimPhase.Locomotion && sr != null && flipCooldown <= 0f && Mathf.Abs(velocity.x) > 0.30f)
            {
                bool wantLeft = velocity.x < 0f;
                if (sr.flipX != wantLeft)
                {
                    sr.flipX = wantLeft;
                    flipCooldown = 0.32f;
                }
            }
        }

        public void SetMoving(bool moving)
        {
            isMoving = moving;
        }

        public void SetFacing(float dirX, bool immediate = false)
        {
            if (sr == null)
                return;
            if (!immediate && (Mathf.Abs(dirX) < 0.30f || flipCooldown > 0f))
                return;
            if (Mathf.Abs(dirX) < 0.06f)
                return;

            sr.flipX = dirX < 0f;
            flipCooldown = immediate ? 0.20f : 0.32f;
        }

        public void StartAttackWindup(Vector3 directionToTarget, UnitCombatStyle style, float duration)
        {
            phase = AnimPhase.Windup;
            activeAttackStyle = style;
            attackDir = directionToTarget.sqrMagnitude > 0.0001f ? directionToTarget.normalized : Vector3.up;
            phaseDuration = Mathf.Max(0.06f, duration);
            phaseTimer = phaseDuration;
            SetFacing(attackDir.x, immediate: true);
        }

        public void TriggerAttackStrike(Vector3 directionToTarget, UnitCombatStyle style)
        {
            phase = AnimPhase.StrikeRecovery;
            activeAttackStyle = style;
            if (directionToTarget.sqrMagnitude > 0.0001f)
                attackDir = directionToTarget.normalized;
            phaseDuration = style == UnitCombatStyle.GolemSlam ? 0.36f : 0.28f;
            phaseTimer = phaseDuration;
            SetFacing(attackDir.x, immediate: true);
        }

        public void CancelAttack()
        {
            phase = AnimPhase.Locomotion;
            phaseTimer = 0f;
        }

        public void TriggerHitFlinch()
        {
            hitFlinchTimer = isGolem ? 0.05f : 0.09f;
        }

        public void TriggerKnockbackTilt(Vector2 impulse)
        {
            if (impulse.sqrMagnitude < 0.05f)
                return;
            knockbackTilt = Mathf.Clamp(-impulse.x * (isGolem ? 2.5f : 7.5f), -16f, 16f);
        }

        private Sprite GetAttackFrameByProgress(float normalized01)
        {
            if (atkSeq == null || atkSeq.Length == 0)
                return walkSeq != null && walkSeq.Length > 0 ? walkSeq[0] : null;
            int idx = Mathf.Clamp(Mathf.FloorToInt(normalized01 * atkSeq.Length), 0, atkSeq.Length - 1);
            return atkSeq[idx];
        }

        private void Update()
        {
            if (sr == null || data == null)
                return;

            float dt = Time.deltaTime;
            if (flipCooldown > 0f)
                flipCooldown -= dt;
            if (hitFlinchTimer > 0f)
                hitFlinchTimer = Mathf.Max(0f, hitFlinchTimer - dt);
            if (Mathf.Abs(knockbackTilt) > 0.05f)
                knockbackTilt = Mathf.Lerp(knockbackTilt, 0f, 1f - Mathf.Exp(-10f * dt));
            else
                knockbackTilt = 0f;

            // 1. Deploy drop-in onto grounded shadow
            if (spawnDropTimer > 0f)
            {
                spawnDropTimer = Mathf.Max(0f, spawnDropTimer - dt);
                float t = spawnDropTimer / SpawnDropDuration;
                float dropHeight = (isAir ? AirHoverAltitude : 0f) + 0.78f * t * t;
                float scalePop = Mathf.Lerp(1f, 1.14f, t);
                sr.transform.localPosition = baseLocalPos + new Vector3(0f, dropHeight, 0f);
                sr.transform.localScale = baseScale * scalePop;
                sr.transform.localRotation = Quaternion.identity;
                UpdateGroundedShadow(dropHeight);

                if (spawnDropTimer <= 0f && !hasLanded)
                {
                    hasLanded = true;
                    landBounceTimer = LandBounceDuration;
                    if (!isAir)
                        VFXManager.Instance?.SpawnDustPuff(transform.position + new Vector3(0f, -0.22f, 0f), isGolem ? 0.45f : 0.26f);
                }
                return;
            }

            Vector3 localOffset = Vector3.zero;
            float visualHeight = isAir ? AirHoverAltitude : 0f;
            Vector3 scaleMult = Vector3.one;
            float rotZ = 0f;

            // 2. True 4-frame Attack Cycle (0: Brace -> 1: Windup -> 2: Impact Strike -> 3: Follow-Through)
            if (phase == AnimPhase.Windup)
            {
                phaseTimer = Mathf.Max(0f, phaseTimer - dt);
                float p = 1f - Mathf.Clamp01(phaseTimer / Mathf.Max(0.01f, phaseDuration));
                float ease = p * p;

                // Windup plays first half of attack sequence: [0] Ready -> [1] High Windup / Full Draw
                Sprite windupSprite = atkSeq != null && atkSeq.Length >= 4
                    ? (p < 0.35f ? atkSeq[0] : atkSeq[1])
                    : GetAttackFrameByProgress(p * 0.45f);
                if (windupSprite != null)
                    sr.sprite = windupSprite;

                switch (activeAttackStyle)
                {
                    case UnitCombatStyle.GolemSlam:
                        visualHeight += 0.11f * ease;
                        localOffset -= attackDir * (0.04f * ease);
                        scaleMult = new Vector3(1f - 0.04f * ease, 1f + 0.06f * ease, 1f);
                        break;
                    case UnitCombatStyle.KnightSlash:
                        localOffset -= attackDir * (0.05f * ease);
                        break;
                    case UnitCombatStyle.ArcherBow:
                        localOffset -= attackDir * (0.04f * ease);
                        break;
                    case UnitCombatStyle.MusketeerRifle:
                        localOffset -= attackDir * (0.03f * ease);
                        break;
                    case UnitCombatStyle.MinionSpit:
                        visualHeight += 0.07f * ease;
                        localOffset -= attackDir * (0.05f * ease);
                        break;
                }
            }
            else if (phase == AnimPhase.StrikeRecovery)
            {
                phaseTimer = Mathf.Max(0f, phaseTimer - dt);
                float p = 1f - Mathf.Clamp01(phaseTimer / Mathf.Max(0.01f, phaseDuration));
                float punch = Mathf.Sin(Mathf.Clamp01(p * 1.45f) * Mathf.PI) * (1f - p * 0.4f);
                float decay = Mathf.Pow(1f - p, 1.8f);

                // Strike & Recovery plays second half of attack sequence: [2] Full Impact -> [3] Follow-Through
                Sprite strikeSprite = atkSeq != null && atkSeq.Length >= 4
                    ? (p < 0.58f ? atkSeq[2] : atkSeq[3])
                    : GetAttackFrameByProgress(0.55f + p * 0.45f);
                if (strikeSprite != null)
                    sr.sprite = strikeSprite;

                switch (activeAttackStyle)
                {
                    case UnitCombatStyle.GolemSlam:
                        localOffset += attackDir * (0.11f * decay);
                        visualHeight -= 0.03f * decay;
                        scaleMult = new Vector3(1f + 0.12f * decay, 1f - 0.11f * decay, 1f);
                        break;
                    case UnitCombatStyle.KnightSlash:
                        localOffset += attackDir * (0.16f * punch);
                        scaleMult = new Vector3(1f + 0.05f * punch, 1f - 0.03f * punch, 1f);
                        break;
                    case UnitCombatStyle.MusketeerRifle:
                        localOffset -= attackDir * (0.12f * decay);
                        scaleMult = new Vector3(1f + 0.05f * decay, 1f - 0.04f * decay, 1f);
                        break;
                    case UnitCombatStyle.ArcherBow:
                        localOffset -= attackDir * (0.06f * decay);
                        break;
                    case UnitCombatStyle.MinionSpit:
                        localOffset += attackDir * (0.13f * punch);
                        visualHeight += 0.03f * Mathf.Sin(Time.time * 9f + idlePhase);
                        break;
                }

                if (phaseTimer <= 0f)
                    phase = AnimPhase.Locomotion;
            }
            else
            {
                // 3. True 4-Frame Walk / Wing-Flap Cycle synced smoothly to real movement speed!
                float targetBlend = (isMoving && normalizedSpeed > 0.08f) ? 1f : 0f;
                walkBlend = Mathf.MoveTowards(walkBlend, targetBlend, dt * 8.5f);

                int frameCount = walkSeq != null && walkSeq.Length > 0 ? walkSeq.Length : 1;

                if (isAir)
                {
                    // Flying Minions continuously beat their wings through all 4 flight frames
                    float fps = Mathf.Lerp(6.2f, 9.6f, walkBlend);
                    walkFrameCursor = (walkFrameCursor + dt * fps) % frameCount;
                    int frameIdx = Mathf.FloorToInt(walkFrameCursor) % frameCount;
                    if (walkSeq != null && walkSeq[frameIdx] != null)
                        sr.sprite = walkSeq[frameIdx];

                    // Subtle lift peak synced to wing downstroke
                    float flapAngle = (walkFrameCursor / frameCount) * Mathf.PI * 2f;
                    visualHeight += Mathf.Sin(flapAngle - 0.8f) * 0.065f;
                    rotZ = Mathf.Clamp(-lastVelocity.x * 4.5f, -8.5f, 8.5f);
                }
                else
                {
                    // Velocity-driven real leg stride cycle (frames advance directly with travel speed!)
                    float baseFps = isGolem ? 3.4f : (data.isRanged ? 5.8f : 5.4f);
                    if (walkBlend > 0.12f)
                    {
                        float fps = baseFps * Mathf.Lerp(0.45f, 1.15f, normalizedSpeed);
                        walkFrameCursor = (walkFrameCursor + dt * fps) % frameCount;
                        int frameIdx = Mathf.FloorToInt(walkFrameCursor) % frameCount;
                        if (walkSeq != null && walkSeq[frameIdx] != null)
                            sr.sprite = walkSeq[frameIdx];

                        // Footplant dust puffs on stride contact frames (0 and 2 of 4-frame cycle)
                        if (frameIdx != lastFootstepFrame)
                        {
                            lastFootstepFrame = frameIdx;
                            if (frameIdx == 0 || (frameCount >= 4 && frameIdx == 2))
                            {
                                if (isGolem)
                                    VFXManager.Instance?.SpawnDustPuff(transform.position + new Vector3(0f, -0.24f, 0f), 0.34f);
                                else if (!data.isRanged && frameIdx == 0)
                                    VFXManager.Instance?.SpawnDustPuff(transform.position + new Vector3(0f, -0.22f, 0f), 0.15f);
                            }
                        }

                        // Subtle natural vertical weight lift on passing frames (1 and 3) — no fake wobbling!
                        float strideRad = (walkFrameCursor / frameCount) * Mathf.PI * 4f;
                        float stepLift = Mathf.Max(0f, -Mathf.Cos(strideRad)) * (isGolem ? 0.028f : 0.024f) * walkBlend;
                        visualHeight += stepLift;
                        if (isGolem)
                        {
                            float stompSquash = Mathf.Max(0f, Mathf.Cos(strideRad)) * 0.045f * walkBlend;
                            scaleMult = new Vector3(1f + stompSquash, 1f - stompSquash, 1f);
                        }
                    }
                    else
                    {
                        // Standing ready stance (passing/upright pose) with subtle breathing
                        int idleIdx = frameCount >= 4 ? 1 : 0;
                        if (walkSeq != null && walkSeq[idleIdx] != null)
                            sr.sprite = walkSeq[idleIdx];

                        float breathe = Mathf.Sin(Time.time * 2.8f + idlePhase);
                        scaleMult = new Vector3(1f - breathe * 0.01f, 1f + breathe * 0.014f, 1f);
                    }
                }
            }

            // 4. Post-landing elastic squash
            if (landBounceTimer > 0f)
            {
                landBounceTimer = Mathf.Max(0f, landBounceTimer - dt);
                float lt = landBounceTimer / LandBounceDuration;
                float bounce = Mathf.Sin(lt * Mathf.PI);
                scaleMult.x *= 1f + (isGolem ? 0.14f : 0.10f) * bounce;
                scaleMult.y *= 1f - (isGolem ? 0.12f : 0.09f) * bounce;
            }

            // 5. Tactile hit flinch micro-punch
            if (hitFlinchTimer > 0f)
            {
                float ft = hitFlinchTimer / (isGolem ? 0.05f : 0.09f);
                float amp = isGolem ? 0.03f : 0.075f;
                scaleMult.x *= 1f + amp * ft;
                scaleMult.y *= 1f - amp * 0.8f * ft;
                localOffset.x += Mathf.Sin(Time.time * 72f) * (isGolem ? 0.012f : 0.026f) * ft;
            }

            sr.transform.localPosition = baseLocalPos + localOffset + new Vector3(0f, visualHeight, 0f);
            sr.transform.localScale = Vector3.Scale(baseScale, scaleMult);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ + knockbackTilt);

            UpdateGroundedShadow(visualHeight);
        }

        private void UpdateGroundedShadow(float heightAboveGround)
        {
            if (shadowSr == null)
                return;

            float h = Mathf.Max(0f, heightAboveGround);
            float shrink = 1f / (1f + h * 0.62f);
            shadowSr.transform.localScale = new Vector3(
                shadowBaseScale.x * shrink,
                shadowBaseScale.y * shrink,
                1f);

            Color c = shadowBaseColor;
            c.a = shadowBaseColor.a / (1f + h * 0.50f);
            shadowSr.color = c;
        }
    }
}
