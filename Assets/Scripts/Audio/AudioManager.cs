using System.Collections;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Central audio: crossfaded battle/overtime music, distinct per-unit deploy & attack SFX with light pitch variation,
    /// spell flight sounds, UI feedback sounds, structure destruction, mute toggle and persisted volume sliders.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const string PrefMusicVol = "ArcaneTowers_MusicVol";
        private const string PrefSfxVol = "ArcaneTowers_SfxVol";
        private const string PrefMuted = "ArcaneTowers_Muted";

        [Header("Sources")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("Music Clips")]
        [SerializeField] private AudioClip battleMusic;
        [SerializeField] private AudioClip intenseMusic;

        [Header("Core SFX Clips")]
        [SerializeField] private AudioClip cardDeploySfx;
        [SerializeField] private AudioClip meleeAttackSfx;
        [SerializeField] private AudioClip rangedAttackSfx;
        [SerializeField] private AudioClip golemSmashSfx;
        [SerializeField] private AudioClip fireballSfx;
        [SerializeField] private AudioClip healSfx;
        [SerializeField] private AudioClip towerDestroySfx;
        [SerializeField] private AudioClip fortressDestroySfx;
        [SerializeField] private AudioClip victorySfx;
        [SerializeField] private AudioClip defeatSfx;
        [SerializeField] private AudioClip doubleEnergySfx;
        [SerializeField] private AudioClip tickSfx;
        [SerializeField] private AudioClip hitImpactSfx;

        [Header("Per-Unit Distinct SFX")]
        [SerializeField] private AudioClip knightSlashSfx;
        [SerializeField] private AudioClip archerBowSfx;
        [SerializeField] private AudioClip musketeerShotSfx;
        [SerializeField] private AudioClip minionSpitSfx;
        [SerializeField] private AudioClip fortressCannonSfx;
        [SerializeField] private AudioClip deployKnightSfx;
        [SerializeField] private AudioClip deployHeavySfx;
        [SerializeField] private AudioClip deployRangedSfx;
        [SerializeField] private AudioClip deployAirSfx;
        [SerializeField] private AudioClip unitDeathSfx;

        [Header("Spell Flight & UI SFX")]
        [SerializeField] private AudioClip fireballLaunchSfx;
        [SerializeField] private AudioClip arrowsVolleySfx;
        [SerializeField] private AudioClip uiClickSfx;
        [SerializeField] private AudioClip cardSelectSfx;
        [SerializeField] private AudioClip uiErrorSfx;
        [SerializeField] private AudioClip hornStartSfx;
        [SerializeField] private AudioClip crownChimeSfx;

        public bool IsMuted { get; private set; }
        public float MusicVolume { get; private set; } = 0.70f;
        public float SfxVolume { get; private set; } = 0.85f;

        private AudioSource combatSfxSource;
        private Coroutine musicFadeRoutine;
        private float baseMusicGain = 0.30f;
        private float lastMeleeTime;
        private float lastRangedTime;
        private float lastDeathTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            combatSfxSource = gameObject.AddComponent<AudioSource>();
            combatSfxSource.playOnAwake = false;

            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusicVol, 0.70f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVol, 0.85f));
            IsMuted = PlayerPrefs.GetInt(PrefMuted, 0) == 1;
            ApplyAudioSettings();
        }

        private void Start()
        {
            if (musicSource != null && battleMusic != null)
            {
                baseMusicGain = 0.30f;
                musicSource.clip = battleMusic;
                musicSource.loop = true;
                ApplyAudioSettings();
                musicSource.Play();
            }
        }

        public bool ToggleMute()
        {
            IsMuted = !IsMuted;
            PlayerPrefs.SetInt(PrefMuted, IsMuted ? 1 : 0);
            ApplyAudioSettings();
            return IsMuted;
        }

        public void SetMusicVolume(float volume)
        {
            MusicVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefMusicVol, MusicVolume);
            ApplyAudioSettings();
        }

        public void SetSfxVolume(float volume)
        {
            SfxVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefSfxVol, SfxVolume);
            ApplyAudioSettings();
        }

        private void ApplyAudioSettings()
        {
            if (musicSource != null)
            {
                musicSource.mute = IsMuted;
                if (musicFadeRoutine == null)
                    musicSource.volume = baseMusicGain * MusicVolume;
            }
            if (sfxSource != null)
                sfxSource.mute = IsMuted;
            if (combatSfxSource != null)
                combatSfxSource.mute = IsMuted;
        }

        public void SwitchToIntenseMusic()
        {
            if (musicSource == null || intenseMusic == null || musicSource.clip == intenseMusic)
                return;

            if (musicFadeRoutine != null)
                StopCoroutine(musicFadeRoutine);
            musicFadeRoutine = StartCoroutine(CrossfadeMusic(intenseMusic, 0.36f));
        }

        private IEnumerator CrossfadeMusic(AudioClip next, float newGain)
        {
            const float fadeOut = 0.55f;
            const float fadeIn = 0.65f;

            float startVol = musicSource.volume;
            float t = 0f;
            while (t < fadeOut)
            {
                t += Time.unscaledDeltaTime;
                musicSource.volume = Mathf.Lerp(startVol, 0f, t / fadeOut);
                yield return null;
            }

            baseMusicGain = newGain;
            musicSource.clip = next;
            musicSource.loop = true;
            musicSource.Play();

            t = 0f;
            while (t < fadeIn)
            {
                t += Time.unscaledDeltaTime;
                musicSource.volume = Mathf.Lerp(0f, baseMusicGain * MusicVolume, t / fadeIn);
                yield return null;
            }

            musicFadeRoutine = null;
            ApplyAudioSettings();
        }

        // ---------------------------------------------------------------- UI & match flow
        public void PlayUiClick() => PlaySfx(uiClickSfx, 0.55f);
        public void PlayCardSelect() => PlaySfx(cardSelectSfx, 0.55f);
        public void PlayError() => PlaySfx(uiErrorSfx, 0.45f);
        public void PlayHorn() => PlaySfx(hornStartSfx != null ? hornStartSfx : doubleEnergySfx, 0.65f);
        public void PlayCrown() => PlaySfx(crownChimeSfx, 0.62f);
        public void PlayFireballLaunch() => PlaySfx(fireballLaunchSfx, 0.62f);
        public void PlayArrowsVolley() => PlaySfx(arrowsVolleySfx != null ? arrowsVolleySfx : rangedAttackSfx, 0.58f);

        public void PlayCardDeploy() => PlaySfx(cardDeploySfx, 0.55f);

        // ---------------------------------------------------------------- units
        public void PlayUnitDeploy(UnitData data)
        {
            if (data == null)
            {
                PlayCardDeploy();
                return;
            }

            AudioClip clip;
            float vol;
            if (data.validTargets == TargetMask.Buildings)
            {
                clip = deployHeavySfx != null ? deployHeavySfx : cardDeploySfx;
                vol = 0.72f;
            }
            else if (data.domain == EntityDomain.AirUnit)
            {
                clip = deployAirSfx != null ? deployAirSfx : cardDeploySfx;
                vol = 0.56f;
            }
            else if (data.isRanged)
            {
                clip = deployRangedSfx != null ? deployRangedSfx : cardDeploySfx;
                vol = 0.54f;
            }
            else
            {
                clip = deployKnightSfx != null ? deployKnightSfx : cardDeploySfx;
                vol = 0.58f;
            }

            PlayCombatSfx(clip, vol, 0.96f, 1.05f);
        }

        public void PlayUnitAttack(UnitCombatStyle style)
        {
            switch (style)
            {
                case UnitCombatStyle.KnightSlash:
                    if (Time.time - lastMeleeTime < 0.06f) return;
                    lastMeleeTime = Time.time;
                    PlayCombatSfx(knightSlashSfx != null ? knightSlashSfx : meleeAttackSfx, 0.44f, 0.93f, 1.08f);
                    break;

                case UnitCombatStyle.GolemSlam:
                    PlayCombatSfx(golemSmashSfx != null ? golemSmashSfx : meleeAttackSfx, 0.64f, 0.90f, 1.02f);
                    break;

                case UnitCombatStyle.ArcherBow:
                    if (Time.time - lastRangedTime < 0.06f) return;
                    lastRangedTime = Time.time;
                    PlayCombatSfx(archerBowSfx != null ? archerBowSfx : rangedAttackSfx, 0.38f, 0.94f, 1.09f);
                    break;

                case UnitCombatStyle.MusketeerRifle:
                    PlayCombatSfx(musketeerShotSfx != null ? musketeerShotSfx : rangedAttackSfx, 0.56f, 0.94f, 1.05f);
                    break;

                case UnitCombatStyle.MinionSpit:
                    if (Time.time - lastRangedTime < 0.06f) return;
                    lastRangedTime = Time.time;
                    PlayCombatSfx(minionSpitSfx != null ? minionSpitSfx : rangedAttackSfx, 0.32f, 0.96f, 1.12f);
                    break;
            }
        }

        public void PlayFortressCannon() => PlayCombatSfx(fortressCannonSfx != null ? fortressCannonSfx : rangedAttackSfx, 0.54f, 0.94f, 1.04f);

        public void PlayUnitDeath()
        {
            if (Time.time - lastDeathTime < 0.07f) return;
            lastDeathTime = Time.time;
            PlayCombatSfx(unitDeathSfx != null ? unitDeathSfx : hitImpactSfx, 0.34f, 0.92f, 1.10f);
        }

        public void PlayMeleeAttack(float volume = 0.38f)
        {
            if (Time.time - lastMeleeTime < 0.08f) return;
            lastMeleeTime = Time.time;
            PlayCombatSfx(knightSlashSfx != null ? knightSlashSfx : meleeAttackSfx, volume, 0.94f, 1.07f);
        }

        public void PlayRangedAttack(float volume = 0.35f)
        {
            if (Time.time - lastRangedTime < 0.08f) return;
            lastRangedTime = Time.time;
            PlayCombatSfx(archerBowSfx != null ? archerBowSfx : rangedAttackSfx, volume, 0.94f, 1.07f);
        }

        public void PlayGolemSmash(float volume = 0.58f) => PlayCombatSfx(golemSmashSfx != null ? golemSmashSfx : meleeAttackSfx, volume, 0.92f, 1.02f);
        public void PlayHitImpact(float volume = 0.25f) => PlayCombatSfx(hitImpactSfx, volume, 0.92f, 1.08f);
        public void PlayFireball() => PlaySfx(fireballSfx, 0.78f);
        public void PlayHeal() => PlaySfx(healSfx, 0.60f);
        public void PlayTowerDestroy() => PlaySfx(towerDestroySfx, 0.80f);
        public void PlayFortressDestroy() => PlaySfx(fortressDestroySfx != null ? fortressDestroySfx : towerDestroySfx, 0.90f);
        public void PlayFortressActivate() => PlaySfx(doubleEnergySfx != null ? doubleEnergySfx : cardDeploySfx, 0.75f);
        public void PlayDoubleEnergy() => PlaySfx(doubleEnergySfx, 0.65f);
        public void PlayCountdownTick() => PlaySfx(tickSfx, 0.45f);

        public void PlayVictory()
        {
            if (musicSource != null) musicSource.Stop();
            PlaySfx(victorySfx, 0.75f);
        }

        public void PlayDefeat()
        {
            if (musicSource != null) musicSource.Stop();
            PlaySfx(defeatSfx, 0.75f);
        }

        private void PlaySfx(AudioClip clip, float volume)
        {
            if (sfxSource != null && clip != null && !IsMuted && SfxVolume > 0.001f)
            {
                sfxSource.pitch = 1f;
                sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume * SfxVolume));
            }
        }

        private void PlayCombatSfx(AudioClip clip, float volume, float minPitch, float maxPitch)
        {
            AudioSource src = combatSfxSource != null ? combatSfxSource : sfxSource;
            if (src != null && clip != null && !IsMuted && SfxVolume > 0.001f)
            {
                src.pitch = Random.Range(minPitch, maxPitch);
                src.PlayOneShot(clip, Mathf.Clamp01(volume * SfxVolume));
            }
        }

        public void ConfigureClips(
            AudioSource music, AudioSource sfx,
            AudioClip bgmNormal, AudioClip bgmIntense,
            AudioClip card, AudioClip melee, AudioClip ranged,
            AudioClip fireball, AudioClip heal, AudioClip tower,
            AudioClip victory, AudioClip defeat,
            AudioClip doubleEnergy = null, AudioClip tick = null,
            AudioClip golemSmash = null, AudioClip fortressDestroy = null, AudioClip hitImpact = null,
            AudioClip knightSlash = null, AudioClip archerBow = null, AudioClip musketeerShot = null,
            AudioClip minionSpit = null, AudioClip fortressCannon = null,
            AudioClip deployKnight = null, AudioClip deployHeavy = null,
            AudioClip deployRanged = null, AudioClip deployAir = null, AudioClip unitDeath = null,
            AudioClip fireballLaunch = null, AudioClip arrowsVolley = null,
            AudioClip uiClick = null, AudioClip cardSelect = null, AudioClip uiError = null,
            AudioClip hornStart = null, AudioClip crownChime = null)
        {
            musicSource = music;
            sfxSource = sfx;
            battleMusic = bgmNormal;
            intenseMusic = bgmIntense;
            cardDeploySfx = card;
            meleeAttackSfx = melee;
            rangedAttackSfx = ranged;
            fireballSfx = fireball;
            healSfx = heal;
            towerDestroySfx = tower;
            victorySfx = victory;
            defeatSfx = defeat;
            doubleEnergySfx = doubleEnergy;
            tickSfx = tick;
            golemSmashSfx = golemSmash;
            fortressDestroySfx = fortressDestroy;
            hitImpactSfx = hitImpact;
            knightSlashSfx = knightSlash;
            archerBowSfx = archerBow;
            musketeerShotSfx = musketeerShot;
            minionSpitSfx = minionSpit;
            fortressCannonSfx = fortressCannon;
            deployKnightSfx = deployKnight;
            deployHeavySfx = deployHeavy;
            deployRangedSfx = deployRanged;
            deployAirSfx = deployAir;
            unitDeathSfx = unitDeath;
            fireballLaunchSfx = fireballLaunch;
            arrowsVolleySfx = arrowsVolley;
            uiClickSfx = uiClick;
            cardSelectSfx = cardSelect;
            uiErrorSfx = uiError;
            hornStartSfx = hornStart;
            crownChimeSfx = crownChime;
        }
    }
}
