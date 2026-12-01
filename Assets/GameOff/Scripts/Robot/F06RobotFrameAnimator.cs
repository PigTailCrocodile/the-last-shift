using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Shift.F06
{
    /// <summary>
    /// 机器人序列帧播放器（不依赖 Animator，避免两套系统同时改同一个 SpriteRenderer）。
    ///
    /// 预留的“更换动画/模型”接口：
    ///  - SetAnimationSet(set)          整体替换五组动画资源（64px 素材：4/2/6/6/6）；
    ///  - SetFrames(state, frames, fps) 单独替换某状态的帧（运行时覆盖）；
    ///  - SetFps(state, fps)            单独调整某状态帧率；
    ///  - PlayLoop(state) / PlayRepairOnce(callback) / StopAll() / SetFacing(bool)；
    ///  - AnimationSet / CurrentState / CurrentFrame 只读查询。
    /// 后续更新模型时只需替换 F06RobotAnimationSet 资产中的帧引用，或调用 SetAnimationSet。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class F06RobotFrameAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private F06RobotAnimationSet animationSet;
        [SerializeField] private F06RobotAnimState initialState = F06RobotAnimState.Damaged;
        [Tooltip("默认朝右；向左移动时由 mover 调用 SetFacing(false) 使用 flipX。")]
        [SerializeField] private bool faceRight = true;

        private readonly Dictionary<F06RobotAnimState, Sprite[]> frameOverrides = new Dictionary<F06RobotAnimState, Sprite[]>();
        private readonly Dictionary<F06RobotAnimState, float> fpsOverrides = new Dictionary<F06RobotAnimState, float>();
        private Coroutine loopRoutine;
        private Coroutine onceRoutine;
        private F06RobotAnimState currentState;
        private bool hasState;
        private bool resumeLoop;

        public F06RobotAnimationSet AnimationSet => animationSet;
        public F06RobotAnimState CurrentState => currentState;
        public bool IsPlayingOnce => onceRoutine != null;
        public Sprite CurrentFrame => spriteRenderer != null ? spriteRenderer.sprite : null;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            ApplyFacing();
        }

        private void OnEnable()
        {
            if (!hasState) PlayLoop(initialState);
            else if (resumeLoop) PlayLoop(currentState);
        }

        /// <summary>整体替换动画资源集（后续更新模型的主要入口）。</summary>
        public void SetAnimationSet(F06RobotAnimationSet set, bool replayCurrent = true)
        {
            animationSet = set;
            if (replayCurrent && isActiveAndEnabled) PlayLoop(currentState);
        }

        /// <summary>运行时替换某状态的帧；传 null 或空数组恢复资源集。</summary>
        public void SetFrames(F06RobotAnimState state, Sprite[] frames, float fps = 0f)
        {
            if (frames == null || frames.Length == 0) frameOverrides.Remove(state);
            else frameOverrides[state] = frames;
            if (fps > 0f) fpsOverrides[state] = fps;
            if (state == currentState && isActiveAndEnabled) PlayLoop(state);
        }

        /// <summary>调整某状态的帧率；传 0 恢复资源集默认值。</summary>
        public void SetFps(F06RobotAnimState state, float fps)
        {
            if (fps > 0f) fpsOverrides[state] = fps;
            else fpsOverrides.Remove(state);
            if (state == currentState && isActiveAndEnabled) PlayLoop(state);
        }

        /// <summary>循环播放某状态。</summary>
        public void PlayLoop(F06RobotAnimState state)
        {
            currentState = state;
            hasState = true;
            resumeLoop = true;
            StopOnce();
            StopLoop();
            if (!isActiveAndEnabled) return;
            var frames = ResolveFrames(state);
            if (spriteRenderer == null || frames == null || frames.Length == 0)
            {
                Debug.LogWarning("[F06RobotFrameAnimator] No frames for state " + state + " on '" + name + "'.", this);
                return;
            }
            loopRoutine = StartCoroutine(LoopRoutine(frames, ResolveFps(state)));
        }

        /// <summary>单次播放维修动画，结束后回调（只回调一次）。</summary>
        public void PlayRepairOnce(Action onCompleted)
        {
            StopLoop();
            StopOnce();
            hasState = true;
            resumeLoop = false;
            currentState = F06RobotAnimState.Repair;
            if (!isActiveAndEnabled) return;
            var frames = ResolveFrames(F06RobotAnimState.Repair);
            if (spriteRenderer == null || frames == null || frames.Length == 0)
            {
                Debug.LogWarning("[F06RobotFrameAnimator] No repair frames on '" + name + "'.", this);
                onCompleted?.Invoke();
                return;
            }
            onceRoutine = StartCoroutine(OnceRoutine(frames, ResolveFps(F06RobotAnimState.Repair), onCompleted));
        }

        /// <summary>停止循环与单次播放，保留当前帧。</summary>
        public void StopAll()
        {
            resumeLoop = false;
            StopLoop();
            StopOnce();
        }

        /// <summary>设置朝向：true 朝右（原始素材），false 朝左（flipX）。</summary>
        public void SetFacing(bool right)
        {
            faceRight = right;
            ApplyFacing();
        }

        private void ApplyFacing()
        {
            if (spriteRenderer != null) spriteRenderer.flipX = !faceRight;
        }

        private Sprite[] ResolveFrames(F06RobotAnimState state)
        {
            if (frameOverrides.TryGetValue(state, out var frames) && frames != null && frames.Length > 0) return frames;
            return animationSet != null ? animationSet.GetFrames(state) : null;
        }

        private float ResolveFps(F06RobotAnimState state)
        {
            if (fpsOverrides.TryGetValue(state, out var fps) && fps > 0f) return fps;
            return animationSet != null ? animationSet.GetFps(state) : 8f;
        }

        private IEnumerator LoopRoutine(Sprite[] frames, float fps)
        {
            int index = 0;
            float interval = 1f / Mathf.Max(0.1f, fps);
            while (true)
            {
                spriteRenderer.sprite = frames[index % frames.Length];
                index++;
                yield return new WaitForSeconds(interval);
            }
        }

        private IEnumerator OnceRoutine(Sprite[] frames, float fps, Action onCompleted)
        {
            float interval = 1f / Mathf.Max(0.1f, fps);
            for (int i = 0; i < frames.Length; i++)
            {
                spriteRenderer.sprite = frames[i];
                yield return new WaitForSeconds(interval);
            }
            onceRoutine = null;
            onCompleted?.Invoke();
        }

        private void StopLoop()
        {
            if (loopRoutine == null) return;
            StopCoroutine(loopRoutine);
            loopRoutine = null;
        }

        private void StopOnce()
        {
            if (onceRoutine == null) return;
            StopCoroutine(onceRoutine);
            onceRoutine = null;
        }

        private void OnDisable()
        {
            StopLoop();
            StopOnce();
        }
    }
}
