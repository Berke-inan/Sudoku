using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace gameManagement
{
    // Sesler kodla üretilir (ses dosyası yok); play modu dışında hiçbir şey çalmaz.
    public static class Sfx
    {
        const int Rate = 44100;

        static AudioSource _source;
        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

        // Son istenen ses; play modu dışında da güncellenir, testler hangi sesin tetiklendiğini buradan okur
        public static string LastPlayed { get; private set; }

        public static void Click() => Play("click", BuildClick);   // sayı tuşu
        public static void Erase() => Play("erase", BuildErase);   // silgi
        public static void Undo() => Play("undo", BuildUndo);
        public static void Notes() => Play("notes", BuildNotes);   // not tuşu ve not girişi
        public static void Hint() => Play("hint", BuildHint);
        public static void Menu() => Play("menu", BuildMenu);      // NEW GAME, PAUSE, ayarlar, zorluk, diyalog düğmeleri
        public static void Win() => Play("win", BuildWin);

        public static void Error()
        {
            Play("error", BuildError);
#if UNITY_ANDROID || UNITY_IOS
            // shortcut: Handheld.Vibrate sabit süreli, "hafif" titreşim için yerel API gerekir; hafifletmek istenirse ekle
            if (Application.isPlaying && GameSettings.VibrationEnabled) Handheld.Vibrate();
#endif
        }

        public static AudioClip BuildClick() => Build("sfx_click", 0.35f, (1300f, 0.03f));
        public static AudioClip BuildErase() => Build("sfx_erase", 0.45f, (300f, 0.08f));
        public static AudioClip BuildUndo() => Build("sfx_undo", 0.4f, (880f, 0.05f), (587.33f, 0.09f));
        public static AudioClip BuildNotes() => Build("sfx_notes", 0.3f, (2000f, 0.03f));
        public static AudioClip BuildHint() => Build("sfx_hint", 0.35f, (1174.66f, 0.07f), (1567.98f, 0.07f), (2093f, 0.2f));
        public static AudioClip BuildMenu() => Build("sfx_menu", 0.4f, (440f, 0.07f));
        public static AudioClip BuildError() => Build("sfx_error", 0.45f, (220f, 0.11f), (165f, 0.16f));

        public static AudioClip BuildWin() =>
            Build("sfx_win", 0.5f, (523.25f, 0.13f), (659.25f, 0.13f), (783.99f, 0.13f), (1046.5f, 0.5f));

        static void Play(string key, Func<AudioClip> build)
        {
            LastPlayed = key;
            if (!Application.isPlaying || !GameSettings.SoundEnabled) return;

            if (!Clips.TryGetValue(key, out var clip) || clip == null)
            {
                clip = build();
                Clips[key] = clip;
            }

            if (_source == null)
            {
                var go = new GameObject("Sfx");
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
            }

            _source.PlayOneShot(clip);
        }

        // Notaları art arda çalar; her nota kısa atak, üstel sönüm ve sonda yumuşak kesilme ile tık sesi çıkarmaz
        static AudioClip Build(string name, float volume, params (float freq, float seconds)[] notes)
        {
            int total = 0;
            foreach (var n in notes) total += (int)(n.seconds * Rate);

            var data = new float[total];
            int pos = 0;

            foreach (var (freq, seconds) in notes)
            {
                int len = (int)(seconds * Rate);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)Rate;
                    float attack = Mathf.Min(1f, t / 0.003f);
                    float release = Mathf.Min(1f, (seconds - t) / 0.01f);
                    float decay = Mathf.Exp(-t / (seconds * 0.4f));
                    float wave = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * freq * t);
                    data[pos + i] = wave * attack * release * decay * volume;
                }

                pos += len;
            }

            var clip = AudioClip.Create(name, total, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
