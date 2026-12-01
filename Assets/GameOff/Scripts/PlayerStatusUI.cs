using UnityEngine;
using UnityEngine.UI;

namespace GameOff
{
    public sealed class PlayerStatusUI : MonoBehaviour
    {
        [SerializeField] private PlayerShiftState state;
        [SerializeField] private Image radiationFill;
        [SerializeField] private Text radiationText, gearText;
        public void Configure(PlayerShiftState source, Image radiation, Text radiationLabel, Text gearLabel)
        {
            Unsubscribe();state=source;radiationFill=radiation;
            radiationText=radiationLabel;gearText=gearLabel;
            if(isActiveAndEnabled)Subscribe();
        }
        private void OnEnable(){Subscribe();}
        private void OnDisable(){Unsubscribe();}
        private void Subscribe(){if(state==null)return;state.Changed-=Refresh;state.Changed+=Refresh;Refresh();}
        private void Unsubscribe(){if(state!=null)state.Changed-=Refresh;}
        private void Refresh()
        {
            radiationFill.fillAmount = state.Radiation / PlayerShiftState.MaximumRadiation;
            // Reserve the full number for the actual collapse threshold.
            radiationText.text = $"RAD  {Mathf.FloorToInt(state.Radiation)} / {PlayerShiftState.MaximumRadiation:0}";
            gearText.text = "GEAR " + PlayerShiftState.Label(state.CurrentGear);
        }
    }
}
