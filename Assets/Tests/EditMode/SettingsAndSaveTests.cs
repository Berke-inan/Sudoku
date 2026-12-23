using System.IO;
using gameManagement;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using static Sudoku.Tests.TestRig;

namespace Sudoku.Tests
{
    public class SettingsAndSaveTests
    {
        TestRig rig;

        [SetUp] public void SetUp() => rig = TestRig.Create();
        [TearDown] public void TearDown() => rig.Dispose();

        // ---------- Ayarlar ----------

        [Test]
        public void Settings_DefaultToOn_AndPersistChanges()
        {
            Assert.IsTrue(GameSettings.StrikeRuleEnabled);
            Assert.IsTrue(GameSettings.TimerVisible);
            Assert.IsTrue(GameSettings.SoundEnabled);
            Assert.IsTrue(GameSettings.VibrationEnabled);

            GameSettings.StrikeRuleEnabled = false;
            GameSettings.TimerVisible = false;
            GameSettings.SoundEnabled = false;
            Assert.IsFalse(GameSettings.SoundEnabled);
            Assert.IsTrue(GameSettings.VibrationEnabled, "ses kapanınca titreşim etkilenmemeli");
            GameSettings.VibrationEnabled = false;
            Assert.IsFalse(GameSettings.VibrationEnabled);
            Assert.IsFalse(GameSettings.StrikeRuleEnabled);
            Assert.IsFalse(GameSettings.TimerVisible);
        }

        [Test]
        public void StrikeRule_On_ThirdMistakeEndsGameAndDeletesSave()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            EnterWrongNumbers(3);

            Assert.AreEqual(3, Get<int>(rig.Gm, "mistakes"));
            Assert.AreEqual("GAME OVER", rig.DialogTitle());
            Assert.IsFalse(GameSave.TryLoad(out _), "Biten oyun kayıtta kalmamalı");
        }

        [Test]
        public void StrikeRule_Off_MistakesKeepCountingWithoutGameOver()
        {
            GameSettings.StrikeRuleEnabled = false;
            rig.Gm.StartNewGame(Difficulty.Easy);
            EnterWrongNumbers(4);

            Assert.AreEqual(4, Get<int>(rig.Gm, "mistakes"));
            Assert.IsFalse(rig.HasDialogOpen(), "Kural kapalıyken oyun bitmemeli");
            Assert.IsTrue(GameSave.TryLoad(out _), "Oyun sürüyor, kayıt durmalı");
        }

        [Test]
        public void StrikeRule_MistakeLabelDropsTheLimitWhenOff()
        {
            var label = new Label();
            Set(rig.Ui, "_mistakesLabel", label);

            rig.Ui.UpdateMistakeCountUI(2);
            StringAssert.Contains("2 / 3", label.text);

            GameSettings.StrikeRuleEnabled = false;
            rig.Ui.UpdateMistakeCountUI(2);
            StringAssert.DoesNotContain("/ 3", label.text);
            StringAssert.Contains("2", label.text);
        }

        [Test]
        public void TimerSetting_HidesAndShowsTheTimerLabel()
        {
            var label = new Label();
            Set(rig.Ui, "_timerLabel", label);

            GameSettings.TimerVisible = false;
            rig.Ui.ApplyTimerVisibility();
            Assert.AreEqual(DisplayStyle.None, label.style.display.value);

            GameSettings.TimerVisible = true;
            rig.Ui.ApplyTimerVisibility();
            Assert.AreEqual(DisplayStyle.Flex, label.style.display.value);
        }

        // ---------- Auto-save ----------

        [Test]
        public void Save_RoundTripRestoresBoardNotesCountersAndTimer()
        {
            rig.Gm.StartNewGame(Difficulty.Hard);
            rig.Ui.ElapsedSeconds = 123.5f;

            var p = rig.Puzzle;
            var empties = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 81; i++) if (p[i / 9, i % 9] == 0) empties.Add(i);

            int correctCell = empties[0], wrongCell = empties[1], hintCell = empties[2], notesCell = empties[3];

            rig.Board.SelectCell(correctCell);
            Call(rig.Ui, "OnNumpadPressed", rig.Solved[correctCell / 9, correctCell % 9]);

            int wrong = WrongDigitFor(wrongCell);
            rig.Board.SelectCell(wrongCell);
            Call(rig.Ui, "OnNumpadPressed", wrong);

            rig.Board.SelectCell(hintCell);
            rig.Gm.GiveHint();

            rig.Board.SetNotesMask(notesCell, (1 << 2) | (1 << 5) | (1 << 9));
            rig.Gm.SaveGame();

            Assert.IsTrue(GameSave.TryLoad(out var data), "Kayıt okunamadı");
            Assert.AreEqual((int)Difficulty.Hard, data.difficulty);

            using (var rig2 = TestRig.Create())
            {
                rig2.Gm.LoadSavedGame(data);

                Assert.AreEqual(Get<int>(rig.Gm, "mistakes"), Get<int>(rig2.Gm, "mistakes"));
                Assert.AreEqual(Get<int>(rig.Gm, "remainingHint"), Get<int>(rig2.Gm, "remainingHint"));
                Assert.AreEqual(123.5f, rig2.Ui.ElapsedSeconds, 0.001f);
                CollectionAssert.AreEqual(rig.Remaining, rig2.Remaining);
                CollectionAssert.AreEqual(rig.Puzzle, rig2.Puzzle);
                CollectionAssert.AreEqual(rig.Solved, rig2.Solved);

                for (int i = 0; i < 81; i++)
                {
                    Assert.AreEqual(rig.Board.GetCellNumber(i), rig2.Board.GetCellNumber(i), $"hücre {i} sayısı");
                    Assert.AreEqual(rig.Board.IsCellGiven(i), rig2.Board.IsCellGiven(i), $"hücre {i} given");
                    Assert.AreEqual(rig.Board.IsCellError(i), rig2.Board.IsCellError(i), $"hücre {i} hata");
                    Assert.AreEqual(rig.Board.IsCellHint(i), rig2.Board.IsCellHint(i), $"hücre {i} ipucu");
                    Assert.AreEqual(rig.Board.GetNotesMask(i), rig2.Board.GetNotesMask(i), $"hücre {i} notları");
                }

                Assert.IsTrue(rig2.Board.IsCellError(wrongCell));
                Assert.IsTrue(rig2.Board.IsCellHint(hintCell));
                Assert.AreEqual((1 << 2) | (1 << 5) | (1 << 9), rig2.Board.GetNotesMask(notesCell));
            }
        }

        [Test]
        public void Save_LoadedGameIsPlayable()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            Assert.IsTrue(GameSave.TryLoad(out var data));

            using (var rig2 = TestRig.Create())
            {
                rig2.Gm.LoadSavedGame(data);
                int i = 0;
                while (rig2.Puzzle[i / 9, i % 9] != 0) i++;
                int correct = rig2.Solved[i / 9, i % 9];

                rig2.Board.SelectCell(i);
                Call(rig2.Ui, "OnNumpadPressed", correct);
                Assert.AreEqual(correct, rig2.Puzzle[i / 9, i % 9]);
            }
        }

        [Test]
        public void Save_StartShowsContinueDialogWhenSaveExists()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            Assert.IsTrue(GameSave.TryLoad(out _));

            using (var rig2 = TestRig.Create(deleteExistingSave: false))
            {
                Assert.IsTrue(rig2.HasDialogOpen());
                Assert.AreEqual("WELCOME BACK", rig2.DialogTitle());
            }
        }

        [Test]
        public void Save_NoDialogWhenNoSave()
        {
            Assert.IsFalse(rig.HasDialogOpen());
        }

        [Test]
        public void Save_IsDeletedWhenBoardIsComplete()
        {
            rig.Gm.StartNewGame(Difficulty.Easy);
            Assert.IsTrue(GameSave.TryLoad(out _));

            Set(rig.Gm, "puzzleMatris", (int[,])rig.Solved.Clone());
            rig.Gm.SaveGame();
            Assert.IsFalse(GameSave.TryLoad(out _));
        }

        [Test]
        public void Save_CorruptedOrIncompleteFilesAreIgnored()
        {
            var path = GameSave.FilePath;

            File.WriteAllText(path, "this is not json");
            Assert.IsFalse(GameSave.TryLoad(out _));

            File.WriteAllText(path, "{\"version\":1,\"difficulty\":1,\"solved\":[1,2,3]}");
            Assert.IsFalse(GameSave.TryLoad(out _));

            File.WriteAllText(path, "{\"version\":99}");
            Assert.IsFalse(GameSave.TryLoad(out _));

            GameSave.Delete();
            Assert.IsFalse(GameSave.TryLoad(out _));
        }

        [Test]
        public void Save_DifficultyMenuHighlightFollowsLoadedDifficulty()
        {
            var menu = new VisualElement();
            var labels = new[] { new Label("E"), new Label("M"), new Label("H") };
            foreach (var l in labels) menu.Add(l);
            labels[1].AddToClassList("difficulty-menu__item--active");
            Set(rig.Ui, "_difficultyMenu", menu);

            rig.Ui.SetDifficultyUI(Difficulty.Hard);

            Assert.IsFalse(labels[1].ClassListContains("difficulty-menu__item--active"));
            Assert.IsTrue(labels[2].ClassListContains("difficulty-menu__item--active"));
        }

        // ---------- Yardımcılar ----------

        int WrongDigitFor(int index)
        {
            int correct = rig.Solved[index / 9, index % 9];
            for (int d = 1; d <= 9; d++)
                if (d != correct && rig.Remaining[d] > 0) return d;
            Assert.Fail("Yanlış sayı bulunamadı");
            return -1;
        }

        void EnterWrongNumbers(int count)
        {
            var p = rig.Puzzle;
            int done = 0;
            for (int i = 0; i < 81 && done < count; i++)
            {
                if (p[i / 9, i % 9] != 0) continue;
                int wrong = WrongDigitFor(i);
                rig.Board.SelectCell(i);
                Call(rig.Ui, "OnNumpadPressed", wrong);
                done++;
            }
            Assert.AreEqual(count, done);
        }
    }
}
