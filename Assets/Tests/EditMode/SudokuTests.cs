using System.Collections.Generic;
using gameManagement;
using NUnit.Framework;
using UnityEngine;
using static Sudoku.Tests.TestRig;

namespace Sudoku.Tests
{
    public class SudokuTests
    {
        TestRig rig;

        [SetUp] public void SetUp() => rig = TestRig.Create();
        [TearDown] public void TearDown() => rig.Dispose();

        // ---------- Tahta üretimi ----------

        [Test]
        public void MatrisCreater_ProducesValidSolvedGrids()
        {
            for (int n = 0; n < 20; n++)
            {
                rig.Gm.matrisCreater.GenerateMatris();
                AssertValidSolution(rig.Gm.matrisCreater.GetGrid());
            }
        }

        // ---------- Zorluk seviyeleri ----------

        [TestCase(Difficulty.Easy, 42, 20)]
        [TestCase(Difficulty.Medium, 50, 20)]
        [TestCase(Difficulty.Hard, 55, 8)]
        public void Difficulty_PuzzleIsValidSymmetricUniqueAndFiltered(Difficulty d, int target, int runs)
        {
            for (int n = 0; n < runs; n++)
            {
                rig.Gm.StartNewGame(d);
                var p = rig.Puzzle;
                var solved = rig.Solved;

                AssertValidSolution(solved);

                int empty = 0;
                var expectedRemaining = new int[10];
                for (int i = 0; i < 81; i++)
                {
                    int r = i / 9, c = i % 9;
                    if (p[r, c] == 0)
                    {
                        empty++;
                        expectedRemaining[solved[r, c]]++;
                    }
                    else
                    {
                        Assert.AreEqual(solved[r, c], p[r, c], $"{d}: verilen hücre çözümle uyuşmuyor ({r},{c})");
                    }

                    Assert.AreEqual(p[r, c] == 0, p[(80 - i) / 9, (80 - i) % 9] == 0, $"{d}: simetri bozuk, hücre {i}");
                }

                // Çift silme yüzünden hedefin +1 fazlası kabul edilir
                Assert.That(empty, Is.InRange(target, target + 1), $"{d}: boş hücre sayısı");
                CollectionAssert.AreEqual(expectedRemaining, rig.Remaining, $"{d}: kalan sayı sayaçları");

                var clone = (int[,])p.Clone();
                Assert.AreEqual(1, (int)Call(rig.Gm, "GetSolutionCount", clone), $"{d}: tekil çözüm değil");

                if (d == Difficulty.Medium)
                    Assert.IsFalse(IsSolvableBySingles(p, false), "Medium: sadece tek adayla çözülebiliyor");
                if (d == Difficulty.Hard)
                    Assert.IsFalse(IsSolvableBySingles(p, true), "Hard: tek aday + gizli tek ile çözülebiliyor");
            }
        }

        // ---------- Tek aday / gizli tek çözücü ----------

        [Test]
        public void SinglesSolver_SolvesGridMissingOneCell()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            var g = (int[,])rig.Solved.Clone();
            g[4, 4] = 0;
            Assert.IsTrue(IsSolvableBySingles(g, false));
            Assert.IsTrue(IsSolvableBySingles(g, true));
        }

        [Test]
        public void SinglesSolver_EmptyGridIsNotSolvable()
        {
            var g = new int[9, 9];
            Assert.IsFalse(IsSolvableBySingles(g, false));
            Assert.IsFalse(IsSolvableBySingles(g, true));
        }

        [Test]
        public void SinglesSolver_HiddenSinglesSolveSomeBoardsNakedSinglesCannot()
        {
            // Medium tahtalar tek adayla çözülemeyecek şekilde filtrelenir; çoğu gizli tekle çözülür.
            bool found = false;
            for (int n = 0; n < 30 && !found; n++)
            {
                rig.Gm.StartNewGame(Difficulty.Medium);
                var p = rig.Puzzle;
                if (!IsSolvableBySingles(p, false) && IsSolvableBySingles(p, true)) found = true;
            }
            Assert.IsTrue(found, "Gizli tek yolu hiçbir tahtayı çözemedi");
        }

        // ---------- Otomatik tamamlama (8 hücre) ----------

        [Test]
        public void AutoSolveOffer_AppearsAtEightEmptyCells_NotAtNine()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);

            SetEmptyCount(9);
            Call(rig.Gm, "CheckWinCondition");
            Assert.IsFalse(rig.HasDialogOpen(), "9 boş hücrede teklif çıkmamalı");

            SetEmptyCount(8);
            Call(rig.Gm, "CheckWinCondition");
            Assert.IsTrue(rig.HasDialogOpen(), "8 boş hücrede teklif çıkmalı");
        }

        [Test]
        public void AutoSolveOffer_IsOfferedOnlyOnce()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            SetEmptyCount(8);
            Call(rig.Gm, "CheckWinCondition");
            rig.Dialog.CloseDialog();

            Call(rig.Gm, "CheckWinCondition");
            Assert.IsFalse(rig.HasDialogOpen(), "Teklif ikinci kez çıkmamalı");
        }

        [Test]
        public void WinDialog_AppearsWhenNoEmptyCells()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            SetEmptyCount(0);
            Call(rig.Gm, "CheckWinCondition");
            Assert.IsTrue(rig.HasDialogOpen());
        }

        // ---------- İpucu hakkı ----------

        [Test]
        public void HintCount_IsSameAfterNewGameAndRestart_AndSpendingHintsIsRestored()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            int atStart = Get<int>(rig.Gm, "remainingHint");

            rig.Gm.GiveHint();
            Assert.AreEqual(atStart - 1, Get<int>(rig.Gm, "remainingHint"));

            rig.Gm.RestartCurrentPuzzle();
            Assert.AreEqual(atStart, Get<int>(rig.Gm, "remainingHint"));
        }

        // ---------- Silgi ----------

        [Test]
        public void Eraser_DoesNotEraseCorrectEntry_AndUndoStillWorks()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            int i = FirstEmptyIndex();
            int r = i / 9, c = i % 9;
            int correct = rig.Solved[r, c];
            int remainingBefore = rig.Remaining[correct];

            rig.Board.SelectCell(i);
            Call(rig.Ui, "OnNumpadPressed", correct);
            Assert.IsFalse(rig.Board.IsCellEmpty(i));
            Assert.AreEqual(correct, rig.Puzzle[r, c]);

            Call(rig.Ui, "OnNumpadPressed", 0); // silgi
            Assert.IsFalse(rig.Board.IsCellEmpty(i), "Doğru girilen hücre silgiyle silinmemeli");
            Assert.AreEqual(correct, rig.Puzzle[r, c], "UI ve oyun durumu tutarlı kalmalı");

            rig.Gm.Undo();
            Assert.IsTrue(rig.Board.IsCellEmpty(i));
            Assert.AreEqual(0, rig.Puzzle[r, c]);
            Assert.AreEqual(remainingBefore, rig.Remaining[correct]);
        }

        [Test]
        public void Eraser_ErasesWrongEntry_AndCellCanBeFilledCorrectlyAfterwards()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            int i = FirstEmptyIndex();
            int r = i / 9, c = i % 9;
            int correct = rig.Solved[r, c];
            int wrong = -1;
            for (int d = 1; d <= 9; d++)
                if (d != correct && rig.Remaining[d] > 0) { wrong = d; break; }
            Assert.Greater(wrong, 0, "Test için yanlış sayı bulunamadı");

            rig.Board.SelectCell(i);
            Call(rig.Ui, "OnNumpadPressed", wrong);
            Assert.IsTrue(rig.Board.IsCellError(i));
            Assert.AreEqual(1, Get<int>(rig.Gm, "mistakes"));

            Call(rig.Ui, "OnNumpadPressed", 0);
            Assert.IsTrue(rig.Board.IsCellEmpty(i), "Hatalı hücre silgiyle silinmeli");

            Call(rig.Ui, "OnNumpadPressed", correct);
            Assert.AreEqual(correct, rig.Puzzle[r, c]);
        }

        // ---------- Yardımcılar ----------

        bool IsSolvableBySingles(int[,] p, bool hidden) =>
            (bool)Call(rig.Gm, "IsSolvableBySingles", (int[,])p.Clone(), hidden);

        int FirstEmptyIndex()
        {
            var p = rig.Puzzle;
            for (int i = 0; i < 81; i++)
                if (p[i / 9, i % 9] == 0) return i;
            Assert.Fail("Boş hücre yok");
            return -1;
        }

        // puzzleMatris'i çözülmüş tahtadan, ilk n hücre boş olacak şekilde yeniden kurar
        void SetEmptyCount(int n)
        {
            var solved = rig.Solved;
            var p = new int[9, 9];
            for (int i = 0; i < 81; i++) p[i / 9, i % 9] = i < n ? 0 : solved[i / 9, i % 9];
            Set(rig.Gm, "puzzleMatris", p);
            Set(rig.Gm, "_autoSolveOffered", false);
            rig.Dialog.CloseDialog();
        }

        static void AssertValidSolution(int[,] g)
        {
            for (int k = 0; k < 9; k++)
            {
                var row = new HashSet<int>();
                var col = new HashSet<int>();
                var box = new HashSet<int>();
                for (int j = 0; j < 9; j++)
                {
                    row.Add(g[k, j]);
                    col.Add(g[j, k]);
                    box.Add(g[(k / 3) * 3 + j / 3, (k % 3) * 3 + j % 3]);
                }

                Assert.AreEqual(9, row.Count, $"satır {k}");
                Assert.AreEqual(9, col.Count, $"sütun {k}");
                Assert.AreEqual(9, box.Count, $"kutu {k}");
                Assert.IsFalse(row.Contains(0) || col.Contains(0) || box.Contains(0), "0 var");
            }
        }
    }
}
