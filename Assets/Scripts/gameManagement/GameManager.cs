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
        private int remainingHint = 30;
        private int remainingSmartClears = 3;
        private bool _autoSolveOffered = false;

        private Stack<ICommand> moveHistory = new Stack<ICommand>();

        void Start()
        {
            uiBuilder.OnNumberEntered += CheckPlayerInput;
            uiBuilder.OnDifficultyChangedEvent += StartNewGame;

            StartNewGame(Difficulty.Medium);
        }

        public void StartNewGame(Difficulty difficulty)
        {
            mistakes = 0;
            remainingHint = 30;
            remainingSmartClears = 3;
            _autoSolveOffered = false;

            uiBuilder.UpdateSmartClearUI(remainingSmartClears);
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
        }

        private bool CreatePuzzle(Difficulty difficulty)
        {
            puzzleMatris = new int[9, 9];
            int cellsToRemove = 0;

            // Boşaltılacak hücre sayıları artırıldı
            if (difficulty == Difficulty.Easy)
                cellsToRemove = 35;
            else if (difficulty == Difficulty.Medium)
                cellsToRemove = 45;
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

            // AŞAMA 2: Hedefe Ulaşılamadıysa Tekli Rastgele Silme İle Tamamla
            if (removed < cellsToRemove)
            {
                List<int> fullList = new List<int>();
                for (int i = 0; i < 81; i++) fullList.Add(i);

                for (int i = 0; i < fullList.Count; i++)
                {
                    int temp = fullList[i];
                    int randomIndex = UnityEngine.Random.Range(i, fullList.Count);
                    fullList[i] = fullList[randomIndex];
                    fullList[randomIndex] = temp;
                }

                foreach (int index in fullList)
                {
                    if (removed >= cellsToRemove) break;

                    int r = index / 9, c = index % 9;

                    if (puzzleMatris[r, c] == 0) continue;

                    int temp = puzzleMatris[r, c];
                    puzzleMatris[r, c] = 0;

                    if (GetSolutionCount(puzzleMatris) == 1)
                    {
                        remainingNumber[temp] += 1;
                        removed++;
                    }
                    else
                    {
                        puzzleMatris[r, c] = temp;
                    }
                }
            }

            // Her iki yönteme rağmen yeterince hücre silinemiyorsa false döndür, yeniden denesin
            if (removed < cellsToRemove)
            {
                return false;
            }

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
            mistakes = 0;
            remainingHint = 3;
            remainingSmartClears = 3; // Eğer kullanıyorsan

            uiBuilder.UpdateSmartClearUI(remainingSmartClears);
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
            ICommand hintCommand = new HintCommand(this, targetRow, targetCol);
            hintCommand.Execute();
            moveHistory.Push(hintCommand);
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
                ICommand playerMoveCommand = new PlaceCommand(this, index, number);
                playerMoveCommand.Execute();
                moveHistory.Push(playerMoveCommand);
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
                uiBuilder.ShowWinDialog();
                return;
            }

            // 5 veya daha az hücre kaldıysa ve daha önce teklif sunulmadıysa
            if (emptyCellsCount > 0 && emptyCellsCount <= 5 && !_autoSolveOffered)
            {
                _autoSolveOffered = true; // Sadece bir kere sorması için true yapıyoruz
                uiBuilder.ShowAutoSolveOfferDialog();
            }
        }

        public void Undo()
        {
            if (moveHistory.Count == 0) return;

            ICommand lastCommand = moveHistory.Pop();
            lastCommand.Undo();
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
                    _manager.remainingNumber[_number] -= 1;
                    _manager.uiBuilder.UpdateRemainingNumbersUI(_manager.remainingNumber);
                    _manager.uiBuilder.SetPlayerCell(_index, _number, false);
                    _manager.CheckWinCondition();
                }
                else
                {
                    _wasCorrect = false;
                    _manager.mistakes++;
                    _manager.uiBuilder.SetPlayerCell(_index, _number, true);
                    _manager.uiBuilder.UpdateMistakeCountUI(_manager.mistakes);

                    if (_manager.mistakes >= 3)
                    {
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