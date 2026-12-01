using UnityEngine;
using GameOff.Cutscenes;

namespace GameOff.Menus
{
    public sealed class ShiftMenuRegistry : ScriptableObject
    {
        public ShiftMenuScreen title;
        public ShiftMenuScreen pause;
        public CutscenePlayer cutscene;
    }
}
