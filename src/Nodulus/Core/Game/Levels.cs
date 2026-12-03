using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Core.Builders;
using Core.Data;
using Core.Items;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Core.Game
{
    /// <summary>
    /// Serializes/deserializes levels. Levels are organized into yaml files with minimal information to
    /// reconstruct the current game state. The yaml files specify x,y coordinates of the nodes along with the
    /// coordinates and directions of the arcs for each game board level.
    ///
    /// FNA port: the Unity Resources/persistentDataPath lookups are replaced by plain files. Call
    /// <see cref="Init"/> once at startup with the bundled level pack and a writable save directory.
    /// </summary>
    public static class Levels
    {
        private static string _savedLevels;

        private static LevelPack OriginalLevels;
        private static LevelPack CurrentLevels;

        public static int LevelCount => CurrentLevels.Levels.Count;

        public static int CurrentLevelNum => CurrentLevels.CurrentLevelNum;

        public static string CurrentLanguage => CurrentLevels.CurrentLanguage;

        public static Dictionary<string, Dictionary<string, string>> Localization => CurrentLevels.Localization;

        public static IReadOnlyList<Level> All => CurrentLevels.Levels;

        public static void Init(string bundledLevelsPath, string saveDirectory)
        {
            Directory.CreateDirectory(saveDirectory);
            _savedLevels = Path.Combine(saveDirectory, "SavedLevels.yaml");
            LevelParser.TempFilePath = Path.Combine(saveDirectory, "TempLevels.yaml");

            var bundled = File.ReadAllText(bundledLevelsPath);
            OriginalLevels = LevelParser.DeserializeLevelPackText(bundled);
            CurrentLevels = LevelParser.DeserializeLevelPack(_savedLevels, bundled);

            // A save from an older level pack may hold fewer levels; top it up from the bundled pack
            for (var i = CurrentLevels.Levels.Count; i < OriginalLevels.Levels.Count; i++) {
                CurrentLevels.Levels.Add(OriginalLevels.Levels[i]);
            }
        }

        public static GameBoard BuildLevel(int levelNum, bool restart = false)
        {
            if (levelNum < 0 || levelNum >= LevelCount) {
                return null;
            }

            // Restarting resets the board but keeps the level's win count and best score
            var saved = CurrentLevels.Levels[levelNum];
            var level = restart
                ? new Level(OriginalLevels.Levels[levelNum]) {
                    WinCount = saved.WinCount,
                    MovesBestScore = saved.MovesBestScore
                }
                : saved;

            var board = GameBoardBuilder.BuildBoard(level);

            return board;
        }

        public static void SaveLevel(Level level, bool win = false)
        {
            if (win) {
                var originalLevel = OriginalLevels.Levels[level.Number];
                
                var winCount = level.WinCount + 1;
                level = new Level(originalLevel) {
                    WinCount = winCount,
                    MovesBestScore = level.MovesBestScore
                };
            }
            
            CurrentLevels.CurrentLevelNum = level.Number;
            CurrentLevels.Levels[level.Number] = level;
            
            LevelParser.SerializeLevelPack(CurrentLevels, _savedLevels);
        }

        public static void SetCurrentLevel(int levelNum)
        {
            CurrentLevels.CurrentLevelNum = levelNum;
            LevelParser.SerializeLevelPack(CurrentLevels, _savedLevels);
        }
    }

    /// <summary>
    /// Utility for serializing/deserializing levels to/from basic data classes.
    /// </summary>
    public static class LevelParser
    {
        internal static string TempFilePath;

        public static LevelPack DeserializeLevelPack(string filePath, string fallbackText)
        {
            // If the save file doesn't exist (or is unreadable), start from the bundled pack
            if (!File.Exists(filePath)) {
                return DeserializeLevelPackText(fallbackText);
            }

            try {
                return DeserializeLevelPackText(File.ReadAllText(filePath));
            } catch (Exception e) {
                Console.Error.WriteLine($"Could not read {filePath}, starting fresh: {e.Message}");
                return DeserializeLevelPackText(fallbackText);
            }
        }

        /// <summary>
        /// Deserializes a level pack from yaml text.
        /// </summary>
        public static LevelPack DeserializeLevelPackText(string fileText)
        {
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
            
            using (var reader = new StringReader(fileText)) {
                var levelPackSer = deserializer.Deserialize<LevelPackSer>(reader);
                return new LevelPack(levelPackSer);
            }
        }

        /// <summary>
        /// Saves the level pack to persistent storage. The file is small, so this is written synchronously
        /// through a temporary file to avoid corrupting the save if the device is switched off mid-write.
        /// </summary>
        public static void SerializeLevelPack(LevelPack levelPack, string filePath)
        {
            var levelPackSer = LevelPackSer.Create(levelPack);
            
            var serializer = new SerializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .Build();

            try {
                using (var tempFileWriter = new StreamWriter(TempFilePath)) {
                    serializer.Serialize(tempFileWriter, levelPackSer);
                }

                File.Copy(TempFilePath, filePath, true);
                File.Delete(TempFilePath);
            } catch (Exception e) {
                Console.Error.WriteLine($"Could not save progress to {filePath}: {e.Message}");
            }
        }

        /// <summary>
        /// A level pack as it is laid out in a yaml file
        /// </summary>
        public class LevelPackSer
        {
            public LevelPackInfo Info { get; set; }
            public int CurrentLevel { get; set; }
            public string CurrentLanguage { get; set; }
            public Dictionary<string, Dictionary<string, string>> Localization { get; set; }
            public List<LevelSer> Levels { get; set; }

            public static LevelPackSer Create(LevelPack levelPack)
            {
                return new LevelPackSer {
                    Info = levelPack.PackInfo,
                    Levels = levelPack.Levels.Select(LevelSer.Create).ToList(),
                    CurrentLevel = levelPack.CurrentLevelNum,
                    CurrentLanguage = levelPack.CurrentLanguage,
                    Localization = levelPack.Localization
                };
            }
        }

        /// <summary>
        /// A level as it is laid out in a yaml file
        /// </summary>
        public class LevelSer
        {
            public string Name { get; set; }
            public string Description { get; set; }
            public long Moves { get; set; }
            public long MovesBestScore { get; set; }
            public double TimeElapsed { get; set; }
            public long WinCount { get; set; }
            
            public List<int[]> Nodes { get; set; }
            public List<PointDirSer> Arcs { get; set; }
            
            public int[] StartNode { get; set; }
            public int[] FinalNode { get; set; }
            public Direction StartPull { get; set; } = Direction.None;
            
            public List<PointDirSer> Tutorial { get; set; }
            
            public Dictionary<string, string> Localization { get; set; }

            public static LevelSer Create(Level level)
            {
                return new LevelSer {
                    Name = level.Name,
                    Description = level.Description,
                    Moves = level.Moves,
                    MovesBestScore = level.MovesBestScore,
                    TimeElapsed = level.TimeElapsed,
                    Nodes = level.Nodes.Select(node => new[] {node.x, node.y}).ToList(),
                    Arcs = level.Arcs
                        .Select(arc => new PointDirSer {
                            Parent = new[] {arc.Point.x, arc.Point.y},
                            Direction = arc.Direction
                        })
                        .ToList(),
                    StartNode = new[] {level.StartNode.x, level.StartNode.y},
                    FinalNode = new[] {level.FinalNode.x, level.FinalNode.y},
                    StartPull = level.StartPull,
                    WinCount = level.WinCount,
                    Tutorial = level.Tutorial
                        ?.Select(arc => new PointDirSer {
                            Parent = new[] {arc.Point.x, arc.Point.y},
                            Direction = arc.Direction
                        })
                        ?.ToList(),
                    Localization = level.Localization
                };
            }
        }

        public class PointDirSer
        {
            public int[] Parent { get; set; }
            public Direction Direction { get; set; }
        }
    }

    /// <summary>
    /// A collection of levels
    /// </summary>
    public class LevelPack
    {
        public LevelPackInfo PackInfo { get; }
        public int CurrentLevelNum { get; set; }
        public string CurrentLanguage { get; }
        public Dictionary<string, Dictionary<string, string>> Localization { get; }
        public List<Level> Levels { get; }

        public LevelPack(LevelParser.LevelPackSer levelPackSer)
        {
            PackInfo = levelPackSer.Info;
            CurrentLanguage = levelPackSer.CurrentLanguage;
            Levels = levelPackSer.Levels
                .Select((levelSer, i) => new Level(levelSer, i))
                .ToList();
            CurrentLevelNum = levelPackSer.CurrentLevel;
            Localization = levelPackSer.Localization;
        }
    }

    public class LevelPackInfo
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public string Version { get; set; }
        public List<string> AvailableLanguages { get; set; }
    }

    /// <summary>
    /// Information about the game state for one level.
    /// </summary>
    public class Level
    {
        public string Name { get; }
        public string Description { get; }
        public long Moves { get; }
        public long MovesBestScore { get; set; }
        public double TimeElapsed { get; }
        public long WinCount { get; set; }
        
        public int Number { get; }
        
        public List<Point> Nodes { get; }
        public List<PointDir> Arcs { get; }

        public Point StartNode { get; }
        public Point FinalNode { get; }
        
        public Direction StartPull { get; }
        
        public List<PointDir> Tutorial { get; }
        
        public Dictionary<string, string> Localization { get; }
        
        /// <summary>
        /// Unpacks the serialized level and extrapolates fields from serialized structure.
        /// </summary>
        public Level(LevelParser.LevelSer levelSer, int number)
        {
            Name = levelSer.Name;
            Description = levelSer.Description;
            Moves = levelSer.Moves;
            MovesBestScore = levelSer.MovesBestScore;
            TimeElapsed = levelSer.TimeElapsed;
            WinCount = levelSer.WinCount;

            Number = number;

            Nodes = levelSer.Nodes
                .Select(node => new Point(node[0], node[1]))
                .ToList();

            Arcs = levelSer.Arcs
                .Select(arc => {
                    var point = new Point(arc.Parent[0], arc.Parent[1]);
                    return new PointDir(point, arc.Direction);
                })
                .ToList();

            var startNode = levelSer.StartNode ?? levelSer.Nodes[0];
            var finalNode = levelSer.FinalNode ?? levelSer.Nodes[levelSer.Nodes.Count - 1];
            
            StartNode = new Point(startNode[0], startNode[1]);
            FinalNode = new Point(finalNode[0], finalNode[1]);

            StartPull = levelSer.StartPull;

            Tutorial = levelSer.Tutorial
                ?.Select(arc => {
                    var point = new Point(arc.Parent[0], arc.Parent[1]);
                    return new PointDir(point, arc.Direction);
                })
                ?.ToList();

            Localization = levelSer.Localization;
        }

        public Level(string name, string description, int number,
            IEnumerable<Point> nodes, IEnumerable<PointDir> arcs,
            Point startNode, Point finalNode, Direction startPull = Direction.None,
            long moves = 0, long movesBestScore = 0, double timeElapsed = 0, long winCount = 0,
            IEnumerable<PointDir> tutorial = null)
        {
            Name = name;
            Description = description;
            Moves = moves;
            MovesBestScore = movesBestScore;
            TimeElapsed = timeElapsed;
            WinCount = winCount;

            Number = number;

            Nodes = nodes.ToList();
            Arcs = arcs.ToList();

            StartNode = startNode;
            FinalNode = finalNode;

            StartPull = startPull;

            Tutorial = tutorial?.ToList();
        }

        public Level(Level level)
        {
            Name = level.Name;
            Description = level.Description;
            Moves = level.Moves;
            MovesBestScore = level.MovesBestScore;
            TimeElapsed = level.TimeElapsed;
            WinCount = level.WinCount;

            Number = level.Number;

            Nodes = level.Nodes;
            Arcs = level.Arcs;

            StartNode = level.StartNode;
            FinalNode = level.FinalNode;

            StartPull = level.StartPull;

            Tutorial = level.Tutorial;
        }
    }
}
