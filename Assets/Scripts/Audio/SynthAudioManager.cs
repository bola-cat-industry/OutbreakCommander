using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.Audio
{
    /// <summary>
    /// Procedural PCM audio synthesizer implementing craft-game-floors/game-audio.
    /// Zero external asset dependencies; every clip carries a 5ms fade envelope to avoid clicks.
    /// Routes all gain through MusicVolume / SfxVolume with automatic -6 dB pause ducking.
    /// </summary>
    public class SynthAudioManager : MonoBehaviour
    {
        public static SynthAudioManager Instance { get; private set; }

        [Range(0f, 1f)] public float musicVolume = 0.45f;
        [Range(0f, 1f)] public float sfxVolume = 0.70f;

        private AudioSource _ambientSource;
        private AudioSource _uiSource;
        private AudioSource _sfxSource;

        private AudioClip _ambientClip;
        private AudioClip _uiClickClip;
        private AudioClip _confirmBlipClip;
        private AudioClip _buildCompleteClip;
        private AudioClip _shotLightClip;
        private AudioClip _shotHeavyClip;
        private AudioClip _explosionClip;
        private AudioClip _evolutionAlertClip;
        private AudioClip _victoryStingClip;
        private AudioClip _defeatStingClip;

        private float _lastShotTime;
        private const int SampleRate = 22050;

        private void Awake()
        {
            Instance = this;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;

            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.spatialBlend = 0f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.spatialBlend = 0f;

            BuildProceduralClips();

            _ambientSource.clip = _ambientClip;
            _ambientSource.Play();
            ApplyVolumes();
        }

        private void OnEnable()
        {
            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged += OnStateChanged;
        }

        private void Start()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.StateChanged -= OnStateChanged;
                GameLoop.Instance.StateChanged += OnStateChanged;
            }
            ApplyVolumes();
        }

        private void OnDestroy()
        {
            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState state)
        {
            ApplyVolumes();
            if (state == GameState.Won) PlayMilestoneSting(true);
            else if (state == GameState.Lost) PlayMilestoneSting(false);
        }

        public void SetMusicVolume(float v)
        {
            musicVolume = Mathf.Clamp01(v);
            ApplyVolumes();
        }

        public void SetSfxVolume(float v)
        {
            sfxVolume = Mathf.Clamp01(v);
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            bool paused = GameLoop.Instance != null && GameLoop.Instance.State == GameState.Paused;
            float duck = paused ? 0.5f : 1f; // -6 dB pause ducking
            if (_ambientSource != null) _ambientSource.volume = musicVolume * 0.40f * duck;
            if (_uiSource != null) _uiSource.volume = sfxVolume;
            if (_sfxSource != null) _sfxSource.volume = sfxVolume * duck;
        }

        public void PlayUiClick()
        {
            if (_uiSource == null || _uiClickClip == null) return;
            _uiSource.pitch = Random.Range(0.95f, 1.05f);
            _uiSource.PlayOneShot(_uiClickClip, 0.55f * sfxVolume);
        }

        public void PlayConfirmBlip()
        {
            if (_uiSource == null || _confirmBlipClip == null) return;
            _uiSource.pitch = Random.Range(0.92f, 1.08f);
            _uiSource.PlayOneShot(_confirmBlipClip, 0.50f * sfxVolume);
        }

        public void PlayBuildComplete()
        {
            if (_uiSource == null || _buildCompleteClip == null) return;
            _uiSource.pitch = 1f;
            _uiSource.PlayOneShot(_buildCompleteClip, 0.65f * sfxVolume);
        }

        public void PlayShot(bool heavy)
        {
            if (_sfxSource == null) return;
            if (Time.unscaledTime - _lastShotTime < 0.045f) return;
            _lastShotTime = Time.unscaledTime;
            _sfxSource.pitch = Random.Range(0.88f, 1.12f);
            var clip = heavy ? _shotHeavyClip : _shotLightClip;
            _sfxSource.PlayOneShot(clip, (heavy ? 0.42f : 0.24f) * sfxVolume);
        }

        public void PlayExplosion(float intensity = 1f)
        {
            if (_sfxSource == null || _explosionClip == null) return;
            _sfxSource.pitch = Random.Range(0.82f, 1.02f);
            _sfxSource.PlayOneShot(_explosionClip, Mathf.Clamp(intensity, 0.3f, 1f) * 0.85f * sfxVolume);
        }

        public void PlayEvolutionAlert()
        {
            if (_uiSource == null || _evolutionAlertClip == null) return;
            _uiSource.pitch = 1f;
            _uiSource.PlayOneShot(_evolutionAlertClip, 0.78f * sfxVolume);
        }

        public void PlayMilestoneSting(bool victory)
        {
            if (_uiSource == null) return;
            _uiSource.pitch = 1f;
            _uiSource.PlayOneShot(victory ? _victoryStingClip : _defeatStingClip, 0.85f * sfxVolume);
        }

        private void BuildProceduralClips()
        {
            _uiClickClip = CreateNoiseBurst("UiClick", 0.022f, 0.5f, 0.35f);
            _confirmBlipClip = CreateSweepTone("ConfirmBlip", 0.095f, 820f, 1280f, 0.38f);
            _buildCompleteClip = CreateTriad("BuildComplete", new[] { 440f, 659.25f }, 0.11f, 0.35f);
            _shotLightClip = CreateNoiseBurst("ShotLight", 0.055f, 0.65f, 0.28f);
            _shotHeavyClip = CreateSweepTone("ShotHeavy", 0.16f, 240f, 58f, 0.55f);
            _explosionClip = CreateExplosion("Explosion", 0.62f);
            _evolutionAlertClip = CreateSweepTone("EvoAlert", 0.55f, 290f, 155f, 0.48f);
            _victoryStingClip = CreateTriad("VictorySting", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.14f, 0.45f);
            _defeatStingClip = CreateTriad("DefeatSting", new[] { 329.63f, 293.66f, 220f }, 0.22f, 0.45f);
            _ambientClip = CreateAmbientBed("TacticalAmbient", 6.0f);
        }

        private static AudioClip CreateSweepTone(string name, float duration, float startHz, float endHz, float gain)
        {
            int samples = Mathf.Max(256, Mathf.RoundToInt(duration * SampleRate));
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float hz = Mathf.Lerp(startHz, endHz, t);
                phase += 2f * Mathf.PI * hz / SampleRate;
                float env = FadeEnvelope(i, samples) * (1f - t * 0.65f);
                data[i] = Mathf.Sin(phase) * env * gain;
            }
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseBurst(string name, float duration, float lpAlpha, float gain)
        {
            int samples = Mathf.Max(256, Mathf.RoundToInt(duration * SampleRate));
            var data = new float[samples];
            float prev = 0f;
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                prev = Mathf.Lerp(prev, white, lpAlpha);
                float env = FadeEnvelope(i, samples) * Mathf.Pow(1f - t, 1.8f);
                data[i] = prev * env * gain;
            }
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateExplosion(string name, float duration)
        {
            int samples = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[samples];
            float prev = 0f;
            float phase = 0f;
            var rng = new System.Random(4242);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                prev = Mathf.Lerp(prev, white, 0.12f);
                phase += 2f * Mathf.PI * Mathf.Lerp(95f, 34f, t) / SampleRate;
                float rumble = Mathf.Sin(phase) * 0.55f + prev * 0.85f;
                float env = FadeEnvelope(i, samples) * Mathf.Pow(1f - t, 1.5f);
                data[i] = Mathf.Clamp(rumble * env * 0.72f, -1f, 1f);
            }
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTriad(string name, float[] notes, float noteLen, float gain)
        {
            float totalDur = noteLen * notes.Length + 0.14f;
            int samples = Mathf.RoundToInt(totalDur * SampleRate);
            var data = new float[samples];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(n * noteLen * SampleRate);
                int len = Mathf.RoundToInt((noteLen + 0.10f) * SampleRate);
                float freq = notes[n];
                for (int i = 0; i < len && start + i < samples; i++)
                {
                    float t = (float)i / len;
                    float s = Mathf.Sin(2f * Mathf.PI * freq * i / SampleRate) * 0.75f
                            + Mathf.Sin(4f * Mathf.PI * freq * i / SampleRate) * 0.25f;
                    float env = FadeEnvelope(i, len) * (1f - t * 0.5f);
                    data[start + i] = Mathf.Clamp(data[start + i] + s * env * gain, -1f, 1f);
                }
            }
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateAmbientBed(string name, float duration)
        {
            int samples = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[samples];
            float brown = 0f;
            var rng = new System.Random(1337);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.985f + white * 0.045f, -0.6f, 0.6f);
                float drone = Mathf.Sin(2f * Mathf.PI * 55f * i / SampleRate) * 0.10f
                            + Mathf.Sin(2f * Mathf.PI * 82.4f * i / SampleRate) * 0.06f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * t));
                float loopFade = Mathf.Sin(Mathf.PI * t);
                data[i] = Mathf.Clamp((brown * 0.45f + drone) * (0.65f + 0.35f * loopFade), -0.8f, 0.8f);
            }
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float FadeEnvelope(int i, int total)
        {
            int fadeSamples = Mathf.Min(Mathf.RoundToInt(0.005f * SampleRate), total / 4);
            if (fadeSamples <= 1) return 1f;
            if (i < fadeSamples) return (float)i / fadeSamples;
            if (i > total - fadeSamples) return (float)(total - i) / fadeSamples;
            return 1f;
        }
    }
}
