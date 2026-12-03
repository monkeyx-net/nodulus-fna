using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Nodulus.Engine;
using Nodulus.Screens;

namespace Nodulus
{
    public class NodulusGame : Game
    {
        private readonly GraphicsDeviceManager _graphics;
        private readonly Options _options;

        private Screen _screen;
        private TitleScreen _title;
        private LevelSelectScreen _levelSelect;
        private PlayScreen _play;
        private Background _background;

        // Screen fade between menus
        private float _fade;
        private Screen _pending;
        private Action _pendingAction;

        public Renderer Renderer { get; private set; }
        public Fonts Fonts { get; private set; }
        public Audio Audio { get; private set; }
        public Settings Settings { get; }
        public InputState Input { get; } = new InputState();
        public Random Random { get; } = new Random();
        public double LastDelta { get; private set; }

        public NodulusGame(Options options)
        {
            _options = options;
            Settings = new Settings(options.SaveDir);

            _graphics = new GraphicsDeviceManager(this) {
                SynchronizeWithVerticalRetrace = true,
                PreferMultiSampling = options.Msaa,
                IsFullScreen = options.Fullscreen,
            };

            if (options.Width > 0 && options.Height > 0) {
                _graphics.PreferredBackBufferWidth = options.Width;
                _graphics.PreferredBackBufferHeight = options.Height;
            } else if (options.Fullscreen) {
                var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                _graphics.PreferredBackBufferWidth = mode.Width;
                _graphics.PreferredBackBufferHeight = mode.Height;
            } else {
                _graphics.PreferredBackBufferWidth = 960;
                _graphics.PreferredBackBufferHeight = 720;
            }

            IsFixedTimeStep = false;
            IsMouseVisible = !options.Fullscreen;
            Window.Title = "Nodulus";
            Window.AllowUserResizing = !options.Fullscreen;
            if (!string.IsNullOrEmpty(options.Script)) Input.LoadScript(options.Script);
        }

        protected override void LoadContent()
        {
            Renderer = new Renderer(GraphicsDevice);
            Fonts = new Fonts(GraphicsDevice, _options.ContentDir);
            Audio = new Audio(_options.ContentDir, Settings);
            _background = new Background();

            _title = new TitleScreen(this);
            _levelSelect = new LevelSelectScreen(this);
            _play = new PlayScreen(this);

            if (_options.StartLevel >= 0) {
                SetScreen(_play);
                _play.LoadLevel(Math.Min(_options.StartLevel, Core.Game.Levels.LevelCount - 1));
            } else {
                SetScreen(_title);
            }
        }

        private void SetScreen(Screen screen)
        {
            _screen?.Leave();
            _screen = screen;
            _screen.Enter();
        }

        /// <summary>Fades out, switches screen (running an action in between), and fades back in.</summary>
        private void Transition(Screen screen, Action action = null)
        {
            if (_pending != null) return;
            _pending = screen;
            _pendingAction = action;
        }

        public void ShowTitle() => Transition(_title);

        public void ShowLevelSelect(int level) => Transition(_levelSelect, () => _levelSelect.Select(level));

        public void Play(int level) => Transition(_play, () => _play.LoadLevel(level));

        protected override void Update(GameTime gameTime)
        {
            var dt = (float) Math.Min(0.1, gameTime.ElapsedGameTime.TotalSeconds);
            LastDelta = dt;

            Input.Update(dt);
            Audio.Update(dt);
            Tweens.Update(dt);
            _background.Update(Renderer, dt);

            if (_pending != null) {
                _fade = Math.Min(1f, _fade + dt * 5f);
                if (_fade >= 1f) {
                    var next = _pending;
                    var action = _pendingAction;
                    _pending = null;
                    _pendingAction = null;
                    SetScreen(next);
                    action?.Invoke();
                }
            } else {
                _fade = Math.Max(0f, _fade - dt * 4f);
                _screen.Update(dt);
            }

            if (_options.ScreenshotAfter > 0f) {
                _options.ScreenshotAfter -= dt;
                if (_options.ScreenshotAfter <= 0f) {
                    SaveScreenshot(_options.ScreenshotPath);
                    Exit();
                }
            }

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(150, 154, 140), 1f, 0);
            _background.Draw(Renderer);
            _screen.Draw();

            if (_fade > 0.001f) {
                Renderer.Begin2D();
                Renderer.Rect(0, 0, Renderer.Width, Renderer.Height, new Color(150, 154, 140) * _fade);
                Renderer.End2D();
            }

            base.Draw(gameTime);
        }

        /// <summary>Test hook: saves the back buffer as PNG (used with --screenshot for headless checks).</summary>
        private void SaveScreenshot(string path)
        {
            try {
                var w = GraphicsDevice.PresentationParameters.BackBufferWidth;
                var h = GraphicsDevice.PresentationParameters.BackBufferHeight;
                var target = new RenderTarget2D(GraphicsDevice, w, h, false, SurfaceFormat.Color, DepthFormat.Depth24);
                GraphicsDevice.SetRenderTarget(target);
                Draw(new GameTime());
                GraphicsDevice.SetRenderTarget(null);
                using (var stream = System.IO.File.Create(path)) {
                    target.SaveAsPng(stream, w, h);
                }
                Console.WriteLine($"Saved screenshot to {path}");
            } catch (Exception e) {
                Console.Error.WriteLine($"Screenshot failed: {e}");
            }
        }
    }
}
