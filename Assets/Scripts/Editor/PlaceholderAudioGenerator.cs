using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class PlaceholderAudioGenerator {
    private const int SampleRate = 22050;
    public const string OutputDirectory = "Assets/_Assets/Audio/Placeholders";

    [MenuItem("Tools/SiegeFront/1. Generate Placeholder Audio")]
    public static void GenerateAllAudio() {
        Directory.CreateDirectory(OutputDirectory);

        SaveWav(Path.Combine(OutputDirectory, "sfx_ui_click.wav"), GenClick());
        SaveWav(Path.Combine(OutputDirectory, "sfx_spawn_unit.wav"), GenSpawn());
        SaveWav(Path.Combine(OutputDirectory, "sfx_hit_slash.wav"), GenSlash());
        SaveWav(Path.Combine(OutputDirectory, "sfx_hit_blunt.wav"), GenBlunt());
        SaveWav(Path.Combine(OutputDirectory, "sfx_hit_pierce.wav"), GenPierce());
        SaveWav(Path.Combine(OutputDirectory, "sfx_unit_death.wav"), GenDeath());
        SaveWav(Path.Combine(OutputDirectory, "sfx_boss_slam.wav"), GenBossSlam());
        SaveWav(Path.Combine(OutputDirectory, "sfx_boss_horn.wav"), GenBossHorn());
        SaveWav(Path.Combine(OutputDirectory, "sfx_boss_summon.wav"), GenBossSummon());
        SaveWav(Path.Combine(OutputDirectory, "sfx_cave_explosion.wav"), GenExplosion());
        SaveWav(Path.Combine(OutputDirectory, "sfx_victory.wav"), GenVictory());
        SaveWav(Path.Combine(OutputDirectory, "sfx_defeat.wav"), GenDefeat());
        SaveWav(Path.Combine(OutputDirectory, "bgm_battle_loop.wav"), GenBattleBgm());

        AssetDatabase.Refresh();
        Debug.Log($"[PlaceholderAudioGenerator] Generated 13 placeholder WAV files in {OutputDirectory}");
    }

    private static float[] GenClick() {
        int n = (int)(SampleRate * 0.06f);
        float[] s = new float[n];
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 55f);
            float f = 950f - 350f * (t / 0.06f);
            s[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.45f;
        }
        return s;
    }

    private static float[] GenSpawn() {
        int n = (int)(SampleRate * 0.16f);
        float[] s = new float[n];
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 22f);
            float drum = Mathf.Sin(2f * Mathf.PI * (140f - 60f * (t / 0.16f)) * t);
            float ping = Mathf.Sin(2f * Mathf.PI * (320f + 240f * (t / 0.16f)) * t) * 0.4f;
            s[i] = (drum + ping) * env * 0.42f;
        }
        return s;
    }

    private static float[] GenSlash() {
        int n = (int)(SampleRate * 0.12f);
        float[] s = new float[n];
        var rng = new System.Random(101);
        float lp = 0f;
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 30f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.45f + noise * 0.55f;
            float hp = noise - lp;
            float ring = Mathf.Sin(2f * Mathf.PI * (1400f - 600f * (t / 0.12f)) * t) * 0.35f;
            s[i] = (hp * 0.65f + ring) * env * 0.45f;
        }
        return s;
    }

    private static float[] GenBlunt() {
        int n = (int)(SampleRate * 0.15f);
        float[] s = new float[n];
        var rng = new System.Random(202);
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 25f);
            float f = 170f * Mathf.Exp(-t * 14f) + 45f;
            float body = Mathf.Sin(2f * Mathf.PI * f * t);
            float thwack = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 80f) * 0.4f;
            s[i] = Mathf.Clamp((body + thwack) * env * 0.55f, -0.95f, 0.95f);
        }
        return s;
    }

    private static float[] GenPierce() {
        int n = (int)(SampleRate * 0.11f);
        float[] s = new float[n];
        var rng = new System.Random(303);
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 36f);
            float f = 1150f - 700f * (t / 0.11f);
            float twang = Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * (f * 2.1f) * t);
            float air = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 60f) * 0.25f;
            s[i] = (twang * 0.7f + air) * env * 0.4f;
        }
        return s;
    }

    private static float[] GenDeath() {
        int n = (int)(SampleRate * 0.22f);
        float[] s = new float[n];
        var rng = new System.Random(404);
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 16f);
            float f = 320f * Mathf.Exp(-t * 8f) + 65f;
            float tone = Mathf.Sin(2f * Mathf.PI * f * t);
            float puff = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 24f) * 0.3f;
            s[i] = (tone * 0.75f + puff) * env * 0.42f;
        }
        return s;
    }

    private static float[] GenBossSlam() {
        int n = (int)(SampleRate * 0.45f);
        float[] s = new float[n];
        var rng = new System.Random(505);
        float lp = 0f;
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 8.5f);
            float f = 115f * Mathf.Exp(-t * 9f) + 38f;
            float sub = Mathf.Sin(2f * Mathf.PI * f * t);
            float rumbleRaw = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.85f + rumbleRaw * 0.15f;
            s[i] = Mathf.Clamp((sub * 0.8f + lp * 0.9f) * env * 0.65f, -0.95f, 0.95f);
        }
        return s;
    }

    private static float[] GenBossHorn() {
        int n = (int)(SampleRate * 0.7f);
        float[] s = new float[n];
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float attack = Mathf.Min(1f, t / 0.08f);
            float decay = t > 0.45f ? Mathf.Exp(-(t - 0.45f) * 8f) : 1f;
            float env = attack * decay;
            float vib = 1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
            float f1 = 165f * vib;
            float f2 = 247.5f * vib;
            float w = BrassWave(f1, t) * 0.65f + BrassWave(f2, t) * 0.45f;
            s[i] = Mathf.Clamp(w * env * 0.42f, -0.95f, 0.95f);
        }
        return s;
    }

    private static float BrassWave(float f, float t) {
        return 0.6f * Mathf.Sin(2f * Mathf.PI * f * t)
             + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t)
             + 0.15f * Mathf.Sin(6f * Mathf.PI * f * t);
    }

    private static float[] GenBossSummon() {
        int n = (int)(SampleRate * 0.55f);
        float[] s = new float[n];
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Sin(Mathf.PI * (t / 0.55f));
            float sweep = 180f + 220f * (t / 0.55f);
            float lfo = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 14f * t);
            float w = Mathf.Sin(2f * Mathf.PI * sweep * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * (sweep * 1.189f) * t) * 0.4f;
            s[i] = w * env * lfo * 0.45f;
        }
        return s;
    }

    private static float[] GenExplosion() {
        int n = (int)(SampleRate * 0.9f);
        float[] s = new float[n];
        var rng = new System.Random(707);
        float lp = 0f;
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 4.2f);
            float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.88f + raw * 0.12f;
            float boom = Mathf.Sin(2f * Mathf.PI * (90f * Mathf.Exp(-t * 5f) + 32f) * t);
            s[i] = Mathf.Clamp((lp * 1.2f + boom * 0.65f) * env * 0.65f, -0.95f, 0.95f);
        }
        return s;
    }

    private static float[] GenVictory() {
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
        float[] starts = { 0f, 0.12f, 0.24f, 0.36f };
        int n = (int)(SampleRate * 0.85f);
        float[] s = new float[n];
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float sum = 0f;
            for (int k = 0; k < notes.Length; k++) {
                if (t < starts[k]) continue;
                float nt = t - starts[k];
                float env = Mathf.Exp(-nt * (k == 3 ? 4.5f : 8f)) * Mathf.Min(1f, nt / 0.015f);
                sum += (Mathf.Sin(2f * Mathf.PI * notes[k] * nt) * 0.7f
                     + Mathf.Sin(4f * Mathf.PI * notes[k] * nt) * 0.2f) * env;
            }
            s[i] = Mathf.Clamp(sum * 0.38f, -0.95f, 0.95f);
        }
        return s;
    }

    private static float[] GenDefeat() {
        float[] notes = { 440.0f, 392.0f, 349.23f, 293.66f };
        float[] starts = { 0f, 0.15f, 0.30f, 0.45f };
        int n = (int)(SampleRate * 0.85f);
        float[] s = new float[n];
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            float sum = 0f;
            for (int k = 0; k < notes.Length; k++) {
                if (t < starts[k]) continue;
                float nt = t - starts[k];
                float env = Mathf.Exp(-nt * (k == 3 ? 4f : 7.5f)) * Mathf.Min(1f, nt / 0.02f);
                sum += Mathf.Sin(2f * Mathf.PI * notes[k] * nt) * env;
            }
            s[i] = Mathf.Clamp(sum * 0.4f, -0.95f, 0.95f);
        }
        return s;
    }

    private static float[] GenBattleBgm() {
        const float duration = 8.0f;
        int n = (int)(SampleRate * duration);
        float[] s = new float[n];
        float[] bassFreqs = { 146.83f, 116.54f, 130.81f, 110.00f };
        float[] melNotes = {
            293.66f, 349.23f, 440.00f, 392.00f, 349.23f, 329.63f, 293.66f, 220.00f,
            293.66f, 349.23f, 440.00f, 523.25f, 440.00f, 392.00f, 349.23f, 329.63f
        };
        for (int i = 0; i < n; i++) {
            float t = i / (float)SampleRate;
            int bar = Math.Min(3, (int)(t / 2.0f));
            float beatT = t % 0.5f;
            int step = Math.Min(15, (int)(t / 0.5f));

            float bassEnv = Mathf.Exp(-beatT * 4.5f) * Mathf.Min(1f, beatT / 0.02f);
            float bf = bassFreqs[bar];
            float bass = (Mathf.Sin(2f * Mathf.PI * bf * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * bf * t)) * bassEnv * 0.22f;

            float melEnv = Mathf.Exp(-beatT * 6.5f) * Mathf.Min(1f, beatT / 0.015f);
            float mf = melNotes[step];
            float mel = (Mathf.Sin(2f * Mathf.PI * mf * t) * 0.75f + Mathf.Sin(4f * Mathf.PI * mf * t) * 0.15f) * melEnv * 0.16f;

            float drum = Mathf.Sin(2f * Mathf.PI * (90f * Mathf.Exp(-beatT * 28f)) * beatT) * Mathf.Exp(-beatT * 20f) * 0.15f;
            s[i] = Mathf.Clamp(bass + mel + drum, -0.8f, 0.8f);
        }
        return s;
    }

    private static void SaveWav(string path, float[] samples) {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        int dataSize = samples.Length * 2;
        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataSize);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        bw.Write(dataSize);
        for (int i = 0; i < samples.Length; i++) {
            short v = (short)Mathf.Clamp(samples[i] * 32767f, -32767f, 32767f);
            bw.Write(v);
        }
    }
}

