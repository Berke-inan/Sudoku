using gameManagement;
using NUnit.Framework;
using Ui;
using UnityEngine.UIElements;
using static Sudoku.Tests.TestRig;

namespace Sudoku.Tests
{
    public class FogTests
    {
        TestRig rig;

        [SetUp] public void SetUp()
        {
            rig = TestRig.Create();
            Set(rig.Ui, "gameManager", rig.Gm);
            rig.Gm.Fog = true;
            rig.Gm.StartNewGame(Difficulty.Easy);
        }
        [TearDown] public void TearDown() => rig.Dispose();

        VisualElement[] Cells => Get<VisualElement[]>(rig.Board, "_cells");

        int Fogged()
        {
            int n = 0;
            foreach (var c in Cells) if (c.ClassListContains("cell--fog")) n++;
            return n;
        }

        [Test]
        public void OnlyTheSelectedRowColumnAndBoxAreVisible()
        {
            Assert.AreEqual(81, Fogged());

            rig.Board.SelectCell(0);
            Assert.AreEqual(81 - 21, Fogged());
            Assert.IsFalse(Cells[8].ClassListContains("cell--fog"), "satır");
            Assert.IsFalse(Cells[72].ClassListContains("cell--fog"), "sütun");
            Assert.IsFalse(Cells[20].ClassListContains("cell--fog"), "kutu");
            Assert.IsTrue(Cells[80].ClassListContains("cell--fog"));

            rig.Board.SelectCell(80);
            Assert.IsTrue(Cells[0].ClassListContains("cell--fog"), "eski alan kararır");
            rig.Board.SelectCell(80);
            Assert.AreEqual(81, Fogged(), "seçim kalkınca her yer karanlık");
        }

        [Test]
        public void HintWithoutSelectionLightsTheHintedCell()
        {
            rig.Gm.GiveHint();
            int i = rig.Board.SelectedIndex;
            Assert.GreaterOrEqual(i, 0);
            Assert.IsTrue(rig.Board.IsCellHint(i));
        }

        [Test]
        public void Win_LiftsTheFogAndUnlocksFogBadge()
        {
            rig.Gm.SolvePuzzle();
            Assert.AreEqual(0, Fogged());
            StringAssert.Contains("NIGHT OWL", rig.Root.Q<Label>(className: "dialog-message").text);
        }

        [Test]
        public void Save_KeepsFog_AndClassicClearsIt()
        {
            Assert.IsTrue(GameSave.TryLoad(out var data));

            rig.Gm.Fog = false;
            rig.Gm.StartNewGame(Difficulty.Easy);
            Assert.AreEqual(0, Fogged());

            rig.Gm.LoadSavedGame(data);
            Assert.IsTrue(rig.Gm.Fog);
            Assert.AreEqual(81, Fogged());
        }

        [Test]
        public void NewGameDialog_StartsFogAndNeverBothModes()
        {
            rig.Gm.Fog = false;
            rig.Gm.Blitz = true;
            Call(rig.Ui, "OnNewGameClicked");
            var button = rig.Root.Q<Button>("BtnFog");
            ((System.Action)typeof(Clickable)
                .GetField("clicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(button.clickable))();

            Assert.IsTrue(rig.Gm.Fog);
            Assert.IsFalse(rig.Gm.Blitz);
            Assert.AreEqual(81, Fogged());
        }
    }
}
