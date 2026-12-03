using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;

namespace Nodulus.Engine
{
    /// <summary>
    /// The original's sound clips (GameAudio.GameClip).
    /// </summary>
    public enum GameClip
    {
        GameStart,
        WinBoard,
        NodeEnter,
        NodeLeave,
        MovePushHigh,
        MovePushMid,
        MovePushLow,
        MovePullHigh,
        MovePullMid,
        MovePullLow,
        ArcMoveHigh,
        ArcMoveMid,
        ArcMoveLow,
        NodeRotate90,
        InvalidRotate,
        MenuSelect,
        GameEnd,
        LevelEnable,
    }

    /// <summary>
    /// Sound effects and looping music. Audio failures (no device, missing file) are logged and ignored so the
    /// game still runs silently.
    /// </summary>
    public class Audio
    {
        private const float MusicVolume = 0.35f;
        private const float MusicFadeTime = 3f;

        private readonly Dictionary<GameClip, SoundEffect> _clips = new Dictionary<GameClip, SoundEffect>();
        private readonly Settings _settings;
        private readonly object _musicTween = new object();
        private Song _song;
        private float _musicLevel;

        // Avoid stacking the same short clip many times in one frame (e.g. NodeEnter for every node)
        private readonly Dictionary<GameClip, double> _lastPlayed = new Dictionary<GameClip, double>();
        private double _clock;

        public Audio(string contentDir, Settings settings)
        {
            _settings = settings;

            foreach (GameClip clip in Enum.GetValues(typeof(GameClip))) {
                var path = Path.Combine(contentDir, "Audio", clip + ".wav");
                try {
                    using (var stream = File.OpenRead(path)) {
                        _clips[clip] = SoundEffect.FromStream(stream);
                    }
                } catch (Exception e) {
                    Console.Error.WriteLine($"Could not load {path}: {e.Message}");
                }
            }

            var musicPath = Path.Combine(contentDir, "Music", "Ambient.ogg");
            try {
                if (File.Exists(musicPath)) {
                    _song = Song.FromUri("Ambient", new Uri(Path.GetFullPath(musicPath)));
                }
            } catch (Exception e) {
                Console.Error.WriteLine($"Could not load {musicPath}: {e.Message}");
            }
        }

        public void Update(float dt)
        {
            _clock += dt;
        }

        public void Play(GameClip clip, float delay = 0f, float volume = 1f)
        {
            if (!_settings.Sfx) return;

            if (delay > 0f) {
                Tweens.Delay(this, delay, () => Play(clip, 0f, volume));
                return;
            }

            if (_lastPlayed.TryGetValue(clip, out var last) && _clock - last < 0.05) return;
            _lastPlayed[clip] = _clock;

            if (_clips.TryGetValue(clip, out var effect)) {
                try {
                    effect.Play(Math.Max(0f, Math.Min(1f, volume)), 0f, 0f);
                } catch (Exception e) {
                    Console.Error.WriteLine($"Could not play {clip}: {e.Message}");
                }
            }
        }

        public void StartMusic()
        {
            if (!_settings.Music || _song == null) return;

            try {
                MediaPlayer.IsRepeating = true;
                if (MediaPlayer.State != MediaState.Playing) {
                    _musicLevel = 0f;
                    MediaPlayer.Volume = 0f;
                    MediaPlayer.Play(_song);
                }

                Tweens.Cancel(_musicTween);
                var from = _musicLevel;
                Tweens.Value(_musicTween, from, MusicVolume, MusicFadeTime, v => {
                    _musicLevel = v;
                    MediaPlayer.Volume = v;
                }).SetEase(Ease.InOutSine);
            } catch (Exception e) {
                Console.Error.WriteLine($"Could not play music: {e.Message}");
                _song = null;
            }
        }

        public void StopMusic()
        {
            Tweens.Cancel(_musicTween);
            try {
                MediaPlayer.Stop();
            } catch (Exception) {
                // ignore
            }
            _musicLevel = 0f;
        }

        public void SetMusic(bool on)
        {
            _settings.Music = on;
            if (on) StartMusic(); else StopMusic();
        }
    }
}
