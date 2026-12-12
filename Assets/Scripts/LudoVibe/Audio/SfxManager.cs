using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public enum SfxId
    {
        Click,
        Dice,
        Step,
        Capture,
        Safe,
        Coin,
        Ladder,
        Snake,
        Tick,
        Win,
        Six,
        FinishToken,
        Invalid
    }

    /// <summary>
    /// Synthesized PCM audio manager (no external audio assets required) with fade envelopes and static gain controls.
    /// </summary>
    public sealed class SfxManager : MonoBehaviour
    {
        public static SfxManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [SerializeField] private float sfxGain = 0.85f;
        [SerializeField] private float musicGain = 0.55f;
        [SerializeField] private bool soundEnabled = true;

        private AudioSource _sfxSource;
        private AudioSource _ambientSource;
        private readonly Dictionary<SfxId, AudioClip> _clips = new Dictionary<SfxId, AudioClip>();
        private const int SampleRate = 44100;

        public float SfxGain => sfxGain;
        public float MusicGain => musicGain;
        public bool SoundEnabled => soundEnabled;
        public AudioSource SfxAudioSource => _sfxSource;
        public AudioSource AmbientAudioSource => _ambientSource;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.playOnAwake = false;
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;

            BuildAllClips();
            StartAmbientBed();
        }

        public void ApplySettings(bool enabled, float musicVol, float sfxVol)
        {
            soundEnabled = enabled;
            musicGain = Mathf.Clamp01(musicVol);
            sfxGain = Mathf.Clamp01(sfxVol);
            if (_ambientSource != null)
            {
                _ambientSource.volume = soundEnabled ? musicGain * 0.14f : 0f;
            }
        }

        public void Play(SfxId id, float pitchJitter = 0.05f)
        {
            if (!soundEnabled || _sfxSource == null) return;
            if (!_clips.TryGetValue(id, out var clip) || clip == null) return;
            _sfxSource.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            _sfxSource.PlayOneShot(clip, sfxGain);
        }

        private void StartAmbientBed()
        {
            var bed = GenerateAmbientBed(4.0f);
            _ambientSource.clip = bed;
            _ambientSource.volume = soundEnabled ? musicGain * 0.14f : 0f;
            _ambientSource.Play();
        }

        private void BuildAllClips()
        {
            _clips[SfxId.Click]   = GenerateClick();
            _clips[SfxId.Dice]    = GenerateDiceRattle();
            _clips[SfxId.Step]    = GenerateToneSlide(440f, 580f, 0.075f, 0.24f, Wave.Sine);
            _clips[SfxId.Capture] = GenerateCapture();
            _clips[SfxId.Safe]    = GenerateChordSequence(new[] { 587.33f, 880f }, 0.095f, 0.24f, Wave.Triangle);
            _clips[SfxId.Coin]    = GenerateChordSequence(new[] { 987.77f, 1318.51f }, 0.11f, 0.26f, Wave.Sine);
            _clips[SfxId.Ladder]  = GenerateChordSequence(new[] { 440f, 554.37f, 659.25f, 880f }, 0.085f, 0.24f, Wave.Triangle);
            _clips[SfxId.Snake]   = GenerateToneSlide(620f, 160f, 0.38f, 0.22f, Wave.Saw);
            _clips[SfxId.Tick]    = GenerateToneSlide(780f, 700f, 0.032f, 0.18f, Wave.Triangle);
            _clips[SfxId.Win]     = GenerateChordSequence(new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.14f, 0.28f, Wave.Triangle);
            _clips[SfxId.Six]         = GenerateChordSequence(new[] { 659.25f, 880f, 1174.66f }, 0.065f, 0.24f, Wave.Triangle);
            _clips[SfxId.FinishToken] = GenerateChordSequence(new[] { 587.33f, 783.99f, 1174.66f }, 0.08f, 0.26f, Wave.Sine);
            _clips[SfxId.Invalid]     = GenerateToneSlide(220f, 140f, 0.12f, 0.22f, Wave.Saw);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var clip in _clips.Values)
            {
                if (clip != null) Destroy(clip);
            }
            _clips.Clear();
            if (_ambientSource != null && _ambientSource.clip != null)
            {
                Destroy(_ambientSource.clip);
                _ambientSource.clip = null;
            }
        }

        private enum Wave { Sine, Triangle, Square, Saw }

        private static float SampleWave(Wave w, float phase)
        {
            float p = phase - Mathf.Floor(phase);
            switch (w)
            {
                case Wave.Triangle: return 1f - 4f * Mathf.Abs(p - 0.5f);
                case Wave.Square:   return p < 0.5f ? 0.7f : -0.7f;
                case Wave.Saw:      return (2f * p - 1f) * 0.65f;
                default:            return Mathf.Sin(p * Mathf.PI * 2f);
            }
        }

        private static void ApplyFade(float[] data, float fadeSeconds = 0.005f)
        {
            int fadeSamples = Mathf.Min(data.Length / 2, Mathf.Max(1, Mathf.RoundToInt(fadeSeconds * SampleRate)));
            for (int i = 0; i < fadeSamples; i++)
            {
                float env = i / (float)fadeSamples;
                data[i] *= env;
                data[data.Length - 1 - i] *= env;
            }
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            ApplyFade(data);
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateClick()
        {
            int len = Mathf.RoundToInt(0.055f * SampleRate);
            var data = new float[len];
            float phase = 0f;
            var rng = new System.Random(42);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float freq = Mathf.Lerp(540f, 720f, t);
                phase += freq / SampleRate;
                float tone = SampleWave(Wave.Triangle, phase) * 0.20f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.06f * (1f - t);
                data[i] = (tone + noise) * (1f - t);
            }
            return MakeClip("SFX_Click", data);
        }

        private static AudioClip GenerateDiceRattle()
        {
            int len = Mathf.RoundToInt(0.28f * SampleRate);
            var data = new float[len];
            float[] freqs = { 280f, 410f, 320f, 490f };
            for (int hit = 0; hit < 4; hit++)
            {
                int start = Mathf.RoundToInt(hit * 0.062f * SampleRate);
                int hitLen = Mathf.RoundToInt(0.048f * SampleRate);
                float phase = 0f;
                for (int i = 0; i < hitLen && start + i < len; i++)
                {
                    float u = i / (float)hitLen;
                    float f = Mathf.Lerp(freqs[hit], freqs[hit] * 0.72f, u);
                    phase += f / SampleRate;
                    data[start + i] += SampleWave(Wave.Square, phase) * 0.16f * (1f - u);
                }
            }
            return MakeClip("SFX_Dice", data);
        }

        private static AudioClip GenerateCapture()
        {
            int len = Mathf.RoundToInt(0.24f * SampleRate);
            var data = new float[len];
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float sec = i / (float)SampleRate;
                if (sec < 0.14f)
                {
                    float u = sec / 0.14f;
                    p1 += Mathf.Lerp(280f, 100f, u) / SampleRate;
                    data[i] += SampleWave(Wave.Saw, p1) * 0.24f * (1f - u);
                }
                if (sec >= 0.065f)
                {
                    float u = (sec - 0.065f) / 0.175f;
                    p2 += Mathf.Lerp(640f, 880f, u) / SampleRate;
                    data[i] += SampleWave(Wave.Triangle, p2) * 0.24f * (1f - u);
                }
            }
            return MakeClip("SFX_Capture", data);
        }

        private static AudioClip GenerateToneSlide(float fStart, float fEnd, float duration, float vol, Wave wave)
        {
            int len = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float f = Mathf.Lerp(fStart, fEnd, u);
                phase += f / SampleRate;
                data[i] = SampleWave(wave, phase) * vol * Mathf.Pow(1f - u, 0.7f);
            }
            return MakeClip($"SFX_{fStart:0}", data);
        }

        private static AudioClip GenerateChordSequence(float[] notes, float noteStep, float vol, Wave wave)
        {
            float totalSec = notes.Length * noteStep + 0.14f;
            int len = Mathf.RoundToInt(totalSec * SampleRate);
            var data = new float[len];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(n * noteStep * SampleRate);
                int noteLen = Mathf.RoundToInt((noteStep + 0.12f) * SampleRate);
                float phase = 0f;
                for (int i = 0; i < noteLen && start + i < len; i++)
                {
                    float u = i / (float)noteLen;
                    phase += notes[n] / SampleRate;
                    float env = Mathf.Min(1f, i / (0.008f * SampleRate)) * (1f - u * 0.92f);
                    data[start + i] += SampleWave(wave, phase) * vol * env;
                }
            }
            for (int i = 0; i < len; i++) data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);
            return MakeClip("SFX_Chord", data);
        }

        private static AudioClip GenerateAmbientBed(float duration)
        {
            int len = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[len];
            var rng = new System.Random(108);
            float brown = 0f;
            for (int i = 0; i < len; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.985f + white * 0.045f, -0.6f, 0.6f);
                float t = i / (float)len;
                float swell = Mathf.Sin(t * Mathf.PI * 2f) * 0.08f;
                float pad = (Mathf.Sin(i / (float)SampleRate * Mathf.PI * 2f * 130.81f) * 0.05f
                           + Mathf.Sin(i / (float)SampleRate * Mathf.PI * 2f * 196.00f) * 0.035f) * (0.65f + 0.35f * swell);
                data[i] = (brown * 0.25f + pad);
            }
            // Seamless crossfade loop ends
            int xfade = Mathf.RoundToInt(0.2f * SampleRate);
            for (int i = 0; i < xfade; i++)
            {
                float w = i / (float)xfade;
                data[i] = Mathf.Lerp(data[len - xfade + i], data[i], w);
            }
            return MakeClip("Ambient_Bed", data);
        }
    }
}
