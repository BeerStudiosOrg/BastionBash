using MyLib.Events;
using MyLib.Settings;
using UnityEngine;

public class GameAudioController : MonoBehaviour {
    [Header("Audio Sources")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Placeholder / Production Audio Clips")]
    [SerializeField] private AudioClip bgmBattleLoop;
    [SerializeField] private AudioClip sfxUiClick;
    [SerializeField] private AudioClip sfxSpawnUnit;
    [SerializeField] private AudioClip sfxHitSlash;
    [SerializeField] private AudioClip sfxHitBlunt;
    [SerializeField] private AudioClip sfxHitPierce;
    [SerializeField] private AudioClip sfxResistClink;
    [SerializeField] private AudioClip sfxCritCrunch;
    [SerializeField] private AudioClip sfxOverpenZip;
    [SerializeField] private AudioClip sfxUnitDeath;
    [SerializeField] private AudioClip sfxBossSlam;
    [SerializeField] private AudioClip sfxBossHorn;
    [SerializeField] private AudioClip sfxBossSummon;
    [SerializeField] private AudioClip sfxCaveExplosion;
    [SerializeField] private AudioClip sfxVictory;
    [SerializeField] private AudioClip sfxDefeat;

    // Per-category 0.05s cooldown gating per production spec §5.3
    private float lastSlashSfxTime;
    private float lastBluntSfxTime;
    private float lastPierceSfxTime;
    private float lastResistSfxTime;
    private float lastCritSfxTime;
    private float lastOverpenSfxTime;
    private float lastDeathSfxTime;
    private float lastSpawnSfxTime;

    private const int PitchedPoolSize = 10;
    private readonly System.Collections.Generic.List<AudioSource> pitchedSfxPool = new System.Collections.Generic.List<AudioSource>(PitchedPoolSize);
    private int pitchedPoolCursor;

    public bool IsMuted => SettingsManager.IsAudioMuted;

    private void Awake() {
        SettingsManager.Initialize();
        ApplyMuteState(SettingsManager.IsAudioMuted);

        if (bgmSource != null && bgmBattleLoop != null) {
            bgmSource.clip = bgmBattleLoop;
            bgmSource.loop = true;
            bgmSource.volume = 0.28f;
            if (!SettingsManager.IsAudioMuted) bgmSource.Play();
        }
    }

    private void OnEnable() {
        SettingsManager.OnAudioMuteChanged += ApplyMuteState;
        EventBus.Subscribe<UIClickEvent>(HandleUiClick);
        EventBus.Subscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Subscribe<UnitAttackedEvent>(HandleUnitAttacked);
        EventBus.Subscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Subscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Subscribe<SpecialAbilityTriggeredEvent>(HandleSpecialAbility);
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void OnDisable() {
        SettingsManager.OnAudioMuteChanged -= ApplyMuteState;
        EventBus.Unsubscribe<UIClickEvent>(HandleUiClick);
        EventBus.Unsubscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Unsubscribe<UnitAttackedEvent>(HandleUnitAttacked);
        EventBus.Unsubscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Unsubscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Unsubscribe<SpecialAbilityTriggeredEvent>(HandleSpecialAbility);
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    public void ToggleMute() {
        SettingsManager.ToggleAudio();
    }

    private void ApplyMuteState(bool muted) {
        if (bgmSource != null) {
            bgmSource.mute = muted;
            if (!muted && bgmBattleLoop != null && !bgmSource.isPlaying) {
                bgmSource.Play();
            }
        }
        if (sfxSource != null) {
            sfxSource.mute = muted;
        }
        for (int i = 0; i < pitchedSfxPool.Count; i++) {
            if (pitchedSfxPool[i] != null) {
                pitchedSfxPool[i].mute = muted;
            }
        }
    }

    private void HandleUiClick(UIClickEvent _) => PlaySfx(sfxUiClick, 0.7f, 1.0f);

    private void HandleUnitSpawned(UnitSpawnedEvent evt) {
        if (evt.faction != Faction.Player) return;
        if (Time.unscaledTime - lastSpawnSfxTime < 0.06f) return;
        lastSpawnSfxTime = Time.unscaledTime;
        PlaySfx(sfxSpawnUnit, 0.75f, Random.Range(0.95f, 1.08f));
    }

    private void HandleUnitAttacked(UnitAttackedEvent evt) {
        float now = Time.unscaledTime;
        switch (evt.damageType) {
            case DamageType.Blunt:
                if (now - lastBluntSfxTime < 0.05f) return;
                lastBluntSfxTime = now;
                PlaySfx(sfxHitBlunt, 0.5f, Random.Range(0.92f, 1.08f));
                break;
            case DamageType.Piercing:
                if (now - lastPierceSfxTime < 0.05f) return;
                lastPierceSfxTime = now;
                PlaySfx(sfxHitPierce, 0.5f, Random.Range(0.92f, 1.08f));
                break;
            default:
                if (now - lastSlashSfxTime < 0.05f) return;
                lastSlashSfxTime = now;
                PlaySfx(sfxHitSlash, 0.5f, Random.Range(0.92f, 1.08f));
                break;
        }
    }

    private void HandleUnitDamaged(UnitDamagedEvent evt) {
        float now = Time.unscaledTime;
        if (evt.multiplier > 1.1f) {
            if (now - lastCritSfxTime < 0.05f) return;
            lastCritSfxTime = now;
            if (sfxCritCrunch != null) PlaySfx(sfxCritCrunch, 0.55f, Random.Range(1.00f, 1.12f));
        } else if (evt.damageType == DamageType.Piercing && evt.multiplier > 0.78f && evt.multiplier < 0.85f) {
            if (now - lastOverpenSfxTime < 0.05f) return;
            lastOverpenSfxTime = now;
            if (sfxOverpenZip != null) PlaySfx(sfxOverpenZip, 0.42f, Random.Range(0.95f, 1.08f));
        } else if (evt.multiplier < 0.9f) {
            if (now - lastResistSfxTime < 0.05f) return;
            lastResistSfxTime = now;
            if (sfxResistClink != null) PlaySfx(sfxResistClink, 0.45f, Random.Range(1.12f, 1.26f));
        }
    }

    private void HandleUnitDied(UnitDiedEvent evt) {
        if (evt.isBoss) {
            PlaySfx(sfxCaveExplosion, 0.9f, 1f);
            return;
        }
        if (Time.unscaledTime - lastDeathSfxTime < 0.06f) return;
        lastDeathSfxTime = Time.unscaledTime;
        PlaySfx(sfxUnitDeath, 0.55f, Random.Range(0.92f, 1.08f));
    }

    private void HandleSpecialAbility(SpecialAbilityTriggeredEvent evt) {
        if (evt.abilityKey == "boss_slam_telegraph" || evt.abilityKey == "boss_stomp_telegraph" ||
            evt.abilityKey == "boss_cleave_telegraph" || evt.abilityKey == "boss_horn_buff" ||
            evt.abilityKey == "boss_summon_portal") {
            return;
        }
        if (evt.abilityKey == "cave_sacrifice") {
            PlaySfx(sfxBossHorn, 0.80f, 0.92f);
            PlaySfx(sfxCaveExplosion, 0.85f, 1f);
            return;
        }
        AudioClip clip = evt.abilityKey switch {
            "boss_horn" => sfxBossHorn,
            "boss_summon" => sfxBossSummon,
            "cave_destroyed" => sfxCaveExplosion,
            _ => sfxBossSlam
        };
        PlaySfx(clip, 0.85f, 1f);
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        if (evt.state == GameState.WaveWin) {
            PlaySfx(sfxVictory, 0.9f, 1f);
        } else if (evt.state == GameState.WaveLost) {
            PlaySfx(sfxDefeat, 0.9f, 1f);
        }
    }

    private void PlaySfx(AudioClip clip, float volume, float pitch) {
        if (clip == null || sfxSource == null || SettingsManager.IsAudioMuted) return;

        if (Mathf.Approximately(pitch, 1f)) {
            sfxSource.pitch = 1f;
            sfxSource.PlayOneShot(clip, volume);
            return;
        }

        AudioSource voice = AcquirePitchedVoice();
        if (voice == null) {
            sfxSource.pitch = 1f;
            sfxSource.PlayOneShot(clip, volume);
            return;
        }

        voice.Stop();
        voice.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
        voice.spatialBlend = sfxSource.spatialBlend;
        voice.mute = SettingsManager.IsAudioMuted;
        voice.pitch = pitch;
        voice.clip = clip;
        voice.volume = Mathf.Clamp01(sfxSource.volume * volume);
        voice.Play();
    }

    private AudioSource AcquirePitchedVoice() {
        for (int i = 0; i < pitchedSfxPool.Count; i++) {
            AudioSource candidate = pitchedSfxPool[i];
            if (candidate != null && !candidate.isPlaying) {
                return candidate;
            }
        }

        if (pitchedSfxPool.Count < PitchedPoolSize) {
            GameObject child = new GameObject($"PitchedSfxVoice_{pitchedSfxPool.Count}");
            child.transform.SetParent(transform, false);
            AudioSource created = child.AddComponent<AudioSource>();
            created.playOnAwake = false;
            created.loop = false;
            created.mute = SettingsManager.IsAudioMuted;
            pitchedSfxPool.Add(created);
            return created;
        }

        AudioSource recycled = pitchedSfxPool[pitchedPoolCursor % pitchedSfxPool.Count];
        pitchedPoolCursor = (pitchedPoolCursor + 1) % pitchedSfxPool.Count;
        return recycled;
    }
}
