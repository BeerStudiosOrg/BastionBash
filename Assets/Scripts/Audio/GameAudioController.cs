using System.Collections;
using System.Collections.Generic;
using MyLib.Events;
using MyLib.Settings;
using UnityEngine;

public enum ImpactSoundKind {
    None,
    Overpen,
    Resist,
    Crit,
    NormalSlash,
    NormalBlunt,
    NormalPierce
}

public class GameAudioController : MonoBehaviour {
    private const int SfxVoicePoolSize = 10;
    private const float BaseMusicVolume = 0.26f;
    private const float PausedMusicDuckFactor = 0.40f;
    private const float MusicCrossfadeSeconds = 1.0f;
    private const float ResultFadeOutSeconds = 0.35f;

    [Header("Dependencies")]
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private MonetizationManager monetizationManager;

    [Header("Audio Sources")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Music Tracks (Section 3)")]
    [SerializeField] private AudioClip bgmMenu;
    [SerializeField] private AudioClip bgmBattleA;
    [SerializeField] private AudioClip bgmBattleB;
    [SerializeField] private AudioClip bgmBoss;
    [SerializeField] private AudioClip bgmVictory;
    [SerializeField] private AudioClip bgmDefeat;

    [Header("Variant SFX Arrays (Section 4)")]
    [SerializeField] private AudioClip[] sfxHitSlashVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxHitBluntVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxHitPierceVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxDeathSlimeVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxDeathBoneVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxDeathGoblinVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxDeathPlayerVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxResistClinkVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxCritCrunchVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxOverpenZipVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxSpawnUnitVariants = new AudioClip[0];
    [SerializeField] private AudioClip[] sfxUiClickVariants = new AudioClip[0];

    [Header("Core Boss & Stinger SFX")]
    [SerializeField] private AudioClip sfxBossSlam;
    [SerializeField] private AudioClip sfxTitanCleave;
    [SerializeField] private AudioClip sfxBossHorn;
    [SerializeField] private AudioClip sfxBossSummon;
    [SerializeField] private AudioClip sfxBossDeathCry;
    [SerializeField] private AudioClip sfxCaveExplosion;
    [SerializeField] private AudioClip sfxVictory;
    [SerializeField] private AudioClip sfxDefeat;

    [Header("New Feedback SFX (Section 5)")]
    [SerializeField] private AudioClip sfxTelegraphSlam;
    [SerializeField] private AudioClip sfxTelegraphStomp;
    [SerializeField] private AudioClip sfxTelegraphCleave;
    [SerializeField] private AudioClip sfxBowShot;
    [SerializeField] private AudioClip sfxCrossbowShot;
    [SerializeField] private AudioClip sfxCitadelAlarm;
    [SerializeField] private AudioClip sfxEnergyDenied;
    [SerializeField] private AudioClip sfxWaveStart;
    [SerializeField] private AudioClip sfxStarChime;
    [SerializeField] private AudioClip sfxUnlockFanfare;
    [SerializeField] private AudioClip sfxUpgradeAnvil;
    [SerializeField] private AudioClip sfxGoldCoins;

    private struct VoiceSlot {
        public AudioSource source;
        public int priority; // 0 = normal hit/death, 1 = modifier/ui/feedback, 2 = boss warning/alarm/click/denied
        public float startTime;
    }

    private readonly List<VoiceSlot> sfxVoicePool = new List<VoiceSlot>(SfxVoicePoolSize);
    private AudioSource bgmSecondarySource;
    private AudioSource activeBgmSource;
    private AudioClip currentTargetBgmClip;
    private Coroutine musicTransitionRoutine;
    private Coroutine resultBedRoutine;

    private float musicDuckFactor = 1f;
    private float targetMusicDuckFactor = 1f;
    private int currentChapterIndex;
    private bool inResultScreen;
    private bool appPausedBackground;

    // Non-repeating random variant memory
    private int lastSlashIdx = -1;
    private int lastBluntIdx = -1;
    private int lastPierceIdx = -1;
    private int lastDeathSlimeIdx = -1;
    private int lastDeathBoneIdx = -1;
    private int lastDeathGoblinIdx = -1;
    private int lastDeathPlayerIdx = -1;
    private int lastResistIdx = -1;
    private int lastCritIdx = -1;
    private int lastOverpenIdx = -1;
    private int lastSpawnIdx = -1;
    private int lastClickIdx = -1;

    // Cooldown gating (unscaled time so UI/stingers work smoothly)
    private float lastSlashSfxTime = -10f;
    private float lastBluntSfxTime = -10f;
    private float lastPierceSfxTime = -10f;
    private float lastResistSfxTime = -10f;
    private float lastCritSfxTime = -10f;
    private float lastOverpenSfxTime = -10f;
    private float lastRangedShotSfxTime = -10f;
    private float lastDeathSfxTime = -10f;
    private float lastSpawnSfxTime = -10f;
    private float lastEnergyDeniedTime = -10f;
    private float lastGoldCoinsTime = -10f;
    private float lastBossDeathExplosionTime = -10f;

    public bool IsMuted => SettingsManager.IsAudioMuted;
    public float MusicVolume => profileManager != null ? profileManager.MusicVolume : 1f;
    public float SfxVolume => profileManager != null ? profileManager.SfxVolume : 1f;
    public AudioClip CurrentBgmClip => activeBgmSource != null ? activeBgmSource.clip : null;
    public int LastPlayedImpactPriority { get; private set; }
    public float CurrentMusicDuckFactor => targetMusicDuckFactor;

    /// <summary>
    /// Section 6.1 priority: overpenetration (0.78-0.85), then resist (&lt; 0.9), then crit (&gt; 1.1), then normal type sound.
    /// Exactly one impact sound per hit.
    /// </summary>
    public static ImpactSoundKind ClassifyImpactSound(DamageType damageType, float multiplier) {
        if (damageType == DamageType.Piercing && multiplier >= 0.78f && multiplier <= 0.85f) {
            return ImpactSoundKind.Overpen;
        }
        if (multiplier < 0.9f) {
            return ImpactSoundKind.Resist;
        }
        if (multiplier > 1.1f) {
            return ImpactSoundKind.Crit;
        }
        return damageType switch {
            DamageType.Blunt => ImpactSoundKind.NormalBlunt,
            DamageType.Piercing => ImpactSoundKind.NormalPierce,
            _ => ImpactSoundKind.NormalSlash
        };
    }

    private void Awake() {
        SettingsManager.Initialize();
        if (profileManager == null) profileManager = FindAnyObjectByType<PlayerProfileManager>();
        if (monetizationManager == null) monetizationManager = FindAnyObjectByType<MonetizationManager>();

        EnsureSecondaryBgmSource();
        activeBgmSource = bgmSource;
        ApplyMuteState(SettingsManager.IsAudioMuted);

        if (bgmMenu != null && bgmSource != null) {
            bgmSource.clip = bgmMenu;
            bgmSource.loop = true;
            bgmSource.volume = EffectiveMusicGain();
            currentTargetBgmClip = bgmMenu;
            if (!SettingsManager.IsAudioMuted) bgmSource.Play();
        }
    }

    private void EnsureSecondaryBgmSource() {
        if (bgmSecondarySource != null || bgmSource == null) return;
        GameObject child = new GameObject("BgmCrossfadeVoice");
        child.transform.SetParent(transform, false);
        bgmSecondarySource = child.AddComponent<AudioSource>();
        bgmSecondarySource.playOnAwake = false;
        bgmSecondarySource.loop = true;
        bgmSecondarySource.spatialBlend = bgmSource.spatialBlend;
        bgmSecondarySource.outputAudioMixerGroup = bgmSource.outputAudioMixerGroup;
        bgmSecondarySource.mute = SettingsManager.IsAudioMuted;
        bgmSecondarySource.volume = 0f;
    }

    private void OnEnable() {
        SettingsManager.OnAudioMuteChanged += ApplyMuteState;
        EventBus.Subscribe<UIClickEvent>(HandleUiClick);
        EventBus.Subscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Subscribe<UnitAttackedEvent>(HandleUnitAttacked);
        EventBus.Subscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Subscribe<BossShieldHitBlockedEvent>(HandleShieldHitBlocked);
        EventBus.Subscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Subscribe<SpecialAbilityTriggeredEvent>(HandleSpecialAbility);
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Subscribe<WaveStartedEvent>(HandleWaveStarted);
        EventBus.Subscribe<BossSpawnedEvent>(HandleBossSpawned);
        EventBus.Subscribe<CitadelHealthThresholdEvent>(HandleCitadelThreshold);
        EventBus.Subscribe<EnergyDeniedEvent>(HandleEnergyDenied);
        EventBus.Subscribe<StarAwardedEvent>(HandleStarAwarded);
        EventBus.Subscribe<UnlockFanfareEvent>(HandleUnlockFanfare);
        EventBus.Subscribe<UpgradePurchasedEvent>(HandleUpgradePurchased);
        EventBus.Subscribe<GoldAwardedEvent>(HandleGoldAwarded);
    }

    private void OnDisable() {
        SettingsManager.OnAudioMuteChanged -= ApplyMuteState;
        EventBus.Unsubscribe<UIClickEvent>(HandleUiClick);
        EventBus.Unsubscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Unsubscribe<UnitAttackedEvent>(HandleUnitAttacked);
        EventBus.Unsubscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Unsubscribe<BossShieldHitBlockedEvent>(HandleShieldHitBlocked);
        EventBus.Unsubscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Unsubscribe<SpecialAbilityTriggeredEvent>(HandleSpecialAbility);
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Unsubscribe<WaveStartedEvent>(HandleWaveStarted);
        EventBus.Unsubscribe<BossSpawnedEvent>(HandleBossSpawned);
        EventBus.Unsubscribe<CitadelHealthThresholdEvent>(HandleCitadelThreshold);
        EventBus.Unsubscribe<EnergyDeniedEvent>(HandleEnergyDenied);
        EventBus.Unsubscribe<StarAwardedEvent>(HandleStarAwarded);
        EventBus.Unsubscribe<UnlockFanfareEvent>(HandleUnlockFanfare);
        EventBus.Unsubscribe<UpgradePurchasedEvent>(HandleUpgradePurchased);
        EventBus.Unsubscribe<GoldAwardedEvent>(HandleGoldAwarded);
    }

    private void OnApplicationPause(bool paused) {
        if (Application.isEditor) return;
        appPausedBackground = paused;
        if (paused) {
            AudioListener.pause = true;
        } else if (monetizationManager == null || !monetizationManager.IsFullscreenAdActive) {
            AudioListener.pause = false;
        }
    }

    private void Update() {
        if (Mathf.Abs(musicDuckFactor - targetMusicDuckFactor) > 0.002f) {
            musicDuckFactor = Mathf.MoveTowards(musicDuckFactor, targetMusicDuckFactor, Time.unscaledDeltaTime * 3.0f);
            if (musicTransitionRoutine == null && activeBgmSource != null && activeBgmSource.isPlaying) {
                activeBgmSource.volume = EffectiveMusicGain();
            }
        }
    }

    public void ToggleMute() {
        SettingsManager.ToggleAudio();
    }

    public void RefreshMixVolumes() {
        if (musicTransitionRoutine == null && activeBgmSource != null) {
            activeBgmSource.volume = EffectiveMusicGain();
        }
        ApplyMuteState(SettingsManager.IsAudioMuted);
    }

    private float EffectiveMusicGain() => Mathf.Clamp01(BaseMusicVolume * MusicVolume * musicDuckFactor);
    private float EffectiveSfxGain(float relativeVolume) => Mathf.Clamp01(relativeVolume * SfxVolume);

    private void ApplyMuteState(bool muted) {
        if (bgmSource != null) {
            bgmSource.mute = muted;
        }
        if (bgmSecondarySource != null) {
            bgmSecondarySource.mute = muted;
        }
        if (!muted && activeBgmSource != null && currentTargetBgmClip != null && !activeBgmSource.isPlaying && !inResultScreen) {
            activeBgmSource.Play();
        }
        if (sfxSource != null) {
            sfxSource.mute = muted;
        }
        for (int i = 0; i < sfxVoicePool.Count; i++) {
            if (sfxVoicePool[i].source != null) {
                sfxVoicePool[i].source.mute = muted;
            }
        }
    }

    private void CrossfadeToMusic(AudioClip nextClip, float duration, bool loop = true) {
        if (nextClip == null || bgmSource == null) return;
        EnsureSecondaryBgmSource();

        if (currentTargetBgmClip == nextClip && activeBgmSource != null && activeBgmSource.isPlaying && musicTransitionRoutine == null) {
            activeBgmSource.loop = loop;
            return;
        }

        if (musicTransitionRoutine != null) {
            StopCoroutine(musicTransitionRoutine);
            musicTransitionRoutine = null;
        }

        currentTargetBgmClip = nextClip;
        AudioSource outgoing = activeBgmSource != null ? activeBgmSource : bgmSource;
        AudioSource incoming = outgoing == bgmSource ? bgmSecondarySource : bgmSource;
        activeBgmSource = incoming;

        incoming.outputAudioMixerGroup = bgmSource.outputAudioMixerGroup;
        incoming.clip = nextClip;
        incoming.loop = loop;
        incoming.mute = SettingsManager.IsAudioMuted;
        incoming.volume = 0f;
        if (!SettingsManager.IsAudioMuted) {
            incoming.Play();
        }

        if (duration <= 0.01f) {
            outgoing.Stop();
            outgoing.volume = 0f;
            incoming.volume = EffectiveMusicGain();
            return;
        }

        musicTransitionRoutine = StartCoroutine(CrossfadeRoutine(outgoing, incoming, duration));
    }

    private IEnumerator CrossfadeRoutine(AudioSource outgoing, AudioSource incoming, float duration) {
        float startOutVol = outgoing != null ? outgoing.volume : 0f;
        float elapsed = 0f;
        while (elapsed < duration) {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float targetGain = EffectiveMusicGain();
            if (outgoing != null) outgoing.volume = Mathf.Lerp(startOutVol, 0f, t);
            if (incoming != null) incoming.volume = Mathf.Lerp(0f, targetGain, t);
            yield return null;
        }
        if (outgoing != null) {
            outgoing.Stop();
            outgoing.volume = 0f;
        }
        if (incoming != null) {
            incoming.volume = EffectiveMusicGain();
        }
        musicTransitionRoutine = null;
    }

    private void FadeOutMusic(float duration) {
        if (resultBedRoutine != null) {
            StopCoroutine(resultBedRoutine);
            resultBedRoutine = null;
        }
        if (musicTransitionRoutine != null) {
            StopCoroutine(musicTransitionRoutine);
            musicTransitionRoutine = null;
        }
        currentTargetBgmClip = null;
        musicTransitionRoutine = StartCoroutine(FadeOutAllMusicRoutine(duration));
    }

    private IEnumerator FadeOutAllMusicRoutine(float duration) {
        float startPrimary = bgmSource != null ? bgmSource.volume : 0f;
        float startSecondary = bgmSecondarySource != null ? bgmSecondarySource.volume : 0f;
        float elapsed = 0f;
        while (elapsed < duration) {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (bgmSource != null) bgmSource.volume = Mathf.Lerp(startPrimary, 0f, t);
            if (bgmSecondarySource != null) bgmSecondarySource.volume = Mathf.Lerp(startSecondary, 0f, t);
            yield return null;
        }
        if (bgmSource != null) { bgmSource.Stop(); bgmSource.volume = 0f; }
        if (bgmSecondarySource != null) { bgmSecondarySource.Stop(); bgmSecondarySource.volume = 0f; }
        musicTransitionRoutine = null;
    }

    private void ScheduleResultMusicBed(AudioClip bedClip, float delaySeconds, GameState expectedState) {
        if (bedClip == null) return;
        if (resultBedRoutine != null) StopCoroutine(resultBedRoutine);
        resultBedRoutine = StartCoroutine(DelayedResultBedRoutine(bedClip, delaySeconds, expectedState));
    }

    private IEnumerator DelayedResultBedRoutine(AudioClip bedClip, float delaySeconds, GameState expectedState) {
        yield return new WaitForSecondsRealtime(delaySeconds);
        resultBedRoutine = null;
        if (!inResultScreen || appPausedBackground) yield break;
        CrossfadeToMusic(bedClip, 0.9f, loop: true);
    }

    private void CancelResultBed() {
        if (resultBedRoutine != null) {
            StopCoroutine(resultBedRoutine);
            resultBedRoutine = null;
        }
    }

    private static AudioClip PickVariant(AudioClip[] variants, ref int lastIndex) {
        if (variants == null || variants.Length == 0) return null;
        if (variants.Length == 1) {
            lastIndex = 0;
            return variants[0];
        }
        int chosen = Random.Range(0, variants.Length - 1);
        if (chosen >= lastIndex && lastIndex >= 0) chosen++;
        lastIndex = chosen;
        return variants[chosen];
    }

    // -----------------------------------------------------------------------
    // Event Handlers
    // -----------------------------------------------------------------------
    private void HandleWaveStarted(WaveStartedEvent evt) {
        inResultScreen = false;
        CancelResultBed();
        currentChapterIndex = evt.chapterIndex;
        targetMusicDuckFactor = 1f;

        AudioClip battleClip = evt.chapterIndex >= 2 && bgmBattleB != null ? bgmBattleB : bgmBattleA;
        CrossfadeToMusic(battleClip, MusicCrossfadeSeconds, loop: true);
        PlaySfx(sfxWaveStart, 0.62f, 1.0f, priority: 1);
    }

    private void HandleBossSpawned(BossSpawnedEvent _) {
        if (bgmBoss != null) {
            CrossfadeToMusic(bgmBoss, MusicCrossfadeSeconds, loop: true);
        }
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        switch (evt.state) {
            case GameState.MainMenu:
                inResultScreen = false;
                CancelResultBed();
                targetMusicDuckFactor = 1f;
                CrossfadeToMusic(bgmMenu, MusicCrossfadeSeconds, loop: true);
                break;

            case GameState.WavePaused:
                targetMusicDuckFactor = PausedMusicDuckFactor;
                break;

            case GameState.WavePlaying:
                inResultScreen = false;
                CancelResultBed();
                targetMusicDuckFactor = 1f;
                break;

            case GameState.WaveWin:
                inResultScreen = true;
                targetMusicDuckFactor = 1f;
                FadeOutMusic(ResultFadeOutSeconds);
                PlaySfx(sfxVictory, 0.90f, 1.0f, priority: 2);
                ScheduleResultMusicBed(bgmVictory, 2.2f, GameState.WaveWin);
                break;

            case GameState.WaveLost:
                inResultScreen = true;
                targetMusicDuckFactor = 1f;
                FadeOutMusic(ResultFadeOutSeconds);
                PlaySfx(sfxDefeat, 0.90f, 1.0f, priority: 2);
                ScheduleResultMusicBed(bgmDefeat, 1.2f, GameState.WaveLost);
                break;
        }
    }

    private void HandleUiClick(UIClickEvent _) {
        PlaySfx(PickVariant(sfxUiClickVariants, ref lastClickIdx), 0.65f, 1.0f, priority: 2);
    }

    private void HandleEnergyDenied(EnergyDeniedEvent _) {
        float now = Time.unscaledTime;
        if (now - lastEnergyDeniedTime < 0.16f) return;
        lastEnergyDeniedTime = now;
        PlaySfx(sfxEnergyDenied, 0.65f, 1.0f, priority: 2);
    }

    private void HandleCitadelThreshold(CitadelHealthThresholdEvent evt) {
        float pitch = evt.thresholdPercent <= 20 ? 1.18f : 1.0f;
        float vol = evt.thresholdPercent <= 20 ? 0.95f : 0.82f;
        PlaySfx(sfxCitadelAlarm, vol, pitch, priority: 2);
    }

    private void HandleStarAwarded(StarAwardedEvent evt) {
        float pitch = evt.starIndex switch {
            0 => 1.00f,
            1 => 1.12f,
            _ => 1.26f
        };
        PlaySfx(sfxStarChime, 0.72f, pitch, priority: 1);
    }

    private void HandleUnlockFanfare(UnlockFanfareEvent _) {
        PlaySfx(sfxUnlockFanfare, 0.80f, 1.0f, priority: 1);
    }

    private void HandleUpgradePurchased(UpgradePurchasedEvent _) {
        PlaySfx(sfxUpgradeAnvil, 0.78f, Random.Range(0.96f, 1.04f), priority: 1);
    }

    private void HandleGoldAwarded(GoldAwardedEvent _) {
        float now = Time.unscaledTime;
        if (now - lastGoldCoinsTime < 0.18f) return;
        lastGoldCoinsTime = now;
        PlaySfx(sfxGoldCoins, 0.68f, Random.Range(0.96f, 1.06f), priority: 1);
    }

    private void HandleUnitSpawned(UnitSpawnedEvent evt) {
        if (evt.faction != Faction.Player) return;
        float now = Time.unscaledTime;
        if (now - lastSpawnSfxTime < 0.06f) return;
        lastSpawnSfxTime = now;
        PlaySfx(PickVariant(sfxSpawnUnitVariants, ref lastSpawnIdx), 0.68f, Random.Range(0.95f, 1.08f), priority: 1);
    }

    private void HandleUnitAttacked(UnitAttackedEvent evt) {
        // Section 6.1: only play bow/crossbow LAUNCH twang/snap here; impact sounds belong strictly to HandleUnitDamaged.
        if (!evt.isRanged || evt.isBoss) return;
        float now = Time.unscaledTime;
        if (now - lastRangedShotSfxTime < 0.06f) return;
        lastRangedShotSfxTime = now;

        string id = (evt.unitName ?? string.Empty).ToLowerInvariant();
        if (id.Contains("crossbow")) {
            PlaySfx(sfxCrossbowShot, 0.44f, Random.Range(0.94f, 1.06f), priority: 0);
        } else {
            PlaySfx(sfxBowShot, 0.36f, Random.Range(0.94f, 1.08f), priority: 0);
        }
    }

    private void HandleShieldHitBlocked(BossShieldHitBlockedEvent _) {
        float now = Time.unscaledTime;
        lastResistSfxTime = now;
        LastPlayedImpactPriority = 1;
        PlaySfx(PickVariant(sfxResistClinkVariants, ref lastResistIdx), 0.48f, Random.Range(1.08f, 1.22f), priority: 1);
    }

    private void HandleUnitDamaged(UnitDamagedEvent evt) {
        if (evt.isBlockedByShield) return;
        float now = Time.unscaledTime;
        ImpactSoundKind kind = ClassifyImpactSound(evt.damageType, evt.multiplier);

        switch (kind) {
            case ImpactSoundKind.Overpen:
                if (now - lastOverpenSfxTime < 0.05f) return;
                lastOverpenSfxTime = now;
                LastPlayedImpactPriority = 1;
                PlaySfx(PickVariant(sfxOverpenZipVariants, ref lastOverpenIdx), 0.44f, Random.Range(0.95f, 1.08f), priority: 1);
                break;

            case ImpactSoundKind.Resist:
                if (now - lastResistSfxTime < 0.05f) return;
                lastResistSfxTime = now;
                LastPlayedImpactPriority = 1;
                PlaySfx(PickVariant(sfxResistClinkVariants, ref lastResistIdx), 0.46f, Random.Range(1.12f, 1.26f), priority: 1);
                break;

            case ImpactSoundKind.Crit:
                if (now - lastCritSfxTime < 0.05f) return;
                lastCritSfxTime = now;
                LastPlayedImpactPriority = 1;
                PlaySfx(PickVariant(sfxCritCrunchVariants, ref lastCritIdx), 0.56f, Random.Range(1.00f, 1.12f), priority: 1);
                break;

            case ImpactSoundKind.NormalBlunt:
                if (now - lastBluntSfxTime < 0.05f) return;
                lastBluntSfxTime = now;
                LastPlayedImpactPriority = 0;
                PlaySfx(PickVariant(sfxHitBluntVariants, ref lastBluntIdx), 0.46f, Random.Range(0.92f, 1.08f), priority: 0);
                break;

            case ImpactSoundKind.NormalPierce:
                if (now - lastPierceSfxTime < 0.05f) return;
                lastPierceSfxTime = now;
                LastPlayedImpactPriority = 0;
                PlaySfx(PickVariant(sfxHitPierceVariants, ref lastPierceIdx), 0.44f, Random.Range(0.92f, 1.08f), priority: 0);
                break;

            case ImpactSoundKind.NormalSlash:
                if (now - lastSlashSfxTime < 0.05f) return;
                lastSlashSfxTime = now;
                LastPlayedImpactPriority = 0;
                PlaySfx(PickVariant(sfxHitSlashVariants, ref lastSlashIdx), 0.44f, Random.Range(0.92f, 1.08f), priority: 0);
                break;
        }
    }

    private void HandleUnitDied(UnitDiedEvent evt) {
        if (evt.isBoss) {
            lastBossDeathExplosionTime = Time.unscaledTime;
            PlaySfx(sfxBossDeathCry, 0.92f, 1.0f, priority: 2);
            PlaySfx(sfxCaveExplosion, 0.85f, 1.0f, priority: 2);
            return;
        }

        float now = Time.unscaledTime;
        if (now - lastDeathSfxTime < 0.06f) return;
        lastDeathSfxTime = now;

        AudioClip clip;
        if (evt.faction == Faction.Player) {
            clip = PickVariant(sfxDeathPlayerVariants, ref lastDeathPlayerIdx);
        } else {
            string id = (evt.unitName ?? string.Empty).ToLowerInvariant();
            if (id.Contains("slime")) {
                clip = PickVariant(sfxDeathSlimeVariants, ref lastDeathSlimeIdx);
            } else if (id.Contains("skeleton") || id.Contains("bone")) {
                clip = PickVariant(sfxDeathBoneVariants, ref lastDeathBoneIdx);
            } else {
                clip = PickVariant(sfxDeathGoblinVariants, ref lastDeathGoblinIdx);
            }
        }
        PlaySfx(clip, 0.50f, Random.Range(0.92f, 1.08f), priority: 0);
    }

    private void HandleSpecialAbility(SpecialAbilityTriggeredEvent evt) {
        if (evt.abilityKey == "boss_horn_buff" || evt.abilityKey == "boss_summon_portal") {
            return;
        }
        if (evt.abilityKey == "boss_slam_telegraph") {
            PlaySfx(sfxTelegraphSlam, 0.95f, 1.0f, priority: 2);
            return;
        }
        if (evt.abilityKey == "boss_stomp_telegraph") {
            PlaySfx(sfxTelegraphStomp, 0.95f, 1.0f, priority: 2);
            return;
        }
        if (evt.abilityKey == "boss_cleave_telegraph") {
            PlaySfx(sfxTelegraphCleave, 0.95f, 1.0f, priority: 2);
            return;
        }
        if (evt.abilityKey == "cave_sacrifice") {
            PlaySfx(sfxBossHorn, 0.82f, 0.92f, priority: 2);
            PlaySfx(sfxCaveExplosion, 0.85f, 1.0f, priority: 2);
            return;
        }

        // Boss death scripts emit boss_slam or cave_destroyed immediately before UnitDiedEvent(isBoss=true).
        if ((evt.abilityKey == "cave_destroyed" || evt.abilityKey == "boss_slam") &&
            Time.unscaledTime - lastBossDeathExplosionTime < 0.15f) {
            return;
        }

        AudioClip clip = evt.abilityKey switch {
            "boss_horn" => sfxBossHorn,
            "boss_summon" => sfxBossSummon,
            "boss_cleave" => sfxTitanCleave,
            "cave_destroyed" => sfxCaveExplosion,
            _ => sfxBossSlam
        };
        PlaySfx(clip, 0.85f, 1.0f, priority: 2);
    }

    private void PlaySfx(AudioClip clip, float volume, float pitch, int priority) {
        if (clip == null || sfxSource == null || SettingsManager.IsAudioMuted) return;

        float finalVol = EffectiveSfxGain(volume);
        if (finalVol <= 0.001f) return;

        int slotIndex = AcquireVoiceSlot(priority);
        if (slotIndex < 0) return; // All 10 voices hold higher-priority sounds; drop this ordinary sound.

        VoiceSlot slot = sfxVoicePool[slotIndex];
        AudioSource voice = slot.source;
        voice.Stop();
        voice.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
        voice.spatialBlend = sfxSource.spatialBlend;
        voice.mute = SettingsManager.IsAudioMuted;
        voice.pitch = pitch;
        voice.clip = clip;
        voice.volume = finalVol;
        voice.Play();

        slot.priority = priority;
        slot.startTime = Time.unscaledTime;
        sfxVoicePool[slotIndex] = slot;
    }

    private int AcquireVoiceSlot(int requestedPriority) {
        for (int i = 0; i < sfxVoicePool.Count; i++) {
            AudioSource s = sfxVoicePool[i].source;
            if (s != null && !s.isPlaying) {
                return i;
            }
        }

        if (sfxVoicePool.Count < SfxVoicePoolSize) {
            GameObject child = new GameObject($"SfxVoice_{sfxVoicePool.Count}");
            child.transform.SetParent(transform, false);
            AudioSource created = child.AddComponent<AudioSource>();
            created.playOnAwake = false;
            created.loop = false;
            created.mute = SettingsManager.IsAudioMuted;
            sfxVoicePool.Add(new VoiceSlot { source = created, priority = -1, startTime = -1f });
            return sfxVoicePool.Count - 1;
        }

        // Pool full: steal oldest voice whose priority <= requestedPriority (never steal strictly higher priority!).
        int bestIdx = -1;
        int lowestPriority = int.MaxValue;
        float oldestTime = float.MaxValue;

        for (int i = 0; i < sfxVoicePool.Count; i++) {
            VoiceSlot vs = sfxVoicePool[i];
            if (vs.priority > requestedPriority) continue;
            if (vs.priority < lowestPriority || (vs.priority == lowestPriority && vs.startTime < oldestTime)) {
                lowestPriority = vs.priority;
                oldestTime = vs.startTime;
                bestIdx = i;
            }
        }
        return bestIdx;
    }
}
