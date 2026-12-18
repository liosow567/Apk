using System;
using System.Collections.Generic;
using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 关卡数据格式（策划书·第七章 UGC 通用）
    /// Level.json
    ///  ├─ meta       : 名称 / 作者 / 难度标签 / 缩略图
    ///  ├─ structures : 结构件列表（类型 / 坐标 / 旋转 / 可动参数）
    ///  ├─ triggers   : 触发逻辑（条件 → 动作）
    ///  └─ solution   : 官方解（用于解空间校验与提示系统）
    /// 官方关与 UGC 编辑器共用同一套结构，编辑器序列化与运行时加载同源。
    /// </summary>
    [Serializable]
    public class LevelData
    {
        public LevelMeta meta;
        public List<StructureData> structures = new List<StructureData>();
        public List<LinkData> links = new List<LinkData>();
        public List<GapData> gaps = new List<GapData>();
        public List<FlashbackData> flashbacks = new List<FlashbackData>();
        public List<TriggerData> triggers = new List<TriggerData>();
        public SolutionData solution = new SolutionData();

        public string playerStart;
        public string goal;
        public string girlAt;                 // 小女孩背影所在结构 id（第一章追人线索）
        public CameraHint camera = new CameraHint();
        public PaletteData palette = new PaletteData();

        public string coach;                  // 教学提示（仅官方教学章）
        public string year;                   // 记忆题注·年份
        public string caption;                // 记忆题注·文案
        public bool finale;                   // 第一章终幕（第7关）
        public bool chapterHard;              // 第二章末硬核关（第14关）：章节收束
        public bool noGuide;                  // 硬核挑战关：禁用提示与视角参考框
        public MuralData mural = new MuralData();   // 通关解锁的记忆壁画（默认空对象避免 NRE）
    }

    [Serializable]
    public class LevelMeta
    {
        public string name;
        public string author = "Huilang Studio";
        public string difficulty = "入门";
        public string act;
        public int order;
    }

    [Serializable]
    public class PaletteData
    {
        public string top = "F2DDB6";
        public string side = "C98357";
        public string accent = "D8A85E";
        public string scarf = "D9763F";
        public bool cold = false;             // 冷色章节（第二章）切换冷色模型集与场景氛围
        public bool ash = false;              // 灰烬章节（第三章）切换灰烬模型集（色彩被抽干）
    }

    [Serializable]
    public class CameraHint
    {
        public float az = 42f;
        public float el = 36f;
        public float dist = 22f;
        public float tx, ty = 1f, tz;
        public bool ortho = true;         // 初始投影态：正交 / 透视
    }

    /// <summary>结构件：低多边形石造平台，坐标 (x,y,z) 中 y 为顶面高度</summary>
    [Serializable]
    public class StructureData
    {
        public string id;
        public StructureType type = StructureType.Platform;
        public float x, y = 1.2f, z;
        public float w = 2.4f, h = 1.4f, d = 2.4f;
        public string topColor, sideColor;    // 可选，覆盖章节色板
        public bool movable;                  // 可动结构
        public MovableKind movableKind;
        public int alignTo;                   // 目标对齐档位（旋转塔盘用）
        public PropKind prop = PropKind.None; // 结构上的装饰/旧物
        public string attachTo;               // 绑定父结构 id：跟随父结构整体平移/旋转/翻转（滑动底座带动一组结构）
        public bool invisible;                // 逻辑参照物：不渲染，但参与寻路与对齐（视觉欺骗点）
        public int initialStep = 0;           // 关卡预置的可动结构初始档位（默认 0=未对齐）
    }

    public enum StructureType
    {
        Platform, Rotator, SlidingBase, Stair, ScreenWall,
        ClockFace, InvertedPlatform          // 第二章：锈蚀钟面 / 倒置平台（重力反转）
    }
    public enum MovableKind { None, RotateY, Slide, Extend, Flip }
    public enum PropKind { None, Bear, Note, Bottle, Swing, Photo, Tree, Chair, Door, Clock, Pill }

    /// <summary>普通可走连接（现实中相邻）</summary>
    [Serializable]
    public class LinkData
    {
        public string from;
        public string to;
    }

    /// <summary>结构对齐条件：某可动结构必须处于指定档位（多重错觉叠加的单元）</summary>
    [Serializable]
    public class StructAlign
    {
        public string structureId;        // 目标可动结构 id
        public int alignTo = 0;           // 必须处于的档位（Step % 4）
    }

    /// <summary>视角唯一解断桥：唯一机位下视觉对齐才连通（核心机制）</summary>
    [Serializable]
    public class GapData
    {
        public string from;
        public string to;
        public ViewSolution solution = new ViewSolution();
        public int requiresRotator = -1;              // 兼容第一章：按序号取可动结构
        public string hint;
        public bool hidden;                           // 隐藏断桥（视觉欺骗点）
        public List<StructAlign> requires = new List<StructAlign>();  // 多重错觉叠加：多个结构须同时对齐
    }

    /// <summary>唯一解机位：方位角 360°、俯仰 -30~70、正交/透视两态</summary>
    [Serializable]
    public class ViewSolution
    {
        public float az;
        public float el;
        public bool ortho = true;         // true=正交，false=透视
        public float tolAz = 14f;
        public float tolEl = 16f;
        // 视觉重合校验：>0 时要求断桥两端投影到屏幕的距离 < 该值（视口归一化 0-1）。
        // 默认 -1 关闭（第一章：角度唯一解已保证美术重合，避免浮点误判）。
        public float overlapTol = -1f;
    }

    [Serializable]
    public class FlashbackData
    {
        public string id;
        public string structureId;        // 挂在哪个结构上
        public string icon;
        public string text;
    }

    [Serializable]
    public class TriggerData
    {
        public string condition;          // 预留：踩上平台 → 触发结构运动
        public string action;
    }

    [Serializable]
    public class SolutionData
    {
        public int optimalSteps;          // 最优解步数
        public List<string> steps = new List<string>();
    }

    [Serializable]
    public class MuralData
    {
        public string title;
        public string text;
        public MuralMotif motif;
    }

    /// <summary>壁画母题：21 幅，对应 21 关（预生成 PNG 的文件名后缀）</summary>
    public enum MuralMotif
    {
        // 第一章·静默之门（暖）
        Cradle, Footprints, FirstWord, Swing, SunlitHall, Echo, TurnBack,
        // 第二章·倒置钟楼（冷）——记忆开始出错
        ReverseRoom, BackClock, MixedAge, NoteDown, CorridorLoop, FadedPill, CrossedOut,
        // 第三章·断裂终章（灰烬/血锈/深空）——崩塌与终局
        Collapse, MirrorHall, MissingPiece, FoldWall, CatchUp, YoungElla, EmptyBed
    }
}
