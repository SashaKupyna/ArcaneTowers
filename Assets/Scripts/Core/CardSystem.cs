using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Manages a 8-card cycling deck: 4 active cards in hand and 4 waiting in queue.
    /// </summary>
    public class CardSystem : MonoBehaviour
    {
        public const int HandSize = 4;

        [SerializeField] private List<CardData> startingDeck = new List<CardData>();

        private readonly CardData[] hand = new CardData[HandSize];
        private readonly Queue<CardData> queue = new Queue<CardData>();

        public event Action OnDeckChanged;

        public IReadOnlyList<CardData> Hand => hand;
        public CardData NextCard => queue.Count > 0 ? queue.Peek() : null;

        public void Initialize(List<CardData> deckOverride = null)
        {
            List<CardData> source = deckOverride != null && deckOverride.Count > 0 ? deckOverride : startingDeck;
            queue.Clear();

            var shuffled = new List<CardData>(source);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }

            for (int i = 0; i < shuffled.Count; i++)
            {
                if (i < HandSize)
                    hand[i] = shuffled[i];
                else
                    queue.Enqueue(shuffled[i]);
            }

            OnDeckChanged?.Invoke();
        }

        public CardData GetHandCard(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= HandSize)
                return null;
            return hand[slotIndex];
        }

        /// <summary>
        /// Moves the played card to the back of the queue and draws the next queued card into its slot.
        /// </summary>
        public CardData PlayCardFromSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= HandSize || hand[slotIndex] == null)
                return null;

            CardData played = hand[slotIndex];
            if (queue.Count > 0)
            {
                hand[slotIndex] = queue.Dequeue();
                queue.Enqueue(played);
            }

            OnDeckChanged?.Invoke();
            return played;
        }

        public void SetStartingDeck(List<CardData> deck)
        {
            startingDeck = new List<CardData>(deck);
        }
    }
}
