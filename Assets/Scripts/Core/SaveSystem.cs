using System;
using System.Collections.Generic;
using UnityEngine;

namespace Huilang.Poem
{
    [Serializable]
    public class SaveData
    {
        public int unlockedLevel = 0;      // 已解锁到第几关（0 基）
        public int maxStepsRecord;
        public bool assistMode = false;    // 辅助模式：关闭错位判定
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.8f;
        public List<int> viewedMurals = new List<int>();
        public bool chapter1Complete = false;
        public bool chapter2Complete = false;
        public bool chapter3Complete = false;
        public string ending = "";             // 终局分支：remember / forget
    }

    /// <summary>轻量存档（PlayerPrefs + Json），通关进度/壁画/设置持久化</summary>
    public static class SaveSystem
    {
        const string Key = "Huilang_Poem_Save_v1";

        public static SaveData Load()
        {
            if (!PlayerPrefs.HasKey(Key)) return new SaveData();
            try { return JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key)); }
            catch { return new SaveData(); }
        }

        public static void Save(SaveData d)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
