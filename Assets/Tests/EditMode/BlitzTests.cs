using gameManagement;
using NUnit.Framework;
using Ui;
using UnityEngine.UIElements;
using static Sudoku.Tests.TestRig;

namespace Sudoku.Tests
{
    public class BlitzTests
    {
        TestRig rig;

        [SetUp] public void SetUp()
        {
            rig = TestRig.Create();
            Set(rig.Ui, "gameManager", rig.Gm);
            rig.Ui.SetDifficultyUI(Difficulty.Easy);
            rig.Gm.Blitz = true;
            rig.Gm.StartNewGame(Difficulty.Easy);
        }
        [TearDown] public void TearDown() => rig.Dispose();

        int Empty()
        {
            int i = 0;
            while (rig.Puzzle[i / 9, i % 9] != 0) i++;
            return i;
        }

        void Enter(bool correct)
        {
            int i = Empty(), answer = rig.Solved[i / 9, i % 9], digit = answer;
            if (!correct)
                for (digit = 1; digit == answer || rig.Remaining[digit] <= 0; digit++) { }
            rig.Board.SelectCell(i);
            Call(rig.Ui, "OnNumpadPressed", digit);
        }

        [Test]
        public void Time_StartsByDifficultyAndMovesChangeIt()
        {
            Assert.AreEqual(300f, rig.Ui.TimeLeft);
            Enter(true);
            Assert.AreEqual(303f, rig.Ui.TimeLeft);
            Enter(false);
            Assert.AreEqual(293f, rig.Ui.TimeLeft);
        }

        [Test]
        public void TimeUp_EndsTheGameAndDeletesTheSave()
        {
            rig.Ui.Tick(299f);
            Assert.IsFalse(rig.HasDialogOpen());
            rig.Ui.Tick(2f);
            Assert.AreEqual("TIME'S UP", rig.DialogTitle());
            Assert.IsFalse(GameSave.TryLoad(out _));
        }

        [Test]
        public void NoStrikeLimitNoHintNoUndo()
        {
            for (int i = 0; i < 4; i++) Enter(false);
            Assert.IsFalse(rig.HasDialogOpen());

            int before = Empty();
            rig.Gm.GiveHint();
            Assert.AreEqual(before, Empty());

            Enter(true);
            float time = rig.Ui.TimeLeft;
            rig.Gm.Undo();
            Assert.AreNotEqual(before, Empty(), "undo kapalı");
            Assert.AreEqual(time, rig.Ui.TimeLeft);
        }

        [Test]
        public void Save_KeepsBlitzModeAndRemainingTime()
        {
            rig.Ui.Tick(100f);
            Enter(true);
            Assert.IsTrue(GameSave.TryLoad(out var data));
            rig.Gm.Blitz = false;

            rig.Gm.LoadSavedGame(data);

            Assert.IsTrue(rig.Gm.Blitz);
            Assert.AreEqual(203f, rig.Ui.TimeLeft, 0.01f);
        }

        [Test]
        public void Win_UnlocksBlitzBadgesWithoutCountingHints()
        {
            rig.Gm.SolvePuzzle();

            var data = GameStats.Load();
            Assert.AreEqual(1, data.hintlessWins);
            var text = rig.Root.Q<Label>(className: "dialog-message").text;
            StringAssert.Contains("BLITZ START", text);
            StringAssert.Contains("BEAT THE CLOCK", text);
        }

        [Test]
        public void Restart_InBlitzOpensAFreshBoard()
        {
            var old = (int[,])rig.Solved.Clone();
            Call(rig.Ui, "RestartCurrentGame");
            CollectionAssert.AreNotEqual(old, rig.Solved);
            Assert.AreEqual(300f, rig.Ui.TimeLeft);
        }

        [Test]
        public void NewGameDialog_CanSwitchBackToClassic()
        {
            Call(rig.Ui, "OnNewGameClicked");
            var classic = rig.Root.Q<Button>(className: "dialog-btn--primary");
            ((System.Action)typeof(Clickable)
                .GetField("clicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(classic.clickable))();

            Assert.IsFalse(rig.Gm.Blitz);
            Assert.AreEqual(0f, rig.Ui.BlitzBudget);
        }
    }
}
