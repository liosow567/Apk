using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 结构工厂：加载离线预生成的低多边形石造模型（非运行时生成几何）。
    /// 美术总纲：靠明暗而非线条界定边界——明暗与褪色描金已烘焙进模型顶点色。
    /// 结构件按关卡尺寸 (w,h,d) 缩放到目标，保留寻路碰撞体。
    /// </summary>
    public static class StructureFactory
    {
        public static GameObject Build(StructureData s, PaletteData pal)
        {
            var go = new GameObject("S_" + s.id);
            go.tag = "Structure";
            go.transform.position = new Vector3(s.x, s.y, s.z);

            // 逻辑参照物（invisible）：不生成视觉，仅参与寻路与对齐判定（视觉欺骗点）
            if (!s.invisible)
            {
                // 加载预生成模型（按结构类型 + 章节色板选模型）
                string model = ModelLibrary.StructureModel(s.type, pal != null && pal.cold, pal != null && pal.ash);
                var visual = ModelLibrary.Spawn(model, go.transform);
                visual.name = "Visual_" + model;

                // 缩放到关卡尺寸：模型原始平台约 2.2 宽、1.3 高；按 w 横向、h 纵向缩放
                Vector3 ms = visual.transform.localScale;
                visual.transform.localScale = new Vector3(
                    ms.x * (s.w / 2.2f),
                    ms.y * (s.h / 1.3f),
                    ms.z * (s.d / 2.2f)
                );
            }

            // 顶面碰撞体（寻路用）：无重力触发，Platform 顶面在 y=0 处
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(s.w, 0.3f, s.d);
            col.center = new Vector3(0, 0, 0);

            // 可动结构标记（旋转塔盘 / 滑杆等）
            if (s.movable)
            {
                var ctl = go.AddComponent<StructureController>();
                ctl.Configure(s);
            }

            // 装饰 / 旧物：加载预生成模型
            if (s.prop != PropKind.None)
            {
                string pm = ModelLibrary.PropModel(s.prop);
                if (!string.IsNullOrEmpty(pm))
                {
                    var prop = ModelLibrary.Spawn(pm, go.transform, new Vector3(0, s.h * 0.5f + 0.2f, 0));
                    prop.name = "Prop_" + pm;
                }
            }
            return go;
        }
    }
}
