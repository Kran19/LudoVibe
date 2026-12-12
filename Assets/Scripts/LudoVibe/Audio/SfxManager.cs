using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    public enum MusicTrack
    {
        Lobby,
        Gameplay
    }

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
        Invalid,
        TurnStart,
        TimerWarn,
        Forfeit,
        ModalOpen,
        ModalClose,
        Emoji,
        Equip
    }

    /// <summary>
    /// Self-contained procedural PCM music &amp; polyphonic SFX engine (zero external asset dependencies).
    /// Supports dual-source crossfading Lobby/Gameplay soundtracks, pause mellowing, stinger ducking,
    /// and a 6-voice SFX pool so overlapping sounds retain independent pitch.
    /// </summary>
    public sealed class SfxManager : MonoBehaviour
    {
        public static SfxManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [SerializeField] private float sfxGain = 0.85f;
        [SerializeField] private float musicGain = 0.55f;
        [SerializeField] private bool soundEnabled = true;

        private const int SampleRate = 44100;
        private const int SfxPoolSize = 6;
        private const float MusicMasterScale = 0.44f;
        private const float MusicCrossfadeSeconds = 0.65f;

        private readonly AudioSource[] _sfxPool = new AudioSource[SfxPoolSize];
        private int _sfxCursor;
        private AudioSource _sfxSource;
        private AudioSource _musicSourceA;
        private AudioSource _musicSourceB;
        private bool _usingSourceA = true;
        private float _crossfadeT = 1f; // 1 = fully faded onto active source

        private float _pauseScale = 1f;
        private float _pauseTarget = 1f;
        private float _duckScale = 1f;
        private float _duckHoldTimer;

        private MusicTrack _currentTrack = MusicTrack.Lobby;
        private readonly Dictionary<SfxId, AudioClip> _clips = new Dictionary<SfxId, AudioClip>();
        private readonly Dictionary<MusicTrack, AudioClip> _musicClips = new Dictionary<MusicTrack, AudioClip>();
        private readonly Dictionary<SfxId, float> _lastPlayedTime = new Dictionary<SfxId, float>();

        public float SfxGain => sfxGain;
        public float MusicGain => musicGain;
        public bool SoundEnabled => soundEnabled;
        public MusicTrack CurrentMusicTrack => _currentTrack;
        public AudioSource SfxAudioSource => _sfxSource;
        public AudioSource AmbientAudioSource => _usingSourceA ? _musicSourceA : _musicSourceB;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            for (int i = 0; i < SfxPoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.priority = 128;
                _sfxPool[i] = src;
            }
            _sfxSource = _sfxPool[0];

            _musicSourceA = CreateMusicSource(true);
            _musicSourceB = CreateMusicSource(false);

            BuildAllClips();
            BuildMusicTracks();
            SetMusicTrack(MusicTrack.Lobby, immediate: true);
        }

        private AudioSource CreateMusicSource(bool primary)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.priority = primary ? 32 : 48;
            src.volume = 0f;
            return src;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            if (_crossfadeT < 1f)
                _crossfadeT = Mathf.MoveTowards(_crossfadeT, 1f, dt / MusicCrossfadeSeconds);

            if (!Mathf.Approximately(_pauseScale, _pauseTarget))
                _pauseScale = Mathf.MoveTowards(_pauseScale, _pauseTarget, dt * 3.5f);

            if (_duckHoldTimer > 0f)
            {
                _duckHoldTimer = Mathf.Max(0f, _duckHoldTimer - dt);
            }
            else if (_duckScale < 1f)
            {
                _duckScale = Mathf.MoveTowards(_duckScale, 1f, dt * 1.15f);
            }

            UpdateMusicVolumes();
        }

        public void ApplySettings(bool enabled, float musicVol, float sfxVol)
        {
            soundEnabled = enabled;
            musicGain = Mathf.Clamp01(musicVol);
            sfxGain = Mathf.Clamp01(sfxVol);
            UpdateMusicVolumes();
        }

        public void SetPausedMellow(bool paused)
        {
            _pauseTarget = paused ? 0.42f : 1f;
            UpdateMusicVolumes();
        }

        public void SetMusicTrack(MusicTrack track, bool immediate = false)
        {
            if (!_musicClips.TryGetValue(track, out var clip) || clip == null) return;

            var active = AmbientAudioSource;
            if (_currentTrack == track && active != null && active.clip == clip && active.isPlaying)
            {
                if (immediate) _crossfadeT = 1f;
                UpdateMusicVolumes();
                return;
            }

            _currentTrack = track;

            if (immediate || active == null || !active.isPlaying)
            {
                _usingSourceA = true;
                _musicSourceB.Stop();
                _musicSourceB.volume = 0f;
                _musicSourceA.clip = clip;
                _musicSourceA.time = 0f;
                _musicSourceA.Play();
                _crossfadeT = 1f;
                UpdateMusicVolumes();
                return;
            }

            // Crossfade smoothly to the alternate music source
            _usingSourceA = !_usingSourceA;
            var incoming = _usingSourceA ? _musicSourceA : _musicSourceB;
            incoming.clip = clip;
            incoming.time = 0f;
            incoming.volume = 0f;
            incoming.Play();
            _crossfadeT = 0f;
            UpdateMusicVolumes();
        }

        public void Play(SfxId id, float pitchJitter = 0.05f)
        {
            if (!soundEnabled || _sfxPool[0] == null) return;
            if (!_clips.TryGetValue(id, out var clip) || clip == null) return;

            float now = Time.unscaledTime;
            float minGap = (id == SfxId.Tick || id == SfxId.Step || id == SfxId.TimerWarn) ? 0.015f : 0.025f;
            if (_lastPlayedTime.TryGetValue(id, out float prev) && (now - prev) < minGap)
                return;
            _lastPlayedTime[id] = now;

            var src = AcquireVoice();
            if (src == null) return;
            float jitter = pitchJitter > 0f ? UnityEngine.Random.Range(-pitchJitter, pitchJitter) : 0f;
            src.pitch = Mathf.Clamp(1f + jitter, 0.7f, 1.4f);
            src.PlayOneShot(clip, sfxGain);

            // Briefly duck music for big celebratory or dramatic gameplay stingers
            if (id == SfxId.Win) TriggerMusicDuck(0.24f, 0.85f);
            else if (id == SfxId.FinishToken || id == SfxId.Capture || id == SfxId.Ladder || id == SfxId.Snake || id == SfxId.Forfeit)
                TriggerMusicDuck(0.48f, 0.25f);
        }

        public AudioClip GetClip(SfxId id) => _clips.TryGetValue(id, out var c) ? c : null;
        public AudioClip GetMusicClip(MusicTrack track) => _musicClips.TryGetValue(track, out var c) ? c : null;

        private AudioSource AcquireVoice()
        {
            for (int i = 0; i < SfxPoolSize; i++)
            {
                int idx = (_sfxCursor + i) % SfxPoolSize;
                if (_sfxPool[idx] != null && !_sfxPool[idx].isPlaying)
                {
                    _sfxCursor = (idx + 1) % SfxPoolSize;
                    return _sfxPool[idx];
                }
            }
            var fallback = _sfxPool[_sfxCursor];
            _sfxCursor = (_sfxCursor + 1) % SfxPoolSize;
            return fallback;
        }

        private void TriggerMusicDuck(float duckTarget, float holdSeconds)
        {
            _duckScale = Mathf.Min(_duckScale, Mathf.Clamp(duckTarget, 0.1f, 1f));
            _duckHoldTimer = Mathf.Max(_duckHoldTimer, holdSeconds);
            UpdateMusicVolumes();
        }

        private void UpdateMusicVolumes()
        {
            float baseVol = soundEnabled ? musicGain * MusicMasterScale * _pauseScale * _duckScale : 0f;
            var active = _usingSourceA ? _musicSourceA : _musicSourceB;
            var outgoing = _usingSourceA ? _musicSourceB : _musicSourceA;

            if (active != null)
            {
                float inW = Mathf.Sin(_crossfadeT * Mathf.PI * 0.5f);
                active.volume = baseVol * inW;
            }
            if (outgoing != null)
            {
                if (_crossfadeT >= 1f)
                {
                    outgoing.volume = 0f;
                    if (outgoing.isPlaying) outgoing.Stop();
                }
                else
                {
                    float outW = Mathf.Cos(_crossfadeT * Mathf.PI * 0.5f);
                    outgoing.volume = baseVol * outW;
                }
            }
        }

        private void BuildMusicTracks()
        {
            _musicClips[MusicTrack.Lobby] = GenerateLobbyTheme();
            _musicClips[MusicTrack.Gameplay] = GenerateGameplayTheme();
        }

        private void BuildAllClips()
        {
            _clips[SfxId.Click]       = GenerateClick();
            _clips[SfxId.Dice]        = GenerateDiceRattle();
            _clips[SfxId.Step]        = GenerateStepHop();
            _clips[SfxId.Capture]     = GenerateCapture();
            _clips[SfxId.Safe]        = GenerateSafeChime();
            _clips[SfxId.Coin]        = GenerateCoinChime();
            _clips[SfxId.Ladder]      = GenerateLadderRun();
            _clips[SfxId.Snake]       = GenerateSnakeSlide();
            _clips[SfxId.Tick]        = GenerateDiceTick();
            _clips[SfxId.Win]         = GenerateWinFanfare();
            _clips[SfxId.Six]         = GenerateSixSparkle();
            _clips[SfxId.FinishToken] = GenerateFinishToken();
            _clips[SfxId.Invalid]     = GenerateInvalidKnock();
            _clips[SfxId.TurnStart]   = GenerateTurnStart();
            _clips[SfxId.TimerWarn]   = GenerateTimerWarn();
            _clips[SfxId.Forfeit]     = GenerateForfeit();
            _clips[SfxId.ModalOpen]   = GenerateModalPop(true);
            _clips[SfxId.ModalClose]  = GenerateModalPop(false);
            _clips[SfxId.Emoji]       = GenerateEmojiPop();
            _clips[SfxId.Equip]       = GenerateEquipSnap();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var clip in _clips.Values)
            {
                if (clip != null) Destroy(clip);
            }
            _clips.Clear();
            foreach (var clip in _musicClips.Values)
            {
                if (clip != null) Destroy(clip);
            }
            _musicClips.Clear();
        }

        // ==================== SYNTHESIS HELPERS ====================

        private static float MidiToFreq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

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

        private static void SoftLimitAndNormalize(float[] data, float targetPeak)
        {
            float peak = 0.0001f;
            for (int i = 0; i < data.Length; i++)
            {
                // Soft saturation keeps transients warm without harsh clipping
                float x = data[i];
                float soft = x / (1f + 0.35f * Mathf.Abs(x));
                data[i] = soft;
                float a = Mathf.Abs(soft);
                if (a > peak) peak = a;
            }
            float gain = Mathf.Min(1.5f, targetPeak / peak);
            for (int i = 0; i < data.Length; i++)
                data[i] = Mathf.Clamp(data[i] * gain, -0.96f, 0.96f);
        }

        private static AudioClip MakeClip(string name, float[] data, bool applyEdgeFade = true)
        {
            SoftLimitAndNormalize(data, 0.82f);
            if (applyEdgeFade) ApplyFade(data, 0.005f);
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void AddMarimbaNote(float[] data, float startSec, int midi, float durSec, float amp, bool wrapLoop)
        {
            float f = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startSec * SampleRate);
            int len = Mathf.RoundToInt(durSec * SampleRate);
            int atk = Mathf.Max(1, Mathf.RoundToInt(0.004f * SampleRate));
            float p1 = 0f, p2 = 0f, p4 = 0f;

            for (int i = 0; i < len; i++)
            {
                int idx = wrapLoop ? ((start + i) % data.Length + data.Length) % data.Length : (start + i);
                if (!wrapLoop && (idx < 0 || idx >= data.Length)) continue;

                float t = i / (float)SampleRate;
                float env = (i < atk ? i / (float)atk : 1f) * Mathf.Exp(-t * (5.8f / Mathf.Max(0.12f, durSec)));
                float clickEnv = Mathf.Exp(-t * 36f);

                p1 += f / SampleRate;
                p2 += (f * 2f) / SampleRate;
                p4 += (f * 3.98f) / SampleRate;

                float sample = Mathf.Sin(p1 * Mathf.PI * 2f) * 0.78f
                             + Mathf.Sin(p2 * Mathf.PI * 2f) * 0.22f
                             + Mathf.Sin(p4 * Mathf.PI * 2f) * 0.16f * clickEnv;
                data[idx] += sample * amp * env;
            }
        }

        private static void AddPadChord(float[] data, float startSec, int[] midis, float durSec, float amp, bool wrapLoop)
        {
            int start = Mathf.RoundToInt(startSec * SampleRate);
            int len = Mathf.RoundToInt(durSec * SampleRate);
            int atk = Mathf.Max(1, Mathf.RoundToInt(0.08f * SampleRate));
            int rel = Mathf.Max(1, Mathf.RoundToInt(0.16f * SampleRate));

            float[] phases = new float[midis.Length];
            float[] freqs = new float[midis.Length];
            for (int n = 0; n < midis.Length; n++) freqs[n] = MidiToFreq(midis[n]);

            for (int i = 0; i < len; i++)
            {
                int idx = wrapLoop ? ((start + i) % data.Length + data.Length) % data.Length : (start + i);
                if (!wrapLoop && (idx < 0 || idx >= data.Length)) continue;

                float env = 1f;
                if (i < atk) env = i / (float)atk;
                else if (i > len - rel) env = Mathf.Max(0f, (len - i) / (float)rel);

                float sum = 0f;
                for (int n = 0; n < midis.Length; n++)
                {
                    phases[n] += freqs[n] / SampleRate;
                    sum += Mathf.Sin(phases[n] * Mathf.PI * 2f) * 0.72f
                         + Mathf.Sin(phases[n] * Mathf.PI * 4f) * 0.14f;
                }
                data[idx] += (sum / Mathf.Max(1, midis.Length)) * amp * env;
            }
        }

        private static void AddBassNote(float[] data, float startSec, int midi, float durSec, float amp, bool wrapLoop)
        {
            float f = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startSec * SampleRate);
            int len = Mathf.RoundToInt(durSec * SampleRate);
            int atk = Mathf.Max(1, Mathf.RoundToInt(0.005f * SampleRate));
            float p1 = 0f, p2 = 0f;

            for (int i = 0; i < len; i++)
            {
                int idx = wrapLoop ? ((start + i) % data.Length + data.Length) % data.Length : (start + i);
                if (!wrapLoop && (idx < 0 || idx >= data.Length)) continue;

                float t = i / (float)SampleRate;
                float env = (i < atk ? i / (float)atk : 1f) * Mathf.Exp(-t * 4.5f) * Mathf.Clamp01((len - i) / (0.02f * SampleRate));
                p1 += f / SampleRate;
                p2 += (f * 2f) / SampleRate;
                float sample = Mathf.Sin(p1 * Mathf.PI * 2f) * 0.82f + Mathf.Sin(p2 * Mathf.PI * 2f) * 0.24f * Mathf.Exp(-t * 9f);
                data[idx] += sample * amp * env;
            }
        }

        private static void AddSoftKick(float[] data, float startSec, float amp, bool wrapLoop)
        {
            int start = Mathf.RoundToInt(startSec * SampleRate);
            int len = Mathf.RoundToInt(0.085f * SampleRate);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                int idx = wrapLoop ? ((start + i) % data.Length + data.Length) % data.Length : (start + i);
                if (!wrapLoop && (idx < 0 || idx >= data.Length)) continue;

                float u = i / (float)len;
                float freq = Mathf.Lerp(120f, 48f, Mathf.Pow(u, 0.45f));
                phase += freq / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, i / (0.003f * SampleRate)) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.7f);
                data[idx] += Mathf.Sin(phase * Mathf.PI * 2f) * amp * env;
            }
        }

        private static void AddSoftRim(float[] data, float startSec, float amp, bool wrapLoop)
        {
            int start = Mathf.RoundToInt(startSec * SampleRate);
            int len = Mathf.RoundToInt(0.032f * SampleRate);
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < len; i++)
            {
                int idx = wrapLoop ? ((start + i) % data.Length + data.Length) % data.Length : (start + i);
                if (!wrapLoop && (idx < 0 || idx >= data.Length)) continue;

                float u = i / (float)len;
                p1 += Mathf.Lerp(920f, 560f, u) / SampleRate;
                p2 += Mathf.Lerp(1480f, 940f, u) / SampleRate;
                float env = Mathf.Pow(1f - u, 2.2f);
                data[idx] += (Mathf.Sin(p1 * Mathf.PI * 2f) * 0.7f + Mathf.Sin(p2 * Mathf.PI * 2f) * 0.35f) * amp * env;
            }
        }

        private static void AddShaker(float[] data, float startSec, float amp, System.Random rng, bool wrapLoop)
        {
            int start = Mathf.RoundToInt(startSec * SampleRate);
            int len = Mathf.RoundToInt(0.026f * SampleRate);
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                int idx = wrapLoop ? ((start + i) % data.Length + data.Length) % data.Length : (start + i);
                if (!wrapLoop && (idx < 0 || idx >= data.Length)) continue;

                float u = i / (float)len;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = (w - prev) * 0.5f; // Crisp bright high-passed brush
                prev = w;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Pow(1f - u, 1.2f);
                data[idx] += hp * amp * env;
            }
        }

        // ==================== MUSIC COMPOSITIONS ====================

        private static AudioClip GenerateLobbyTheme()
        {
            // Cheerful 104 BPM C-major casual boardgame groove (4 bars = 9.2308s exact loop)
            const float bpm = 104f;
            float eighth = 60f / bpm * 0.5f;
            float bar = eighth * 8f;
            int totalSamples = Mathf.RoundToInt(bar * 4f * SampleRate);
            var data = new float[totalSamples];
            var rng = new System.Random(707);

            // Warm electric-piano pads: C - G - Am - F
            AddPadChord(data, bar * 0f, new[] { 60, 64, 67 }, bar, 0.14f, true);
            AddPadChord(data, bar * 1f, new[] { 59, 62, 67 }, bar, 0.14f, true);
            AddPadChord(data, bar * 2f, new[] { 57, 60, 64 }, bar, 0.14f, true);
            AddPadChord(data, bar * 3f, new[] { 57, 60, 65 }, bar, 0.14f, true);

            // Bouncy bassline per bar (MIDI notes: C2=36, G2=43, A2=45, F2=41, D2=38, E2=40)
            int[] bassRoots = { 48, 43, 45, 41 };
            int[] bassFifths = { 43, 50, 40, 48 };
            for (int b = 0; b < 4; b++)
            {
                float t0 = b * bar;
                AddBassNote(data, t0 + eighth * 0f, bassRoots[b], eighth * 1.8f, 0.24f, true);
                AddBassNote(data, t0 + eighth * 3f, bassFifths[b], eighth * 1.2f, 0.18f, true);
                AddBassNote(data, t0 + eighth * 4f, bassRoots[b], eighth * 1.6f, 0.22f, true);
                AddBassNote(data, t0 + eighth * 6f, bassFifths[b], eighth * 1.2f, 0.18f, true);
            }

            // Upbeat marimba melody motif across 32 eighth-note steps (0 = rest)
            int[] melody =
            {
                76, 0, 79, 81,  79, 0, 76, 74,   // Bar 1 (C): E5 - G5 A5 G5 - E5 D5
                72, 0, 74, 79,  79, 0, 83, 81,   // Bar 2 (G): C5 - D5 G5 G5 - B5 A5
                79, 0, 76, 81,  79, 0, 76, 72,   // Bar 3 (Am): G5 - E5 A5 G5 - E5 C5
                77, 76, 74, 72, 74, 0, 79, 0     // Bar 4 (F): F5 E5 D5 C5 D5 - G5 -
            };
            for (int s = 0; s < melody.Length; s++)
            {
                if (melody[s] <= 0) continue;
                AddMarimbaNote(data, s * eighth, melody[s], eighth * 1.9f, 0.22f, true);
            }

            // Soft percussion groove
            for (int b = 0; b < 4; b++)
            {
                float t0 = b * bar;
                AddSoftKick(data, t0 + eighth * 0f, 0.22f, true);
                AddSoftRim(data,  t0 + eighth * 2f, 0.11f, true);
                AddSoftKick(data, t0 + eighth * 4f, 0.20f, true);
                AddSoftKick(data, t0 + eighth * 5f, 0.12f, true);
                AddSoftRim(data,  t0 + eighth * 6f, 0.11f, true);
                for (int e = 0; e < 8; e++)
                    AddShaker(data, t0 + eighth * e, (e % 2 == 1) ? 0.055f : 0.025f, rng, true);
            }

            SoftLimitAndNormalize(data, 0.62f);
            // Tiny 4ms seamless splice guard at exact loop edge
            int splice = Mathf.RoundToInt(0.004f * SampleRate);
            for (int i = 0; i < splice; i++)
            {
                float w = i / (float)splice;
                float avg = 0.5f * (data[i] + data[totalSamples - 1 - i]);
                data[i] = Mathf.Lerp(avg, data[i], w);
                data[totalSamples - 1 - i] = Mathf.Lerp(avg, data[totalSamples - 1 - i], w);
            }

            var clip = AudioClip.Create("Music_Lobby_104BPM", totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateGameplayTheme()
        {
            // Energetic yet warm 112 BPM Am - F - C - G gameplay marimba groove (4 bars = 8.5714s)
            const float bpm = 112f;
            float eighth = 60f / bpm * 0.5f;
            float bar = eighth * 8f;
            int totalSamples = Mathf.RoundToInt(bar * 4f * SampleRate);
            var data = new float[totalSamples];
            var rng = new System.Random(909);

            // Airy harmonic pads
            AddPadChord(data, bar * 0f, new[] { 57, 60, 64, 67 }, bar, 0.12f, true); // Am7
            AddPadChord(data, bar * 1f, new[] { 57, 60, 64, 65 }, bar, 0.12f, true); // Fmaj7
            AddPadChord(data, bar * 2f, new[] { 55, 60, 64, 67 }, bar, 0.12f, true); // C
            AddPadChord(data, bar * 3f, new[] { 55, 59, 62, 64 }, bar, 0.12f, true); // G6

            // Playful driving marimba arpeggio pattern per bar
            int[][] arpBars =
            {
                new[] { 69, 72, 76, 79, 76, 72, 79, 76 }, // Am
                new[] { 65, 69, 72, 76, 72, 69, 76, 72 }, // F
                new[] { 72, 76, 79, 84, 79, 76, 79, 72 }, // C
                new[] { 67, 71, 74, 76, 74, 71, 74, 79 }  // G
            };
            int[] bassRoots = { 45, 41, 48, 43 };
            int[] bassFifths = { 40, 48, 43, 50 };

            for (int b = 0; b < 4; b++)
            {
                float t0 = b * bar;
                for (int e = 0; e < 8; e++)
                {
                    float vel = (e == 0 || e == 3 || e == 6) ? 0.19f : 0.13f;
                    AddMarimbaNote(data, t0 + e * eighth, arpBars[b][e], eighth * 1.6f, vel, true);
                    AddShaker(data, t0 + e * eighth, (e % 2 == 1) ? 0.055f : 0.025f, rng, true);
                }

                AddBassNote(data, t0 + eighth * 0f, bassRoots[b], eighth * 1.5f, 0.23f, true);
                AddBassNote(data, t0 + eighth * 2f, bassRoots[b] + 12, eighth * 0.9f, 0.15f, true);
                AddBassNote(data, t0 + eighth * 4f, bassFifths[b], eighth * 1.5f, 0.21f, true);
                AddBassNote(data, t0 + eighth * 6f, bassRoots[b], eighth * 1.2f, 0.19f, true);

                AddSoftKick(data, t0 + eighth * 0f, 0.23f, true);
                AddSoftRim(data,  t0 + eighth * 2f, 0.12f, true);
                AddSoftKick(data, t0 + eighth * 4f, 0.22f, true);
                AddSoftRim(data,  t0 + eighth * 6f, 0.12f, true);
                AddSoftRim(data,  t0 + eighth * 7f, 0.07f, true);
            }

            SoftLimitAndNormalize(data, 0.60f);
            int splice = Mathf.RoundToInt(0.004f * SampleRate);
            for (int i = 0; i < splice; i++)
            {
                float w = i / (float)splice;
                float avg = 0.5f * (data[i] + data[totalSamples - 1 - i]);
                data[i] = Mathf.Lerp(avg, data[i], w);
                data[totalSamples - 1 - i] = Mathf.Lerp(avg, data[totalSamples - 1 - i], w);
            }

            var clip = AudioClip.Create("Music_Gameplay_112BPM", totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ==================== LAYERED SFX SYNTHESIZER ====================

        private static AudioClip GenerateClick()
        {
            int len = Mathf.RoundToInt(0.044f * SampleRate);
            var data = new float[len];
            float phase = 0f;
            var rng = new System.Random(42);
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float freq = Mathf.Lerp(960f, 440f, Mathf.Pow(u, 0.45f));
                phase += freq / SampleRate;
                float wood = Mathf.Sin(phase * Mathf.PI * 2f) * 0.48f + Mathf.Sin(phase * Mathf.PI * 4f) * 0.12f;
                float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.18f * Mathf.Exp(-u * 14f);
                data[i] = (wood + snap) * Mathf.Pow(1f - u, 1.35f);
            }
            return MakeClip("SFX_Click", data);
        }

        private static AudioClip GenerateDiceTick()
        {
            int len = Mathf.RoundToInt(0.024f * SampleRate);
            var data = new float[len];
            float p = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                p += Mathf.Lerp(1380f, 820f, u) / SampleRate;
                data[i] = (Mathf.Sin(p * Mathf.PI * 2f) * 0.5f + Mathf.Sin(p * Mathf.PI * 6f) * 0.16f) * Mathf.Pow(1f - u, 1.8f);
            }
            return MakeClip("SFX_DiceTick", data, applyEdgeFade: false);
        }

        private static AudioClip GenerateDiceRattle()
        {
            int len = Mathf.RoundToInt(0.32f * SampleRate);
            var data = new float[len];
            float[] hitTimes = { 0.000f, 0.052f, 0.098f, 0.155f, 0.220f };
            float[] hitFreqs = { 760f, 1080f, 890f, 1240f, 680f };
            var rng = new System.Random(17);

            for (int h = 0; h < hitTimes.Length; h++)
            {
                int start = Mathf.RoundToInt(hitTimes[h] * SampleRate);
                int hitLen = Mathf.RoundToInt(0.042f * SampleRate);
                float p1 = 0f, p2 = 0f;
                float amp = (h == hitTimes.Length - 1) ? 0.34f : 0.28f;
                for (int i = 0; i < hitLen && start + i < len; i++)
                {
                    float u = i / (float)hitLen;
                    float f = Mathf.Lerp(hitFreqs[h], hitFreqs[h] * 0.68f, u);
                    p1 += f / SampleRate;
                    p2 += (f * 2.4f) / SampleRate;
                    float wood = Mathf.Sin(p1 * Mathf.PI * 2f) * 0.7f + Mathf.Sin(p2 * Mathf.PI * 2f) * 0.3f;
                    float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.22f * Mathf.Exp(-u * 10f);
                    data[start + i] += (wood + grit) * amp * Mathf.Pow(1f - u, 1.6f);
                }
            }
            return MakeClip("SFX_Dice", data);
        }

        private static AudioClip GenerateStepHop()
        {
            int len = Mathf.RoundToInt(0.072f * SampleRate);
            var data = new float[len];
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float f = Mathf.Lerp(500f, 740f, Mathf.Sin(u * Mathf.PI * 0.5f));
                p1 += f / SampleRate;
                p2 += (f * 2f) / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, i / (0.004f * SampleRate)) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.35f);
                data[i] = (Mathf.Sin(p1 * Mathf.PI * 2f) * 0.72f + Mathf.Sin(p2 * Mathf.PI * 2f) * 0.25f) * 0.42f * env;
            }
            return MakeClip("SFX_Step", data);
        }

        private static AudioClip GenerateCapture()
        {
            int len = Mathf.RoundToInt(0.32f * SampleRate);
            var data = new float[len];
            float pPunch = 0f, pSlide = 0f;
            for (int i = 0; i < len; i++)
            {
                float sec = i / (float)SampleRate;
                if (sec < 0.14f)
                {
                    float u = sec / 0.14f;
                    pPunch += Mathf.Lerp(210f, 52f, Mathf.Pow(u, 0.55f)) / SampleRate;
                    data[i] += Mathf.Sin(pPunch * Mathf.PI * 2f) * 0.55f * Mathf.Pow(1f - u, 1.4f);
                }
                if (sec >= 0.03f && sec < 0.20f)
                {
                    float u = (sec - 0.03f) / 0.17f;
                    pSlide += Mathf.Lerp(740f, 290f, u) / SampleRate;
                    data[i] += Mathf.Sin(pSlide * Mathf.PI * 2f) * 0.28f * (1f - u);
                }
            }
            AddMarimbaNote(data, 0.11f, 81, 0.18f, 0.35f, false); // Crisp A5 pop reward
            AddMarimbaNote(data, 0.15f, 88, 0.17f, 0.32f, false); // E6 sparkle
            return MakeClip("SFX_Capture", data);
        }

        private static AudioClip GenerateSafeChime()
        {
            var data = new float[Mathf.RoundToInt(0.28f * SampleRate)];
            AddMarimbaNote(data, 0.00f, 79, 0.22f, 0.32f, false); // G5
            AddMarimbaNote(data, 0.05f, 83, 0.23f, 0.34f, false); // B5
            AddMarimbaNote(data, 0.09f, 86, 0.19f, 0.28f, false); // D6
            return MakeClip("SFX_Safe", data);
        }

        private static AudioClip GenerateCoinChime()
        {
            var data = new float[Mathf.RoundToInt(0.26f * SampleRate)];
            AddCoinNote(data, 0.00f, 987.77f, 0.12f, 0.34f);  // B5
            AddCoinNote(data, 0.06f, 1318.51f, 0.20f, 0.38f); // E6
            return MakeClip("SFX_Coin", data);
        }

        private static void AddCoinNote(float[] data, float startSec, float freq, float durSec, float amp)
        {
            int start = Mathf.RoundToInt(startSec * SampleRate);
            int len = Mathf.RoundToInt(durSec * SampleRate);
            float p1 = 0f, p2 = 0f, p3 = 0f;
            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(i / (0.002f * SampleRate)) * Mathf.Exp(-t * 14f);
                p1 += freq / SampleRate;
                p2 += (freq * 2f) / SampleRate;
                p3 += (freq * 3.01f) / SampleRate;
                data[start + i] += (Mathf.Sin(p1 * Mathf.PI * 2f) * 0.68f
                                  + Mathf.Sin(p2 * Mathf.PI * 2f) * 0.26f
                                  + Mathf.Sin(p3 * Mathf.PI * 2f) * 0.14f) * amp * env;
            }
        }

        private static AudioClip GenerateLadderRun()
        {
            int[] notes = { 72, 74, 76, 79, 81, 84 }; // C5 D5 E5 G5 A5 C6
            var data = new float[Mathf.RoundToInt(0.50f * SampleRate)];
            for (int i = 0; i < notes.Length; i++)
                AddMarimbaNote(data, i * 0.062f, notes[i], 0.18f, 0.32f, false);
            return MakeClip("SFX_Ladder", data);
        }

        private static AudioClip GenerateSnakeSlide()
        {
            int len = Mathf.RoundToInt(0.44f * SampleRate);
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float sec = i / (float)SampleRate;
                float vibrato = 1f + Mathf.Sin(sec * 34f) * 0.035f;
                float freq = Mathf.Lerp(960f, 200f, Mathf.Pow(u, 0.72f)) * vibrato;
                phase += freq / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, i / (0.015f * SampleRate)) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 0.85f);
                data[i] = (Mathf.Sin(phase * Mathf.PI * 2f) * 0.75f + Mathf.Sin(phase * Mathf.PI * 4f) * 0.20f) * 0.38f * env;
            }
            return MakeClip("SFX_Snake", data);
        }

        private static AudioClip GenerateSixSparkle()
        {
            int[] notes = { 72, 76, 79, 84 }; // C5 E5 G5 C6
            var data = new float[Mathf.RoundToInt(0.36f * SampleRate)];
            for (int i = 0; i < notes.Length; i++)
                AddMarimbaNote(data, i * 0.052f, notes[i], 0.18f, 0.34f, false);
            return MakeClip("SFX_Six", data);
        }

        private static AudioClip GenerateFinishToken()
        {
            int[] notes = { 79, 83, 86, 91 }; // G5 B5 D6 G6
            var data = new float[Mathf.RoundToInt(0.42f * SampleRate)];
            for (int i = 0; i < notes.Length; i++)
                AddMarimbaNote(data, i * 0.065f, notes[i], 0.22f, 0.36f, false);
            return MakeClip("SFX_FinishToken", data);
        }

        private static AudioClip GenerateWinFanfare()
        {
            var data = new float[Mathf.RoundToInt(0.95f * SampleRate)];
            // Punchy victory fanfare: C5 -> E5 -> G5 -> G5 -> C6 chord!
            AddMarimbaNote(data, 0.00f, 72, 0.16f, 0.36f, false);
            AddMarimbaNote(data, 0.10f, 76, 0.16f, 0.36f, false);
            AddMarimbaNote(data, 0.20f, 79, 0.14f, 0.36f, false);
            AddMarimbaNote(data, 0.30f, 79, 0.14f, 0.34f, false);
            AddPadChord(data,    0.42f, new[] { 60, 64, 67, 72 }, 0.52f, 0.30f, false);
            AddMarimbaNote(data, 0.42f, 84, 0.50f, 0.42f, false);
            AddCoinNote(data,    0.46f, 1567.98f, 0.42f, 0.24f); // G6 shimmer
            return MakeClip("SFX_Win", data);
        }

        private static AudioClip GenerateInvalidKnock()
        {
            var data = new float[Mathf.RoundToInt(0.15f * SampleRate)];
            AddMarimbaNote(data, 0.00f, 55, 0.08f, 0.34f, false); // G3 dull knock
            AddMarimbaNote(data, 0.06f, 51, 0.09f, 0.36f, false); // Eb3 lower knock
            return MakeClip("SFX_Invalid", data);
        }

        private static AudioClip GenerateTurnStart()
        {
            var data = new float[Mathf.RoundToInt(0.19f * SampleRate)];
            AddMarimbaNote(data, 0.00f, 76, 0.10f, 0.28f, false); // E5
            AddMarimbaNote(data, 0.055f, 79, 0.13f, 0.30f, false); // G5
            return MakeClip("SFX_TurnStart", data);
        }

        private static AudioClip GenerateTimerWarn()
        {
            int len = Mathf.RoundToInt(0.048f * SampleRate);
            var data = new float[len];
            float p = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                p += 1160f / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, i / (0.002f * SampleRate)) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.9f);
                data[i] = (Mathf.Sin(p * Mathf.PI * 2f) * 0.72f + Mathf.Sin(p * Mathf.PI * 4f) * 0.24f) * 0.36f * env;
            }
            return MakeClip("SFX_TimerWarn", data);
        }

        private static AudioClip GenerateForfeit()
        {
            var data = new float[Mathf.RoundToInt(0.36f * SampleRate)];
            AddMarimbaNote(data, 0.00f, 67, 0.12f, 0.32f, false); // G4
            AddMarimbaNote(data, 0.075f, 66, 0.12f, 0.32f, false); // F#4
            AddMarimbaNote(data, 0.15f, 65, 0.12f, 0.32f, false); // F4
            AddMarimbaNote(data, 0.225f, 62, 0.14f, 0.34f, false); // D4
            return MakeClip("SFX_Forfeit", data);
        }

        private static AudioClip GenerateModalPop(bool opening)
        {
            float dur = opening ? 0.105f : 0.085f;
            int len = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[len];
            float fStart = opening ? 390f : 640f;
            float fEnd = opening ? 740f : 340f;
            float p = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                p += Mathf.Lerp(fStart, fEnd, Mathf.Sin(u * Mathf.PI * 0.5f)) / SampleRate;
                float env = Mathf.Sin(u * Mathf.PI) * 0.32f;
                data[i] = Mathf.Sin(p * Mathf.PI * 2f) * env;
            }
            return MakeClip(opening ? "SFX_ModalOpen" : "SFX_ModalClose", data);
        }

        private static AudioClip GenerateEmojiPop()
        {
            int len = Mathf.RoundToInt(0.095f * SampleRate);
            var data = new float[len];
            float p = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                p += Mathf.Lerp(470f, 990f, u * u) / SampleRate;
                float env = Mathf.Sin(u * Mathf.PI) * 0.36f;
                data[i] = Mathf.Sin(p * Mathf.PI * 2f) * env;
            }
            return MakeClip("SFX_Emoji", data);
        }

        private static AudioClip GenerateEquipSnap()
        {
            var data = new float[Mathf.RoundToInt(0.17f * SampleRate)];
            AddMarimbaNote(data, 0.00f, 69, 0.09f, 0.32f, false); // A4
            AddMarimbaNote(data, 0.045f, 81, 0.12f, 0.34f, false); // A5
            return MakeClip("SFX_Equip", data);
        }
    }
}
