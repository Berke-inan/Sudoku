using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using gameManagement;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using static Sudoku.Tests.TestRig;
using Object = UnityEngine.Object;

namespace Sudoku.Tests
{
    public class SfxTests
    {
        static readonly Dictionary<string, Func<AudioClip>> Builders = new Dictionary<string, Func<AudioClip>>
        {
            { "click", Sfx.BuildClick }, { "erase", Sfx.BuildErase }, { "undo", Sfx.BuildUndo },
            { "notes", Sfx.BuildNotes }, { "hint", Sfx.BuildHint }, { "menu", Sfx.BuildMenu },
            { "error", Sfx.BuildError }, { "win", Sfx.BuildWin },
        };

        static float[] Samples(AudioClip clip)
        {
            var data = new float[clip.samples];
            clip.GetData(data, 0);
            return data;
        }

        // ---------- Ses üretimi ----------

        [TestCase("click")] [TestCase("erase")] [TestCase("undo")] [TestCase("notes")]
        [TestCase("hint")] [TestCase("menu")] [TestCase("error")] [TestCase("win")]
        public void GeneratedClip_IsAudibleNotClippingAndStartsAndEndsSoftly(string name)
        {
            var clip = Builders[name]();
            try
            {
                var s = Samples(clip);
                float peak = s.Max(Mathf.Abs);
                Assert.Greater(peak, 0.05f, "ses neredeyse sessiz");
                Assert.Less(peak, 1f, "ses kırpılıyor");
                Assert.Less(Mathf.Abs(s[0]), 0.01f, "tık çıkarır: başlangıç");
                Assert.Less(Mathf.Abs(s[s.Length - 1]), 0.01f, "tık çıkarır: bitiş");
            }
            finally { Object.DestroyImmediate(clip); }
        }

        [Test]
        public void EverySoundIsDifferentFromTheOthers()
        {
            var clips = Builders.ToDictionary(kv => kv.Key, kv => kv.Value());
            try
            {
                foreach (var a in clips)
                    foreach (var b in clips)
                    {
                        if (string.CompareOrdinal(a.Key, b.Key) >= 0) continue;
                        bool same = a.Value.samples == b.Value.samples && Samples(a.Value).SequenceEqual(Samples(b.Value));
                        Assert.IsFalse(same, $"{a.Key} ve {b.Key} aynı ses");
                    }
            }
            finally { foreach (var c in clips.Values) Object.DestroyImmediate(c); }
        }

        [Test]
        public void PlayingSounds_OutsidePlayMode_DoesNothingAndDoesNotThrow()
        {
            Assert.DoesNotThrow(() => { Sfx.Click(); Sfx.Error(); Sfx.Win(); Sfx.Menu(); });
            Assert.IsNull(GameObject.Find("Sfx"), "Play modu dışında ses nesnesi oluşmamalı");
        }

        // ---------- Hangi tuş hangi sesi çalıyor ----------

        static void Reset() => Sfx.Win(); // başka hiçbir eylem "win" çalmaz; bayat değer kalmasın diye

        [Test]
        public void WrongNumber_EndsWithErrorSound_EraseKey_PlaysErase()
        {
            using (var rig = TestRig.Create())
            {
                rig.Gm.StartNewGame(Difficulty.Easy);
                rig.Board.SelectCell(FirstEmpty(rig));

                Reset();
                Call(rig.Ui, "OnNumpadPressed", WrongDigit(rig));
                Assert.AreEqual("error", Sfx.LastPlayed, "yanlış sayı: tık yerine hata sesi son çalan olmalı");

                Reset();
                Call(rig.Ui, "OnNumpadPressed", 0);
                Assert.AreEqual("erase", Sfx.LastPlayed);
            }
        }

        [Test]
        public void NumberKey_PlaysClickWhenNothingSelected()
        {
            using (var rig = TestRig.Create())
            {
                Reset();
                Call(rig.Ui, "OnNumpadPressed", 5);
                Assert.AreEqual("click", Sfx.LastPlayed);
            }
        }

        [Test]
        public void NotesButton_AndNoteEntry_PlayNotesSound()
        {
            using (var rig = TestRig.Create())
            {
                Reset();
                Call(rig.Ui, "ToggleNotesMode");
                Assert.AreEqual("notes", Sfx.LastPlayed, "notes düğmesi");

                rig.Board.SelectCell(FirstEmpty(rig));
                Reset();
                Call(rig.Ui, "OnNumpadPressed", 4);
                Assert.AreEqual("notes", Sfx.LastPlayed, "not modunda sayı girişi");
            }
        }

        [Test]
        public void Undo_PlaysUndoSoundOnlyWhenThereIsSomethingToUndo()
        {
            using (var rig = TestRig.Create())
            {
                rig.Gm.StartNewGame(Difficulty.Easy);

                Reset();
                rig.Gm.Undo();
                Assert.AreEqual("win", Sfx.LastPlayed, "geri alınacak hamle yokken ses çalmamalı");

                int i = FirstEmpty(rig);
                rig.Board.SelectCell(i);
                Call(rig.Ui, "OnNumpadPressed", rig.Solved[i / 9, i % 9]);

                Reset();
                rig.Gm.Undo();
                Assert.AreEqual("undo", Sfx.LastPlayed);
            }
        }

        [Test]
        public void Hint_PlaysHintSound()
        {
            using (var rig = TestRig.Create())
            {
                rig.Gm.StartNewGame(Difficulty.Easy);
                Reset();
                rig.Gm.GiveHint();
                Assert.AreEqual("hint", Sfx.LastPlayed);
            }
        }

        [Test]
        public void MenuButtons_PlayMenuSound()
        {
            using (var rig = TestRig.Create())
            {
                foreach (var action in new[] { "OnNewGameClicked", "TogglePause", "ShowSettings" })
                {
                    rig.Dialog.CloseDialog();
                    Reset();
                    Call(rig.Ui, action);
                    Assert.AreEqual("menu", Sfx.LastPlayed, action);
                }

                Reset();
                Call(rig.Ui, "SelectDifficulty", Difficulty.Hard, new Label());
                Assert.AreEqual("menu", Sfx.LastPlayed, "zorluk sekmesi");
            }
        }

        [Test]
        public void DialogButtons_PlayMenuSoundAndStillRunTheirAction()
        {
            using (var rig = TestRig.Create())
            {
                bool ran = false;
                rig.Dialog.ShowMessage("T", "M", "OK", () => ran = true);

                var button = rig.Root.Q<Button>();
                var clicked = (Action)typeof(Clickable).GetField("clicked", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(button.clickable);

                Reset();
                clicked();

                Assert.AreEqual("menu", Sfx.LastPlayed);
                Assert.IsTrue(ran);
                Assert.IsFalse(rig.HasDialogOpen(), "diyalog kapanmalı");
            }
        }

        [Test]
        public void MistakeAndWin_PlayTheirSounds()
        {
            using (var rig = TestRig.Create())
            {
                rig.Gm.StartNewGame(Difficulty.Easy);
                int i = FirstEmpty(rig);
                rig.Board.SelectCell(i);
                Reset();
                Call(rig.Ui, "OnNumpadPressed", WrongDigit(rig));
                Assert.AreEqual("error", Sfx.LastPlayed);

                Set(rig.Gm, "puzzleMatris", (int[,])rig.Solved.Clone());
                Call(rig.Gm, "CheckWinCondition");
                Assert.AreEqual("win", Sfx.LastPlayed);
            }
        }

        [Test]
        public void WinWave_StartsOnEveryCellAndNewGameClearsIt()
        {
            using (var rig = TestRig.Create())
            {
                rig.Gm.StartNewGame(Difficulty.Easy);

                Assert.DoesNotThrow(() => rig.Board.PlayWinWave());

                // Dalga arayüz paneline bağlı olmadığında zamanlanmaz; sınıf elle eklenip yeni oyunda silindiğini doğrula
                var cells = Get<VisualElement[]>(rig.Board, "_cells");
                foreach (var c in cells) c.AddToClassList("cell--win");

                rig.Gm.StartNewGame(Difficulty.Easy);
                foreach (var c in cells) Assert.IsFalse(c.ClassListContains("cell--win"));
            }
        }

        // ---------- Yardımcılar ----------

        static int FirstEmpty(TestRig rig)
        {
            var p = rig.Puzzle;
            for (int i = 0; i < 81; i++) if (p[i / 9, i % 9] == 0) return i;
            Assert.Fail("Boş hücre yok");
            return -1;
        }

        static int WrongDigit(TestRig rig)
        {
            int i = rig.Board.SelectedIndex;
            int correct = rig.Solved[i / 9, i % 9];
            for (int d = 1; d <= 9; d++) if (d != correct && rig.Remaining[d] > 0) return d;
            Assert.Fail("Yanlış sayı yok");
            return -1;
        }
    }
}
