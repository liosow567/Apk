using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Huilang.Poem
{
    /// <summary>
    /// 统一输入路由（策划书·基础操作）
    /// · 点击地面路径点 → 角色自动寻路
    /// · 单指拖拽 → 旋转视角
    /// · 双指拖拽 → 平移机位
    /// · 长按可动结构 → 拉动/转动
    /// · 双指捏合 → 切换正交/透视
    /// 触摸与鼠标/键盘统一抽象，PC 上可按住右键旋转、中键平移、滚轮切模式。
    /// </summary>
    public class TouchInputRouter : MonoBehaviour
    {
        public static TouchInputRouter Instance { get; private set; }

        [Header("灵敏度")]
        public float rotateSpeed = 0.32f;
        public float panSpeed = 1.0f;
        public float tapThresholdPx = 14f;
        public float longPressSeconds = 0.55f;

        // 事件（由玩法层订阅）
        public event Action<Vector2> OnTap;                 // 点击屏幕（像素坐标，左上原点）
        public event Action<Vector2> OnLongPress;           // 长按屏幕
        public event Action OnPinchToggle;                  // 捏合切换正交/透视

        private Vector2 _p0, _p1;
        private Vector2 _lastSingle, _lastMid;
        private float _pressTimer;
        private Vector2 _pressStart;
        private int _fingerCount;
        private bool _longFired;
        private bool _dragging;
        private float _lastPinchDist;

        void Awake() { Instance = this; }

        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            HandleMouseKeyboard();
#else
            HandleTouch();
#endif
        }

        // ---------- 触摸 ----------
        private void HandleTouch()
        {
            int n = Input.touchCount;
            if (n == 0) { EndGesture(); return; }

            if (n == 1)
            {
                Touch t = Input.GetTouch(0);
                if (_fingerCount != 1) { BeginSingle(t.position); }
                _fingerCount = 1;

                switch (t.phase)
                {
                    case TouchPhase.Began:
                        BeginSingle(t.position);
                        break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        float moved = Vector2.Distance(t.position, _pressStart);
                        if (moved > tapThresholdPx) _dragging = true;
                        if (!_dragging && !_longFired)
                        {
                            _pressTimer += Time.deltaTime;
                            if (_pressTimer >= longPressSeconds)
                            {
                                _longFired = true;
                                OnLongPress?.Invoke(t.position);
                            }
                        }
                        if (_dragging)
                            IllusionCamera.Instance?.Rotate(t.deltaPosition.x * rotateSpeed, -t.deltaPosition.y * rotateSpeed);
                        _lastSingle = t.position;
                        break;
                    case TouchPhase.Ended:
                        if (!_dragging && !_longFired && Vector2.Distance(t.position, _pressStart) < tapThresholdPx)
                            OnTap?.Invoke(t.position);
                        EndGesture();
                        break;
                }
            }
            else if (n >= 2)
            {
                Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
                Vector2 mid = (a.position + b.position) * 0.5f;
                float dist = Vector2.Distance(a.position, b.position);

                if (_fingerCount < 2)
                {
                    _lastMid = mid; _lastPinchDist = dist; _dragging = true; _longFired = true;
                }
                _fingerCount = 2;

                // 双指平移
                Vector2 dm = mid - _lastMid;
                IllusionCamera.Instance?.Pan(dm * panSpeed);
                _lastMid = mid;

                // 捏合切换（张合超过阈值触发一次）
                float pinchDelta = dist - _lastPinchDist;
                if (Mathf.Abs(pinchDelta) > 40f)
                {
                    OnPinchToggle?.Invoke();
                    _lastPinchDist = dist;
                }
            }
        }

        private void BeginSingle(Vector2 pos)
        {
            _pressStart = pos; _lastSingle = pos;
            _pressTimer = 0; _longFired = false; _dragging = false;
        }

        private void EndGesture()
        {
            _fingerCount = 0; _dragging = false; _longFired = false; _pressTimer = 0;
        }

        // ---------- 编辑器/PC ----------
        private void HandleMouseKeyboard()
        {
            var cam = IllusionCamera.Instance;
            if (cam == null) return;

            // 左键点击/长按
            if (Input.GetMouseButtonDown(0))
            {
                _pressStart = Input.mousePosition; _pressTimer = 0; _longFired = false; _dragging = false;
            }
            if (Input.GetMouseButton(0))
            {
                float moved = Vector2.Distance(Input.mousePosition, _pressStart);
                if (moved > tapThresholdPx) _dragging = true;
                if (!_dragging && !_longFired)
                {
                    _pressTimer += Time.deltaTime;
                    if (_pressTimer >= longPressSeconds)
                    {
                        _longFired = true;
                        OnLongPress?.Invoke(Input.mousePosition);
                    }
                }
            }
            if (Input.GetMouseButtonUp(0))
            {
                if (!_dragging && !_longFired && Vector2.Distance(Input.mousePosition, _pressStart) < tapThresholdPx)
                    OnTap?.Invoke(Input.mousePosition);
            }

            // 右键拖拽旋转
            if (Input.GetMouseButton(1))
                cam.Rotate(Input.GetAxis("Mouse X") * rotateSpeed * 6f, -Input.GetAxis("Mouse Y") * rotateSpeed * 6f);
            // 中键拖拽平移
            if (Input.GetMouseButton(2))
                cam.Pan(new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * panSpeed * 18f);
            // 滚轮切换正交/透视
            if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
                OnPinchToggle?.Invoke();

            // 键盘视角（便于 PC 调试找机位）：方向键旋转，Q/E 切模式
            if (Input.GetKey(KeyCode.LeftArrow)) cam.Rotate(-60f * Time.deltaTime, 0);
            if (Input.GetKey(KeyCode.RightArrow)) cam.Rotate(60f * Time.deltaTime, 0);
            if (Input.GetKey(KeyCode.UpArrow)) cam.Rotate(0, 45f * Time.deltaTime);
            if (Input.GetKey(KeyCode.DownArrow)) cam.Rotate(0, -45f * Time.deltaTime);
            if (Input.GetKeyDown(KeyCode.Q)) OnPinchToggle?.Invoke();
        }
    }
}
