using System;
using System.IO;
using UnityEngine;

namespace gameManagement
{
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int difficulty;
        public int[] solved, initial, puzzle; // 81 elemanlı düz diziler
        public int[] hint;                    // 1 = hücre ipucuyla dolduruldu
        public int[] errorNumber;             // hatalı girilmiş (kırmızı) sayı, yoksa 0
        public int[] notes;                   // bit n = n rakamı notu açık
        public int mistakes, remainingHint;
        public float elapsed;
        public bool autoSolveOffered;
        public bool counted;
        public bool fog;
        public bool dungeon, rewardPending; // rewardPending: bölüm bitti, eşya seçilmedi
        public int floor, hp, shields, startHints;
        public float blitzBudget; // 0 = klasik; Blitz'te toplam süre hakkı
    }

    public static class GameSave
    {
        // Testler kendi dosyasını kullanabilsin diye değiştirilebilir; null = varsayılan yol
        public static string FilePath;

        static string PathToFile => FilePath ?? Path.Combine(Application.persistentDataPath, "savegame.json");

        public static void Save(SaveData data)
        {
            try { File.WriteAllText(PathToFile, JsonUtility.ToJson(data)); }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); }
        }

        public static bool TryLoad(out SaveData data)
        {
            data = null;
            try
            {
                if (!File.Exists(PathToFile)) return false;
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathToFile));
            }
            catch (Exception) { data = null; return false; }

            if (data != null && data.version == 1 && Is81(data.solved) && Is81(data.initial) && Is81(data.puzzle)
                && Is81(data.hint) && Is81(data.errorNumber) && Is81(data.notes) && data.difficulty >= 0 && data.difficulty <= 2)
                return true;

            data = null;
            return false;
        }

        public static void Delete()
        {
            try { if (File.Exists(PathToFile)) File.Delete(PathToFile); }
            catch (Exception) { /* silinemediyse sonraki kayıt üzerine yazar */ }
        }

        static bool Is81(int[] a) => a != null && a.Length == 81;
    }
}
