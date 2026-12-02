using TMPro;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Crisp world-space SDF floating text popup for spell damage, healing, and fortress activation.
    /// </summary>
    public class FloatingText : MonoBehaviour
    {
        private TextMeshPro tmp;
        private float lifetime = 0.82f;
        private float elapsed;
        private Color baseColor;

        private static TMP_FontAsset cachedFont;
        private static Material cachedWorldMat;

        public static void Spawn(Vector3 worldPos, string text, Color color, int fontSize = 36)
        {
            GameObject go = new GameObject("FloatingText");
            go.transform.position = worldPos + new Vector3(Random.Range(-0.14f, 0.14f), 0.42f, 0f);

            if (cachedFont == null)
                cachedFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (cachedWorldMat == null)
            {
                cachedWorldMat = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - ArcaneWorld");
                if (cachedWorldMat == null)
                    cachedWorldMat = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
            }

            FloatingText ft = go.AddComponent<FloatingText>();
            ft.tmp = go.AddComponent<TextMeshPro>();
            if (cachedFont != null)
                ft.tmp.font = cachedFont;
            if (cachedWorldMat != null)
                ft.tmp.fontSharedMaterial = cachedWorldMat;

            ft.tmp.fontSize = Mathf.Clamp(fontSize * 0.105f, 2.8f, 4.8f);
            ft.tmp.fontStyle = FontStyles.Normal;
            ft.tmp.characterSpacing = 1.5f;
            ft.tmp.extraPadding = true;
            ft.tmp.alignment = TextAlignmentOptions.Center;
            ft.tmp.textWrappingMode = TextWrappingModes.NoWrap;
            ft.tmp.text = text;
            ft.baseColor = color;
            ft.tmp.color = color;
            ft.tmp.sortingOrder = 2050;
            ft.transform.localScale = Vector3.one * 0.75f;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / lifetime);
            transform.position += Vector3.up * (Mathf.Lerp(1.15f, 0.45f, t) * Time.deltaTime);

            // Crisp pop-in scale punch on first 0.14s
            float pop = t < 0.18f ? Mathf.Lerp(0.72f, 1.12f, t / 0.18f) : Mathf.Lerp(1.12f, 0.96f, (t - 0.18f) / 0.82f);
            transform.localScale = Vector3.one * pop;

            if (tmp != null)
            {
                Color c = baseColor;
                c.a = 1f - t * t;
                tmp.color = c;
            }

            if (elapsed >= lifetime)
                Destroy(gameObject);
        }
    }
}
