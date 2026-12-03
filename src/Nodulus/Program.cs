using System;
using System.Globalization;
using System.IO;
using Core.Game;

namespace Nodulus
{
    public class Options
    {
        public string ContentDir;
        public string SaveDir;
        public bool Fullscreen = true;
        public bool Msaa = true;
        public int Width;
        public int Height;
        public int StartLevel = -1;
        public float ScreenshotAfter;
        public string ScreenshotPath = "screenshot.png";
        public string Script;
    }

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            var options = new Options {
                ContentDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content"),
                SaveDir = DefaultSaveDir(),
            };

            if (Environment.GetEnvironmentVariable("NODULUS_MSAA") == "0") options.Msaa = false;

            for (var i = 0; i < args.Length; i++) {
                switch (args[i]) {
                    case "--windowed":
                        options.Fullscreen = false;
                        break;
                    case "--fullscreen":
                        options.Fullscreen = true;
                        break;
                    case "--no-msaa":
                        options.Msaa = false;
                        break;
                    case "--size" when i + 1 < args.Length:
                        var parts = args[++i].Split('x');
                        options.Width = int.Parse(parts[0], CultureInfo.InvariantCulture);
                        options.Height = int.Parse(parts[1], CultureInfo.InvariantCulture);
                        break;
                    case "--level" when i + 1 < args.Length:
                        options.StartLevel = int.Parse(args[++i], CultureInfo.InvariantCulture) - 1;
                        break;
                    case "--save-dir" when i + 1 < args.Length:
                        options.SaveDir = args[++i];
                        break;
                    case "--screenshot" when i + 2 < args.Length:
                        options.ScreenshotAfter = float.Parse(args[++i], CultureInfo.InvariantCulture);
                        options.ScreenshotPath = args[++i];
                        break;
                    case "--script" when i + 1 < args.Length:
                        options.Script = args[++i];
                        break;
                    case "--help":
                    case "-h":
                        Console.WriteLine("Nodulus [--windowed] [--size WxH] [--level N] [--save-dir DIR] [--no-msaa]");
                        return 0;
                }
            }

            try {
                Levels.Init(Path.Combine(options.ContentDir, "Levels", "BeginnerLevels.yaml"), options.SaveDir);

                using (var game = new NodulusGame(options)) {
                    game.Run();
                }
                return 0;
            } catch (Exception e) {
                Console.Error.WriteLine(e);
                return 1;
            }
        }

        private static string DefaultSaveDir()
        {
            var env = Environment.GetEnvironmentVariable("NODULUS_SAVE_DIR");
            if (!string.IsNullOrEmpty(env)) return env;

            var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (string.IsNullOrEmpty(xdg)) {
                xdg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
            }
            return Path.Combine(xdg, "Nodulus");
        }
    }
}
