using System;
using System.Collections.Generic;
using Ui;
using UnityEngine;

namespace gameManagement
{
    public interface ICommand
    {
        void Execute();
        void Undo();
    }

    public class GameManager : MonoBehaviour
    {
        public MatrisCreater matrisCreater;
        public GameUI uiBuilder;
        public BoardUI boardUI;
        private int[,] initialPuzzleMatris;
        private int[] initialRemainingNumber;

        private int[,] solvedMatris;
        private int[,] puzzleMatris;
        private int[] remainingNumber = new int[10];

        private int mistakes = 0;
        private const int HintLimit = 30; // test değeri, yayında 3
        private int remainingHint = HintLimit;
        private bool _autoSolveOffered = false;
        private Difficulty currentDifficulty = Difficulty.Medium;
        public bool Blitz; // sonraki yeni oyunun modu; devam edilen oyunda kayıttan gelir
        public bool Fog;   // Savaş Sisi, Blitz ile birlikte seçilemez
        public bool Dungeon; // koşu; diğer modlarla birlikte seçilemez
        public static readonly Difficulty[] Floors = { Difficulty.Easy, Difficulty.Easy, Difficulty.Medium, Difficulty.Medium, Difficulty.Hard };
        public const int MaxHp = 5;
        private int _floor, _hp, _shields, _startHints;
        private bool _rewardPending;
        private static readonly float[] BlitzSeconds = { 300f, 420f, 600f };
        private const float BlitzBonus = 3f, BlitzPenalty = 10f;
        private bool _finished = false;
        private bool _counted = false; // bu oyun istatistikte "oynandı" sayıldı mı
        private float _saveTimer = 0f;

        private Stack<ICommand> moveHistory = new Stack<ICommand>();

        void Start()
        {
            uiBuilder.OnNumberEntered += CheckPlayerInput;
            uiBuilder.OnDifficultyChangedEvent += d => { Dungeon = false; StartNewGame(d); };
            uiBuilder.OnTimeUp += HandleTimeUp;

            if (GameSave.TryLoad(out SaveData saved))
                uiBuilder.ShowContinueDialog(() => LoadSavedGame(saved), () => StartNewGame(Difficulty.Medium));
            else
                StartNewGame(Difficulty.Medium);
        }

        // Anlık kayıt yetmez (uygulama aniden kapanabilir), süre için de 5 sn'de bir kaydet
        void Update()
        {
            _saveTimer += Time.unscaledDeltaTime;
            if (_saveTimer < 5f) return;
            _saveTimer = 0f;
            SaveGame();
        }

        void OnApplicationPause(bool paused) { if (paused) SaveGame(); }
        void OnApplicationQuit() => SaveGame();

        public void StartDungeon()
        {
            Dungeon = true;
            Blitz = Fog = false;
            _floor = 0;
            _hp = MaxHp;
            _shields = 0;
            remainingHint = 0; // zindanda ipucu yalnızca parşömenle
            StartNewGame(Floors[0]);
        }

        // Bölüm sonu eşyası: 0 İksir, 1 Parşömen, 2 Kalkan; sonra bir sonraki bölüm açılır
        public void ChooseReward(int item)
        {
            if (!_rewardPending) return;
            _rewardPending = false;

            if (item == 0) _hp = Mathf.Min(MaxHp, _hp + 2);
            else if (item == 1) remainingHint++;
            else _shields++;

            _floor++;
            StartNewGame(Floors[_floor]);
        }

        private void RefreshDungeonUI() =>
            uiBuilder.SetDungeonStatus($"FLOOR {_floor + 1}/{Floors.Length}  •  HP {_hp}/{MaxHp}  •  SHIELD {_shields}");

        public void StartNewGame(Difficulty difficulty)
        {
            currentDifficulty = difficulty;
            _finished = false;
            _counted = false;
            mistakes = 0;
            if (!Dungeon) remainingHint = Blitz ? 0 : HintLimit; // Blitz'te ipucu yok, zindanda hak taşınır
            _startHints = remainingHint;
            _rewardPending = false;
            _autoSolveOffered = false;

            uiBuilder.UpdateMistakeCountUI(0);
            uiBuilder.UpdateHintUI(remainingHint);
            moveHistory.Clear();

            bool puzzleCreated = false;
            while (!puzzleCreated)
            {
                matrisCreater.GenerateMatris();
                solvedMatris = matrisCreater.GetGrid();
                remainingNumber = new int[10];
                puzzleCreated = CreatePuzzle(difficulty);
            }

            uiBuilder.LoadMatrixToUI(puzzleMatris);
            uiBuilder.SetBlitzBudget(Blitz ? BlitzSeconds[(int)difficulty] : 0f);
            boardUI.SetFog(Fog);
            if (Dungeon)
            {
                uiBuilder.SetDifficultyUI(difficulty);
                RefreshDungeonUI();
            }
            SaveGame();
        }

        private bool CreatePuzzle(Difficulty difficulty)
        {
            puzzleMatris = new int[9, 9];
            int cellsToRemove = 0;

            // Boşaltılacak hücre sayıları artırıldı
            if (difficulty == Difficulty.Easy)
                cellsToRemove = 42;
            else if (difficulty == Difficulty.Medium)
                cellsToRemove = 50;
            else if (difficulty == Difficulty.Hard)
                cellsToRemove = 55;

            // Çözülmüş matrisi kopyala
            for (int r = 0; r < 9; r++)
            {
                for (int c = 0; c < 9; c++)
                {
                    puzzleMatris[r, c] = solvedMatris[r, c];
                }
            }

            // AŞAMA 1: Simetrik Silme İçin Tahtanın Yarısını Listele
            List<int> halfList = new List<int>();
            for (int i = 0; i <= 40; i++)
            {
                halfList.Add(i); // 40. indeks tahtanın tam merkezidir
            }

            // Listeyi karıştır
            for (int i = 0; i < halfList.Count; i++)
            {
                int temp = halfList[i];
                int randomIndex = UnityEngine.Random.Range(i, halfList.Count);
                halfList[i] = halfList[randomIndex];
                halfList[randomIndex] = temp;
            }

            int removed = 0;

            // Simetrik olarak iki hücreyi birden silmeyi dene
            foreach (int index in halfList)
            {
                if (removed >= cellsToRemove) break;

                int symIndex = 80 - index; // Simetrik karşılığını bul

                int r1 = index / 9, c1 = index % 9;
                int r2 = symIndex / 9, c2 = symIndex % 9;

                // Hücrelerden biri zaten silindiyse atla
                if (puzzleMatris[r1, c1] == 0 || puzzleMatris[r2, c2] == 0) continue;

                int temp1 = puzzleMatris[r1, c1];
                int temp2 = puzzleMatris[r2, c2];

                // İkisini de geçici olarak sil
                puzzleMatris[r1, c1] = 0;
                puzzleMatris[r2, c2] = 0;

                // Hala tekil çözüm olup olmadığını kontrol et
                if (GetSolutionCount(puzzleMatris) == 1)
                {
                    remainingNumber[temp1] += 1;
                    removed++;

                    if (index != symIndex) // Merkez hücre değilse ikinciyi de sayıma dahil et
                    {
                        remainingNumber[temp2] += 1;
                        removed++;
                    }
                }
                else
                {
                    // Çözüm bozulduysa sayıları geri yerine koy
                    puzzleMatris[r1, c1] = temp1;
                    puzzleMatris[r2, c2] = temp2;
                }
            }

            // Simetrik silmeyle hedefe ulaşılamadıysa false döndür, yeniden denesin (simetri her seviyede zorunlu)
            if (removed < cellsToRemove)
            {
                return false;
            }

            // Zorluk filtresi: Medium sadece "tek aday" ile, Hard tek aday + gizli tek ile çözülebiliyorsa reddedilir
            if (difficulty == Difficulty.Medium && IsSolvableBySingles(puzzleMatris, false)) return false;
            if (difficulty == Difficulty.Hard && IsSolvableBySingles(puzzleMatris, true)) return false;

            // Başarılıysa UI ve Başlangıç Yedeklerini Al
            uiBuilder.UpdateRemainingNumbersUI(remainingNumber);

            initialPuzzleMatris = new int[9, 9];
            for (int r = 0; r < 9; r++)
            {
                for (int c = 0; c < 9; c++)
                {
                    initialPuzzleMatris[r, c] = puzzleMatris[r, c];
                }
            }

            initialRemainingNumber = new int[10];
            Array.Copy(remainingNumber, initialRemainingNumber, 10);

            return true;
        }

        public void RestartCurrentPuzzle()
        {
            _finished = false;
            mistakes = 0;
            remainingHint = HintLimit;

            uiBuilder.UpdateMistakeCountUI(0);
            uiBuilder.UpdateHintUI(remainingHint);
            moveHistory.Clear();

            // Matrisi ve kalan sayıları ilk üretildiği orjinal yedeğe geri döndür
            for (int r = 0; r < 9; r++)
            {
                for (int c = 0; c < 9; c++)
                {
                    puzzleMatris[r, c] = initialPuzzleMatris[r, c];
                }
            }

            Array.Copy(initialRemainingNumber, remainingNumber, 10);

            // UI'ı bu orjinal duruma göre tekrar yükle
            uiBuilder.UpdateRemainingNumbersUI(remainingNumber);
            uiBuilder.LoadMatrixToUI(puzzleMatris);
            SaveGame();
        }

        private int GetSolutionCount(int[,] grid)
        {
            int minCandidates = 10;
            int bestRow = -1;
            int bestCol = -1;
            List<int> bestCandidates = null;

            bool foundSingle = false;

            for (int r = 0; r < 9; r++)
            {
                for (int c = 0; c < 9; c++)
                {
                    if (grid[r, c] == 0)
                    {
                        List<int> candidates = GetValidCandidates(grid, r, c);

                        if (candidates.Count == 1)
                        {
                            bestRow = r;
                            bestCol = c;
                            bestCandidates = candidates;

                            foundSingle = true;
                            break;
                        }

                        if (candidates.Count < minCandidates)
                        {
                            minCandidates = candidates.Count;
                            bestRow = r;
                            bestCol = c;
                            bestCandidates = candidates;
                        }
                    }
                }

                if (foundSingle) break;
            }

            if (bestRow == -1) return 1;
            if (bestCandidates.Count == 0) return 0;

            int solutionCount = 0;

            foreach (int candidate in bestCandidates)
            {
                grid[bestRow, bestCol] = candidate;
                solutionCount += GetSolutionCount(grid);
                grid[bestRow, bestCol] = 0;

                if (solutionCount > 1) break;
            }

            return solutionCount;
        }

        // Sadece tek aday (naked single) ve istenirse gizli tek (hidden single) ile bulmaca bitiyor mu?
        private bool IsSolvableBySingles(int[,] puzzle, bool allowHiddenSingles)
        {
            int[,] g = (int[,])puzzle.Clone();
            bool progress = true;

            while (progress)
            {
                progress = false;

                for (int r = 0; r < 9; r++)
                {
                    for (int c = 0; c < 9; c++)
                    {
                        if (g[r, c] != 0) continue;
                        List<int> candidates = GetValidCandidates(g, r, c);
                        if (candidates.Count == 1)
                        {
                            g[r, c] = candidates[0];
                            progress = true;
                        }
                    }
                }

                if (!progress && allowHiddenSingles) progress = FillOneHiddenSingle(g);
            }

            for (int r = 0; r < 9; r++)
                for (int c = 0; c < 9; c++)
                    if (g[r, c] == 0) return false;

            return true;
        }

        private bool FillOneHiddenSingle(int[,] g)
        {
            for (int r = 0; r < 9; r++)
            {
                for (int c = 0; c < 9; c++)
                {
                    if (g[r, c] != 0) continue;

                    foreach (int d in GetValidCandidates(g, r, c))
                    {
                        if (IsOnlyPlaceInAnyUnit(g, r, c, d))
                        {
                            g[r, c] = d;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool IsOnlyPlaceInAnyUnit(int[,] g, int r, int c, int d)
        {
            bool rowOnly = true, colOnly = true, boxOnly = true;

            for (int k = 0; k < 9; k++)
            {
                if (k != c && g[r, k] == 0 && GetValidCandidates(g, r, k).Contains(d)) rowOnly = false;
                if (k != r && g[k, c] == 0 && GetValidCandidates(g, k, c).Contains(d)) colOnly = false;
            }

            int startRow = r - (r % 3);
            int startCol = c - (c % 3);

            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    int rr = startRow + i, cc = startCol + j;
                    if ((rr != r || cc != c) && g[rr, cc] == 0 && GetValidCandidates(g, rr, cc).Contains(d))
                        boxOnly = false;
                }
            }

            return rowOnly || colOnly || boxOnly;
        }

        private List<int> GetValidCandidates(int[,] grid, int row, int col)
        {
            List<int> candidates = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9 };

            for (int i = 0; i < 9; i++)
            {
                candidates.Remove(grid[row, i]);
                candidates.Remove(grid[i, col]);
            }

            int startRow = row - (row % 3);
            int startCol = col - (col % 3);

            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    candidates.Remove(grid[startRow + r, startCol + c]);
                }
            }

            return candidates;
        }

        public void GiveHint()
        {
            if (remainingHint <= 0) return;

            int targetRow = -1;
            int targetCol = -1;

            // 1. Önce kullanıcının seçtiği bir hücre var mı kontrol et
            int selectedIndex = boardUI.SelectedIndex;

            if (selectedIndex >= 0)
            {
                int r = selectedIndex / 9;
                int c = selectedIndex % 9;

                // Eğer seçilen hücre boşsa (0 ise), hedefimiz burası
                if (puzzleMatris[r, c] == 0)
                {
                    targetRow = r;
                    targetCol = c;
                }
            }

            // 2. Seçili hücre yoksa veya seçili hücre zaten doluysa, rastgele boş bir hücre bul
            if (targetRow == -1)
            {
                List<int> emptyCells = new List<int>();

                // Tahtadaki tüm boş hücreleri listeye topla
                for (int r = 0; r < 9; r++)
                {
                    for (int c = 0; c < 9; c++)
                    {
                        if (puzzleMatris[r, c] == 0)
                        {
                            emptyCells.Add(r * 9 + c);
                        }
                    }
                }

                // Tahtada hiç boş yer kalmadıysa (tedbir amaçlı) ipucu verme
                if (emptyCells.Count == 0) return;

                // Boş hücreler arasından rastgele birini seç
                int randomIndex = emptyCells[UnityEngine.Random.Range(0, emptyCells.Count)];
                targetRow = randomIndex / 9;
                targetCol = randomIndex % 9;
            }

            // 3. Bulunan veya seçilen hedef hücre için ipucu komutunu çalıştır
            CountAsPlayed();
            Sfx.Hint();
            // Sisteki rastgele hücreye verilen ipucu görünsün diye o hücre aydınlatılır
            if (Fog && boardUI.SelectedIndex != targetRow * 9 + targetCol) boardUI.SelectCell(targetRow * 9 + targetCol);
            ICommand hintCommand = new HintCommand(this, targetRow, targetCol);
            hintCommand.Execute();
            moveHistory.Push(hintCommand);
            SaveGame();
        }

        public void SolvePuzzle()
        {
            for (int row = 0; row < 9; row++)
            {
                for (int col = 0; col < 9; col++)
                {
                    if (puzzleMatris[row, col] == 0)
                    {
                        puzzleMatris[row, col] = solvedMatris[row, col];
                        remainingNumber[puzzleMatris[row, col]] -= 1;
                        uiBuilder.UpdateRemainingNumbersUI(remainingNumber);
                        uiBuilder.SetHintCell(row, col, puzzleMatris[row, col]);
                    }
                }
            }

            CheckWinCondition();
            SaveGame();
        }

        private void CountAsPlayed()
        {
            if (_counted) return;
            _counted = true;
            GameStats.RecordStart(currentDifficulty);
        }

        private void CheckPlayerInput(int index, int number)
        {
            if (remainingNumber[number] <= 0)
            {
                return;
            }

            int r = index / 9;
            int c = index % 9;

            if (puzzleMatris[r, c] == 0)
            {
                CountAsPlayed();
                ICommand playerMoveCommand = new PlaceCommand(this, index, number);
                playerMoveCommand.Execute();
                moveHistory.Push(playerMoveCommand);
                SaveGame();
            }
        }

        private void CheckWinCondition()
        {
            int emptyCellsCount = 0;

            for (int r = 0; r < 9; r++)
            {
                for (int c = 0; c < 9; c++)
                {
                    if (puzzleMatris[r, c] == 0)
                    {
                        emptyCellsCount++;
                    }
                }
            }

            // Hiç boş hücre kalmadıysa oyuncu kazanmıştır
            if (emptyCellsCount == 0)
            {
                if (_finished) return; // aynı kazanma iki kez yazılmasın
                _finished = true;
                CountAsPlayed();

                float seconds = uiBuilder.ElapsedSeconds;
                int hintsUsed = Blitz ? 0 : (Dungeon ? _startHints : HintLimit) - remainingHint;
                int dungeon = !Dungeon ? 0 : _floor == Floors.Length - 1 ? GameStats.RunCompleted : GameStats.FloorCleared;
                float timeLeft = Blitz ? uiBuilder.TimeLeft : 0f;
                int score = GameStats.Score(currentDifficulty, seconds, mistakes, hintsUsed);
                bool newBest = GameStats.RecordWin(currentDifficulty, seconds, score, mistakes, hintsUsed);
                var quests = GameStats.RecordQuestWin(currentDifficulty, seconds, mistakes, hintsUsed, Blitz, Fog, dungeon);
                var badges = GameStats.AwardBadges(currentDifficulty, seconds, mistakes, hintsUsed, Blitz, timeLeft, Fog, dungeon);
                if (dungeon == GameStats.FloorCleared)
                {
                    _rewardPending = true;
                    uiBuilder.ShowFloorClearedDialog(_floor + 1, score, badges, quests, ChooseReward);
                }
                else uiBuilder.ShowWinDialog(score, newBest, badges, quests);
                return;
            }

            // 8 veya daha az hücre kaldıysa ve daha önce teklif sunulmadıysa
            if (emptyCellsCount > 0 && emptyCellsCount <= 8 && !_autoSolveOffered)
            {
                _autoSolveOffered = true; // Sadece bir kere sorması için true yapıyoruz
                uiBuilder.ShowAutoSolveOfferDialog();
            }
        }

        private void HandleTimeUp()
        {
            if (_finished) return;
            _finished = true;
            SaveGame();
            uiBuilder.ShowTimeUpDialog();
        }

        public void Undo()
        {
            // Blitz'te geri alıp tekrar girerek süre biriktirilemesin
            if (Blitz || Dungeon || moveHistory.Count == 0) return;

            Sfx.Undo();
            ICommand lastCommand = moveHistory.Pop();
            lastCommand.Undo();
            SaveGame();
        }

        // ---------- Auto-save ----------

        public void SaveGame()
        {
            if (puzzleMatris == null) return;

            // Biten (kazanılan ya da kaybedilen) oyun kayıtta kalmaz
            if (!_rewardPending && (_finished || CountEmptyCells() == 0))
            {
                GameSave.Delete();
                return;
            }

            GameSave.Save(BuildSave());
        }

        private int CountEmptyCells()
        {
            int count = 0;
            foreach (int v in puzzleMatris)
                if (v == 0) count++;
            return count;
        }

        private SaveData BuildSave()
        {
            var data = new SaveData
            {
                difficulty = (int)currentDifficulty,
                solved = Flatten(solvedMatris),
                initial = Flatten(initialPuzzleMatris),
                puzzle = Flatten(puzzleMatris),
                hint = new int[81],
                errorNumber = new int[81],
                notes = new int[81],
                mistakes = mistakes,
                remainingHint = remainingHint,
                elapsed = uiBuilder.ElapsedSeconds,
                autoSolveOffered = _autoSolveOffered,
                counted = _counted,
                blitzBudget = uiBuilder.BlitzBudget,
                fog = Fog,
                dungeon = Dungeon,
                rewardPending = _rewardPending,
                floor = _floor,
                hp = _hp,
                shields = _shields,
                startHints = _startHints
            };

            for (int i = 0; i < 81; i++)
            {
                data.hint[i] = boardUI.IsCellHint(i) ? 1 : 0;
                data.errorNumber[i] = boardUI.IsCellError(i) ? boardUI.GetCellNumber(i) : 0;
                data.notes[i] = boardUI.GetNotesMask(i);
            }

            return data;
        }

        // Geri alma geçmişi (undo) kaydedilmez; devam edilen oyunda ilk hamleden başlar.
        public void LoadSavedGame(SaveData data)
        {
            currentDifficulty = (Difficulty)data.difficulty;
            solvedMatris = Unflatten(data.solved);
            initialPuzzleMatris = Unflatten(data.initial);
            puzzleMatris = Unflatten(data.puzzle);
            remainingNumber = CountRemaining(puzzleMatris);
            initialRemainingNumber = CountRemaining(initialPuzzleMatris);

            mistakes = data.mistakes;
            remainingHint = data.remainingHint;
            _autoSolveOffered = data.autoSolveOffered;
            _counted = data.counted;
            _finished = false;
            moveHistory.Clear();

            uiBuilder.SetDifficultyUI(currentDifficulty);
            uiBuilder.LoadMatrixToUI(initialPuzzleMatris);

            for (int i = 0; i < 81; i++)
            {
                int r = i / 9, c = i % 9;
                int n = puzzleMatris[r, c];

                if (initialPuzzleMatris[r, c] == 0 && n != 0)
                {
                    if (data.hint[i] == 1) boardUI.SetHintCell(i, n);
                    else boardUI.SetPlayerCell(i, n, false);
                }
                else if (data.errorNumber[i] != 0)
                {
                    boardUI.SetPlayerCell(i, data.errorNumber[i], true);
                }
            }

            for (int i = 0; i < 81; i++) boardUI.SetNotesMask(i, data.notes[i]);
            boardUI.ClearSelection();
            Fog = data.fog;
            boardUI.SetFog(Fog);

            uiBuilder.ElapsedSeconds = data.elapsed;
            Blitz = data.blitzBudget > 0f;
            uiBuilder.SetBlitzBudget(data.blitzBudget);
            uiBuilder.UpdateMistakeCountUI(mistakes);
            uiBuilder.UpdateHintUI(remainingHint);
            uiBuilder.UpdateRemainingNumbersUI(remainingNumber);

            Dungeon = data.dungeon;
            _floor = data.floor;
            _hp = data.hp;
            _shields = data.shields;
            _startHints = data.startHints;
            _rewardPending = data.rewardPending;
            uiBuilder.SetDungeonStatus(null);
            if (Dungeon) RefreshDungeonUI();
            if (_rewardPending)
            {
                _finished = true;
                uiBuilder.ShowFloorClearedDialog(_floor + 1, 0, new List<string>(), new List<string>(), ChooseReward);
            }
        }

        private int[] CountRemaining(int[,] puzzle)
        {
            var counts = new int[10];
            for (int r = 0; r < 9; r++)
                for (int c = 0; c < 9; c++)
                    if (puzzle[r, c] == 0) counts[solvedMatris[r, c]]++;
            return counts;
        }

        private static int[] Flatten(int[,] m)
        {
            var flat = new int[81];
            for (int i = 0; i < 81; i++) flat[i] = m[i / 9, i % 9];
            return flat;
        }

        private static int[,] Unflatten(int[] flat)
        {
            var m = new int[9, 9];
            for (int i = 0; i < 81; i++) m[i / 9, i % 9] = flat[i];
            return m;
        }

        private class PlaceCommand : ICommand
        {
            private GameManager _manager;
            private int _index;
            private int _number;
            private bool _wasCorrect;

            public PlaceCommand(GameManager manager, int index, int number)
            {
                _manager = manager;
                _index = index;
                _number = number;
            }

            public void Execute()
            {
                int r = _index / 9;
                int c = _index % 9;

                if (_manager.solvedMatris[r, c] == _number)
                {
                    _wasCorrect = true;
                    _manager.puzzleMatris[r, c] = _number;
                    _manager.uiBuilder.AddBlitzTime(BlitzBonus);
                    _manager.remainingNumber[_number] -= 1;
                    _manager.uiBuilder.UpdateRemainingNumbersUI(_manager.remainingNumber);
                    _manager.uiBuilder.SetPlayerCell(_index, _number, false);
                    _manager.CheckWinCondition();
                }
                else
                {
                    _wasCorrect = false;
                    _manager.mistakes++;
                    Sfx.Error();
                    _manager.uiBuilder.AddBlitzTime(-BlitzPenalty);
                    _manager.uiBuilder.SetPlayerCell(_index, _number, true);
                    _manager.uiBuilder.UpdateMistakeCountUI(_manager.mistakes);

                    if (_manager.Dungeon)
                    {
                        if (_manager._shields > 0) _manager._shields--;
                        else _manager._hp--;
                        _manager.RefreshDungeonUI();
                        if (_manager._hp <= 0)
                        {
                            _manager._finished = true;
                            _manager.uiBuilder.ShowDungeonFailedDialog(_manager._floor + 1);
                        }
                        return;
                    }

                    if (!_manager.Blitz && GameSettings.StrikeRuleEnabled && _manager.mistakes >= 3)
                    {
                        _manager._finished = true;
                        _manager.uiBuilder.ShowGameOverDialog();
                    }
                }
            }

            public void Undo()
            {
                int r = _index / 9;
                int c = _index % 9;

                if (_wasCorrect)
                {
                    _manager.remainingNumber[_number]++;
                    _manager.uiBuilder.UpdateRemainingNumbersUI(_manager.remainingNumber);
                    _manager.puzzleMatris[r, c] = 0;
                }

                _manager.boardUI.ClearCell(_index);
            }
        }

        private class HintCommand : ICommand
        {
            private GameManager _manager;
            private int _r;
            private int _c;

            public HintCommand(GameManager manager, int r, int c)
            {
                _manager = manager;
                _r = r;
                _c = c;
            }

            public void Execute()
            {
                _manager.remainingHint--;
                _manager.puzzleMatris[_r, _c] = _manager.solvedMatris[_r, _c];
                _manager.uiBuilder.SetHintCell(_r, _c, _manager.puzzleMatris[_r, _c]);
                _manager.uiBuilder.UpdateHintUI(_manager.remainingHint);
                _manager.remainingNumber[_manager.puzzleMatris[_r, _c]] -= 1;
                _manager.uiBuilder.UpdateRemainingNumbersUI(_manager.remainingNumber);
                _manager.CheckWinCondition();
            }

            public void Undo()
            {
                int lastIndex = _r * 9 + _c;
                int currentNumber = _manager.puzzleMatris[_r, _c];

                _manager.remainingNumber[currentNumber]++;
                _manager.uiBuilder.UpdateRemainingNumbersUI(_manager.remainingNumber);

                _manager.puzzleMatris[_r, _c] = 0;
                _manager.boardUI.ClearCell(lastIndex);
            }
        }
    }
}