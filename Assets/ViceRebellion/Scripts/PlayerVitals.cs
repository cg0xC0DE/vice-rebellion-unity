using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ViceRebellion
{
    public class PlayerVitals : MonoBehaviour
    {
        public float maxHp = 100f;
        public float maxArmor = 100f;

        public float HP { get; private set; }
        public float Armor { get; private set; }
        public bool IsNearDeath => !IsDead && HP > 0f && HP <= 25f;
        public bool IsDead { get; private set; }
        public bool InvulnerableNearDeathLock { get; set; }
        public bool FloorHpAt45ForQA { get; set; }
        public bool IsRegenerating { get; private set; }
        public float LastDamageFlashTime { get; private set; } = -10f;
        public Volume postVolume;

        private float _invulnUntil = -10f;
        public float SpawnShieldRemaining => Mathf.Max(0f, _invulnUntil - Time.time);

        private Vignette _vignette;
        private ColorAdjustments _colorAdj;
        private ChromaticAberration _chromAb;
        private float _baseSat = 18f;
        private float _baseVig = 0.22f;
        private Color _baseVigCol = new Color(0.05f, 0.03f, 0.04f);
        private bool _wasNearDeath = false;

        private void Awake()
        {
            HP = maxHp;
            Armor = 65f;
        }

        private void Start()
        {
            if (postVolume == null) postVolume = FindFirstObjectByType<Volume>();
            if (postVolume != null && postVolume.profile != null)
            {
                postVolume.profile.TryGet(out _vignette);
                postVolume.profile.TryGet(out _colorAdj);
                postVolume.profile.TryGet(out _chromAb);
                if (_colorAdj != null) _baseSat = _colorAdj.saturation.value;
                if (_vignette != null) { _baseVig = _vignette.intensity.value; _baseVigCol = _vignette.color.value; }
            }
        }

        public bool Heal(float amt)
        {
            if (IsDead || HP >= maxHp - 0.5f) return false;
            HP = Mathf.Min(maxHp, HP + amt);
            return true;
        }

        public bool AddArmor(float amt)
        {
            if (IsDead || Armor >= maxArmor - 0.5f) return false;
            Armor = Mathf.Min(maxArmor, Armor + amt);
            return true;
        }

        public void ApplyEnemyDamage(float dmg, Vector3 attackerPos)
        {
            if (IsDead || Time.time < _invulnUntil) return;
            LastDamageFlashTime = Time.time;

            if (Armor > 0f)
            {
                float absorbed = Mathf.Min(Armor, dmg * 0.72f);
                Armor -= absorbed;
                dmg -= absorbed;
            }
            float minFloor = FloorHpAt45ForQA ? 45f : (InvulnerableNearDeathLock ? 8f : 0f);
            HP = Mathf.Max(minFloor, HP - dmg);

            if (IsNearDeath && !_wasNearDeath)
            {
                _wasNearDeath = true;
                ViceTelemetry.NearDeathTriggered = true;
                CrowdPanicManager.Instance?.NotifyCombatEvent("player_near_death", transform.position);
                ViceHUD.Instance?.ShowBanner("濒死状态！寻找掩体或拾取急救包！", new Color(1f, 0.14f, 0.14f), 3.6f);
            }

            if (HP <= 0f)
            {
                TriggerWastedDeath(attackerPos);
            }
        }

        public void SetNearDeathForQA(float targetHp)
        {
            FloorHpAt45ForQA = false;
            if (IsDead)
            {
                IsDead = false;
                Time.timeScale = 1.0f;
            }
            InvulnerableNearDeathLock = true;
            Armor = 0f;
            HP = Mathf.Clamp(targetHp, 1f, 25f);
            LastDamageFlashTime = Time.time;
            _wasNearDeath = true;
            ViceTelemetry.NearDeathTriggered = true;
            CrowdPanicManager.Instance?.NotifyCombatEvent("player_near_death", transform.position);
            ViceHUD.Instance?.ShowBanner("濒死状态！寻找掩体或拾取急救包！", new Color(1f, 0.14f, 0.14f), 3.6f);
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voTrevorFlip,
                "老崔：妈的快撑不住了……必须找急救包或掩体！", 3.6f, true);
        }

        public void TriggerWastedDeath(Vector3 attackerPos)
        {
            InvulnerableNearDeathLock = false;
            if (IsDead) return;
            IsDead = true;
            HP = 0f;
            ViceTelemetry.WastedDeathTriggered = true;
            Time.timeScale = 0.28f;
            ViceHUD.Instance?.ClearBanner();
            ViceAudioManager.Instance?.SetNearDeathAudio(false, 0f);
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.wastedImpactDrop, "WASTED · 老崔扑街了！", 4.5f, true);
            PlayerController.Instance?.OnPlayerWasted(attackerPos);
        }

        public void Respawn()
        {
            IsDead = false;
            _wasNearDeath = false;
            IsRegenerating = false;
            HP = maxHp;
            Armor = 80f;
            _invulnUntil = Time.time + 4.0f;
            LastDamageFlashTime = -10f;
            Time.timeScale = 1.0f;
            ViceTelemetry.RestartRecoveredHp = HP;
            ViceHUD.Instance?.ClearBanner();
            ViceAudioManager.Instance?.SetNearDeathAudio(false, 0f);
            ResetPostFX();
            if (!ViceAutomatedQA.IsRunning)
                WantedDirector.Instance?.ResetForPlayerRespawn();
            PlayerController.Instance?.OnPlayerRespawn();
        }

        private void ResetPostFX()
        {
            if (_vignette != null) { _vignette.intensity.Override(_baseVig); _vignette.color.Override(_baseVigCol); }
            if (_colorAdj != null) { _colorAdj.saturation.Override(_baseSat); }
            if (_chromAb != null) { _chromAb.intensity.Override(0.08f); }
        }

        private void Update()
        {
            if (IsDead)
            {
                if (_vignette != null) { _vignette.intensity.Override(0.68f); _vignette.color.Override(new Color(0.55f, 0.02f, 0.02f)); }
                if (_colorAdj != null) { _colorAdj.saturation.Override(-85f); }
                if (_chromAb != null) { _chromAb.intensity.Override(0.70f); }

                if (ViceInput.KeyDown(UnityEngine.InputSystem.Key.R))
                    Respawn();
                return;
            }

            float hitAge = Time.time - LastDamageFlashTime;
            float hitSpike = hitAge < 0.35f ? (1f - hitAge / 0.35f) * 0.25f : 0f;

            // Passive slow health regeneration after 4.0s out of direct fire
            if (HP > 0f && HP < maxHp && hitAge >= 4.0f && !InvulnerableNearDeathLock)
            {
                IsRegenerating = true;
                HP = Mathf.Min(maxHp, HP + 7.5f * Time.deltaTime);
            }
            else
            {
                IsRegenerating = false;
            }

            if (IsNearDeath)
            {
                float sev = Mathf.Clamp01((25f - HP) / 22f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
                if (_vignette != null)
                {
                    _vignette.color.Override(Color.Lerp(new Color(0.72f, 0.02f, 0.02f), new Color(0.98f, 0.04f, 0.04f), pulse));
                    _vignette.intensity.Override(Mathf.Clamp01(0.60f + 0.14f * pulse + hitSpike));
                }
                if (_colorAdj != null) _colorAdj.saturation.Override(Mathf.Lerp(-68f, -84f, sev));
                if (_chromAb != null) _chromAb.intensity.Override(0.45f + 0.25f * pulse);
                ViceAudioManager.Instance?.SetNearDeathAudio(true, 0.4f + 0.6f * sev);
            }
            else
            {
                _wasNearDeath = false;
                if (_vignette != null)
                {
                    _vignette.color.Override(Color.Lerp(_baseVigCol, new Color(0.75f, 0.03f, 0.03f), hitSpike * 3f));
                    _vignette.intensity.Override(_baseVig + hitSpike);
                }
                if (_colorAdj != null) _colorAdj.saturation.Override(_baseSat);
                if (_chromAb != null) _chromAb.intensity.Override(0.08f + hitSpike * 0.8f);
                ViceAudioManager.Instance?.SetNearDeathAudio(false, 0f);
            }
        }
    }
}
