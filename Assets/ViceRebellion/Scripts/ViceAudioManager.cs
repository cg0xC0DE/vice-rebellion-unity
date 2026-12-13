using System;
using UnityEngine;

namespace ViceRebellion
{
    public class ViceAudioManager : MonoBehaviour
    {
        public static ViceAudioManager Instance { get; private set; }

        [Header("Legacy Stage 1 & V2 Clips")]
        public AudioClip doorKick;
        public AudioClip laundryCrash;
        public AudioClip glassShatter;
        public AudioClip explosionBoom;
        public AudioClip handcuffClick;
        public AudioClip minigunFire;
        public AudioClip minigunSpin;
        public AudioClip carbineShot;
        public AudioClip droneHoverLoop;
        public AudioClip droneCrash;
        public AudioClip swatSirenLoop;
        public AudioClip oceanWavesLoop;
        public AudioClip v8EngineLoop;
        public AudioClip[] footstepsWood;
        public AudioClip[] footstepsStreet;

        [Header("Legacy Chinese VO")]
        public AudioClip voTrevorIntro;
        public AudioClip voTrevorFlip;
        public AudioClip voTrevorRage;
        public AudioClip voTrevorMinigun;
        public AudioClip voTrevorSwat;
        public AudioClip voTrevorStunt;
        public AudioClip voWifeNag01;
        public AudioClip voWife911;
        public AudioClip voCopFreeze;
        public AudioClip voCopCuff;
        public AudioClip voSwatDeploy;
        public AudioClip voSwatDown;
        public AudioClip[] voPedPanic;

        [Header("V3 Panic, Destruction, Chopper & Survival Clips")]
        public AudioClip screamFemale01;
        public AudioClip screamFemale02;
        public AudioClip screamMale01;
        public AudioClip crowdPanicLoop;
        public AudioClip voCrowdCrazy;
        public AudioClip voCrowdPolice;
        public AudioClip voCrowdMinigun;
        public AudioClip voCrowdCarBoom;
        public AudioClip voCrowdChopper;
        public AudioClip glassShatterV3;
        public AudioClip carExplosionHeavy;
        public AudioClip neonSparkZap;
        public AudioClip hydrantWaterGeyser;
        public AudioClip heliRotorLoop;
        public AudioClip heliAutocannonBurst;
        public AudioClip heliCrashAlarm;
        public AudioClip heartbeatNearDeathLoop;
        public AudioClip wastedImpactDrop;
        public AudioClip pickupMedkitArmor;
        public AudioClip voTrevorWipeout;
        public AudioClip voPoliceChopperRadio;
        public AudioClip voSolPeacefulOk;
        public AudioClip voTrevorSunsetWow;

        private AudioSource _voSource;
        private AudioSource _oceanLoop;
        private AudioSource _panicLoop;
        private AudioSource _heartbeatLoop;
        private AudioLowPassFilter _lowPass;
        private float _masterUserVol = 0.85f;
        private float _lastScreamTime = -10f;
        private float _lastSubtitleTime = -10f;

        public string CurrentSubtitle { get; private set; } = "";
        public float SubtitleExpiresAt { get; private set; } = 0f;
        public bool IsMutedForQA { get; private set; }

        private void Awake()
        {
            Instance = this;
            ApplySilentCheck();

            _voSource = gameObject.AddComponent<AudioSource>();
            _voSource.spatialBlend = 0f;
            _voSource.playOnAwake = false;

            _oceanLoop = CreateLoopSource(oceanWavesLoop, 0.22f);
            _panicLoop = CreateLoopSource(crowdPanicLoop, 0.0f);
            _heartbeatLoop = CreateLoopSource(heartbeatNearDeathLoop, 0.0f);
        }

        private void Update()
        {
            ApplySilentCheck();
            if (Time.time > SubtitleExpiresAt)
                CurrentSubtitle = "";
        }

        public void ApplySilentCheck()
        {
            IsMutedForQA = ViceTelemetry.DetectSilentMode();
            if (IsMutedForQA)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }
            else
            {
                AudioListener.pause = false;
                AudioListener.volume = _masterUserVol;
            }
        }

        public void SetUserMasterVolume(float v)
        {
            _masterUserVol = Mathf.Clamp01(v);
            ApplySilentCheck();
        }

        public float GetUserMasterVolume() => _masterUserVol;

        public void EnsureLowPassOnCamera(Camera cam)
        {
            if (cam == null) return;
            _lowPass = cam.GetComponent<AudioLowPassFilter>();
            if (_lowPass == null) _lowPass = cam.gameObject.AddComponent<AudioLowPassFilter>();
            _lowPass.cutoffFrequency = 22000f;
        }

        public void SetNearDeathAudio(bool active, float severity)
        {
            if (_heartbeatLoop != null)
            {
                if (active && !_heartbeatLoop.isPlaying && _heartbeatLoop.clip != null && !IsMutedForQA)
                    _heartbeatLoop.Play();
                _heartbeatLoop.volume = active ? Mathf.Lerp(0.35f, 0.78f, severity) : 0f;
                if (!active && _heartbeatLoop.isPlaying && severity <= 0.01f)
                    _heartbeatLoop.Stop();
            }
            if (_lowPass != null)
            {
                _lowPass.cutoffFrequency = active ? Mathf.Lerp(2600f, 680f, severity) : 22000f;
            }
        }

        public void SetCrowdPanicLevel(bool active, float vol = 0.38f)
        {
            if (_panicLoop == null || _panicLoop.clip == null) return;
            if (active && !_panicLoop.isPlaying && !IsMutedForQA)
                _panicLoop.Play();
            _panicLoop.volume = active ? vol : 0f;
        }

        public AudioSource CreateLoopSource(AudioClip clip, float vol)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = vol;
            src.playOnAwake = false;
            if (clip != null && vol > 0.001f && !IsMutedForQA) src.Play();
            return src;
        }

        public void PlayAt(AudioClip clip, Vector3 pos, float volume = 0.75f, float pitchMin = 0.94f, float pitchMax = 1.06f, float maxDist = 55f)
        {
            if (clip == null || IsMutedForQA) return;
            var go = new GameObject("SFX_" + clip.name);
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
            src.spatialBlend = 0.85f;
            src.minDistance = 3f;
            src.maxDistance = maxDist;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.Play();
            Destroy(go, clip.length + 0.15f);
        }

        public void Play2D(AudioClip clip, float volume = 0.85f)
        {
            if (clip == null || IsMutedForQA) return;
            _voSource.PlayOneShot(clip, volume);
        }

        public void ClearSubtitle()
        {
            CurrentSubtitle = "";
            SubtitleExpiresAt = 0f;
            _lastSubtitleTime = -10f;
        }

        public void PlayVoice(AudioClip clip, string subtitle, float duration = 3.8f, bool force = false)
        {
            if (!string.IsNullOrEmpty(subtitle) && (force || Time.time - _lastSubtitleTime > 1.1f || Time.time > SubtitleExpiresAt))
            {
                CurrentSubtitle = subtitle;
                SubtitleExpiresAt = Time.time + duration;
                _lastSubtitleTime = Time.time;
            }
            if (clip != null && !IsMutedForQA)
            {
                if (force && _voSource.isPlaying) _voSource.Stop();
                _voSource.PlayOneShot(clip, 0.92f);
            }
        }

        public void PlayCrowdScream(Vector3 pos, bool withVoiceCallout = true)
        {
            if (Time.time - _lastScreamTime < 0.75f) return;
            _lastScreamTime = Time.time;
            AudioClip[] screams = { screamFemale01, screamFemale02, screamMale01 };
            var sc = screams[UnityEngine.Random.Range(0, screams.Length)];
            PlayAt(sc, pos, 0.72f, 0.95f, 1.08f, 45f);
            if (withVoiceCallout && UnityEngine.Random.value < 0.65f)
            {
                AudioClip[] calls = { voCrowdCrazy, voCrowdPolice, voCrowdMinigun };
                string[] subs = { "路人：啊！这个人疯了！", "路人：警察！快叫警察！", "路人：快跑啊！他掏出加特林了！" };
                int idx = UnityEngine.Random.Range(0, calls.Length);
                PlayAt(calls[idx], pos, 0.82f, 0.98f, 1.03f, 50f);
                if (Time.time > SubtitleExpiresAt)
                    PlayVoice(null, subs[idx], 2.8f, false);
            }
        }

        private AudioClip _hornClip;

        public void PlayCarHorn()
        {
            if (IsMutedForQA) return;
            if (_hornClip == null)
            {
                const int sr = 22050;
                const int len = (int)(sr * 0.36f);
                float[] data = new float[len];
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Min(1f, t / 0.025f) * Mathf.Min(1f, (0.36f - t) / 0.05f);
                    float w1 = Mathf.Sin(2f * Mathf.PI * 392f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 784f * t);
                    float w2 = Mathf.Sin(2f * Mathf.PI * 493.88f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 987.76f * t);
                    data[i] = Mathf.Clamp((w1 + w2) * 0.24f * env, -0.85f, 0.85f);
                }
                _hornClip = AudioClip.Create("ViceV8Horn", len, 1, sr, false);
                _hornClip.SetData(data, 0);
            }
            Play2D(_hornClip, 0.55f);
        }
    }
}
