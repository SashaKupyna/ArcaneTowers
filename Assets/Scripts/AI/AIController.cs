using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Utility-scoring AI opponent sharing the exact same EnergySystem and CardSystem rules.
    /// Evaluates defense threats, weaker player towers, energy saving, and spell clusters.
    /// </summary>
    public class AIController : MonoBehaviour
    {
        [Header("AI Tuning")]
        [SerializeField] private float minThinkInterval = 0.85f;
        [SerializeField] private float maxThinkInterval = 1.45f;
        [SerializeField] private float threatDefenseRange = 4.6f;

        private GameManager gameManager;
        private EnergySystem energySystem;
        private CardSystem cardSystem;
        private AIDifficulty difficulty = AIDifficulty.Normal;
        private float thinkTimer = 1.6f;

        private struct CandidateAction
        {
            public bool isWait;
            public int slotIndex;
            public Vector3 position;
            public float score;
        }

        public void Initialize(GameManager gm, EnergySystem energy, CardSystem deck)
        {
            gameManager = gm;
            energySystem = energy;
            cardSystem = deck;
            thinkTimer = 1.8f;
        }

        public void SetDifficulty(AIDifficulty level)
        {
            difficulty = level;
            switch (difficulty)
            {
                case AIDifficulty.Easy:
                    minThinkInterval = 1.45f;
                    maxThinkInterval = 2.25f;
                    break;
                case AIDifficulty.Hard:
                    minThinkInterval = 0.52f;
                    maxThinkInterval = 0.92f;
                    break;
                default:
                    minThinkInterval = 0.85f;
                    maxThinkInterval = 1.45f;
                    break;
            }
        }

        private void Update()
        {
            if (gameManager == null || !gameManager.HasMatchStarted || gameManager.IsMatchEnded || energySystem == null || cardSystem == null)
                return;

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f)
                return;

            float rateMult = gameManager.EnergyMultiplier switch
            {
                >= 3 => 0.44f,
                2 => 0.65f,
                _ => 1.0f
            };
            thinkTimer = Random.Range(minThinkInterval * rateMult, maxThinkInterval * rateMult);
            DecideAndAct();
        }

        private void DecideAndAct()
        {
            var actions = new List<CandidateAction>();

            // Option 0: Wait & save energy for stronger plays (spend much faster during 2x / 3x!)
            float saveScore = gameManager.EnergyMultiplier >= 3
                ? (energySystem.CurrentEnergy < 3.5f ? 8f : -28f)
                : (gameManager.EnergyMultiplier == 2
                    ? (energySystem.CurrentEnergy < 4.5f ? 14f : -16f)
                    : (energySystem.CurrentEnergy < 5.5f ? 32f : (energySystem.CurrentEnergy < 8.5f ? 14f : -10f)));
            actions.Add(new CandidateAction { isWait = true, score = saveScore });

            // Measure threats on left & right halves of AI territory
            int leftThreats = CountPlayerUnitsInZone(Lane.Left, out Vector3 leftThreatPos, out bool leftHasAir);
            int rightThreats = CountPlayerUnitsInZone(Lane.Right, out Vector3 rightThreatPos, out bool rightHasAir);

            Lane preferredAttackLane = ChooseWeakerPlayerLane();

            for (int i = 0; i < CardSystem.HandSize; i++)
            {
                CardData card = cardSystem.GetHandCard(i);
                if (card == null || !energySystem.CanAfford(card.energyCost))
                    continue;

                if (card.cardKind == CardKind.Fireball || card.cardKind == CardKind.Arrows)
                {
                    if (FindBestCluster(Team.Player, card.spellRadius, out Vector3 clusterPos, out int count) && count >= 2)
                    {
                        float perUnit = card.cardKind == CardKind.Arrows ? 19f : 23f;
                        float score = 44f + count * perUnit;
                        actions.Add(new CandidateAction { slotIndex = i, position = clusterPos, score = score });
                    }
                    else if (card.cardKind == CardKind.Fireball && difficulty != AIDifficulty.Easy && FindFinishableTower(card, out Vector3 finishPos))
                    {
                        actions.Add(new CandidateAction { slotIndex = i, position = finishPos, score = difficulty == AIDifficulty.Hard ? 110f : 95f });
                    }
                }
                else if (card.cardKind == CardKind.Heal)
                {
                    if (FindBestInjuredCluster(Team.Enemy, card.spellRadius, out Vector3 healPos, out float missingHpSum) && missingHpSum >= 120f)
                    {
                        float score = 35f + Mathf.Min(50f, missingHpSum * 0.09f);
                        actions.Add(new CandidateAction { slotIndex = i, position = healPos, score = score });
                    }
                }
                else if (card.cardKind == CardKind.Unit && card.unitData != null)
                {
                    // Evaluate Left and Right lane options
                    EvaluateUnitOnLane(actions, i, card, Lane.Left, leftThreats, leftThreatPos, leftHasAir, preferredAttackLane);
                    EvaluateUnitOnLane(actions, i, card, Lane.Right, rightThreats, rightThreatPos, rightHasAir, preferredAttackLane);
                }
            }

            CandidateAction best = actions[0];
            for (int i = 1; i < actions.Count; i++)
            {
                if (actions[i].score > best.score)
                    best = actions[i];
            }

            if (!best.isWait)
                gameManager.TryPlayCardForAI(best.slotIndex, best.position);
        }

        private void EvaluateUnitOnLane(
            List<CandidateAction> actions,
            int slotIndex,
            CardData card,
            Lane lane,
            int laneThreats,
            Vector3 threatPos,
            bool laneHasAir,
            Lane preferredAttackLane)
        {
            float laneX = lane == Lane.Left ? -2.35f : 2.35f;
            float score = 20f;
            Vector3 spawnPos;

            bool canCounterAir = (card.unitData.validTargets & TargetMask.AirUnits) != 0;
            bool buildingsOnly = card.unitData.validTargets == TargetMask.Buildings;

            if (laneThreats > 0 && !buildingsOnly)
            {
                // Defense priority scales with difficulty!
                float defenseBonus = difficulty == AIDifficulty.Hard ? 14f : (difficulty == AIDifficulty.Easy ? -10f : 0f);
                score += 36f + defenseBonus + laneThreats * 14f;
                if (laneHasAir && canCounterAir)
                    score += 22f;
                else if (laneHasAir && !canCounterAir)
                    score -= 12f;

                float defendY = Mathf.Clamp(threatPos.y + 1.15f, 0.85f, 4.4f);
                float spawnX = laneX + Random.Range(-0.45f, 0.45f);

                // Hard AI "kites" melee defenders toward the arena center so the enemy gets pulled into the range of BOTH towers
                bool isMeleeGround = !card.unitData.isRanged && card.unitData.domain == EntityDomain.GroundUnit;
                if (difficulty == AIDifficulty.Hard && isMeleeGround)
                {
                    spawnX = Mathf.Lerp(laneX, 0f, 0.55f) + Random.Range(-0.2f, 0.2f);
                    defendY = Mathf.Clamp(threatPos.y + 1.45f, 1.1f, 4.4f);
                }

                spawnPos = new Vector3(spawnX, defendY, 0f);
            }
            else
            {
                // Offensive push along weaker player tower or captured pocket!
                if (lane == preferredAttackLane)
                    score += 18f;

                if (buildingsOnly && energySystem.CurrentEnergy >= 5.5f)
                    score += 20f;

                bool pocketOpen = gameManager.IsLanePocketUnlocked(Team.Enemy, lane);
                if (pocketOpen)
                {
                    score += gameManager.IsOvertime ? 26f : 18f;
                    float pocketY = buildingsOnly ? Random.Range(-2.55f, -1.65f) : Random.Range(-2.25f, -1.05f);
                    float pocketX = lane == Lane.Left ? Random.Range(-3.15f, -1.05f) : Random.Range(1.05f, 3.15f);
                    spawnPos = new Vector3(pocketX, pocketY, 0f);
                }
                else
                {
                    float attackY = buildingsOnly ? 3.85f : Random.Range(1.1f, 2.7f);
                    spawnPos = new Vector3(laneX + Random.Range(-0.35f, 0.35f), attackY, 0f);
                }
            }

            if (gameManager.IsOvertime)
                score += 8f;

            if (!gameManager.IsValidUnitSpawnPosition(Team.Enemy, spawnPos))
                return;

            // Difficulty-scaled score jitter so Easy feels forgiving and Hard plays sharp counters
            float jitter = difficulty == AIDifficulty.Easy ? 11f : (difficulty == AIDifficulty.Hard ? 1.8f : 4f);
            score += Random.Range(-jitter, jitter);
            actions.Add(new CandidateAction { slotIndex = slotIndex, position = spawnPos, score = score });
        }

        private Lane ChooseWeakerPlayerLane()
        {
            Tower left = gameManager.PlayerLeftTower;
            Tower right = gameManager.PlayerRightTower;

            float leftHp = (left != null && left.Health != null && left.Health.IsAlive) ? left.Health.CurrentHp : 0f;
            float rightHp = (right != null && right.Health != null && right.Health.IsAlive) ? right.Health.CurrentHp : 0f;

            if (Mathf.Approximately(leftHp, rightHp))
            {
                int leftAllies = CountFriendlyUnitsInLane(Lane.Left);
                int rightAllies = CountFriendlyUnitsInLane(Lane.Right);
                if (leftAllies != rightAllies)
                    return leftAllies > rightAllies ? Lane.Left : Lane.Right;
                return Random.value > 0.5f ? Lane.Left : Lane.Right;
            }

            return leftHp < rightHp ? Lane.Left : Lane.Right;
        }

        private int CountFriendlyUnitsInLane(Lane lane)
        {
            int count = 0;
            for (int i = 0; i < Health.ActiveEntities.Count; i++)
            {
                Health h = Health.ActiveEntities[i];
                if (h == null || !h.IsAlive || h.Team != Team.Enemy || h.Domain == EntityDomain.Building)
                    continue;
                bool inLane = lane == Lane.Left ? h.transform.position.x < 0f : h.transform.position.x >= 0f;
                if (inLane) count++;
            }
            return count;
        }

        private bool FindFinishableTower(CardData fireball, out Vector3 towerPos)
        {
            float lethal = fireball.spellPower * fireball.buildingDamageMultiplier;
            foreach (Tower t in gameManager.GetTeamStructures(Team.Player))
            {
                if (t != null && t.Health != null && t.Health.IsAlive && t.Health.CurrentHp <= lethal)
                {
                    towerPos = t.transform.position;
                    return true;
                }
            }
            towerPos = Vector3.zero;
            return false;
        }

        private int CountPlayerUnitsInZone(Lane lane, out Vector3 averagePos, out bool hasAir)
        {
            int count = 0;
            Vector3 sum = Vector3.zero;
            hasAir = false;

            for (int i = 0; i < Health.ActiveEntities.Count; i++)
            {
                Health h = Health.ActiveEntities[i];
                if (h == null || !h.IsAlive || h.Team != Team.Player || h.Domain == EntityDomain.Building)
                    continue;

                bool matchesLane = lane == Lane.Left ? h.transform.position.x < 0f : h.transform.position.x >= 0f;
                if (!matchesLane)
                    continue;

                if (h.transform.position.y > -0.6f && h.transform.position.y < threatDefenseRange)
                {
                    count++;
                    sum += h.transform.position;
                    if (h.Domain == EntityDomain.AirUnit)
                        hasAir = true;
                }
            }

            averagePos = count > 0 ? sum / count : Vector3.zero;
            return count;
        }

        private bool FindBestCluster(Team targetTeam, float radius, out Vector3 bestCenter, out int bestCount)
        {
            bestCenter = Vector3.zero;
            bestCount = 0;

            for (int i = 0; i < Health.ActiveEntities.Count; i++)
            {
                Health anchor = Health.ActiveEntities[i];
                if (anchor == null || !anchor.IsAlive || anchor.Team != targetTeam || anchor.Domain == EntityDomain.Building)
                    continue;

                int count = 0;
                Vector3 center = anchor.transform.position;
                for (int j = 0; j < Health.ActiveEntities.Count; j++)
                {
                    Health other = Health.ActiveEntities[j];
                    if (other == null || !other.IsAlive || other.Team != targetTeam || other.Domain == EntityDomain.Building)
                        continue;

                    if (Vector2.Distance(center, other.transform.position) <= radius)
                        count++;
                }

                if (count > bestCount)
                {
                    bestCount = count;
                    bestCenter = center;
                }
            }

            return bestCount > 0;
        }

        private bool FindBestInjuredCluster(Team friendlyTeam, float radius, out Vector3 bestCenter, out float bestMissingHp)
        {
            bestCenter = Vector3.zero;
            bestMissingHp = 0f;

            for (int i = 0; i < Health.ActiveEntities.Count; i++)
            {
                Health anchor = Health.ActiveEntities[i];
                if (anchor == null || !anchor.IsAlive || anchor.Team != friendlyTeam || anchor.Domain == EntityDomain.Building)
                    continue;

                float missing = 0f;
                Vector3 center = anchor.transform.position;
                for (int j = 0; j < Health.ActiveEntities.Count; j++)
                {
                    Health other = Health.ActiveEntities[j];
                    if (other == null || !other.IsAlive || other.Team != friendlyTeam || other.Domain == EntityDomain.Building)
                        continue;

                    if (Vector2.Distance(center, other.transform.position) <= radius)
                        missing += (other.MaxHp - other.CurrentHp);
                }

                if (missing > bestMissingHp)
                {
                    bestMissingHp = missing;
                    bestCenter = center;
                }
            }

            return bestMissingHp > 0f;
        }
    }
}
