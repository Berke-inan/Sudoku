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
        public int questWeek;
        public int[] weeklyProgress = new int[GameStats.QuestsPerDay]; // ThisWeeksQuests() sırasıyla
        public bool weekSweptOnce;
        public int ratedWins, flawlessWins, hintlessWins; // radar grafiği için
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
            ("WELL ROUNDED", "Every profile skill at 50%"),
            ("WEEK CHAMPION", "Finish all weekly quests in a week"),
            ("BLITZ START", "Win a Blitz game"),
            ("BEAT THE CLOCK", "Win Blitz with 2 minutes left"),
            ("NIGHT OWL", "Win a Fog of War game"),
            ("THROUGH THE MIST", "Win Fog of War on Hard"),
            ("DUNGEON DELVER", "Clear a Dungeon floor"),
            ("DUNGEON MASTER", "Complete a Dungeon run"),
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
        public const int FloorCleared = 1, RunCompleted = 2; // Zindan ilerlemesi, 0 = zindan değil
        const int WinQuest = 0, HardQuest = 1, FlawlessQuest = 2, NoHintQuest = 3, NotesQuest = 4, TwoWinsQuest = 5, FastQuest = 6, BlitzQuest = 7, FogQuest = 8, FloorQuest = 9;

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
            ("Solve a Blitz puzzle", 1, 1000),
            ("Solve a Fog of War puzzle", 1, 1000),
            ("Clear a Dungeon floor", 1, 1000),
        };

        public static readonly (string name, int target, int reward)[] WeeklyQuests =
        {
            ("Solve 10 puzzles", 10, 3000),
            ("Solve 3 Hard puzzles", 3, 4000),
            ("Solve 5 with no mistakes", 5, 3000),
            ("Add 100 notes", 100, 2000),
            ("Solve 5 without hints", 5, 3000),
            ("Solve 5 Blitz puzzles", 5, 4000),
            ("Solve 3 Fog of War puzzles", 3, 4000),
            ("Complete a Dungeon run", 1, 5000),
        };
        const int TenWinsWeekly = 0, HardWeekly = 1, FlawlessWeekly = 2, NotesWeekly = 3, NoHintWeekly = 4, BlitzWeekly = 5, FogWeekly = 6, RunWeekly = 7;

        // Gün 0 (2020-01-01) çarşamba; +2 ile haftalar pazartesi başlar
        static int Week => (Today() + 2) / 7;

        public static int[] ThisWeeksQuests() => Rotate(Week, WeeklyQuests.Length);

        static int[] Rotate(int period, int poolSize)
        {
            var picked = new int[QuestsPerDay];
            for (int i = 0; i < QuestsPerDay; i++) picked[i] = (period + i * 2) % poolSize;
            return picked;
        }

        // Güne göre döner: aynı gün aynı görevler, üçü birbirinden farklı
        public static int[] TodaysQuests() => Rotate(Today(), Quests.Length);

        // Yeni güne geçildiyse ilerleme sıfırlanır (saat geri alınırsa sıfırlanmaz)
        public static StatsData LoadForToday()
        {
            var data = Load();
            if (Today() > data.questDay || data.questProgress == null || data.questProgress.Length != QuestsPerDay)
            {
                data.questDay = Today();
                data.questProgress = new int[QuestsPerDay];
            }
            if (Week > data.questWeek || data.weeklyProgress == null || data.weeklyProgress.Length != QuestsPerDay)
            {
                data.questWeek = Week;
                data.weeklyProgress = new int[QuestsPerDay];
            }
            return data;
        }

        // Kazanılan oyunu görevlere işler, bu oyunla tamamlananların adlarını döndürür
        public static List<string> RecordQuestWin(Difficulty difficulty, float seconds, int mistakes, int hintsUsed, bool blitz = false, bool fog = false, int dungeon = 0)
        {
            var data = LoadForToday();
            var completed = new List<string>();

            Daily(data, WinQuest, completed);
            Daily(data, TwoWinsQuest, completed);
            Weekly(data, TenWinsWeekly, completed);
            if (difficulty == Difficulty.Hard)
            {
                Daily(data, HardQuest, completed);
                Weekly(data, HardWeekly, completed);
            }
            if (mistakes == 0)
            {
                Daily(data, FlawlessQuest, completed);
                Weekly(data, FlawlessWeekly, completed);
            }
            if (hintsUsed == 0)
            {
                Daily(data, NoHintQuest, completed);
                Weekly(data, NoHintWeekly, completed);
            }
            if (seconds < 600f) Daily(data, FastQuest, completed);
            if (blitz)
            {
                Daily(data, BlitzQuest, completed);
                Weekly(data, BlitzWeekly, completed);
            }
            if (fog)
            {
                Daily(data, FogQuest, completed);
                Weekly(data, FogWeekly, completed);
            }
            if (dungeon >= FloorCleared) Daily(data, FloorQuest, completed);
            if (dungeon == RunCompleted) Weekly(data, RunWeekly, completed);

            Save(data);
            return completed;
        }

        public static void RecordNote()
        {
            var data = LoadForToday();
            var completed = new List<string>();
            bool changed = Daily(data, NotesQuest, completed);
            changed |= Weekly(data, NotesWeekly, completed);
            if (!changed) return;

            // Not görevi kazanma dışında biter; görev rozetleri sonraki kazanmayı beklemesin
            if (completed.Count > 0) Unlock(data, QuestBadges(data));
            Save(data);
        }

        static bool Daily(StatsData data, int quest, List<string> completed)
        {
            if (!Progress(data, Quests, TodaysQuests(), data.questProgress, quest, completed, out bool finished, out bool all))
                return false;
            if (finished) data.questsDone++;
            data.sweptOnce |= all;
            return true;
        }

        static bool Weekly(StatsData data, int quest, List<string> completed)
        {
            if (!Progress(data, WeeklyQuests, ThisWeeksQuests(), data.weeklyProgress, quest, completed, out _, out bool all))
                return false;
            data.weekSweptOnce |= all;
            return true;
        }

        // Görev şu an aktif ve bitmemişse bir ilerletir; bitince ödülü bakiyeye ekler
        static bool Progress(StatsData data, (string name, int target, int reward)[] pool, int[] active, int[] progress,
            int quest, List<string> completed, out bool finished, out bool all)
        {
            finished = all = false;
            int slot = Array.IndexOf(active, quest);
            var (name, target, reward) = pool[quest];
            if (slot < 0 || progress[slot] >= target) return false;

            if (++progress[slot] < target) return true;

            finished = true;
            data.points += reward;
            completed.Add(name);

            all = true;
            for (int i = 0; i < QuestsPerDay; i++) all &= progress[i] >= pool[active[i]].target;
            return true;
        }

        // Görev rozetleri Badges listesinde bu sıradan başlar
        const int QuestBadgeStart = 12, WeekChampionBadge = 15;

        static bool[] QuestBadges(StatsData data)
        {
            var earned = new bool[Badges.Length];
            earned[QuestBadgeStart] = data.sweptOnce;
            earned[QuestBadgeStart + 1] = data.questsDone >= 10;
            earned[WeekChampionBadge] = data.weekSweptOnce;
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

        public static readonly string[] SkillNames = { "SPEED", "ACCURACY", "NO HINTS", "WIN RATE", "STREAK" };

        // Radar eksenleri, 0..1 (SkillNames sırasıyla)
        public static float[] Skills(StatsData data)
        {
            float speed = 0;
            int levelsWon = 0, played = 0, won = 0;
            for (int i = 0; i < data.byDifficulty.Length; i++)
            {
                var s = data.byDifficulty[i];
                played += s.played;
                won += s.won;
                if (s.won == 0) continue;
                speed += Mathf.Clamp01(1f - s.bestTime / ParSeconds(i));
                levelsWon++;
            }

            float Share(int part, int whole) => whole > 0 ? Mathf.Clamp01((float)part / whole) : 0f;
            return new[]
            {
                levelsWon > 0 ? speed / levelsWon : 0f,
                Share(data.flawlessWins, data.ratedWins),
                Share(data.hintlessWins, data.ratedWins),
                Share(won, played),
                Share(CurrentStreak(data), 7),
            };
        }

        // Testler kendi dosyasını kullanabilsin diye değiştirilebilir; null = varsayılan yol
        public static string FilePath;

        static string PathToFile => FilePath ?? Path.Combine(Application.persistentDataPath, "stats.json");

        static int ParSeconds(int level) => 600 + 300 * level;

        // Zorluk taban puanı + hedef sürenin altındaki her saniye için bonus - ipucu ve hata cezaları
        public static int Score(Difficulty difficulty, float seconds, int mistakes, int hintsUsed)
        {
            int level = (int)difficulty;
            int basePoints = 1000 * (level + 1);
            int bonus = Mathf.Max(0, ParSeconds(level) - (int)seconds) * PointsPerSecond;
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
        public static bool RecordWin(Difficulty difficulty, float seconds, int score, int mistakes = 0, int hintsUsed = 0)
        {
            var data = Load();
            var s = data.byDifficulty[(int)difficulty];
            bool newBest = score > s.bestScore;

            s.won++;
            data.points += score;
            data.ratedWins++;
            if (mistakes == 0) data.flawlessWins++;
            if (hintsUsed == 0) data.hintlessWins++;
            AdvanceStreak(data);
            if (newBest) s.bestScore = score;
            if (s.bestTime <= 0f || seconds < s.bestTime) s.bestTime = seconds;

            Save(data);
            return newBest;
        }

        // RecordWin'den sonra çağrılır; yalnızca bu kazanmayla yeni açılan rozetlerin adlarını döndürür
        public static List<string> AwardBadges(Difficulty difficulty, float seconds, int mistakes, int hintsUsed,
            bool blitz = false, float timeLeft = 0f, bool fog = false, int dungeon = 0)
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
                Array.TrueForAll(Skills(data), v => v >= 0.5f),
                data.weekSweptOnce,
                blitz,
                blitz && timeLeft >= 120f,
                fog,
                fog && hard,
                dungeon >= FloorCleared,
                dungeon == RunCompleted,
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
