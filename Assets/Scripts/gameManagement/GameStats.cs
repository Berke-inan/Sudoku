using System;
using System.Collections.Generic;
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
        public int badges; // bit n = GameStats.Badges[n] kazanıldı
        public int points; // harcanabilir bakiye: her kazanmanın puanı eklenir
        public int streak, freezes;
        public int lastWinDay; // GameStats.Today() değeri, 0 = hiç kazanılmadı
        public int questDay;
        public int[] questProgress = new int[GameStats.QuestsPerDay]; // TodaysQuests() sırasıyla
        public int questsDone;
        public bool sweptOnce; // bir günde tüm görevler bitirildi mi
    }

    // Puan hesabı ve yerel istatistik
    public static class GameStats
    {
        const int PointsPerSecond = 2, HintPenalty = 100, MistakePenalty = 50;

        // Sıra kayıttaki bit numarasıdır: yeni rozet yalnızca sona eklenir
        public static readonly (string name, string description)[] Badges =
        {
            ("FIRST STEP", "Solve your first puzzle"),
            ("SPEEDSTER", "Solve in under 3 minutes"),
            ("FLAWLESS", "Solve with no mistakes"),
            ("SELF MADE", "Solve without hints"),
            ("HARD BOILED", "Solve a Hard puzzle"),
            ("UNTOUCHABLE", "Hard, no mistakes, no hints"),
            ("ALL-ROUNDER", "Win on every difficulty"),
            ("VETERAN", "Win 10 puzzles"),
            ("CENTURION", "Win 100 puzzles"),
            ("ON A ROLL", "Reach a 3-day streak"),
            ("WEEK WARRIOR", "Reach a 7-day streak"),
            ("UNSTOPPABLE", "Reach a 30-day streak"),
            ("CLEAN SWEEP", "Finish all daily quests in a day"),
            ("QUESTER", "Complete 10 daily quests"),
        };

        public const int FreezePrice = 5000, MaxFreezes = 2;

        // Yerel takvim günü; testler günü değiştirebilsin diye değiştirilebilir
        public static Func<int> Today = DefaultToday;
        public static int DefaultToday() => (DateTime.Now.Date - new DateTime(2020, 1, 1)).Days;

        // Son kazanmadan bu yana tamamen kaçırılan gün sayısı
        static int MissedDays(StatsData data) => Mathf.Max(0, Today() - data.lastWinDay - 1);

        // Ekranda gösterilecek seri: kaçırılan günleri dondurucular karşılamıyorsa 0
        public static int CurrentStreak(StatsData data) => MissedDays(data) <= data.freezes ? data.streak : 0;

        public static bool TryBuyFreeze()
        {
            var data = Load();
            if (data.freezes >= MaxFreezes || data.points < FreezePrice) return false;

            data.streak = CurrentStreak(data); // kopmuş seri sonradan alınan dondurucuyla dirilmesin
            data.points -= FreezePrice;
            data.freezes++;
            Save(data);
            return true;
        }

        static void AdvanceStreak(StatsData data)
        {
            int today = Today();
            if (data.lastWinDay != 0 && today <= data.lastWinDay) return; // aynı gün ya da saat geri alınmış

            int missed = MissedDays(data);
            if (data.streak == 0 || missed > data.freezes) data.streak = 1;
            else
            {
                data.freezes -= missed;
                data.streak++;
            }

            data.lastWinDay = today;
        }

        public const int QuestsPerDay = 3;
        const int WinQuest = 0, HardQuest = 1, FlawlessQuest = 2, NoHintQuest = 3, NotesQuest = 4, TwoWinsQuest = 5, FastQuest = 6;

        // Görev havuzu; yeni özellik geldikçe buraya da görev eklenir
        public static readonly (string name, int target, int reward)[] Quests =
        {
            ("Solve a puzzle", 1, 500),
            ("Solve a Hard puzzle", 1, 1500),
            ("Solve with no mistakes", 1, 1000),
            ("Solve without hints", 1, 1000),
            ("Add 20 notes", 20, 500),
            ("Solve 2 puzzles", 2, 1000),
            ("Solve in under 10 minutes", 1, 750),
        };

        // Güne göre döner: aynı gün aynı görevler, üçü birbirinden farklı
        public static int[] TodaysQuests()
        {
            var picked = new int[QuestsPerDay];
            for (int i = 0; i < QuestsPerDay; i++) picked[i] = (Today() + i * 2) % Quests.Length;
            return picked;
        }

        // Yeni güne geçildiyse ilerleme sıfırlanır (saat geri alınırsa sıfırlanmaz)
        public static StatsData LoadForToday()
        {
            var data = Load();
            if (Today() > data.questDay || data.questProgress == null || data.questProgress.Length != QuestsPerDay)
            {
                data.questDay = Today();
                data.questProgress = new int[QuestsPerDay];
            }
            return data;
        }

        // Kazanılan oyunu görevlere işler, bu oyunla tamamlananların adlarını döndürür
        public static List<string> RecordQuestWin(Difficulty difficulty, float seconds, int mistakes, int hintsUsed)
        {
            var data = LoadForToday();
            var completed = new List<string>();

            Progress(data, WinQuest, completed);
            Progress(data, TwoWinsQuest, completed);
            if (difficulty == Difficulty.Hard) Progress(data, HardQuest, completed);
            if (mistakes == 0) Progress(data, FlawlessQuest, completed);
            if (hintsUsed == 0) Progress(data, NoHintQuest, completed);
            if (seconds < 600f) Progress(data, FastQuest, completed);

            Save(data);
            return completed;
        }

        public static void RecordNote()
        {
            var data = LoadForToday();
            var completed = new List<string>();
            if (!Progress(data, NotesQuest, completed)) return;

            // Not görevi kazanma dışında biter; görev rozetleri sonraki kazanmayı beklemesin
            if (completed.Count > 0) Unlock(data, QuestBadges(data));
            Save(data);
        }

        // Görev bugün aktif ve bitmemişse bir ilerletir; bitince ödülü bakiyeye ekler
        static bool Progress(StatsData data, int quest, List<string> completed)
        {
            int slot = Array.IndexOf(TodaysQuests(), quest);
            var (name, target, reward) = Quests[quest];
            if (slot < 0 || data.questProgress[slot] >= target) return false;

            if (++data.questProgress[slot] < target) return true;

            data.points += reward;
            data.questsDone++;
            completed.Add(name);

            var today = TodaysQuests();
            bool all = true;
            for (int i = 0; i < QuestsPerDay; i++) all &= data.questProgress[i] >= Quests[today[i]].target;
            data.sweptOnce |= all;
            return true;
        }

        // Görev rozetleri Badges listesinde bu sıradan başlar
        const int QuestBadgeStart = 12;

        static bool[] QuestBadges(StatsData data)
        {
            var earned = new bool[Badges.Length];
            earned[QuestBadgeStart] = data.sweptOnce;
            earned[QuestBadgeStart + 1] = data.questsDone >= 10;
            return earned;
        }

        static List<string> Unlock(StatsData data, bool[] earned)
        {
            var unlocked = new List<string>();
            for (int i = 0; i < earned.Length; i++)
            {
                if (!earned[i] || (data.badges & (1 << i)) != 0) continue;
                data.badges |= 1 << i;
                unlocked.Add(Badges[i].name);
            }
            return unlocked;
        }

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
            data.points += score;
            AdvanceStreak(data);
            if (newBest) s.bestScore = score;
            if (s.bestTime <= 0f || seconds < s.bestTime) s.bestTime = seconds;

            Save(data);
            return newBest;
        }

        // RecordWin'den sonra çağrılır; yalnızca bu kazanmayla yeni açılan rozetlerin adlarını döndürür
        public static List<string> AwardBadges(Difficulty difficulty, float seconds, int mistakes, int hintsUsed)
        {
            var data = Load();
            int wins = 0;
            bool everyLevel = true;
            foreach (var s in data.byDifficulty)
            {
                wins += s.won;
                everyLevel &= s.won > 0;
            }

            bool hard = difficulty == Difficulty.Hard;
            bool[] earned =
            {
                wins >= 1,
                seconds < 180f,
                mistakes == 0,
                hintsUsed == 0,
                hard,
                hard && mistakes == 0 && hintsUsed == 0,
                everyLevel,
                wins >= 10,
                wins >= 100,
                data.streak >= 3,
                data.streak >= 7,
                data.streak >= 30,
                data.sweptOnce,
                data.questsDone >= 10,
            };

            var unlocked = Unlock(data, earned);
            if (unlocked.Count > 0) Save(data);
            return unlocked;
        }

        static void Save(StatsData data)
        {
            try { File.WriteAllText(PathToFile, JsonUtility.ToJson(data)); }
            catch (Exception e) { Debug.LogWarning("Stats save failed: " + e.Message); }
        }
    }
}
