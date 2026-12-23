using System;
using UnityEngine;
using UnityEngine.UIElements;


namespace Ui
{


    public class BoardUI : MonoBehaviour
    {
        private VisualElement _gridContainer;
        private readonly VisualElement[] _cells = new VisualElement[81];
        private readonly Label[] _cellLabels = new Label[81];
        private readonly Label[,] _pencilLabels = new Label[81, 10];

        // Çift tıklama hatasını önlemek için kullanılan zaman tutucu
        private float _lastClickTime = 0f;

        public int SelectedIndex { get; private set; } = -1;
        public event Action<int> OnCellClickedEvent; //TODO:Skinnydev action?

        public void Initialize(VisualElement root)
        {
            _gridContainer = root.Q("GridContainer");
            BuildGrid();
        }

        private void BuildGrid()
        {
            _gridContainer.Clear();
            for (int i = 0; i < 81; i++)
            {
                int row = i / 9;
                int col = i % 9;

                var cell = new VisualElement();
                cell.AddToClassList("cell");
                cell.name = $"cell_{row}_{col}";

                if (col == 2 || col == 5) cell.AddToClassList("cell--box-right");
                if (row == 2 || row == 5) cell.AddToClassList("cell--box-bottom");

                // --- NOT ALANI (PENCIL MARKS) OLUŞTURMA ---
                var pencilContainer = new VisualElement();
                pencilContainer.AddToClassList("cell__pencil-container");
                pencilContainer.pickingMode = PickingMode.Ignore; // Tıklamayı engellemesin

                for (int n = 1; n <= 9; n++)
                {
                    var pLabel = new Label { text = "" }; // Başlangıçta boş
                    pLabel.AddToClassList("pencil-mark");
                    _pencilLabels[i, n] = pLabel;
                    pencilContainer.Add(pLabel);
                }
                cell.Add(pencilContainer);
                // ------------------------------------------

                // ANA NUMARA ETİKETİ
                var label = new Label { text = "" };
                label.AddToClassList("cell__number");
                label.pickingMode = PickingMode.Ignore;
                cell.Add(label);

                int index = i;

                cell.RegisterCallback<PointerDownEvent>(evt =>
                {
                    evt.StopPropagation();
                    HandleCellClick(index);
                });

                _cells[i] = cell;
                _cellLabels[i] = label;
                _gridContainer.Add(cell);
            }
        }

        // Not açıp/kapatmak ve silmek için şu iki yeni metodu ekle:
        public void TogglePencilMark(int index, int number)
        {
            var pLabel = _pencilLabels[index, number];
            // Eğer o sayı zaten not alınmışsa sil, yoksa yaz
            pLabel.text = string.IsNullOrEmpty(pLabel.text) ? number.ToString() : "";
        }

        public void ClearPencilMarks(int index)
        {
            for (int n = 1; n <= 9; n++)
            {
                if (_pencilLabels[index, n] != null)
                    _pencilLabels[index, n].text = "";
            }
        }

        public void ClearRelatedPencilMarks(int index, int number)
        {
            int selRow = index / 9, selCol = index % 9;
            int selBox = (selRow / 3) * 3 + (selCol / 3);

            for (int i = 0; i < 81; i++)
            {
                if (i == index) continue;
                int r = i / 9, c = i % 9;
                int b = (r / 3) * 3 + (c / 3);

                // Aynı satır, sütun veya 3x3 kutuya denk geliyorsa
                if (r == selRow || c == selCol || b == selBox)
                {
                    // İlgili hücredeki sadece girilen sayının notunu sil
                    if (_pencilLabels[i, number] != null)
                    {
                        _pencilLabels[i, number].text = "";
                    }
                }
            }
        }
        public bool IsCellEmpty(int index)
        {
            return string.IsNullOrEmpty(_cellLabels[index].text);
        }
        private void HandleCellClick(int index)
        {
            // Android'deki çift tetiklenme (double-fire) bug'ını engellemek için 0.1 saniyelik koruma
            if (Time.unscaledTime - _lastClickTime < 0.1f) return;
            _lastClickTime = Time.unscaledTime;

            OnCellClickedEvent?.Invoke(index);
        }

        // Savaş Sisi: yalnızca seçili hücrenin satırı, sütunu ve kutusu görünür
        private bool _fog;

        public void SetFog(bool on)
        {
            _fog = on;
            ApplyFog();
        }

        private void ApplyFog()
        {
            for (int i = 0; i < 81; i++)
            {
                if (_cells[i] == null) continue;
                bool lit = _cells[i].ClassListContains("cell--selected") || _cells[i].ClassListContains("cell--related");
                _cells[i].EnableInClassList("cell--fog", _fog && !lit);
            }
        }

        public void SelectCell(int index)
        {
            if (SelectedIndex == index)
            {
                ClearSelection();
                return;
            }

            ClearHighlights();
            SelectedIndex = index;
            _cells[index].AddToClassList("cell--selected");

            int selRow = index / 9, selCol = index % 9;
            int selBox = (selRow / 3) * 3 + (selCol / 3);

            for (int i = 0; i < 81; i++)
            {
                if (i == index) continue;
                int r = i / 9, c = i % 9;
                int b = (r / 3) * 3 + (c / 3);
                if (r == selRow || c == selCol || b == selBox)
                    _cells[i].AddToClassList("cell--related");
            }
            ApplyFog();

            string clickedNumber = _cellLabels[index].text;
            if (!string.IsNullOrEmpty(clickedNumber) && int.TryParse(clickedNumber, out int num))
            {
                HighlightSameNumbers(num);
            }
        }

        public void HighlightSameNumbers(int number)
        {
            string s = number.ToString();
            for (int i = 0; i < 81; i++)
                if (i != SelectedIndex && _cellLabels[i].text == s)
                    _cells[i].AddToClassList("cell--same-number");
        }

        public void SetGivenCell(int index, int number)
        {
            ResetCellStyles(index);
            _cellLabels[index].text = number.ToString();
            _cells[index].AddToClassList("cell--given");
            _cellLabels[index].AddToClassList("cell__number--given");
        }

        public void SetPlayerCell(int index, int number, bool isError)
        {
            ResetCellStyles(index);
            _cellLabels[index].text = number.ToString();

            if (isError)
            {
                _cells[index].AddToClassList("cell--error");
                _cellLabels[index].AddToClassList("cell__number--error");
            }
            else
            {
                _cellLabels[index].AddToClassList("cell__number--player");
                HighlightSameNumbers(number);

                // Kendi içindeki tüm notları temizle
                ClearPencilMarks(index);

                // Etrafındaki hücrelerden bu sayının notunu otomatik düş (Quality of Life)
                ClearRelatedPencilMarks(index, number);
            }
        }

        public void SetHintCell(int index, int number)
        {
            ResetCellStyles(index);
            _cellLabels[index].text = number.ToString();
            _cellLabels[index].AddToClassList("cell__number--hint");

            if (!_cells[index].ClassListContains("cell--given"))
                _cells[index].AddToClassList("cell--given");

            HighlightSameNumbers(number);

            // İpucu verildiği için kendi notlarını temizle
            ClearPencilMarks(index);

            // Etrafındaki hücrelerden ipucu verilen sayının notunu otomatik düş
            ClearRelatedPencilMarks(index, number);
        }

        // Kazanınca sol üstten sağ alta doğru yayılan yeşil dalga
        public void PlayWinWave()
        {
            for (int i = 0; i < 81; i++)
            {
                var cell = _cells[i];
                long delay = (i / 9 + i % 9) * 60;
                cell.schedule.Execute(() => cell.AddToClassList("cell--win")).StartingIn(delay);
            }
        }

        public void ClearCell(int index)
        {
            _cellLabels[index].text = "";
            ResetCellStyles(index);
        }

        public void ClearAllCells()
        {
            ClearSelection();
            for (int i = 0; i < 81; i++)
            {
                _cellLabels[i].text = "";
                ResetCellStyles(i);
            }
        }

        private void ResetCellStyles(int index)
        {
            _cells[index].RemoveFromClassList("cell--given");
            _cells[index].RemoveFromClassList("cell--error");
            _cells[index].RemoveFromClassList("cell--win");
            _cellLabels[index].RemoveFromClassList("cell__number--given");
            _cellLabels[index].RemoveFromClassList("cell__number--player");
            _cellLabels[index].RemoveFromClassList("cell__number--error");
            _cellLabels[index].RemoveFromClassList("cell__number--hint");
        }

        public void ClearSelection()
        {
            ClearHighlights();
            SelectedIndex = -1;
            ApplyFog();
        }

        private void ClearHighlights()
        {
            for (int i = 0; i < 81; i++)
            {
                if (_cells[i] == null) continue;
                _cells[i].RemoveFromClassList("cell--selected");
                _cells[i].RemoveFromClassList("cell--related");
                _cells[i].RemoveFromClassList("cell--same-number");
            }
        }

        public int GetCellNumber(int index) => int.TryParse(_cellLabels[index].text, out int n) ? n : 0;
        public bool IsCellHint(int index) => _cellLabels[index].ClassListContains("cell__number--hint");

        // Notlar bit maskesi olarak okunur/yazılır (bit n = n rakamı notu açık), auto-save için
        public int GetNotesMask(int index)
        {
            int mask = 0;
            for (int n = 1; n <= 9; n++)
                if (!string.IsNullOrEmpty(_pencilLabels[index, n].text)) mask |= 1 << n;
            return mask;
        }

        public void SetNotesMask(int index, int mask)
        {
            for (int n = 1; n <= 9; n++)
                _pencilLabels[index, n].text = (mask & (1 << n)) != 0 ? n.ToString() : "";
        }

        public bool IsCellGiven(int index) => _cells[index].ClassListContains("cell--given");
        public bool IsCellError(int index) => _cells[index].ClassListContains("cell--error");
    }

}