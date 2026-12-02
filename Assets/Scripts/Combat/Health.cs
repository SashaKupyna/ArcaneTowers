using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Shared health component for all units, defense towers, and fortresses.
    /// Features a Clash Royale-style delayed white/gold damage trail bar for heavy-hit clarity.
    /// </summary>
    public class Health : MonoBehaviour
    {
        public static readonly List<Health> ActiveEntities = new List<Health>();

        [Header("Identity")]
        [SerializeField] private Team team = Team.Player;
        [SerializeField] private EntityDomain domain = EntityDomain.GroundUnit;
        [SerializeField] private float maxHp = 400f;
        [SerializeField] private float hitRadius = 0.35f;

        [Header("Optional Visuals")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Transform hpFillBar;
        [SerializeField] private Transform hpDamageTrailBar;
        [SerializeField] private GameObject hpBarRoot;
        [SerializeField] private TMP_Text hpValueText;
        [SerializeField] private bool hideBarAtFullHp = false;

        public Team Team => team;
        public EntityDomain Domain => domain;
        public float MaxHp => maxHp;
        public float CurrentHp { get; private set; }
        public float HitRadius => hitRadius;
        public bool IsAlive { get; private set; } = true;

        public event Action<Health, float, float> OnHealthChanged;
        public event Action<Health> OnDied;

        private Color baseColor = Color.white;
        private float flashTimer;
        private float trailRatio = 1f;
        private float trailHoldTimer;

        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();

            if (spriteRenderer != null)
                baseColor = spriteRenderer.color;

            CurrentHp = maxHp;
            trailRatio = 1f;
            IsAlive = true;
            UpdateHpBar(snapTrail: true);
        }

        private void OnEnable()
        {
            if (!ActiveEntities.Contains(this))
                ActiveEntities.Add(this);
        }

        private void OnDisable()
        {
            ActiveEntities.Remove(this);
        }

        private void Update()
        {
            if (flashTimer > 0f && spriteRenderer != null)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                    spriteRenderer.color = baseColor;
            }

            if (hpDamageTrailBar != null && IsAlive)
            {
                float targetRatio = maxHp > 0f ? Mathf.Clamp01(CurrentHp / maxHp) : 0f;
                if (trailRatio > targetRatio + 0.001f)
                {
                    if (trailHoldTimer > 0f)
                        trailHoldTimer -= Time.deltaTime;
                    else
                    {
                        trailRatio = Mathf.MoveTowards(trailRatio, targetRatio, 1.45f * Time.deltaTime);
                        ApplyBarTransform(hpDamageTrailBar, trailRatio);
                    }
                }
            }
        }

        public void Configure(Team newTeam, EntityDomain newDomain, float newMaxHp, float newHitRadius = 0.35f)
        {
            team = newTeam;
            domain = newDomain;
            maxHp = Mathf.Max(1f, newMaxHp);
            hitRadius = newHitRadius;
            hideBarAtFullHp = newDomain != EntityDomain.Building;
            CurrentHp = maxHp;
            trailRatio = 1f;
            trailHoldTimer = 0f;
            IsAlive = true;

            if (spriteRenderer == null)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
                baseColor = spriteRenderer.color;

            if (hpBarRoot != null)
                hpBarRoot.SetActive(!hideBarAtFullHp);

            UpdateHpBar(snapTrail: true);
            OnHealthChanged?.Invoke(this, CurrentHp, maxHp);
        }

        public void SetBaseColor(Color color)
        {
            baseColor = color;
            if (spriteRenderer != null)
                spriteRenderer.color = color;
        }

        public void SetHpBarColor(Color color)
        {
            if (hpFillBar == null)
                return;
            SpriteRenderer fillSr = hpFillBar.GetComponent<SpriteRenderer>();
            if (fillSr != null)
                fillSr.color = color;
        }

        public void BindHpBar(GameObject root, Transform fill, TMP_Text valueText = null, Transform damageTrail = null)
        {
            hpBarRoot = root;
            hpFillBar = fill;
            hpDamageTrailBar = damageTrail;
            hpValueText = valueText;
            UpdateHpBar(snapTrail: true);
        }

        public bool MatchesMask(TargetMask mask)
        {
            return domain switch
            {
                EntityDomain.GroundUnit => (mask & TargetMask.GroundUnits) != 0,
                EntityDomain.AirUnit => (mask & TargetMask.AirUnits) != 0,
                EntityDomain.Building => (mask & TargetMask.Buildings) != 0,
                _ => false
            };
        }

        public void TakeDamage(float amount)
        {
            if (!IsAlive || amount <= 0f)
                return;

            float dealt = Mathf.Min(CurrentHp, amount);
            CurrentHp = Mathf.Max(0f, CurrentHp - amount);
            trailHoldTimer = 0.14f;
            GameManager.Instance?.RecordDamageToTeam(team, dealt);

            TriggerHitFlash(new Color(1f, 0.58f, 0.58f));
            UpdateHpBar(snapTrail: false);
            OnHealthChanged?.Invoke(this, CurrentHp, maxHp);

            if (CurrentHp <= 0f)
            {
                IsAlive = false;
                ActiveEntities.Remove(this);
                if (hpBarRoot != null)
                    hpBarRoot.SetActive(false);
                OnDied?.Invoke(this);
            }
        }

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f || CurrentHp >= maxHp)
                return;

            float previous = CurrentHp;
            CurrentHp = Mathf.Min(maxHp, CurrentHp + amount);
            if (CurrentHp > previous)
            {
                TriggerHitFlash(new Color(0.6f, 1f, 0.65f));
                UpdateHpBar(snapTrail: true);
                OnHealthChanged?.Invoke(this, CurrentHp, maxHp);
            }
        }

        private void TriggerHitFlash(Color flashColor)
        {
            if (spriteRenderer == null)
                return;
            spriteRenderer.color = flashColor;
            flashTimer = 0.09f;
        }

        private void UpdateHpBar(bool snapTrail)
        {
            if (hpBarRoot != null)
            {
                bool shouldShow = IsAlive && (!hideBarAtFullHp || CurrentHp < maxHp - 0.01f);
                if (hpBarRoot.activeSelf != shouldShow)
                    hpBarRoot.SetActive(shouldShow);
            }

            if (hpFillBar == null)
                return;

            float ratio = maxHp > 0f ? Mathf.Clamp01(CurrentHp / maxHp) : 0f;
            ApplyBarTransform(hpFillBar, ratio);

            if (snapTrail || trailRatio < ratio)
            {
                trailRatio = ratio;
                if (hpDamageTrailBar != null)
                    ApplyBarTransform(hpDamageTrailBar, trailRatio);
            }

            if (hpValueText != null)
                hpValueText.text = Mathf.CeilToInt(CurrentHp).ToString();
        }

        private static void ApplyBarTransform(Transform bar, float ratio)
        {
            Vector3 s = bar.localScale;
            s.x = ratio;
            bar.localScale = s;

            Vector3 p = bar.localPosition;
            p.x = -(1f - ratio) * 0.5f;
            bar.localPosition = p;
        }
    }
}
