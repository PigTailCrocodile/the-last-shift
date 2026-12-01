using UnityEngine;

namespace GameOff
{
    [RequireComponent(typeof(PlayerShiftState))]
    public sealed class ShiftDebugInput:MonoBehaviour
    {
        [SerializeField] private bool enableTestKeys=true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private PlayerShiftState state;
        private void Awake() => state = GetComponent<PlayerShiftState>();

        private void Update()
        {
            if(!enableTestKeys || state.SelectionLocked || state.IsRadiationFull)return;
            if(Input.GetKeyDown(KeyCode.U))state.SetRadiation(state.Radiation+10);
            if(Input.GetKeyDown(KeyCode.I))state.SetRadiation(state.Radiation-10);
            if(Input.GetKeyDown(KeyCode.L))state.ResetState();
        }
#endif
    }
}
