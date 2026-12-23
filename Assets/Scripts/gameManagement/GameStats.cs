using System;
using System.IO;
using Ui;
using UnityEngine;

namespace gameManagement
{
    [Serializable]
    public class DifficultyStats
    {
        public int played, won, bestScore;
        public float bestTime; // 0 = henüz kazanılmadı
    }

    [Serializable]
    public class StatsData
    {
        public DifficultyStats[] byDifficulty = { new DifficultyStats(), new DifficultyStats(), new DifficultyStats() };
    }

    // Puan hesabı ve yerel istatistik
    public static class GameStats
    {
        const int PointsPerSecond = 2, HintPenalty = 100, MistakePenalty = 50;

        // Testler kendi dosyasını kullanabilsin diye değiştirilebilir; null = varsayılan yol
        public static string FilePath;

        static string PathToFile => FilePath ?? Path.Combine(Application.persistentDataPath, "stats.json");

        // Zorluk taban puanı + hedef sürenin altındaki her saniye için bonus - ipucu ve hata cezaları
        public static int Score(Difficulty difficulty, float seconds, int mistakes, int hintsUsed)
        {
            int level = (int)difficulty;
            int basePoints = 1000 * (level + 1);
            int parSeconds = 600 + 300 * level;
            int bonus = Mathf.Max(0, parSeconds - (int)seconds) * PointsPerSecond;
            return Mathf.Max(0, basePoints + bonus - hintsUsed * HintPenalty - mistakes * MistakePenalty);
        }

        public static StatsData Load()
        {
            try
            {
                if (File.Exists(PathToFile))
                {
                    var data = JsonUtility.FromJson<StatsData>(File.ReadAllText(PathToFile));
                    if (data?.byDifficulty != null && data.byDifficulty.Length == 3) return data;
                }
            }
            catch (Exception e) { Debug.LogWarning("Stats load failed: " + e.Message); }

            return new StatsData();
        }

        public static void RecordStart(Difficulty difficulty)
        {
            var data = Load();
            data.byDifficulty[(int)difficulty].played++;
            Save(data);
        }

        // Yeni en yüksek puan ise true
        public static bool RecordWin(Difficulty difficulty, float seconds, int score)
        {
            var data = Load();
            var s = data.byDifficulty[(int)difficulty];
            bool newBest = score > s.bestScore;

            s.won++;
            if (newBest) s.bestScore = score;
            if (s.bestTime <= 0f || seconds < s.bestTime) s.bestTime = seconds;

            Save(data);
            return newBest;
        }

        static void Save(StatsData data)
        {
            try { File.WriteAllText(PathToFile, JsonUtility.ToJson(data)); }
            catch (Exception e) { Debug.LogWarning("Stats save failed: " + e.Message); }
        }
    }
}
