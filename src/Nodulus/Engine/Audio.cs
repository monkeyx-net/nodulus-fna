using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Audio;
using NVorbis;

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
        private readonly string _musicPath;
        private MusicStream _music;
        private bool _musicFailed;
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

            _musicPath = Path.Combine(contentDir, "Music", "Ambient.ogg");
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
            if (!_settings.Music || _musicFailed) return;

            try {
                if (_music == null) {
                    if (!File.Exists(_musicPath)) {
                        _musicFailed = true;
                        return;
                    }
                    _music = new MusicStream(_musicPath);
                }
                if (!_music.Playing) {
                    _musicLevel = 0f;
                    _music.Volume = 0f;
                    _music.Play();
                }

                Tweens.Cancel(_musicTween);
                var from = _musicLevel;
                Tweens.Value(_musicTween, from, MusicVolume, MusicFadeTime, v => {
                    _musicLevel = v;
                    if (_music != null) _music.Volume = v;
                }).SetEase(Ease.InOutSine);
            } catch (Exception e) {
                Console.Error.WriteLine($"Could not play music: {e.Message}");
                _musicFailed = true;
                _music?.Dispose();
                _music = null;
            }
        }

        public void StopMusic()
        {
            Tweens.Cancel(_musicTween);
            try {
                _music?.Stop();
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

    /// <summary>
    /// Streams a looping Ogg Vorbis track through a DynamicSoundEffectInstance. FNA's Song/MediaPlayer opens a
    /// second audio device of its own, which fails (and crashes FAudio) on handhelds whose ALSA device can only
    /// be opened once; this plays on the same device as the sound effects instead.
    /// </summary>
    internal sealed class MusicStream : IDisposable
    {
        private const int FramesPerBuffer = 4096;
        private const int QueuedBuffers = 3;

        private readonly VorbisReader _reader;
        private readonly DynamicSoundEffectInstance _instance;
        private readonly float[] _samples;
        private readonly byte[] _pcm;

        public MusicStream(string path)
        {
            _reader = new VorbisReader(path);
            var channels = _reader.Channels;
            if (channels < 1 || channels > 2) {
                _reader.Dispose();
                throw new NotSupportedException($"{channels}-channel music is not supported");
            }

            _instance = new DynamicSoundEffectInstance(_reader.SampleRate,
                channels == 1 ? AudioChannels.Mono : AudioChannels.Stereo);
            _samples = new float[FramesPerBuffer * channels];
            _pcm = new byte[_samples.Length * 2];
            _instance.BufferNeeded += (sender, args) => Fill();
        }

        public bool Playing => _instance.State == SoundState.Playing;

        public float Volume {
            get => _instance.Volume;
            set => _instance.Volume = Math.Max(0f, Math.Min(1f, value));
        }

        public void Play()
        {
            Fill();
            _instance.Play();
        }

        public void Stop()
        {
            _instance.Stop();
        }

        private void Fill()
        {
            while (_instance.PendingBufferCount < QueuedBuffers) {
                var count = Read();
                if (count <= 0) return;

                for (var i = 0; i < count; i++) {
                    var v = _samples[i];
                    var s = v >= 1f ? short.MaxValue : v <= -1f ? short.MinValue : (short) (v * 32767f);
                    _pcm[i * 2] = (byte) s;
                    _pcm[i * 2 + 1] = (byte) (s >> 8);
                }
                _instance.SubmitBuffer(_pcm, 0, count * 2);
            }
        }

        // Reads a buffer's worth of samples, wrapping to the start of the track when it ends
        private int Read()
        {
            var total = 0;
            var rewound = false;
            while (total < _samples.Length) {
                var read = _reader.ReadSamples(_samples, total, _samples.Length - total);
                if (read > 0) {
                    total += read;
                    rewound = false;
                    continue;
                }
                if (rewound) break; // empty track
                _reader.DecodedPosition = 0;
                rewound = true;
            }
            return total;
        }

        public void Dispose()
        {
            _instance.Dispose();
            _reader.Dispose();
        }
    }
}
