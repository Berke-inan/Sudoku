using UnityEngine;

namespace gameManagement
{
    public static class GameSettings
    {
        const string StrikeKey = "settings.strikeRule";
        const string TimerKey = "settings.showTimer";
        const string SoundKey = "settings.sound";
        const string VibrationKey = "settings.vibration";

        public static bool StrikeRuleEnabled
        {
            get => PlayerPrefs.GetInt(StrikeKey, 1) == 1;
            set => PlayerPrefs.SetInt(StrikeKey, value ? 1 : 0);
        }

        public static bool SoundEnabled
        {
            get => PlayerPrefs.GetInt(SoundKey, 1) == 1;
            set => PlayerPrefs.SetInt(SoundKey, value ? 1 : 0);
        }

        public static bool VibrationEnabled
        {
            get => PlayerPrefs.GetInt(VibrationKey, 1) == 1;
            set => PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0);
        }

        public static bool TimerVisible
        {
            get => PlayerPrefs.GetInt(TimerKey, 1) == 1;
            set => PlayerPrefs.SetInt(TimerKey, value ? 1 : 0);
        }
    }
}
