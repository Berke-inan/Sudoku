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
            ((System.Action)typeof(Clickable)
                .GetField("clicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(button.clickable))();

            Assert.AreEqual("BADGES", rig.DialogTitle());
            var rows = rig.Root.Query<Label>(className: "badge").ToList();
            Assert.AreEqual(GameStats.Badges.Length, rows.Count);
            Assert.AreEqual(rows.Count - 1, rig.Root.Query<Label>(className: "badge--locked").ToList().Count);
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
