using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace GameOff
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class BreakableObstacle2D : MonoBehaviour
    {
        [SerializeField, Min(1)] private int hitsToBreak = 1;
        [SerializeField] private SpriteRenderer obstacleVisual;
        [SerializeField] private SpriteRenderer contactShadow;
        [SerializeField] private ParticleSystem fragments;
        [SerializeField] private UnityEvent onBroken = new UnityEvent();

        private BoxCollider2D footprint;
        private Coroutine hitReaction;
        private Vector3 visualRest;

        public bool IsBroken { get; private set; }
        public int HitsRemaining { get; private set; }

        private void Awake()
        {
            footprint = GetComponent<BoxCollider2D>();
            HitsRemaining = Mathf.Max(1, hitsToBreak);
            if (obstacleVisual != null) visualRest = obstacleVisual.transform.localPosition;
        }

        internal void TakePunch(Vector2 direction)
        {
            if (IsBroken) return;
            HitsRemaining--;
            if (hitReaction != null)
            {
                StopCoroutine(hitReaction);
                hitReaction = null;
            }
            if (obstacleVisual != null && obstacleVisual.transform != transform)
                obstacleVisual.transform.localPosition = visualRest;

            EmitFragments(direction, HitsRemaining == 0 ? 14 : 5);
            if (HitsRemaining > 0)
            {
                if (obstacleVisual != null && obstacleVisual.transform != transform)
                    hitReaction = StartCoroutine(ShakeVisual(direction));
                return;
            }

            IsBroken = true;
            footprint.enabled = false;
            if (obstacleVisual != null) obstacleVisual.enabled = false;
            if (contactShadow != null) contactShadow.enabled = false;
            ExplorationAudio.Play(ExplorationSound.ObstacleBreak);
            onBroken.Invoke();
        }

        private void EmitFragments(Vector2 direction, int count)
        {
            if (fragments == null) return;
            if (!fragments.isPlaying) fragments.Play();
            var fragmentRenderer = fragments.GetComponent<ParticleSystemRenderer>();
            if (fragmentRenderer != null && obstacleVisual != null)
            {
                fragmentRenderer.sortingLayerID = obstacleVisual.sortingLayerID;
                fragmentRenderer.sortingOrder = obstacleVisual.sortingOrder + 1;
            }
            for (int i = 0; i < count; i++)
            {
                var velocity = direction * Random.Range(0.5f, 2.1f) + Vector2.up * Random.Range(0.15f, 1.25f);
                fragments.Emit(new ParticleSystem.EmitParams
                {
                    velocity = new Vector3(velocity.x, velocity.y, 0f),
                    startSize = Random.Range(0.035f, 0.105f),
                    startLifetime = Random.Range(0.16f, 0.40f)
                }, 1);
            }
        }

        private IEnumerator ShakeVisual(Vector2 direction)
        {
            obstacleVisual.transform.localPosition = visualRest + (Vector3)direction * 0.09f;
            yield return new WaitForSeconds(0.06f);
            obstacleVisual.transform.localPosition = visualRest - (Vector3)direction * 0.04f;
            yield return new WaitForSeconds(0.04f);
            obstacleVisual.transform.localPosition = visualRest;
            hitReaction = null;
        }

        private void OnDisable()
        {
            if (hitReaction == null) return;
            StopCoroutine(hitReaction);
            hitReaction = null;
            obstacleVisual.transform.localPosition = visualRest;
        }
    }
}
