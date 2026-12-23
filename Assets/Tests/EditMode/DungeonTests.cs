using gameManagement;
using NUnit.Framework;
using Ui;
using UnityEngine.UIElements;
using static Sudoku.Tests.TestRig;

namespace Sudoku.Tests
{
    public class DungeonTests
    {
        TestRig rig;

        [SetUp] public void SetUp()
        {
            rig = TestRig.Create();
            Set(rig.Ui, "gameManager", rig.Gm);
            rig.Gm.StartDungeon();
        }
        [TearDown] public void TearDown() => rig.Dispose();

        int Hp => Get<int>(rig.Gm, "_hp");
        int Floor => Get<int>(rig.Gm, "_floor");
        int Hints => Get<int>(rig.Gm, "remainingHint");
        int Shields => Get<int>(rig.Gm, "_shields");

        void Mistake()
        {
            int i = 0;
            while (rig.Puzzle[i / 9, i % 9] != 0) i++;
            int digit = 1;
            while (digit == rig.Solved[i / 9, i % 9] || rig.Remaining[digit] <= 0) digit++;
            if (rig.Board.SelectedIndex != i) rig.Board.SelectCell(i);
            Call(rig.Ui, "OnNumpadPressed", digit);
        }

        static void Click(Button button) => ((System.Action)typeof(Clickable)
            .GetField("clicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(button.clickable))();

        void Pick(int item) => Click(rig.Root.Q<Button>($"BtnItem{item}"));

        [Test]
        public void Run_StartsFullHpWithNoHintsAndNoStrikeLimit()
        {
            Assert.AreEqual(5, Hp);
            Assert.AreEqual(0, Hints);
            for (int i = 0; i < 4; i++) Mistake();
            Assert.AreEqual(1, Hp);
            Assert.IsFalse(rig.HasDialogOpen(), "3 hata sınırı zindanda yok");
            Mistake();
            Assert.AreEqual("DUNGEON FAILED", rig.DialogTitle());
            Assert.IsFalse(GameSave.TryLoad(out _));
        }

        [Test]
        public void ClearedFloor_OffersItemsAndHpCarriesOver()
        {
            Mistake(); Mistake(); Mistake();
            rig.Gm.SolvePuzzle();
            Assert.AreEqual("FLOOR 1 CLEARED", rig.DialogTitle());

            Pick(0);
            Assert.AreEqual(1, Floor);
            Assert.AreEqual(4, Hp);
            Assert.IsFalse(rig.HasDialogOpen());

            rig.Gm.SolvePuzzle();
            Pick(1);
            Assert.AreEqual(1, Hints);
            Assert.AreEqual(4, Hp, "bölümler arası yenilenmez");

            rig.Gm.SolvePuzzle();
            Pick(2);
            Assert.AreEqual(1, Shields);
            Mistake();
            Assert.AreEqual(4, Hp);
            Assert.AreEqual(0, Shields);
            Assert.AreEqual(1, Hints, "kullanılmayan parşömen taşınır");
        }

        [Test]
        public void FifthFloor_CompletesTheRun()
        {
            for (int floor = 0; floor < 4; floor++)
            {
                rig.Gm.SolvePuzzle();
                Pick(0);
            }
            rig.Gm.SolvePuzzle();

            Assert.AreEqual("CONGRATULATIONS!", rig.DialogTitle());
            StringAssert.Contains("DUNGEON MASTER", rig.Root.Q<Label>(className: "dialog-message").text);
            Assert.IsFalse(GameSave.TryLoad(out _));
        }

        [Test]
        public void QuitOnTheItemScreen_DoesNotLoseTheRun()
        {
            Mistake();
            rig.Gm.SolvePuzzle();
            rig.Gm.SaveGame();
            Assert.IsTrue(GameSave.TryLoad(out var data));
            rig.Dialog.CloseDialog();

            rig.Gm.LoadSavedGame(data);
            Assert.AreEqual("FLOOR 1 CLEARED", rig.DialogTitle());
            Pick(2);
            Assert.AreEqual(1, Floor);
            Assert.AreEqual(4, Hp);
            Assert.AreEqual(1, Shields);
        }

        [Test]
        public void NoUndo_AndRestartBeginsANewRun()
        {
            Mistake();
            rig.Gm.Undo();
            Assert.AreEqual(4, Hp);

            rig.Gm.SolvePuzzle();
            Pick(0);
            Call(rig.Ui, "RestartCurrentGame");
            Assert.AreEqual(0, Floor);
            Assert.AreEqual(5, Hp);
        }
    }
}
