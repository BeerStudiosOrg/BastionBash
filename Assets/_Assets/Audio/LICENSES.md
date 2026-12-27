# Siege Front — Audio Licenses & Source Log

> Splash screen audio (`Assets/BeerStudios-BrandKit/...`) is unchanged and outside this brief.
> `Assets/_Assets/Audio/Candidates/` is untracked and excluded from commits and builds.
> `Assets/_Assets/Audio/Placeholders/` is kept intact for EditMode test compatibility and is no longer assigned in `GameScene.unity`.

## Final Wired Audio (`Assets/_Assets/Audio/Final/`)

All SFX files were trimmed of leading/trailing dead silence, downmixed to mono (except stereo result stingers `sfx_victory.wav` and `sfx_defeat.wav`), faded briefly at ends to prevent clicks, and peak-normalized to **−3 dBFS (`0.708`)** as 16-bit PCM WAV. Android import settings follow brief Section 7: Music = Stereo Streaming Vorbis (0.70); short SFX = Mono Decompress On Load ADPCM; long stingers (`sfx_victory`, `sfx_defeat`) = Stereo Compressed In Memory Vorbis (0.70).

### Autonomous Picks & Sibling Variants Added
* **`bgm_menu`:** Chose `Exploration` (`236.36s`) over `OldTowerInn` (`105.48s`) — calm campaign-strategy feel suits Main Menu & Armory better than a tavern jig.
* **`bgm_battle_b`:** Chose `RisingMoon` (`224.73s`, RandomMind orchestral medieval) over `DarkShrineLoop` (`56.57s`, shorter synth-like drone) so Chapters 1–4 and result themes share a cohesive orchestral palette.
* **`sfx_ui_click_02`:** Replaced `click_002.ogg` (`0.01s`) with sibling `click_003.ogg` from Kenney Interface Sounds; note both `click_001` and `click_003` are crisp `~10 ms` tactile clicks after silence trimming.
* **Telegraph warnings:** Kept user's `Rise03` for stomp and added sibling rising cues `Rise01` (slam) and `Rise05` (cleave) from the same `SoundPack01` pack so each boss attack has a distinct rising warning.
* **Variation siblings:** Extracted directly from the same verified CC0 packs listed below (`swish_3/4`, `wood_slam_02/03`, `knifeSlice/knifeSlice2`, `slime2`, `bones/1.ogg`, `goblin-11`, `3grunt2`, `metal-small1`, `wood_cracking_02`, `swish-2`, `confirmation_002`).

### Music (`Final/Music/`)

| Filename | Source URL | Author | License | Download Date | Edits Made |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `bgm_menu_exploration.mp3` | https://opengameart.org/content/medieval-exploration | RandomMind | CC0 | 2026-12-26 | None (Streaming Vorbis) |
| `bgm_battle_a.wav` | https://opengameart.org/content/determined-pursuit-epic-orchestra-loop | Emma_MA | CC0 | 2026-12-26 | None (Streaming Vorbis) |
| `bgm_battle_b_rising_moon.mp3` | https://opengameart.org/content/fantasy-rising-moon | RandomMind | CC0 | 2026-12-26 | None (Streaming Vorbis) |
| `bgm_boss.wav` | https://opengameart.org/content/boss-battle-music | SubspaceAudio (Juhani Junkala) | CC0 | 2026-12-26 | None (Streaming Vorbis) |
| `bgm_victory.mp3` | https://opengameart.org/content/medieval-victory-theme | RandomMind | CC0 | 2026-12-26 | None (plays on Victory screen after stinger) |
| `bgm_defeat.mp3` | https://opengameart.org/content/fantasy-lament-for-a-warriors-soul | RandomMind | CC0 | 2026-12-26 | None (plays on Defeat screen after stinger) |

### SFX & Stingers (`Final/SFX/`)

| Filename(s) | Source URL | Author | License | Download Date | Edits Made |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `sfx_victory.wav` | https://opengameart.org/content/classic-fanfare-lick | fvcalderan | CC0 | 2026-12-26 | Stereo, trimmed (2.93s→2.08s), −3 dBFS, Vorbis |
| `sfx_defeat.wav` | https://opengameart.org/content/85-short-music-jingles | Kenney | CC0 | 2026-12-26 | Stereo, trimmed (1.38s→1.31s), −3 dBFS, Vorbis |
| `sfx_hit_slash_01..03.wav` | https://opengameart.org/content/battle-sound-effects | Ogrebane | CC0 (multi-lic) | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_hit_blunt_01..03.wav` | https://opengameart.org/content/100-cc0-metal-and-wood-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_hit_pierce_01..03.wav` | https://opengameart.org/content/50-rpg-sound-effects | Kenney | CC0 | 2026-12-26 | Mono, trimmed (02/03 capped 0.38s), −3 dBFS, ADPCM |
| `sfx_death_slime_01..02.wav` | https://opengameart.org/content/rpg-sound-pack | artisticdude | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_death_bone_01..02.wav` | https://opengameart.org/content/bones-rattle | congusbongus | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_death_goblin_01..02.wav` | https://opengameart.org/content/goblins-sound-pack | artisticdude | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_death_player_01..02.wav` | https://opengameart.org/content/male-gruntyelling-sounds | HaelDB | CC0 | 2026-12-26 | Mono, trimmed (capped 0.65s), −3 dBFS, ADPCM |
| `sfx_resist_clink_01..02.wav` | https://opengameart.org/content/rpg-sound-pack | artisticdude | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_crit_crunch_01..02.wav` | https://opengameart.org/content/100-cc0-metal-and-wood-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_overpen_zip_01..02.wav` | https://opengameart.org/content/swishes-sound-pack | artisticdude | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_spawn_unit_01..02.wav` | https://opengameart.org/content/interface-sounds | Kenney | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_ui_click_01..02.wav` | https://opengameart.org/content/interface-sounds | Kenney | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_boss_horn.wav` | https://opengameart.org/content/their-coming-generic-horn-sound | StumpyStrust | CC0 | 2026-12-26 | Mono, capped 5.15s→2.40s w/ 350ms fade, −3 dBFS, ADPCM |
| `sfx_boss_slam.wav` | https://opengameart.org/content/100-cc0-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_boss_summon.wav` | https://opengameart.org/content/80-cc0-rpg-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_boss_death_cry.wav` | https://opengameart.org/content/80-cc0-creature-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_cave_explosion.wav` | https://opengameart.org/content/muffled-distant-explosion | NenadSimic | CC0 | 2026-12-26 | Mono, trimmed 5.14s→1.38s w/ fade, −3 dBFS, ADPCM |
| `sfx_titan_cleave.wav` | https://opengameart.org/content/100-cc0-metal-and-wood-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_telegraph_slam.wav` | https://opengameart.org/content/level-up-power-up-coin-get-13-sounds | wobbleboxx | CC0 | 2026-12-26 | AIF→WAV, mono, rising climax trimmed 0.19s, −3 dBFS, ADPCM |
| `sfx_telegraph_stomp.wav` | https://opengameart.org/content/level-up-power-up-coin-get-13-sounds | wobbleboxx | CC0 | 2026-12-26 | AIF→WAV, mono, rising climax trimmed 0.30s, −3 dBFS, ADPCM |
| `sfx_telegraph_cleave.wav` | https://opengameart.org/content/level-up-power-up-coin-get-13-sounds | wobbleboxx | CC0 | 2026-12-26 | AIF→WAV, mono, rising climax trimmed 0.36s, −3 dBFS, ADPCM |
| `sfx_bow_shot.wav` | https://opengameart.org/content/interface-sounds | Kenney | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_crossbow_shot.wav` | https://opengameart.org/content/100-cc0-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_citadel_alarm.wav` | https://opengameart.org/content/ui-sound-effects-button-clicks-user-feedback-notifications | Robin Lamb | CC0 | 2026-12-26 | Mono, trimmed 1.77s→0.43s, −3 dBFS, ADPCM |
| `sfx_energy_denied.wav` | https://opengameart.org/content/interface-sounds | Kenney | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_wave_start.wav` | https://opengameart.org/content/100-cc0-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed 1.19s→0.77s, −3 dBFS, ADPCM |
| `sfx_star_chime.wav` | https://opengameart.org/content/point-bell | HaelDB | CC0 | 2026-12-26 | Mono, trimmed 1.16s→0.77s, boosted 0.083→−3 dBFS, ADPCM |
| `sfx_unlock_fanfare.wav` | https://opengameart.org/content/85-short-music-jingles | Kenney | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_upgrade_anvil.wav` | https://opengameart.org/content/100-cc0-metal-and-wood-sfx | rubberduck | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
| `sfx_gold_coins.wav` | https://opengameart.org/content/rpg-sound-pack | artisticdude | CC0 | 2026-12-26 | Mono, trimmed, fade, −3 dBFS, ADPCM |
