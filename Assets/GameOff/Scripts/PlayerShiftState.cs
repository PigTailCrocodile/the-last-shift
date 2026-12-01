using System;
using UnityEngine;

namespace GameOff
{
    public enum ShiftGear { N, One, Two, Three, R }

    [DisallowMultipleComponent]
    public sealed class PlayerShiftState : MonoBehaviour
    {
        public const float MaximumRadiation = 100f;
        [SerializeField, Range(0, MaximumRadiation)] private float radiation;
        [SerializeField] private ShiftGear currentGear = ShiftGear.One;
        private ThirdGearProjection projection;
        private PlayerMoveRight movement;
        private PerceptionBalance balance;
        private bool discoveryResonance;
        internal bool IsProjected => projection != null && projection.IsProjected;
        internal Vector2 InteractionPosition => IsProjected ? projection.Position : (Vector2)transform.position;
        internal bool CanAccumulateRadiation => !SelectionLocked && !IsRadiationFull && !Cutscenes.CutscenePlayer.IsPlaying &&
            (movement == null || !movement.IsRecoveringFromRadiation) &&
            (projection == null || !projection.FieldInterfaceOpen);
        internal bool CanUseFieldRecall => TryHandleRewindInWorkspace == null &&
            (projection == null || !projection.FieldBlocked) && !SelectionLocked;
        internal float BodySpeedMultiplier => currentGear == ShiftGear.One ? balance.gear1.bodySpeedMultiplier :
            currentGear == ShiftGear.Two ? balance.gear2.bodySpeedMultiplier : 1f;
        public bool SelectionLocked { get; private set; }
        public float Radiation => radiation;
        public ShiftGear CurrentGear => currentGear;
        public bool IsRadiationFull => radiation >= MaximumRadiation;
        public event Action Changed;
        public event Action<ShiftGear> GearChanged;
        public event Action RewindRequested;
        // A modal interface may consume R before the in-world listeners receive it.
        internal Func<bool> TryHandleRewindInWorkspace { get; set; }
        internal Func<bool> TryHandleFieldRewind { get; set; }

        private void Awake()
        {
            balance = PerceptionBalance.Load();
            if (TryGetComponent(out movement))
            {
                projection = gameObject.AddComponent<ThirdGearProjection>();
                projection.Initialize(this, movement, balance);
            }
        }

        private void FixedUpdate()
        {
            if (!CanAccumulateRadiation) return;
            float rate = currentGear switch
            {
                ShiftGear.One => balance.gear1.extraRadiationPerSecond,
                ShiftGear.Two => balance.gear2.extraRadiationPerSecond,
                ShiftGear.Three => balance.gear3.extraRadiationPerSecond,
                _ => 0f
            };
            if (rate > 0f) SetRadiation(radiation + rate * Time.fixedDeltaTime);
        }

        public void SetRadiation(float value)
        {
            if(float.IsNaN(value)||float.IsInfinity(value))return;
            float previous = radiation;
            radiation=Mathf.Clamp(value,0,MaximumRadiation);
            projection?.OnRadiationChanged(previous, radiation);
            Changed?.Invoke();
        }
        public bool CanSelect(ShiftGear gear)
        {
            if(!Enum.IsDefined(typeof(ShiftGear),gear))return false;
            if(SelectionLocked)return gear==currentGear;
            if (IsProjected)
                return (gear == ShiftGear.R && !projection.FieldBlocked) ||
                    (gear == ShiftGear.Three && gear == currentGear);
            return gear != ShiftGear.Three || discoveryResonance || (projection != null && projection.CanEnter);
        }
        public bool TrySelect(ShiftGear gear) => TrySelect(gear, true);
        internal bool TrySelectSilently(ShiftGear gear) => TrySelect(gear, false);
        private bool TrySelect(ShiftGear gear, bool audible)
        {
            if(!CanSelect(gear))
            {
                if (IsProjected && !SelectionLocked) projection.ShowReturnRequired();
                return false;
            }
            bool fieldRecall = gear == ShiftGear.R && TryHandleRewindInWorkspace == null;
            bool handledInField = fieldRecall && !IsProjected && currentGear != gear &&
                TryHandleFieldRewind?.Invoke() == true;
            if (fieldRecall && !handledInField && !IsProjected && RewindRequested == null)
            {
                if (currentGear == ShiftGear.N) return true;
                SetGear(ShiftGear.N);
                if (audible) ExplorationAudio.Play(ExplorationSound.Gear);
                return true;
            }
            bool changed = gear != currentGear;
            bool enteringR = changed && gear == ShiftGear.R && !IsProjected;
            SetGear(gear);
            if (enteringR && !handledInField && TryHandleRewindInWorkspace?.Invoke() != true) RewindRequested?.Invoke();
            if (audible && changed && currentGear == gear) ExplorationAudio.Play(ExplorationSound.Gear);
            return true;
        }
        private void SetGear(ShiftGear value)
        {
            if (currentGear == value) return;
            currentGear = value;
            projection?.ApplyGear(value);
            GearChanged?.Invoke(value);
            Changed?.Invoke();
        }
        internal void FinishProjection() => SetGear(ShiftGear.N);
        internal void SetDiscoveryResonance(bool available)
        {
            discoveryResonance = available;
            if (!available && currentGear == ShiftGear.Three && !IsProjected) FinishProjection();
        }
        internal void SetSelectionLocked(bool locked) => SelectionLocked = locked;
        internal void RecoverFromRadiation()
        {
            SetRadiation(0);
            SetGear(ShiftGear.N);
        }
        public void ResetState()
        {SelectionLocked=false;radiation=0;SetGear(ShiftGear.One);Changed?.Invoke();}
        public static string Label(ShiftGear gear)
        {return gear==ShiftGear.One?"1":gear==ShiftGear.Two?"2":gear==ShiftGear.Three?"3":gear.ToString();}
    }
}
