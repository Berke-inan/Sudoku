using System;
using System.Reflection;
using gameManagement;
using Ui;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Sudoku.Tests
{
    // GameManager + GameUI + BoardUI + DialogUI'yi sahne/UIDocument olmadan bir araya getirir.
    public class TestRig : IDisposable
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public GameObject Go;
        public GameManager Gm;
        public GameUI Ui;
        public BoardUI Board;
        public DialogUI Dialog;
        public VisualElement Root;

        static readonly string TestSavePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sudoku_test_save.json");
        static readonly string TestStatsPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sudoku_test_stats.json");
        static bool _prevStrike, _prevTimer, _prevSound, _prevVibration;
        static int _live;

        public static TestRig Create(bool deleteExistingSave = true)
        {
            // Gerçek kayıt ve ayarlara dokunmamak için testler kendi dosya ve varsayılan ayarlarını kullanır
            if (_live++ == 0)
            {
                _prevStrike = GameSettings.StrikeRuleEnabled;
                _prevTimer = GameSettings.TimerVisible;
                _prevSound = GameSettings.SoundEnabled;
                GameSettings.SoundEnabled = true;
                _prevVibration = GameSettings.VibrationEnabled;
                GameSettings.VibrationEnabled = true;
                GameSettings.StrikeRuleEnabled = true;
                GameSettings.TimerVisible = true;
                GameSave.FilePath = TestSavePath;
                GameStats.FilePath = TestStatsPath;
                GameStats.Today = () => 1000; // testler gerçek tarihe bağlı olmasın
            }
            if (deleteExistingSave) GameSave.Delete();
            if (_live == 1) System.IO.File.Delete(TestStatsPath);

            var r = new TestRig { Go = new GameObject("TestRig") };
            var creater = r.Go.AddComponent<MatrisCreater>();
            r.Ui = r.Go.AddComponent<GameUI>(); // RequireComponent: UIDocument, BoardUI, DialogUI
            r.Board = r.Go.GetComponent<BoardUI>();
            r.Dialog = r.Go.GetComponent<DialogUI>();

            r.Root = new VisualElement();
            r.Root.Add(new VisualElement { name = "GridContainer" });
            r.Board.Initialize(r.Root);
            r.Dialog.Initialize(r.Root);
            Set(r.Ui, "_boardUI", r.Board);
            Set(r.Ui, "_dialogUI", r.Dialog);

            r.Gm = r.Go.AddComponent<GameManager>();
            r.Gm.matrisCreater = creater;
            r.Gm.uiBuilder = r.Ui;
            r.Gm.boardUI = r.Board;
            Call(r.Gm, "Start"); // olaylara abone olur ve Medium oyun başlatır
            return r;
        }

        public void Dispose()
        {
            if (Go == null) return;
            Object.DestroyImmediate(Go);
            Go = null;

            if (--_live == 0)
            {
                GameSave.Delete();
                GameSave.FilePath = null;
                System.IO.File.Delete(TestStatsPath);
                GameStats.FilePath = null;
                GameStats.Today = GameStats.DefaultToday;
                GameSettings.StrikeRuleEnabled = _prevStrike;
                GameSettings.TimerVisible = _prevTimer;
                GameSettings.SoundEnabled = _prevSound;
                GameSettings.VibrationEnabled = _prevVibration;
            }
        }

        public string DialogTitle()
        {
            foreach (var child in Root.Children())
                if (child.ClassListContains("dialog-overlay"))
                    return child.Q<Label>(className: "dialog-title")?.text;
            return null;
        }

        public int[,] Puzzle => Get<int[,]>(Gm, "puzzleMatris");
        public int[,] Solved => Get<int[,]>(Gm, "solvedMatris");
        public int[] Remaining => Get<int[]>(Gm, "remainingNumber");

        public bool HasDialogOpen()
        {
            foreach (var child in Root.Children())
                if (child.ClassListContains("dialog-overlay")) return true;
            return false;
        }

        public static T Get<T>(object o, string field) => (T)o.GetType().GetField(field, All).GetValue(o);
        public static void Set(object o, string field, object value) => o.GetType().GetField(field, All).SetValue(o, value);

        public static object Call(object o, string method, params object[] args)
        {
            var m = o.GetType().GetMethod(method, All);
            if (m == null) throw new MissingMethodException(o.GetType().Name, method);
            return m.Invoke(o, args);
        }
    }
}
