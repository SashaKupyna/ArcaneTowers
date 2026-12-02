using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Stores unit combat stats, movement parameters, and multi-frame walk/attack sprite cycles.
    /// </summary>
    [CreateAssetMenu(fileName = "NewUnitData", menuName = "Arcane Towers/Unit Data")]
    public class UnitData : ScriptableObject
    {
        [Header("Identity")]
        public string unitName = "Warrior";
        public EntityDomain domain = EntityDomain.GroundUnit;
        public TargetMask validTargets = TargetMask.AllGround;

        [Header("Stats")]
        public float maxHp = 400f;
        public float damage = 55f;
        public float moveSpeed = 1.6f;
        public float attackRange = 0.9f;
        public float detectionRange = 3.6f;
        public float attackCooldown = 1.0f;
        public float collisionRadius = 0.35f;

        [Header("Combat Visuals")]
        public bool isRanged = false;
        public float projectileSpeed = 7.5f;
        public GameObject projectilePrefab;

        [Header("Fallback Single Sprites (Player / Default)")]
        public Sprite walkFrame0;
        public Sprite walkFrame1;
        public Sprite attackFrame;

        [Header("Fallback Single Sprites (Enemy Team Variant)")]
        public Sprite enemyWalkFrame0;
        public Sprite enemyWalkFrame1;
        public Sprite enemyAttackFrame;

        [Header("Multi-Frame Animation Cycles (4 Walk + 4 Attack)")]
        public Sprite[] walkFrames;
        public Sprite[] attackFrames;
        public Sprite[] enemyWalkFrames;
        public Sprite[] enemyAttackFrames;

        public float visualScale = 0.72f;
    }
}
