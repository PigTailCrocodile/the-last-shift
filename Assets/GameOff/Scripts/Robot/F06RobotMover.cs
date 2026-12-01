using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Shift.F06
{
    /// <summary>按 Inspector 指定的路径点行走；超时或路径缺失时返回失败。</summary>
    public sealed class F06RobotMover : MonoBehaviour
    {
        [SerializeField] private F06RobotFrameAnimator animator;
        [SerializeField, Min(0.1f)] private float speed = 1.5f;
        [SerializeField, Min(0.01f)] private float arriveThreshold = 0.05f;

        public IEnumerator MoveAlong(IList<Transform> points, Action<bool> onDone)
        {
            if (points == null || points.Count == 0)
            {
                onDone?.Invoke(false);
                yield break;
            }

            bool ok = true;
            for (int i = 0; i < points.Count; i++)
            {
                var point = points[i];
                if (point == null)
                {
                    ok = false;
                    break;
                }

                float timeout = Mathf.Max(2f, Vector2.Distance(transform.position, point.position) / speed * 2f + 2f);
                float elapsed = 0f;
                while (Vector2.Distance(transform.position, point.position) > arriveThreshold)
                {
                    elapsed += Time.deltaTime;
                    if (elapsed > timeout)
                    {
                        ok = false;
                        break;
                    }

                    Vector2 delta = point.position - transform.position;
                    Vector2 direction = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.zero;
                    if (animator != null)
                    {
                        if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
                        {
                            animator.SetFacing(direction.x >= 0f);
                            if (animator.CurrentState != F06RobotAnimState.WalkRight) animator.PlayLoop(F06RobotAnimState.WalkRight);
                        }
                        else if (animator.CurrentState != F06RobotAnimState.WalkDown)
                        {
                            animator.PlayLoop(F06RobotAnimState.WalkDown);
                        }
                    }

                    transform.position = Vector2.MoveTowards(transform.position, point.position, speed * Time.deltaTime);
                    yield return null;
                }

                if (!ok) break;
            }

            if (ok && animator != null && animator.CurrentState != F06RobotAnimState.Ready)
                animator.PlayLoop(F06RobotAnimState.Ready);
            onDone?.Invoke(ok);
        }
    }
}
