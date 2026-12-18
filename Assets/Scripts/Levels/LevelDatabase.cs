using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 关卡数据库：从 Resources/Levels 加载 JSON。
    /// 官方三章共 21 关（1-7 / 8-14 / 15-21），UGC 关卡走同一加载器。
    /// Get(globalIndex) 统一按 0..20 索引；Chapter1 属性保留兼容。
    /// </summary>
    public static class LevelDatabase
    {
        private static List<LevelData> _all;

        /// <summary>全部 21 关（按 order 排序，0 基）</summary>
        public static IReadOnlyList<LevelData> All
        {
            get
            {
                if (_all == null) LoadAll();
                return _all;
            }
        }

        /// <summary>兼容旧接口：第一章 7 关</summary>
        public static IReadOnlyList<LevelData> Chapter1 => All.Where(l => l.meta.order <= 7).ToList();
        public static IReadOnlyList<LevelData> Chapter2 => All.Where(l => l.meta.order >= 8 && l.meta.order <= 14).ToList();
        public static IReadOnlyList<LevelData> Chapter3 => All.Where(l => l.meta.order >= 15 && l.meta.order <= 21).ToList();
        public static int AllCount => All.Count;

        private static void LoadAll()
        {
            _all = new List<LevelData>();
            // 关卡文件按全局编号命名：Ch01=Level01..07, Ch02=Level08..14, Ch03=Level15..21。
            // 必须用全局 order 反查实际文件名与所属章节目录，不能按每章 01..07 读取，
            // 否则第二、三章文件全部 Load 失败，导致整局只剩 7 关。
            for (int order = 1; order <= 21; order++)
            {
                string ch = order <= 7 ? "Chapter01" : (order <= 14 ? "Chapter02" : "Chapter03");
                string file = $"Levels/{ch}/Level{order:00}";
                var text = Resources.Load<TextAsset>(file);
                if (text == null) { Debug.LogWarning($"[回廊之诗] 缺少关卡资源 {file}.json"); continue; }
                var data = JsonUtility.FromJson<LevelData>(NormalizeEnums(text.text));
                if (data == null || data.meta == null)
                {
                    Debug.LogError($"[回廊之诗] 关卡 {file}.json 解析失败");
                    continue;
                }
                data.meta.order = order;   // 全局 order 1..21，保证壁画/进度一致
                _all.Add(data);
            }
            _all = _all.OrderBy(l => l.meta.order).ToList();
        }

        public static LevelData Get(int globalIndex)
        {
            var all = All;
            return globalIndex >= 0 && globalIndex < all.Count ? all[globalIndex] : null;
        }

        public static void Reload() { _all = null; }

        /// <summary>全局 order（1..21）→ 预生成壁画资源名（不含后缀路径）</summary>
        public static string MuralName(int order)
        {
            string[] names = {
                "mural_01_cradle", "mural_02_footprints", "mural_03_firstword", "mural_04_swing",
                "mural_05_sunlithall", "mural_06_echo", "mural_07_turnback",
                "mural_08_reverseroom", "mural_09_backclock", "mural_10_mixedage", "mural_11_notedown",
                "mural_12_corridorloop", "mural_13_fadedpill", "mural_14_crossedout",
                "mural_15_collapse", "mural_16_mirrorhall", "mural_17_missingpiece", "mural_18_foldwall",
                "mural_19_catchup", "mural_20_youngella", "mural_21_emptybed"
            };
            return order >= 1 && order <= names.Length ? names[order - 1] : "mural_07_turnback";
        }

        /// <summary>
        /// 把 JSON 里的枚举字符串（如 "type":"Bear"）规范化为整数索引，
        /// 保证 JsonUtility 在任何 Unity 版本都能正确反序列化枚举字段。
        /// </summary>
        private static string NormalizeEnums(string json)
        {
            json = ReplaceEnumField(json, "type", Enum.GetNames(typeof(StructureType)));
            json = ReplaceEnumField(json, "movableKind", Enum.GetNames(typeof(MovableKind)));
            json = ReplaceEnumField(json, "prop", Enum.GetNames(typeof(PropKind)));
            json = ReplaceEnumField(json, "motif", Enum.GetNames(typeof(MuralMotif)));
            return json;
        }

        private static string ReplaceEnumField(string json, string field, string[] names)
        {
            var pattern = $"(\"{Regex.Escape(field)}\"\\s*:\\s*\"([A-Za-z]+)\")";
            return Regex.Replace(json, pattern, m =>
            {
                for (int i = 0; i < names.Length; i++)
                    if (names[i] == m.Groups[2].Value)
                        return $"\"{field}\":{i}";
                return m.Value;
            });
        }
    }
}
