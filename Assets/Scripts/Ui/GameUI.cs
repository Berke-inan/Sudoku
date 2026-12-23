using UnityEngine;
using UnityEngine.UIElements;
using gameManagement;



public enum Difficulty { Easy, Medium, Hard }


namespace Ui
{
  
    [RequireComponent(typeof(UIDocument))]
    [RequireComponent(typeof(BoardUI))]
    [RequireComponent(typeof(DialogUI))]


    public class GameUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameManager gameManager;

        private UIDocument _uiDocument;
        private BoardUI _boardUI;
        private DialogUI _dialogUI;

        private readonly Label[] _remainingNumberLabels = new Label[10];
        private readonly Button[] _numpadButtons = new Button[10];

        private VisualElement _root;
        private Label _timerLabel;
        private Label _mistakesLabel;
        private Button _hintButton;
        private VisualElement _difficultyMenu;
        private Button _notesButton;
        private bool _isNotesModeActive = false;



        private Difficulty _currentDifficulty = Difficulty.Medium;
        private int _remainingHints = 3;
        private float _elapsedSeconds = 0f;
        private bool _timerRunning = false;
        private bool _isPaused = false;
        private int _mistakeCount = 0;

        public float ElapsedSeconds { get => _elapsedSeconds; set => _elapsedSeconds = value; }

        public event System.Action<int, int> OnNumberEntered;
        public event System.Action<Difficulty> OnDifficultyChangedEvent;
        public event System.Action OnTimeUp;

        private float _blitzBudget = 0f; // 0 = klasik mod
        public float BlitzBudget => _blitzBudget;
        private string _dungeonStatus; // null = zindan değil

        public void SetDungeonStatus(string status)
        {
            _dungeonStatus = status;
            _root?.Q<Button>("BtnUndo")?.SetEnabled(status == null && _blitzBudget <= 0f);
            UpdateMistakeCountUI(_mistakeCount);
        }
        public float TimeLeft => _blitzBudget - _elapsedSeconds;

        private void Awake()
        {
            _uiDocument = GetComponent<UIDocument>();
            _boardUI = GetComponent<BoardUI>();
            _dialogUI = GetComponent<DialogUI>();
        }

        private void OnEnable()
        {
            _root = _uiDocument.rootVisualElement.Q("Root") ?? _uiDocument.rootVisualElement;

            _boardUI.Initialize(_root);
            _dialogUI.Initialize(_root);
            _boardUI.OnCellClickedEvent += HandleCellClicked;

            _timerLabel = _root.Q<Label>("TimerLabel");
            _mistakesLabel = _root.Q<Label>("MistakesLabel");
            ApplyTimerVisibility();

            BuildNumpad();
            BindControlButtons();
            BuildDifficultyMenu();

            _timerRunning = true;
        }

        private void OnDisable()
        {
            _boardUI.OnCellClickedEvent -= HandleCellClicked;
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float deltaTime)
        {
            if (!_timerRunning) return;
            _elapsedSeconds += deltaTime;
            RefreshTimerLabel();

            if (_blitzBudget > 0f && TimeLeft <= 0f)
            {
                _timerRunning = false;
                OnTimeUp?.Invoke();
            }
        }

        private void RefreshTimerLabel()
        {
            if (_timerLabel == null) return;
            _timerLabel.text = _blitzBudget > 0f
                ? $"BLITZ {FormatTime(Mathf.Ceil(Mathf.Max(0f, TimeLeft)))}"
                : FormatTime(_elapsedSeconds);
        }

        // Elapsed gerçek geçen süre olarak kalır; bonus ve ceza süre hakkını değiştirir
        public void SetBlitzBudget(float seconds)
        {
            _blitzBudget = seconds;
            _root?.Q<Button>("BtnUndo")?.SetEnabled(seconds <= 0f);
            ApplyTimerVisibility();
            UpdateMistakeCountUI(_mistakeCount);
            RefreshTimerLabel();
        }

        public void AddBlitzTime(float seconds)
        {
            if (_blitzBudget <= 0f) return;
            _blitzBudget += seconds;
            RefreshTimerLabel();
        }

        public void ShowTimeUpDialog()
        {
            _dialogUI.ShowMessage("TIME'S UP", "The clock ran out. Try again!", "NEW BLITZ", StartNewGame);
        }

        private string FormatTime(float seconds)
        {
            return $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
        }

        private void BuildNumpad()
        {
            var numpadContainer = _root.Q("NumpadContainer");
            if (numpadContainer == null) return;
            numpadContainer.Clear();

            for (int n = 1; n <= 9; n++)
            {
                int cn = n;
                var btn = new Button(() => OnNumpadPressed(cn)) { text = cn.ToString() };
                btn.AddToClassList("numpad__btn");

                // Yeni Eklenen Kısım: Rozet (Badge) Etiketi Oluşturma
                var badgeLabel = new Label { text = "9" };
                badgeLabel.AddToClassList("numpad__badge");
                badgeLabel.pickingMode = PickingMode.Ignore; // Hata veren CSS kodu yerine buraya eklendi
                btn.Add(badgeLabel);
                // Referansları saklıyoruz
                _numpadButtons[cn] = btn;
                _remainingNumberLabels[cn] = badgeLabel;

                numpadContainer.Add(btn);
            }

            var erase = new Button(() => OnNumpadPressed(0)) { text = "⌫" };
            erase.AddToClassList("numpad__btn");
            erase.AddToClassList("numpad__btn--erase");
            numpadContainer.Add(erase);
        }

        private void BindControlButtons()
        {
            _root.Q<Button>("BtnNewGame")?.RegisterCallback<ClickEvent>(_ => OnNewGameClicked());
            _root.Q<Button>("BtnPause")?.RegisterCallback<ClickEvent>(_ => TogglePause());
            _root.Q<Button>("BtnSettings")?.RegisterCallback<ClickEvent>(_ => ShowSettings());
            _root.Q<Button>("BtnStats")?.RegisterCallback<ClickEvent>(_ => ShowStats());

            _hintButton = _root.Q<Button>("BtnHint");
            _hintButton?.RegisterCallback<ClickEvent>(_ => OnHintOrSolveClicked());

            _root.Q<Button>("BtnUndo")?.RegisterCallback<ClickEvent>(_ => OnUndoClicked());
            _notesButton = _root.Q<Button>("BtnNotes");
            _notesButton?.RegisterCallback<ClickEvent>(_ => ToggleNotesMode());
        }
        public void ApplyTimerVisibility()
        {
            if (_timerLabel != null)
                _timerLabel.style.display = GameSettings.TimerVisible || _blitzBudget > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ShowSettings()
        {
            Sfx.Menu();
            var body = new VisualElement();

            var strike = new Toggle("3-MISTAKE RULE") { value = GameSettings.StrikeRuleEnabled };
            strike.AddToClassList("dialog-toggle");
            strike.RegisterValueChangedCallback(e =>
            {
                GameSettings.StrikeRuleEnabled = e.newValue;
                UpdateMistakeCountUI(_mistakeCount);
            });

            var timer = new Toggle("SHOW TIMER") { value = GameSettings.TimerVisible };
            timer.AddToClassList("dialog-toggle");
            timer.RegisterValueChangedCallback(e =>
            {
                GameSettings.TimerVisible = e.newValue;
                ApplyTimerVisibility();
            });

            var sound = new Toggle("SOUND") { value = GameSettings.SoundEnabled };
            sound.AddToClassList("dialog-toggle");
            sound.RegisterValueChangedCallback(e => GameSettings.SoundEnabled = e.newValue);

            var vibration = new Toggle("VIBRATION") { value = GameSettings.VibrationEnabled };
            vibration.AddToClassList("dialog-toggle");
            vibration.RegisterValueChangedCallback(e => GameSettings.VibrationEnabled = e.newValue);

            body.Add(sound);
            body.Add(vibration);
            body.Add(strike);
            body.Add(timer);
            _dialogUI.ShowMessage("SETTINGS", null, "CLOSE", null, body: body);
        }

        private static string Days(int count) => count == 1 ? "1 day" : $"{count} days";

        private void ShowStats()
        {
            Sfx.Menu();
            var data = GameStats.Load();
            var stats = data.byDifficulty;
            var text = new System.Text.StringBuilder();
            text.Append($"Streak {Days(GameStats.CurrentStreak(data))}\nPoints {data.points}  •  Freezes {data.freezes}/{GameStats.MaxFreezes}\n\nWON  •  BEST TIME  •  BEST SCORE\n");

            for (int i = 0; i < stats.Length; i++)
            {
                var s = stats[i];
                int rate = s.played > 0 ? Mathf.RoundToInt(100f * s.won / s.played) : 0;
                string best = s.won > 0 ? FormatTime(s.bestTime) : "--:--";
                text.Append($"{((Difficulty)i).ToString().ToUpperInvariant()}  {s.won}/{s.played} ({rate}%)  •  {best}  •  {s.bestScore}\n");
            }

            var buy = new Button(() =>
            {
                if (GameStats.TryBuyFreeze()) ShowStats();
            }) { name = "BtnBuyFreeze", text = $"BUY STREAK FREEZE ({GameStats.FreezePrice})" };
            buy.AddToClassList("dialog-btn");
            buy.AddToClassList("freeze-btn");
            buy.SetEnabled(data.freezes < GameStats.MaxFreezes && data.points >= GameStats.FreezePrice);

            var quests = new Button(ShowQuests) { text = "QUESTS" };
            quests.AddToClassList("dialog-btn");
            quests.AddToClassList("freeze-btn");
            quests.AddToClassList("quests-btn");

            var body = new VisualElement();
            body.Add(new RadarChart(GameStats.SkillNames, GameStats.Skills(data)));
            body.Add(quests);
            body.Add(buy);

            _dialogUI.ShowMessage("PROFILE", text.ToString().TrimEnd(), "CLOSE", null, "BADGES", ShowBadges, body);
        }

        private void ShowQuests()
        {
            Sfx.Menu();
            var data = GameStats.LoadForToday();
            var body = new VisualElement();

            AddQuestRows(body, "TODAY", GameStats.Quests, GameStats.TodaysQuests(), data.questProgress);
            AddQuestRows(body, "THIS WEEK", GameStats.WeeklyQuests, GameStats.ThisWeeksQuests(), data.weeklyProgress);

            _dialogUI.ShowMessage("QUESTS", null, "CLOSE", null, body: body);
        }

        private static void AddQuestRows(VisualElement body, string header, (string name, int target, int reward)[] pool, int[] active, int[] progress)
        {
            var title = new Label(header);
            title.AddToClassList("quest-header");
            body.Add(title);

            for (int i = 0; i < active.Length; i++)
            {
                var (name, target, reward) = pool[active[i]];
                bool done = progress[i] >= target;
                var row = new Label($"{(done ? "✓ " : "")}{name}\n{progress[i]}/{target}  •  +{reward} points");
                row.AddToClassList("badge");
                if (!done) row.AddToClassList("badge--locked");
                body.Add(row);
            }
        }

        private void ShowBadges()
        {
            int owned = GameStats.Load().badges;
            var body = new ScrollView();
            body.AddToClassList("badge-list");

            for (int i = 0; i < GameStats.Badges.Length; i++)
            {
                var (name, description) = GameStats.Badges[i];
                bool has = (owned & (1 << i)) != 0;
                // Durum yalnızca renkle değil yazıyla da belli olsun
                var row = new Label($"{(has ? "✓ " : "")}{name}\n{description}");
                row.AddToClassList("badge");
                if (!has) row.AddToClassList("badge--locked");
                body.Add(row);
            }

            _dialogUI.ShowMessage("BADGES", null, "CLOSE", null, body: body);
        }

        public void ShowContinueDialog(System.Action onContinue, System.Action onNewGame)
        {
            _dialogUI.ShowMessage("WELCOME BACK", "You have an unfinished game.", "CONTINUE", onContinue, "NEW GAME", onNewGame);
        }

        public void SetDifficultyUI(Difficulty difficulty)
        {
            _currentDifficulty = difficulty;
            if (_difficultyMenu == null) return;

            int i = 0;
            foreach (var child in _difficultyMenu.Children())
                child.EnableInClassList("difficulty-menu__item--active", i++ == (int)difficulty);
        }

        private void ToggleNotesMode()
        {
            Sfx.Notes();
            _isNotesModeActive = !_isNotesModeActive;
            if (_notesButton != null)
            {
                _notesButton.text = _isNotesModeActive ? "NOTES: ON" : "NOTES: OFF";
                // Aktifken butonun rengini değiştirebilirsin
                if (_isNotesModeActive)
                    _notesButton.AddToClassList("ctrl-btn--primary");
                else
                    _notesButton.RemoveFromClassList("ctrl-btn--primary");
            }
        }

        private void OnUndoClicked()
        {
            // GameManager içindeki Undo fonksiyonunu çağıracağız
            gameManager.Undo();
        }



        private void OnNewGameClicked()
        {
            Sfx.Menu();
            var modes = new VisualElement();
            modes.Add(ModeButton("BtnBlitz", "BLITZ", () => StartNewGame(true)));
            modes.Add(ModeButton("BtnFog", "FOG OF WAR", () => StartNewGame(false, true)));
            modes.Add(ModeButton("BtnDungeon", "DUNGEON", () => { ClearGameState(); gameManager.StartDungeon(); }));

            _dialogUI.ShowMessage(
                "NEW GAME",
                "Choose a mode. Current progress will be lost.",
                "CLASSIC", () => StartNewGame(false),
                "CANCEL", null,
                modes
            );
        }

        private Button ModeButton(string name, string text, System.Action start)
        {
            var button = new Button(() => { Sfx.Menu(); _dialogUI.CloseDialog(); start(); }) { name = name, text = text };
            button.AddToClassList("dialog-btn");
            button.AddToClassList("freeze-btn");
            button.AddToClassList("quests-btn");
            return button;
        }

        private void BuildDifficultyMenu()
        {
            _difficultyMenu = _root.Q<VisualElement>("DifficultyMenu");
            if (_difficultyMenu == null) return;

            string[] names = { "DiffBtn_Easy", "DiffBtn_Medium", "DiffBtn_Hard" };
            Difficulty[] diffs = { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard };

            for (int i = 0; i < 3; i++)
            {
                int ci = i;
                var item = _root.Q<Label>(names[i]);
                if (item != null)
                    item.RegisterCallback<ClickEvent>(_ => SelectDifficulty(diffs[ci], item));
            }
        }

        private void HandleCellClicked(int index)
        {
            if (_isPaused) return;
            _boardUI.SelectCell(index);
        }

        private void OnNumpadPressed(int number)
        {
            if (number == 0) Sfx.Erase();
            else if (_isNotesModeActive) Sfx.Notes();
            else Sfx.Click();
            if (_isPaused || _boardUI.SelectedIndex < 0) return;

            int selectedIndex = _boardUI.SelectedIndex;

            if (_boardUI.IsCellGiven(selectedIndex)) return;

            // EĞER NOT MODU AKTİFSE:
            if (_isNotesModeActive)
            {
                if (number == 0) // Silme tuşuna basıldıysa tüm notları temizle
                {
                    _boardUI.ClearPencilMarks(selectedIndex);
                }
                else // Numpad'den bir sayıya basıldıysa o notu aç/kapat
                {
                    _boardUI.TogglePencilMark(selectedIndex, number);
                    if ((_boardUI.GetNotesMask(selectedIndex) & (1 << number)) != 0) GameStats.RecordNote();
                }
                return; // İşlem bitti, asıl sayı yazma kısmına geçme
            }

            // NOT MODU AKTİF DEĞİLSE NORMAL ÇALIŞMA (Eski kodun aynısı)
            if (number == 0)
            {
                // Doğru girilmiş hücreler silinmez (puzzleMatris ile tutarsız kalıyordu), onlar için Undo var
                if (_boardUI.IsCellError(selectedIndex))
                {
                    _boardUI.ClearCell(selectedIndex);
                }
                return;
            }

            OnNumberEntered?.Invoke(selectedIndex, number);
        }

        private void SelectDifficulty(Difficulty diff, Label selectedItem)
        {
            Sfx.Menu();
            if (_currentDifficulty == diff) return;

            _dialogUI.ShowMessage("WARNING", "Are you sure? Current progress will be lost.", "YES", () =>
            {
                _currentDifficulty = diff;
                foreach (var child in _difficultyMenu.Children())
                    child.RemoveFromClassList("difficulty-menu__item--active");

                selectedItem?.AddToClassList("difficulty-menu__item--active");
                OnDifficultyChangedEvent?.Invoke(diff);
            }, "NO", null);
        }

        private void OnHintOrSolveClicked()
        {
            if (_remainingHints > 0)
            {
                gameManager.GiveHint();
            }
        }

        private void TogglePause()
        {
            Sfx.Menu();
            if (_isPaused) ResumeGame();
            else PauseGame();
        }

        private void PauseGame()
        {
            _isPaused = true;
            _timerRunning = false;

            // Blitz'te aynı tahta tekrar oynanmaz
            // "StartNewGame" yerine "RestartCurrentGame" çağırılacak
            _dialogUI.ShowMessage("PAUSED", null, "RESUME", ResumeGame, "RESTART", RestartCurrentGame);
        }
        private void RestartCurrentGame()
        {
            if (_blitzBudget > 0f || _dungeonStatus != null)
            {
                _dialogUI.CloseDialog();
                StartNewGame();
                return;
            }

            ClearGameState();
            gameManager.RestartCurrentPuzzle();
            _dialogUI.CloseDialog(); // Menüyü kapatmayı unutmayalım
        }

        private void ResumeGame()
        {
            _isPaused = false;
            _timerRunning = true;
            _dialogUI.CloseDialog();
        }

        public void ShowAutoSolveOfferDialog()
        {
            _dialogUI.ShowMessage(
                "AUTO FINISH",
                "Only a few empty cells left! Do you want to auto-finish the puzzle?",
                "YES", () => gameManager.SolvePuzzle(),
                "NO", null
            );
        }

        private void StartNewGame(bool blitz, bool fog = false)
        {
            gameManager.Blitz = blitz;
            gameManager.Fog = fog;
            gameManager.Dungeon = false;
            StartNewGame();
        }

        private void StartNewGame()
        {
            ClearGameState();
            if (gameManager.Dungeon) gameManager.StartDungeon();
            else gameManager.StartNewGame(_currentDifficulty);
        }

        public void LoadMatrixToUI(int[,] matrix)
        {
            ClearGameState();
            for (int r = 0; r < 9; r++)
                for (int c = 0; c < 9; c++)
                    if (matrix[r, c] != 0)
                        _boardUI.SetGivenCell((r * 9) + c, matrix[r, c]);
        }

        private void ClearGameState()
        {
            _isPaused = false;
            _blitzBudget = 0f;
            _dungeonStatus = null;

            _boardUI.ClearAllCells();
            _elapsedSeconds = 0f;
            _timerRunning = true;
            UpdateMistakeCountUI(0);
        }

        // --- Public API for GameManager ---

        public void UpdateMistakeCountUI(int count)
        {
            _mistakeCount = count;
            if (_mistakesLabel != null)
                _mistakesLabel.text = _dungeonStatus ?? (GameSettings.StrikeRuleEnabled && _blitzBudget <= 0f ? $"✕ {count} / 3  MISTAKES" : $"✕ {count}  MISTAKES");
        }

        public void UpdateHintUI(int hintsLeft)
        {
            _remainingHints = hintsLeft;
            if (_hintButton != null)
            {
                _hintButton.text = $"HINT ({hintsLeft})";

                // Opsiyonel: Hak bittiyse butonu tamamen tıklanamaz yapabilirsin
                _hintButton.SetEnabled(hintsLeft > 0);
            }
        }
        public void SetPlayerCell(int index, int number, bool isError) => _boardUI.SetPlayerCell(index, number, isError);
        public void SetHintCell(int row, int col, int number) => _boardUI.SetHintCell((row * 9) + col, number);

        public void ShowGameOverDialog()
        {
            _dialogUI.ShowMessage("GAME OVER", "You've used all 3 lives. Try again!", "START NEW GAME", StartNewGame);
        }

        public void ShowDungeonFailedDialog(int floor)
        {
            _dialogUI.ShowMessage("DUNGEON FAILED", $"You ran out of HP on floor {floor}.", "NEW RUN", StartNewGame);
        }

        public void ShowFloorClearedDialog(int floor, int score, System.Collections.Generic.List<string> newBadges,
            System.Collections.Generic.List<string> doneQuests, System.Action<int> choose)
        {
            _timerRunning = false;
            Sfx.Win();
            _boardUI.PlayWinWave();

            void ShowDialog()
            {
                var items = new VisualElement();
                string[] names = { "POTION  (+2 HP)", "SCROLL  (1 HINT)", "SHIELD  (1 FREE MISTAKE)" };
                for (int i = 0; i < names.Length; i++)
                {
                    int item = i;
                    items.Add(ModeButton($"BtnItem{i}", names[i], () => choose(item)));
                }

                string scoreText = score > 0 ? $"Score: {score}\n" : "";
                _dialogUI.ShowMessage($"FLOOR {floor} CLEARED", $"{scoreText}Choose one item.{RewardText(newBadges, doneQuests)}", null, null, body: items);
            }

            if (_root?.panel != null) _root.schedule.Execute(ShowDialog).StartingIn(1100);
            else ShowDialog();
        }

        private static string RewardText(System.Collections.Generic.List<string> newBadges, System.Collections.Generic.List<string> doneQuests)
        {
            string text = doneQuests.Count > 0 ? $"\n\nQuests done:\n{string.Join("\n", doneQuests)}" : "";
            if (newBadges.Count > 0) text += $"\n\nNew badges:\n{string.Join("\n", newBadges)}";
            return text;
        }

        public void ShowWinDialog(int score, bool newBest, System.Collections.Generic.List<string> newBadges, System.Collections.Generic.List<string> doneQuests)
        {
            _timerRunning = false;
            Sfx.Win();
            _boardUI.SetFog(false);
            _boardUI.PlayWinWave();
            string badgeText = RewardText(newBadges, doneQuests);

            void ShowDialog() => _dialogUI.ShowMessage(
                "CONGRATULATIONS!",
                $"Score: {score}{(newBest ? "  (NEW BEST!)" : "")}\nCompletion Time: {FormatTime(_elapsedSeconds)}\nStreak: {Days(GameStats.Load().streak)}{badgeText}",
                "PLAY AGAIN", StartNewGame
            );

            // Dalga görünsün diye diyalog biraz gecikir; arayüz paneline bağlı değilse (testler) hemen açılır
            if (_root?.panel != null) _root.schedule.Execute(ShowDialog).StartingIn(1100);
            else ShowDialog();
        }

        /// <summary>
        /// GameManager, elindeki 1'den 9'a kadar olan sayıların kalan miktarlarını bir dizi halinde buraya yollayacak.
        /// remainingCounts dizisinin 0. indeksi önemsizdir, 1 ile 9 arasındaki indeksler kullanılır.
        /// </summary>
        public void UpdateRemainingNumbersUI(int[] remainingCounts)
        {
            for (int i = 1; i <= 9; i++)
            {
                if (_remainingNumberLabels[i] == null || _numpadButtons[i] == null) continue;

                int count = remainingCounts[i];

                // Eğer sayı bittiyse (0 veya daha az kaldıysa) gizleyebilir veya 0 yazdırabilirsin.
                // Ben şimdilik ekranda 0 yazmasını uygun gördüm.
                _remainingNumberLabels[i].text = count > 0 ? count.ToString() : "0";

                // Opsiyonel Görsel Geribildirim: Sayı bittiyse butonu görsel olarak silikleştirelim
                if (count <= 0)
                {
                    _numpadButtons[i].AddToClassList("numpad__btn--empty");
                }
                else
                {
                    _numpadButtons[i].RemoveFromClassList("numpad__btn--empty");
                }
            }
        }
    }

}