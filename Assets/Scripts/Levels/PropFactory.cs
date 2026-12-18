using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 场景细节美术工厂：加载离线预生成的旧物模型（玩具熊/药瓶/纸条/电话/秋千/小树）。
    /// 每一件都是催泪伏笔的视觉锚点。全部为预生成资产，运行时不生成几何。
    /// </summary>
    public static class PropFactory
    {
        public static void Build(Transform parent, PropKind kind, Color baseTint)
        {
            string model = ModelLibrary.PropModel(kind);
            if (string.IsNullOrEmpty(model)) return;
            var go = ModelLibrary.Spawn(model, parent, new Vector3(0, 0.02f, 0));
            go.name = "Prop_" + model;
        }
    }
}
