// 音樂與音效：有檔案就播，沒有就安靜（和美術圖一樣，之後放進資料夾就會生效）。
// 檔案放在 Assets/BorderLord/Resources/Audio/music/ 與 Audio/sfx/，檔名見 docs/audio-list.md（OGG 或 WAV 都可以）。
using System.Collections.Generic;
using UnityEngine;

namespace BorderLord.App
{
    public static class AudioKit
    {
        static AudioSource music, music2, sfx;
        static string current;
        static float fade = 1;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> lastPlay = new Dictionary<string, float>();

        public static float MusicVolume { get; private set; } = 0.7f;
        public static float SfxVolume { get; private set; } = 0.8f;

        public static void Init(GameObject host)
        {
            music = host.AddComponent<AudioSource>();
            music2 = host.AddComponent<AudioSource>();
            sfx = host.AddComponent<AudioSource>();
            music.loop = music2.loop = true;
            music.playOnAwake = music2.playOnAwake = sfx.playOnAwake = false;
            MusicVolume = PlayerPrefs.GetFloat("music", 0.7f);
            SfxVolume = PlayerPrefs.GetFloat("sfx", 0.8f);
        }

        static AudioClip Clip(string path)
        {
            if (clips.TryGetValue(path, out var c)) return c;
            c = Resources.Load<AudioClip>("Audio/" + path);
            clips[path] = c;
            return c;
        }

        public static void SetMusicVolume(float v)
        {
            MusicVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("music", MusicVolume);
        }

        public static void SetSfxVolume(float v)
        {
            SfxVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("sfx", SfxVolume);
        }

        /// <summary>
        /// 切換背景音樂：依序找第一首有檔案的（例如細分版 town_day_2，沒有就用通用版 town_day）。
        /// 同一首就不動；全部都沒有就沿用目前的。新舊交叉淡入淡出
        /// </summary>
        public static void Music(params string[] names)
        {
            if (music == null) return;
            string name = null;
            AudioClip clip = null;
            foreach (var n in names)
            {
                if (n == current) return;
                clip = Clip("music/" + n);
                if (clip == null) continue;
                name = n;
                break;
            }
            if (clip == null) return;
            current = name;
            // 把正在播的移到 music2 淡出，新的從 music 淡入
            var t = music2;
            music2 = music;
            music = t;
            music.clip = clip;
            music.volume = 0;
            music.Play();
            fade = 0;
        }

        /// <summary>每一格畫面呼叫：處理淡入淡出與音量</summary>
        public static void Update(float dt)
        {
            if (music == null) return;
            fade = Mathf.Min(1, fade + dt / 1.5f);
            music.volume = MusicVolume * fade;
            music2.volume = MusicVolume * (1 - fade);
            if (fade >= 1 && music2.isPlaying) music2.Stop();
        }

        /// <summary>播一個音效（同一個音效 0.08 秒內不重複播）</summary>
        public static void Sfx(string name)
        {
            if (sfx == null || SfxVolume <= 0) return;
            if (lastPlay.TryGetValue(name, out var t) && Time.unscaledTime - t < 0.08f) return;
            var clip = Clip("sfx/" + name);
            if (clip == null) return;
            lastPlay[name] = Time.unscaledTime;
            sfx.PlayOneShot(clip, SfxVolume);
        }
    }
}
