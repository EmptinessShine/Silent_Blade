using SilentBlade.Core;
using SilentBlade.Save;
using UnityEngine;

namespace SilentBlade.Audio
{
    /// <summary>
    /// Persistent music and SFX player bound to SaveManager settings and CombatEvents.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Music Clips")]
        [SerializeField] private AudioClip menuMusic;
        [SerializeField] private AudioClip duelMusic;

        [Header("SFX Clips")]
        [SerializeField] private AudioClip sfxClick;
        [SerializeField] private AudioClip sfxUpgrade;
        [SerializeField] private AudioClip sfxHitLight;
        [SerializeField] private AudioClip sfxHitHeavy;
        [SerializeField] private AudioClip sfxBlock;
        [SerializeField] private AudioClip sfxDarkStrike;
        [SerializeField] private AudioClip sfxVictory;
        [SerializeField] private AudioClip sfxDefeat;

        private AudioSource _musicSource;
        private AudioSource _sfxSource;
        private bool _duelDucking;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.playOnAwake = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
        }

        private void OnEnable()
        {
            CombatEvents.OnUiClick += HandleUiClick;
            CombatEvents.OnUpgradePurchased += HandleUpgrade;
            CombatEvents.OnAttackHit += HandleAttackHit;
            CombatEvents.OnBlock += HandleBlock;
            CombatEvents.OnDarkStrike += HandleDarkStrike;
            CombatEvents.OnDuelFinished += HandleDuelFinished;

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnSaveChanged += ApplySavedVolumes;
            }
            ApplySavedVolumes();
        }

        private void OnDisable()
        {
            CombatEvents.OnUiClick -= HandleUiClick;
            CombatEvents.OnUpgradePurchased -= HandleUpgrade;
            CombatEvents.OnAttackHit -= HandleAttackHit;
            CombatEvents.OnBlock -= HandleBlock;
            CombatEvents.OnDarkStrike -= HandleDarkStrike;
            CombatEvents.OnDuelFinished -= HandleDuelFinished;

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnSaveChanged -= ApplySavedVolumes;
            }
        }

        public void SetClips(
            AudioClip menu, AudioClip duel,
            AudioClip click, AudioClip upgrade, AudioClip hitLight, AudioClip hitHeavy,
            AudioClip block, AudioClip darkStrike, AudioClip victory, AudioClip defeat)
        {
            menuMusic = menu;
            duelMusic = duel;
            sfxClick = click;
            sfxUpgrade = upgrade;
            sfxHitLight = hitLight;
            sfxHitHeavy = hitHeavy;
            sfxBlock = block;
            sfxDarkStrike = darkStrike;
            sfxVictory = victory;
            sfxDefeat = defeat;
        }

        public void PlayMenuMusic() => PlayMusic(menuMusic);
        public void PlayDuelMusic() => PlayMusic(duelMusic);

        public void PlayMusic(AudioClip clip)
        {
            if (_musicSource == null || clip == null) return;
            if (_musicSource.clip == clip && _musicSource.isPlaying) return;
            _musicSource.clip = clip;
            ApplySavedVolumes();
            _musicSource.Play();
        }

        public void SetPausedDucking(bool paused)
        {
            _duelDucking = paused;
            ApplySavedVolumes();
        }

        public void PlaySfx(AudioClip clip)
        {
            if (_sfxSource == null || clip == null) return;
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data != null && data.sfxMuted) return;
            float vol = data != null ? data.sfxVolume : 0.85f;
            if (vol <= 0.001f) return;
            _sfxSource.PlayOneShot(clip, vol);
        }

        public void ApplySavedVolumes()
        {
            if (_musicSource == null) return;
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data == null)
            {
                _musicSource.volume = _duelDucking ? 0.25f : 0.7f;
                return;
            }

            float target = data.musicMuted ? 0f : data.musicVolume;
            if (_duelDucking) target *= 0.35f;
            _musicSource.volume = target;
            _musicSource.mute = data.musicMuted;
        }

        private void HandleUiClick() => PlaySfx(sfxClick);
        private void HandleUpgrade() => PlaySfx(sfxUpgrade);
        private void HandleAttackHit(bool isHeavy) => PlaySfx(isHeavy ? sfxHitHeavy : sfxHitLight);
        private void HandleBlock() => PlaySfx(sfxBlock);
        private void HandleDarkStrike() => PlaySfx(sfxDarkStrike);
        private void HandleDuelFinished(bool victory) => PlaySfx(victory ? sfxVictory : sfxDefeat);
    }
}
