using UnityEngine;

namespace Shift.F06
{
    [CreateAssetMenu(fileName = "WireFault", menuName = "SHIFT/F06/断线故障素材")]
    public class F06FaultVisual : ScriptableObject
    {
        public FaultKind fault;
        public Sprite broken;
        public Sprite repaired;
    }
}
