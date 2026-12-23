using gameManagement;
using NUnit.Framework;
using Ui;
using UnityEngine.UIElements;
using static Sudoku.Tests.TestRig;

namespace Sudoku.Tests
{
    public class StatsTests
    {
        TestRig rig;

        [SetUp] public void SetUp() => rig = TestRig.Create();
        [TearDown] public void TearDown() => rig.Dispose();

        static DifficultyStats Easy => GameStats.Load().byDifficulty[(int)Difficulty.Easy];

        [Test]
        public void Score_IsBasePlusTimeBonusMinusPenalties()
        {
            Assert.AreEqual(1000 + 2 * 500, GameStats.Score(Difficulty.Easy, 100, 0, 0));
            Assert.AreEqual(3000, GameStats.Score(Difficulty.Hard, 5000, 0, 0), "süre aşımı puan düşürmez");
            Assert.AreEqual(2000 - 200 - 50, GameStats.Score(Difficulty.Medium, 900, 1, 2));
            Assert.AreEqual(0, GameStats.Score(Difficulty.Easy, 5000, 0, 30), "puan eksiye inmez");
        }

        [Test]
        public void Played_CountsOncePerGameAndOnlyAfterFirstMove()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            Assert.AreEqual(0, Easy.played);

            rig.Gm.GiveHint();
            rig.Gm.GiveHint();
            rig.Gm.RestartCurrentPuzzle();
            rig.Gm.GiveHint();
            Assert.AreEqual(1, Easy.played);

            Assert.IsTrue(GameSave.TryLoad(out var data));
            rig.Gm.LoadSavedGame(data);
            rig.Gm.GiveHint();
            Assert.AreEqual(1, Easy.played, "devam edilen oyun tekrar sayılmaz");
        }

        [Test]
        public void Win_IsRecordedOnceWithTimeAndScore()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            rig.Gm.GiveHint();
            rig.Ui.ElapsedSeconds = 100f;
            Set(rig.Gm, "puzzleMatris", (int[,])rig.Solved.Clone());

            Call(rig.Gm, "CheckWinCondition");
            Call(rig.Gm, "CheckWinCondition");

            Assert.AreEqual(1, Easy.won);
            Assert.AreEqual(100f, Easy.bestTime, 0.001f);
            Assert.AreEqual(1900, Easy.bestScore);
            StringAssert.Contains("1900", rig.Root.Q<Label>(className: "dialog-message").text);
        }

        [Test]
        public void AutoFinish_WinsTheGame()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            rig.Gm.SolvePuzzle();

            Assert.AreEqual("CONGRATULATIONS!", rig.DialogTitle());
            Assert.AreEqual(1, Easy.played);
            Assert.AreEqual(1, Easy.won);
            Assert.IsFalse(GameSave.TryLoad(out _));
        }

        [Test]
        public void BestValues_OnlyImprove()
        {
            Assert.IsTrue(GameStats.RecordWin(Difficulty.Easy, 200, 1500));
            Assert.IsFalse(GameStats.RecordWin(Difficulty.Easy, 300, 1200));

            Assert.AreEqual(2, Easy.won);
            Assert.AreEqual(1500, Easy.bestScore);
            Assert.AreEqual(200f, Easy.bestTime, 0.001f);
        }

        [Test]
        public void Badges_UnlockOnceWhenConditionsAreMet()
        {
            GameStats.RecordWin(Difficulty.Easy, 500, 1000);
            CollectionAssert.AreEqual(new[] { "FIRST STEP" }, GameStats.AwardBadges(Difficulty.Easy, 180, 1, 1));
            CollectionAssert.AreEqual(new[] { "SPEEDSTER", "FLAWLESS", "SELF MADE" },
                GameStats.AwardBadges(Difficulty.Easy, 179, 0, 0));
            CollectionAssert.IsEmpty(GameStats.AwardBadges(Difficulty.Easy, 100, 0, 0));
        }

        [Test]
        public void Badges_HardAllDifficultiesAndWinCounts()
        {
            for (int i = 0; i < 8; i++) GameStats.RecordWin(Difficulty.Easy, 500, 1);
            GameStats.RecordWin(Difficulty.Medium, 500, 1);
            CollectionAssert.DoesNotContain(GameStats.AwardBadges(Difficulty.Medium, 500, 1, 1), "VETERAN");

            GameStats.RecordWin(Difficulty.Hard, 500, 1);
            CollectionAssert.IsSupersetOf(GameStats.AwardBadges(Difficulty.Hard, 500, 0, 0),
                new[] { "HARD BOILED", "UNTOUCHABLE", "ALL-ROUNDER", "VETERAN" });

            for (int i = 0; i < 90; i++) GameStats.RecordWin(Difficulty.Easy, 500, 1);
            CollectionAssert.Contains(GameStats.AwardBadges(Difficulty.Easy, 500, 1, 1), "CENTURION");
        }

        [Test]
        public void Win_ShowsNewBadgesInTheDialog()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            rig.Gm.SolvePuzzle();

            StringAssert.Contains("FIRST STEP", rig.Root.Q<Label>(className: "dialog-message").text);
        }

        [Test]
        public void BadgesButton_OpensTheBadgeListAndItStaysOpen()
        {
            GameStats.RecordWin(Difficulty.Easy, 500, 1);
            GameStats.AwardBadges(Difficulty.Easy, 500, 1, 1);
            Call(rig.Ui, "ShowStats");

            var button = rig.Root.Q<Button>(className: "dialog-btn--no");
            Click(button);

            Assert.AreEqual("BADGES", rig.DialogTitle());
            var rows = rig.Root.Query<Label>(className: "badge").ToList();
            Assert.AreEqual(GameStats.Badges.Length, rows.Count);
            Assert.AreEqual(rows.Count - 1, rig.Root.Query<Label>(className: "badge--locked").ToList().Count);
        }

        static void WinOn(int day, int score = 1)
        {
            GameStats.Today = () => day;
            GameStats.RecordWin(Difficulty.Easy, 500, score);
        }

        static int Streak => GameStats.CurrentStreak(GameStats.Load());

        [Test]
        public void Streak_GrowsOncePerDayAndBreaksAfterAMissedDay()
        {
            WinOn(10); WinOn(10);
            Assert.AreEqual(1, Streak);
            WinOn(11);
            Assert.AreEqual(2, Streak);
            WinOn(5);
            Assert.AreEqual(2, Streak, "saat geri alınınca seri değişmez");

            GameStats.Today = () => 12;
            Assert.AreEqual(2, Streak, "bugün henüz oynanmadı, seri sürüyor");
            GameStats.Today = () => 13;
            Assert.AreEqual(0, Streak);
            WinOn(13);
            Assert.AreEqual(1, Streak);
        }

        [Test]
        public void Freeze_CostsPointsIsCappedAndSavesAMissedDay()
        {
            WinOn(10, 4999);
            Assert.IsFalse(GameStats.TryBuyFreeze(), "puan yetmiyor");
            WinOn(11, 11000);
            Assert.IsTrue(GameStats.TryBuyFreeze());
            Assert.IsTrue(GameStats.TryBuyFreeze());
            Assert.IsFalse(GameStats.TryBuyFreeze(), "en fazla 2");
            Assert.AreEqual(15999 - 10000, GameStats.Load().points);

            WinOn(13);
            Assert.AreEqual(3, Streak);
            Assert.AreEqual(1, GameStats.Load().freezes);

            WinOn(16); // 2 gün kaçtı, 1 dondurucu yetmez: seri sıfırlanır, dondurucu harcanmaz
            Assert.AreEqual(1, Streak);
            Assert.AreEqual(1, GameStats.Load().freezes);
        }

        [Test]
        public void Freeze_BoughtAfterTheBreakDoesNotReviveTheStreak()
        {
            WinOn(10, 6000); WinOn(11);
            GameStats.Today = () => 13;
            Assert.IsTrue(GameStats.TryBuyFreeze());
            Assert.AreEqual(0, Streak);
            WinOn(13);
            Assert.AreEqual(1, Streak);
        }

        [Test]
        public void Badges_Streak()
        {
            for (int day = 10; day < 40; day++) WinOn(day);
            CollectionAssert.IsSupersetOf(GameStats.AwardBadges(Difficulty.Easy, 500, 1, 1),
                new[] { "ON A ROLL", "WEEK WARRIOR", "UNSTOPPABLE" });
        }

        [Test]
        public void StatsDialog_BuyButtonBuysAFreeze()
        {
            WinOn(1000, 5000);
            Call(rig.Ui, "ShowStats");
            var button = rig.Root.Q<Button>("BtnBuyFreeze");
            Assert.IsTrue(button.enabledSelf);
            Click(button);

            Assert.AreEqual(1, GameStats.Load().freezes);
            Assert.AreEqual("PROFILE", rig.DialogTitle());
            StringAssert.Contains("Freezes 1/2", rig.Root.Q<Label>(className: "dialog-message").text);
            Assert.IsFalse(rig.Root.Q<Button>("BtnBuyFreeze").enabledSelf);
        }

        static void Click(Button button) => ((System.Action)typeof(Clickable)
            .GetField("clicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(button.clickable))();

        // Gün 1010: günlük görevler 0 (1 bulmaca), 2 (hatasız), 4 (20 not). Havuz büyürse bu günü yeniden seç
        static void UseQuestDay() => GameStats.Today = () => 1010;

        [Test]
        public void Quests_ThreeDifferentOnesPerDayAndTheyRotate()
        {
            UseQuestDay();
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, GameStats.TodaysQuests());
            for (int day = 0; day < 14; day++)
            {
                int d = day;
                GameStats.Today = () => d;
                CollectionAssert.AllItemsAreUnique(GameStats.TodaysQuests());
            }
        }

        [Test]
        public void Quests_PayOnceAndResetNextDay()
        {
            UseQuestDay();
            CollectionAssert.AreEqual(new[] { "Solve a puzzle", "Solve with no mistakes" },
                GameStats.RecordQuestWin(Difficulty.Easy, 500, 0, 1));
            CollectionAssert.IsEmpty(GameStats.RecordQuestWin(Difficulty.Easy, 500, 0, 1));
            Assert.AreEqual(1500, GameStats.Load().points);

            GameStats.Today = () => 1020;
            CollectionAssert.AreEqual(new[] { 0, 0, 0 }, GameStats.LoadForToday().questProgress);

            GameStats.Today = () => 1009;
            Assert.AreEqual(1010, GameStats.LoadForToday().questDay, "saat geri alınınca görevler yenilenmez");
        }

        [Test]
        public void Quests_FinishingAllThreeThroughNotesUnlocksSweepImmediately()
        {
            UseQuestDay();
            GameStats.RecordQuestWin(Difficulty.Easy, 500, 0, 1);
            for (int i = 0; i < 25; i++) GameStats.RecordNote();

            var data = GameStats.Load();
            Assert.AreEqual(20, data.questProgress[2]);
            Assert.AreEqual(500 + 1000 + 500, data.points, "haftalık not görevi 25 notta bitmez");
            Assert.AreNotEqual(0, data.badges & (1 << 12), "CLEAN SWEEP");
            Assert.AreEqual("CLEAN SWEEP", GameStats.Badges[12].name);
            Assert.AreEqual("QUESTER", GameStats.Badges[13].name);
        }

        [Test]
        public void Quests_OnlyAddingANoteCounts()
        {
            UseQuestDay();
            rig.Gm.StartNewGame(Difficulty.Easy);
            int i = 0;
            while (rig.Puzzle[i / 9, i % 9] != 0) i++;
            rig.Board.SelectCell(i);
            Call(rig.Ui, "ToggleNotesMode");

            Call(rig.Ui, "OnNumpadPressed", 1);
            Call(rig.Ui, "OnNumpadPressed", 1); // notu siler
            Assert.AreEqual(1, GameStats.Load().questProgress[2]);
        }

        [Test]
        public void Quests_WinShowsTheFinishedOnes()
        {
            UseQuestDay();
            rig.Gm.StartNewGame(Difficulty.Easy);
            rig.Gm.SolvePuzzle();

            StringAssert.Contains("Solve a puzzle", rig.Root.Q<Label>(className: "dialog-message").text);
        }

        // Gün 1010 → hafta 144: haftalık görevler 0 (10 bulmaca), 2 (5 hatasız), 4 (5 ipucusuz)
        [Test]
        public void Weekly_PaysOnceAndResetsOnMonday()
        {
            UseQuestDay();
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, GameStats.ThisWeeksQuests());
            for (int i = 0; i < 9; i++) GameStats.RecordQuestWin(Difficulty.Easy, 700, 1, 1);
            CollectionAssert.Contains(GameStats.RecordQuestWin(Difficulty.Easy, 700, 1, 1), "Solve 10 puzzles");
            CollectionAssert.IsEmpty(GameStats.RecordQuestWin(Difficulty.Easy, 700, 1, 1));
            Assert.AreEqual(500 + 3000, GameStats.Load().points);

            GameStats.Today = () => 1012; // aynı hafta (pazar)
            Assert.AreEqual(10, GameStats.LoadForToday().weeklyProgress[0]);
            GameStats.Today = () => 1013; // pazartesi
            Assert.AreEqual(0, GameStats.LoadForToday().weeklyProgress[0]);
        }

        [Test]
        public void Weekly_FinishingAllThreeUnlocksWeekChampion()
        {
            UseQuestDay();
            for (int i = 0; i < 9; i++) GameStats.RecordQuestWin(Difficulty.Easy, 700, 0, 0);
            Assert.IsFalse(GameStats.Load().weekSweptOnce);
            GameStats.RecordQuestWin(Difficulty.Easy, 700, 0, 0);
            GameStats.AwardBadges(Difficulty.Easy, 700, 0, 0);

            const int last = 15;
            Assert.AreEqual("WEEK CHAMPION", GameStats.Badges[last].name);
            Assert.AreNotEqual(0, GameStats.Load().badges & (1 << last));
        }

        [Test]
        public void Quests_ButtonOpensTodaysList()
        {
            UseQuestDay();
            Call(rig.Ui, "ShowStats");
            Click(rig.Root.Q<Button>(className: "quests-btn"));

            Assert.AreEqual("QUESTS", rig.DialogTitle());
            Assert.AreEqual(6, rig.Root.Query<Label>(className: "badge").ToList().Count);
        }

        [Test]
        public void Skills_AreZeroWithoutGamesAndFollowTheStats()
        {
            CollectionAssert.AreEqual(new float[5], GameStats.Skills(GameStats.Load()));

            GameStats.RecordStart(Difficulty.Easy);
            GameStats.RecordStart(Difficulty.Easy);
            GameStats.RecordWin(Difficulty.Easy, 150, 1, 0, 2);

            var v = GameStats.Skills(GameStats.Load());
            Assert.AreEqual(0.75f, v[0], 0.001f, "hız: hedefin dörtte biri");
            Assert.AreEqual(1f, v[1], "hatasız");
            Assert.AreEqual(0f, v[2], "ipucu kullanıldı");
            Assert.AreEqual(0.5f, v[3], 0.001f);
            Assert.AreEqual(1f / 7, v[4], 0.001f);
        }

        [Test]
        public void Badges_WellRoundedNeedsEverySkillAtHalf()
        {
            for (int day = 10; day < 13; day++) WinOn(day);
            CollectionAssert.DoesNotContain(GameStats.AwardBadges(Difficulty.Easy, 500, 1, 1), "WELL ROUNDED");

            for (int day = 13; day < 14; day++) WinOn(day);
            GameStats.RecordStart(Difficulty.Easy);
            GameStats.RecordWin(Difficulty.Easy, 100, 1);
            CollectionAssert.Contains(GameStats.AwardBadges(Difficulty.Easy, 100, 0, 0), "WELL ROUNDED");
        }

        [Test]
        public void Profile_HasARadarChartWithEverySkill()
        {
            Call(rig.Ui, "ShowStats");

            var chart = rig.Root.Q<Ui.RadarChart>();
            Assert.IsNotNull(chart);
            Assert.AreEqual(5, chart.Query<Label>(className: "radar__label").ToList().Count);
            Assert.AreEqual(Ui.RadarChart.Point(0, 5, 0).x, Ui.RadarChart.Point(0, 5, 1).x, 0.01f, "ilk eksen tepede");
            Assert.Less(Ui.RadarChart.Point(0, 5, 1).y, Ui.RadarChart.Point(0, 5, 0).y);
        }

        [Test]
        public void StatsDialog_ShowsTheNumbers()
        {
            GameStats.RecordStart(Difficulty.Easy);
            GameStats.RecordWin(Difficulty.Easy, 125, 1950);

            Call(rig.Ui, "ShowStats");

            var text = rig.Root.Q<Label>(className: "dialog-message").text;
            StringAssert.Contains("100%", text);
            StringAssert.Contains("02:05", text);
            StringAssert.Contains("1950", text);
        }
    }
}
