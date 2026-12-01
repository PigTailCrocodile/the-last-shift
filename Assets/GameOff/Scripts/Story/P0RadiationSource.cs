using System.Collections.Generic;
using GameOff;
using UnityEngine;

namespace Shift.Investigation
{
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class P0RadiationSource : MonoBehaviour
    {
        [SerializeField, Min(0)] private float rate = 9f;
        [SerializeField, Range(0, 100)] private float localLimit = 38f;
        [SerializeField, Min(0)] private float excessRate;

        private readonly List<Collider2D> overlaps = new(8);
        private CircleCollider2D range;
        private ContactFilter2D filter;

        private void Awake()
        {
            range = GetComponent<CircleCollider2D>();
            filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
        }

        private void FixedUpdate()
        {
            // The player's Rigidbody2D can sleep while standing at the source.
            range.OverlapCollider(filter, overlaps);
            foreach (var hit in overlaps)
            {
                var player = hit.GetComponentInParent<PlayerShiftState>();
                if (player == null) continue;
                if (!player.CanAccumulateRadiation) break;
                if (player.Radiation < localLimit)
                    player.SetRadiation(Mathf.MoveTowards(player.Radiation, localLimit, rate * Time.fixedDeltaTime));
                else if (excessRate > 0)
                    player.SetRadiation(player.Radiation + excessRate * Time.fixedDeltaTime);
                break;
            }
        }
    }
}
