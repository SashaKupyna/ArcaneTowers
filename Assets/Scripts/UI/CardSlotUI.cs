using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Displays one playable card slot in the 4-card hand UI.
    /// Supports click-to-select, drag-to-arena deployment, and a crisp Clash-style pop when elixir becomes ready.
    /// </summary>
    public class CardSlotUI : MonoBehaviour, IPointerDownHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image selectionBorder;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text tagText;
        [SerializeField] private GameObject lockedOverlay;

        private int slotIndex;
        private Action<int> onPressed;
        private CardData currentCard;
        private bool wasAffordable;
        private bool hasInitializedView;
        private bool isSelectedState;
        private Coroutine readyPopRoutine;
        private Coroutine drawRoutine;
        private CanvasGroup canvasGroup;

        public void Bind(int index, Action<int> callback)
        {
            slotIndex = index;
            onPressed = callback;

            if (button != null)
                button.onClick.RemoveAllListeners();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            if (button != null && !button.interactable)
                return;

            onPressed?.Invoke(slotIndex);
        }

        public void WireUI(
            Button btn, Image bg, Image icon, Image border,
            TMP_Text cost, TMP_Text title, TMP_Text tag, GameObject locked)
        {
            button = btn;
            backgroundImage = bg;
            iconImage = icon;
            selectionBorder = border;
            costText = cost;
            nameText = title;
            tagText = tag;
            lockedOverlay = locked;
        }

        public void UpdateView(CardData card, float currentEnergy, bool isSelected)
        {
            bool cardChanged = currentCard != card;
            currentCard = card;
            isSelectedState = isSelected;

            if (card == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            bool affordable = currentEnergy >= card.energyCost;

            if (iconImage != null)
            {
                iconImage.sprite = card.icon;
                iconImage.color = affordable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.85f);
            }

            if (costText != null)
            {
                costText.text = card.energyCost.ToString();
                costText.color = affordable ? Color.white : new Color(1f, 0.50f, 0.58f);
            }

            if (nameText != null)
                nameText.text = card.cardName;

            if (tagText != null)
                tagText.text = card.shortTag;

            if (backgroundImage != null)
                backgroundImage.color = isSelected
                    ? Color.Lerp(card.accentColor, Color.white, 0.35f)
                    : Color.white;

            if (selectionBorder != null)
                selectionBorder.enabled = isSelected;

            if (lockedOverlay != null)
            {
                lockedOverlay.SetActive(!affordable);
                if (!affordable)
                {
                    Image lockImg = lockedOverlay.GetComponent<Image>();
                    if (lockImg != null && lockImg.type == Image.Type.Filled)
                    {
                        float remainingRatio = 1f - Mathf.Clamp01(currentEnergy / Mathf.Max(1, card.energyCost));
                        lockImg.fillAmount = Mathf.Max(0.14f, remainingRatio);
                    }
                }
            }

            if (button != null)
                button.interactable = affordable;

            // A brand-new card was drawn from the queue: slide/scale it in like Clash Royale
            if (hasInitializedView && cardChanged && Application.isPlaying && isActiveAndEnabled)
            {
                if (drawRoutine != null)
                    StopCoroutine(drawRoutine);
                drawRoutine = StartCoroutine(AnimateCardDraw());
            }
            // Crisp Clash Royale pop-up feedback the exact moment a locked card becomes playable!
            else if (hasInitializedView && !cardChanged && !wasAffordable && affordable && Application.isPlaying && isActiveAndEnabled)
            {
                if (readyPopRoutine != null)
                    StopCoroutine(readyPopRoutine);
                readyPopRoutine = StartCoroutine(AnimateReadyPop());
            }
            else if (readyPopRoutine == null && drawRoutine == null)
            {
                transform.localScale = isSelected ? Vector3.one * 1.07f : Vector3.one;
            }

            wasAffordable = affordable;
            hasInitializedView = true;
        }

        private IEnumerator AnimateCardDraw()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            const float duration = 0.30f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float overshoot = Mathf.Sin(t * Mathf.PI) * 0.07f;
                float sc = Mathf.Lerp(0.58f, 1f, eased) + overshoot;
                transform.localScale = Vector3.one * sc;
                canvasGroup.alpha = Mathf.Clamp01(t * 2.4f);
                yield return null;
            }

            canvasGroup.alpha = 1f;
            transform.localScale = isSelectedState ? Vector3.one * 1.07f : Vector3.one;
            drawRoutine = null;
        }

        private IEnumerator AnimateReadyPop()
        {
            const float duration = 0.22f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float baseSc = isSelectedState ? 1.07f : 1.0f;
                float bump = Mathf.Sin(t * Mathf.PI) * 0.11f;
                transform.localScale = Vector3.one * (baseSc + bump);
                yield return null;
            }
            transform.localScale = isSelectedState ? Vector3.one * 1.07f : Vector3.one;
            readyPopRoutine = null;
        }
    }
}
