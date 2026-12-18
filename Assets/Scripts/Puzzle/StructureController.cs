using System;
using System.Collections;
using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 可动结构（策划书·结构折叠）：
    /// · RotateY 旋转塔盘（每档 90°，可配档位数）
    /// · Slide    滑动底座（按档位在 X/Z 方向平移，带动子节点一起动）
    /// · Extend   伸缩阶梯（按档位抬升/下沉，填补高度差）
    /// · Flip     反转回廊（天花板↔地面，重力反转）
    /// 长按触发，转到 alignTo 档位即"对齐"，为断桥连通提供条件。
    /// 挂在父结构下的子结构（attachTo）会随父结构 transform 一起运动。
    /// </summary>
    public class StructureController : MonoBehaviour
    {
        public string Id { get; private set; }
        public int Step { get; private set; }        // 当前档位
        public int AlignTo { get; private set; }
        public MovableKind Kind { get; private set; }
        public int StepCount { get; private set; }   // 档位总数（循环）

        // 滑动/伸缩的可配步长与轴向（由 JSON 扩展字段或默认给出）
        public Vector3 MoveAxis { get; private set; } = Vector3.right;
        public float MoveStep { get; private set; } = 1.6f;

        private Quaternion _goalRot;
        private Vector3 _goalPos;
        private Vector3 _basePos;
        private Quaternion _baseRot;
        private bool _animating;

        public void Configure(StructureData s)
        {
            Id = s.id; AlignTo = s.alignTo; Kind = s.movableKind;
            _basePos = transform.position;
            _baseRot = transform.rotation;
            _goalRot = _baseRot;
            _goalPos = _basePos;

            // 档位数：旋转恒 4 档；滑动/伸缩/翻转 2 档
            switch (Kind)
            {
                case MovableKind.RotateY: StepCount = 4; break;
                case MovableKind.Slide:
                case MovableKind.Extend:
                case MovableKind.Flip:   StepCount = 2; break;
                default:                 StepCount = 1; break;
            }

            // 滑动底座：伸缩阶梯沿 Y，滑动底座沿 X，重力翻转沿 Z 轴旋转
            if (Kind == MovableKind.Extend) { MoveAxis = Vector3.up; MoveStep = s.h > 0 ? s.h * 0.78f : 1.1f; }
            else if (Kind == MovableKind.Slide) { MoveAxis = Vector3.right; MoveStep = 1.6f; }
        }

        public void Interact(System.Action onDone = null)
        {
            if (_animating || StepCount <= 1) return;
            Step = (Step + 1) % StepCount;
            switch (Kind)
            {
                case MovableKind.RotateY:
                    _goalRot = Quaternion.Euler(0, _baseRot.eulerAngles.y + Step * 90f, 0);
                    break;
                case MovableKind.Slide:
                case MovableKind.Extend:
                    // 奇数档位移一档、偶数档回原位；可配多档时按 step 累加
                    _goalPos = _basePos + MoveAxis * (MoveStep * Step);
                    break;
                case MovableKind.Flip:
                    // 重力反转：翻转 180°，子结构（挂在下面）随之颠倒
                    _goalRot = Quaternion.Euler(_baseRot.eulerAngles.x + Step * 180f,
                                                _baseRot.eulerAngles.y, _baseRot.eulerAngles.z);
                    break;
            }
            AudioDirector.Instance?.Play("rotate");
            _animating = true;
            StartCoroutine(Animate(onDone));
        }

        /// <summary>直接把结构设到指定档位（用于关卡预置初始态，不播放动画）</summary>
        public void SetStep(int step)
        {
            if (StepCount <= 1) return;
            Step = ((step % StepCount) + StepCount) % StepCount;
            switch (Kind)
            {
                case MovableKind.RotateY:
                    _goalRot = Quaternion.Euler(0, _baseRot.eulerAngles.y + Step * 90f, 0); break;
                case MovableKind.Slide:
                case MovableKind.Extend:
                    _goalPos = _basePos + MoveAxis * (MoveStep * Step); break;
                case MovableKind.Flip:
                    _goalRot = Quaternion.Euler(_baseRot.eulerAngles.x + Step * 180f,
                                                _baseRot.eulerAngles.y, _baseRot.eulerAngles.z); break;
            }
            transform.rotation = _goalRot;
            transform.position = _goalPos;
        }

        System.Collections.IEnumerator Animate(System.Action onDone)
        {
            float t = 0;
            Quaternion r0 = transform.rotation;
            Vector3 p0 = transform.position;
            while (t < 1f)
            {
                t += Time.deltaTime * 3.2f;
                float k = MathUtil.SmoothStep(t);
                transform.rotation = Quaternion.Slerp(r0, _goalRot, k);
                transform.position = Vector3.Lerp(p0, _goalPos, k);
                yield return null;
            }
            transform.rotation = _goalRot;
            transform.position = _goalPos;
            _animating = false;
            onDone?.Invoke();
        }

        public bool IsAligned() => StepCount > 1 && (Step % 4 == AlignTo % 4);
        public bool IsAlignedTo(int target) => StepCount > 1 && (Step % 4 == target % 4);
        public bool IsAnimating => _animating;
    }
}
