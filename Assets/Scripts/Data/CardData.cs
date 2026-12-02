using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Defines a playable card in the 6-card deck (either a troop spawn or a spell).
    /// </summary>
    [CreateAssetMenu(fileName = "NewCardData", menuName = "Arcane Towers/Card Data")]
    public class CardData : ScriptableObject
    {
        [Header("Card Info")]
        public string cardName = "Warrior";
        public string shortTag = "MELEE";
        public CardKind cardKind = CardKind.Unit;
        [Range(1, 10)]
        public int energyCost = 3;
        public Sprite icon;
        public Color accentColor = new Color(0.25f, 0.58f, 0.95f);

        [Header("Unit Card Settings")]
        public GameObject unitPrefab;
        public UnitData unitData;
        [Range(1, 5)]
        public int spawnCount = 1;

        [Header("Spell Card Settings")]
        public float spellRadius = 2.2f;
        public float spellPower = 220f; // Fireball damage or Heal per second
        public float spellDuration = 0f; // 0 for instant (Fireball), > 0 for zone (Heal)
        [Range(0f, 1f)]
        public float buildingDamageMultiplier = 0.5f;
    }
}
