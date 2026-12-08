using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Music (menu ↔ run crossfade, ducked on pause/crash) and pooled 2D sound effects.
    /// Hooks gameplay events itself, so gameplay code never references audio.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Music")]
        public AudioClip menuMusic;
        [Tooltip("Optional second menu track (your own). The menu's MUSIC button switches CURRENT / NEW.")]
        public AudioClip menuMusicNew;
        public AudioClip gameMusic;
        [Tooltip("Run music played in turn: when a track ends it fades out, then the next one fades in (loops).")]
        public AudioClip[] gamePlaylist;
        [Range(0f, 1f)] public float musicBaseVolume = 0.55f;
        public float crossfadeSeconds = 1.2f;
        public float playlistFadeOut = 2.5f;
        public float playlistFadeIn = 2f;


        /// <summary>True when there is a second menu track to choose.</summary>
        public bool HasMenuChoice => menuMusic && menuMusicNew;
        public const string MainMusicName = "MAIN MUSIC", SideMusicName = "SIDE MUSIC";

        /// <summary>1 = MAIN MUSIC (your track), 0 = SIDE MUSIC (built-in). Every launch starts on MAIN MUSIC.</summary>
        public static int MenuChoice = 1;
        public string MenuMusicLabel => HasMenuChoice && MenuChoice == 1 ? MainMusicName : SideMusicName;
        AudioClip SelectedMenuClip => HasMenuChoice && MenuChoice == 1 ? menuMusicNew : menuMusic;

        public void ToggleMenuMusic()
        {
            if (!HasMenuChoice) return;
            MenuChoice = 1 - MenuChoice;
            if (gm == null || gm.State == GameState.Ready) PlayMusic(SelectedMenuClip, !HasMenuChoice);
            MusicChanged?.Invoke();
        }

        /// <summary>True when the run has more than one track (pause menu MUSIC button).</summary>
        public bool HasRunChoice => Playlist.Length > 1;
        /// <summary>Track playing in the run: CURRENT (built-in) or NEW (your track).</summary>
        public string RunTrackLabel => playlistIndex == 0 ? SideMusicName : MainMusicName;

        /// <summary>Pause menu: fade over to the next run track now.</summary>
        public void NextRunTrack()
        {
            var list = Playlist;
            if (list.Length < 2) return;
            playlistIndex = (playlistIndex + 1) % list.Length;
            inPlaylist = true;
            PlayMusic(list[playlistIndex], false);
        }

        /// <summary>Raised when the playing track changes by itself (menu labels follow it).</summary>
        public event System.Action MusicChanged;

        int playlistIndex;
        bool inPlaylist;
        Coroutine playlistFade;

        [Header("Sound effects")]
        public AudioClip coin;
        public AudioClip jump;
        public AudioClip slide;
        public AudioClip lane;
        [Tooltip("Air swish for a lane change to the left / right (panned to that side).")]
        public AudioClip swipeLeft, swipeRight;
        [Range(0f, 1f)] public float swipeVolume = 0.55f;
        [Range(0f, 1f)] public float swipePan = 0.35f;
        public AudioClip crash;
        public AudioClip crashImpact;
        public AudioClip powerUp;
        public AudioClip shieldBreak;
        public AudioClip click;
        public AudioClip back;
        public AudioClip start;
        public AudioClip newBest;
        [Tooltip("Played when the run crosses into another world (Day 5).")]
        public AudioClip worldEnter;

        AudioSource musicA, musicB;
        bool aIsCurrent = true;
        float duck = 1f, duckTarget = 1f;
        readonly List<AudioSource> sfx = new List<AudioSource>();
        int nextSfx;
        float lastCoinTime = -10f;
        int coinStreak;
        Coroutine fade;

        void Awake()
        {
            Instance = this;
            GameSettings.Load();
            musicA = NewSource(true);
            musicB = NewSource(true);
            for (int i = 0; i < 10; i++) sfx.Add(NewSource(false));
            voice = NewSource(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Unhook();
        }

        AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            return s;
        }

        // ---------------------------------------------------------------- hooks

        GameManager gm;
        RunSession session;
        PlayerController player;
        PowerUpController powerUps;

        void Start()
        {
            gm = GameManager.Instance;
            session = RunSession.Instance;
            player = PlayerController.Current;
            powerUps = PowerUpController.Instance;
            if (gm) { gm.StateChanged += OnState; OnState(gm.State); }
            if (session)
            {
                session.CoinCollected += OnCoin;
                session.PowerUpCollected += OnPowerUp;
                session.Crashed += OnCrash;
            }
            if (player)
            {
                player.Jumped += OnJump;
                player.SlideStarted += OnSlide;
                player.LaneChanged += OnLane;
            }
            if (powerUps) { powerUps.ShieldBroke += OnShieldBroke; powerUps.Smashed += OnSmashed; }
        }

        void Unhook()
        {
            if (gm) gm.StateChanged -= OnState;
            if (session)
            {
                session.CoinCollected -= OnCoin;
                session.PowerUpCollected -= OnPowerUp;
                session.Crashed -= OnCrash;
            }
            if (player)
            {
                player.Jumped -= OnJump;
                player.SlideStarted -= OnSlide;
                player.LaneChanged -= OnLane;
            }
            if (powerUps) { powerUps.ShieldBroke -= OnShieldBroke; powerUps.Smashed -= OnSmashed; }
        }

        void OnState(GameState s)
        {
            switch (s)
            {
                // Menu: MAIN MUSIC first; when a track ends the other one fades in (with only one, it loops).
                case GameState.Ready: inPlaylist = false; PlayMusic(SelectedMenuClip, !HasMenuChoice); duckTarget = 1f; break;
                case GameState.Running:
                    if (!inPlaylist) StartPlaylist();
                    duckTarget = 1f;
                    break;
                case GameState.Paused: duckTarget = 0.35f; break;
                case GameState.Dead: duckTarget = 0.4f; break;
            }
        }

        void OnCoin(Coin c)
        {
            // Quick pickups climb in pitch (up to a fifth) – makes coin lines feel rewarding.
            coinStreak = Time.unscaledTime - lastCoinTime < 0.45f ? Mathf.Min(coinStreak + 1, 7) : 0;
            lastCoinTime = Time.unscaledTime;
            Play(coin, 0.55f, Mathf.Pow(1.0595f, coinStreak));
        }

        void OnPowerUp(PowerUpKind k) => Play(powerUp, 0.8f, k == PowerUpKind.Magnet ? 1f : k == PowerUpKind.Shield ? 0.9f : 1.12f);
        void OnShieldBroke(Obstacle o) => Play(shieldBreak, 0.9f, 1f);
        void OnSmashed(Obstacle o) => Play(crashImpact, 0.75f, Random.Range(1.15f, 1.35f));
        public void SpeedUp() { Play(start, 0.9f, 1.25f); Play(worldEnter, 0.6f, 1.4f); }
        void OnJump() => Play(jump, 0.45f, Random.Range(0.96f, 1.04f));
        void OnSlide() => Play(slide, 0.4f, 1f);
        int lastLane;

        void OnLane()
        {
            int laneNow = player ? player.Lane : 0;
            bool right = laneNow > lastLane;
            lastLane = laneNow;
            var clip = right ? swipeRight : swipeLeft;
            if (clip) Play(clip, swipeVolume, Random.Range(0.94f, 1.08f), right ? swipePan : -swipePan);
            else Play(lane, 0.22f, Random.Range(0.95f, 1.1f));
        }

        void OnCrash(Obstacle o)
        {
            Play(crash, 1f, 1f);
            Play(crashImpact, 0.8f, 0.9f);
        }

        // ---------------------------------------------------------------- public helpers

        public void Click() => Play(click, 0.6f, 1f);
        public void Back() => Play(back, 0.6f, 1f);
        public void StartRun() => Play(start, 0.7f, 1f);
        public void NewBest() => Play(newBest, 0.8f, 1f);
        public void WorldEnter() => Play(worldEnter, 0.75f, 1f);

        AudioSource voice;

        /// <summary>
        /// Voice lines get their own source: the pooled effect sources change pitch for coin streaks and
        /// smashes, and a pitch change also speeds up anything still playing on that source.
        /// </summary>
        public void PlayVoice(AudioClip clip, float volume)
        {
            if (!clip || !voice) return;
            voice.Stop();
            voice.pitch = 1f;
            voice.panStereo = 0f;
            voice.clip = clip;
            voice.volume = volume * GameSettings.Sfx;
            voice.Play();
        }

        public void Play(AudioClip clip, float volume, float pitch, float pan = 0f)
        {
            if (!clip || sfx.Count == 0) return;
            // Prefer a source that is not playing, so a new pitch never bends a sound still ringing out.
            int pick = nextSfx;
            for (int i = 0; i < sfx.Count; i++)
            {
                int k = (nextSfx + i) % sfx.Count;
                if (!sfx[k].isPlaying) { pick = k; break; }
            }
            var s = sfx[pick];
            nextSfx = (pick + 1) % sfx.Count;
            s.pitch = pitch;
            s.panStereo = pan;
            s.PlayOneShot(clip, volume * GameSettings.Sfx);
        }

        AudioClip[] Playlist => gamePlaylist != null && gamePlaylist.Length > 0 ? gamePlaylist : new[] { gameMusic };

        void StartPlaylist()
        {
            inPlaylist = true;
            playlistIndex = 0;
            var list = Playlist;
            PlayMusic(list[0], list.Length < 2); // with one track it simply loops
        }

        /// <summary>Near the end of a run track: fade it out, then fade the next one in.</summary>
        void UpdatePlaylist()
        {
            if (!inPlaylist && HasMenuChoice && (gm == null || gm.State == GameState.Ready))
            {
                UpdateMenuRotation();
                return;
            }
            if (!inPlaylist || playlistFade != null || fade != null) return;
            var list = Playlist;
            if (list.Length < 2) return;
            var current = aIsCurrent ? musicA : musicB;
            if (!TrackEnding(current)) return;
            playlistIndex = (playlistIndex + 1) % list.Length;
            playlistFade = StartCoroutine(FadeOutThenIn(current, list[playlistIndex]));
        }

        AudioClip watchedClip;
        float watchedTime;

        /// <summary>
        /// True once the playing track has really been heard and is about to end (or has ended).
        /// Guards against a track that is still loading (WebGL streams audio: length 0, not playing yet)
        /// or waiting for the browser's first click, which would otherwise look like "ended".
        /// </summary>
        bool TrackEnding(AudioSource current)
        {
            var clip = current.clip;
            if (!clip || clip.loadState != AudioDataLoadState.Loaded || clip.length <= playlistFadeOut + 1f) return false;
            if (clip != watchedClip) { watchedClip = clip; watchedTime = 0f; }
            if (current.isPlaying) watchedTime = Mathf.Max(watchedTime, current.time);
            if (watchedTime < 1f) return false; // not really started yet
            return !current.isPlaying || clip.length - current.time <= playlistFadeOut;
        }

        /// <summary>Menu: at the end of MAIN MUSIC, SIDE MUSIC fades in, and the other way round.</summary>
        void UpdateMenuRotation()
        {
            if (playlistFade != null || fade != null) return;
            var current = aIsCurrent ? musicA : musicB;
            if (!TrackEnding(current)) return;
            MenuChoice = 1 - MenuChoice;
            playlistFade = StartCoroutine(FadeOutThenIn(current, SelectedMenuClip));
            MusicChanged?.Invoke();
        }

        IEnumerator FadeOutThenIn(AudioSource from, AudioClip nextClip)
        {
            float start = from.volume;
            for (float t = 0f; t < playlistFadeOut && from.isPlaying; t += Time.unscaledDeltaTime)
            {
                from.volume = start * (1f - t / playlistFadeOut);
                yield return null;
            }
            from.Stop();
            from.volume = 0f;
            var to = aIsCurrent ? musicB : musicA;
            aIsCurrent = !aIsCurrent;
            to.clip = nextClip;
            to.loop = false;
            watchedClip = null;
            to.volume = 0f;
            to.Play();
            for (float t = 0f; t < playlistFadeIn; t += Time.unscaledDeltaTime)
            {
                to.volume = TargetMusicVolume * (t / playlistFadeIn);
                yield return null;
            }
            playlistFade = null;
        }

        void PlayMusic(AudioClip clip) => PlayMusic(clip, true);

        void PlayMusic(AudioClip clip, bool loop)
        {
            if (playlistFade != null) { StopCoroutine(playlistFade); playlistFade = null; }
            watchedClip = null; // a new start: the end check waits until this one has really played
            var current = aIsCurrent ? musicA : musicB;
            if (!clip || (current.clip == clip && current.isPlaying)) return;
            var nextSrc = aIsCurrent ? musicB : musicA;
            nextSrc.clip = clip;
            nextSrc.loop = loop;
            nextSrc.volume = 0f;
            nextSrc.Play();
            aIsCurrent = !aIsCurrent;
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Crossfade(current, nextSrc));
        }

        IEnumerator Crossfade(AudioSource from, AudioSource to)
        {
            float fromStart = from.volume;
            for (float t = 0f; t < crossfadeSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / crossfadeSeconds;
                from.volume = fromStart * (1f - k);
                to.volume = TargetMusicVolume * k;
                yield return null;
            }
            from.Stop();
            from.volume = 0f;
            fade = null;
        }

        float TargetMusicVolume => musicBaseVolume * GameSettings.Music * duck;

        void Update()
        {
            duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime * 1.5f);
            UpdatePlaylist();
            if (fade == null && playlistFade == null)
            {
                var current = aIsCurrent ? musicA : musicB;
                current.volume = TargetMusicVolume;
            }
        }
    }
}
