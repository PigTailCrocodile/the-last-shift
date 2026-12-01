using TMPro;
using UnityEngine;

namespace GameOff
{
    [DisallowMultipleComponent]
    internal sealed class ShiftLocalizedText : MonoBehaviour
    {
        [SerializeField] private string original;
        private TMP_Text label;

        internal string Original => original;

        private void OnEnable()
        {
            ShiftLanguage.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => ShiftLanguage.Changed -= Refresh;

        internal void Set(string value)
        {
            original = value;
            Refresh();
        }

        private void Refresh()
        {
            if (original == null) return;
            if (label == null) label = GetComponent<TMP_Text>();
            if (label == null) return;
            string value = ShiftLanguage.Read(original);
            if (label.text != value) label.text = value;
        }
    }
}
