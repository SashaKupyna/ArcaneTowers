using System.Collections;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Handles smooth camera shake on explosions/impacts and a Clash Royale-style
    /// brief slow-motion dramatic zoom punch when a King Fortress collapses.
    /// </summary>
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake Instance { get; private set; }

        private Camera cam;
        private Vector3 originalPos;
        private float originalOrthoSize = 7.8f;
        private float shakeTimer;
        private float shakeMagnitude;
        private Vector3 zoomOffset;

        private void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            originalPos = transform.localPosition;
            if (cam != null)
                originalOrthoSize = cam.orthographicSize;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        public void Shake(float duration, float magnitude)
        {
            shakeTimer = Mathf.Max(shakeTimer, duration);
            shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
        }

        public void PlayDramaticFinish(Vector3 focusWorldPos)
        {
            StartCoroutine(DramaticFinishRoutine(focusWorldPos));
        }

        private IEnumerator DramaticFinishRoutine(Vector3 focusWorldPos)
        {
            Time.timeScale = 0.35f;
            Vector3 targetOffset = new Vector3(
                Mathf.Clamp((focusWorldPos.x - originalPos.x) * 0.22f, -0.6f, 0.6f),
                Mathf.Clamp((focusWorldPos.y - originalPos.y) * 0.22f, -1.0f, 1.0f),
                0f);

            const float zoomInDur = 0.28f;
            const float holdDur = 0.36f;
            const float zoomOutDur = 0.34f;

            float elapsed = 0f;
            while (elapsed < zoomInDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / zoomInDur));
                zoomOffset = Vector3.Lerp(Vector3.zero, targetOffset, t);
                if (cam != null)
                    cam.orthographicSize = Mathf.Lerp(originalOrthoSize, originalOrthoSize * 0.90f, t);
                yield return null;
            }

            yield return new WaitForSecondsRealtime(holdDur);
            Time.timeScale = 1f;

            elapsed = 0f;
            while (elapsed < zoomOutDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / zoomOutDur));
                zoomOffset = Vector3.Lerp(targetOffset, Vector3.zero, t);
                if (cam != null)
                    cam.orthographicSize = Mathf.Lerp(originalOrthoSize * 0.90f, originalOrthoSize, t);
                yield return null;
            }

            zoomOffset = Vector3.zero;
            if (cam != null)
                cam.orthographicSize = originalOrthoSize;
        }

        private void LateUpdate()
        {
            Vector3 shakeOffset = Vector3.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.unscaledDeltaTime;
                Vector2 offset = Random.insideUnitCircle * shakeMagnitude;
                shakeOffset = new Vector3(offset.x, offset.y, 0f);
            }

            transform.localPosition = originalPos + zoomOffset + shakeOffset;
        }
    }
}
