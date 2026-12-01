using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift.Perception.Editor
{
    public static class BuildPerceptionAnimations
    {
        private const string Art = "Assets/SHIFT/Perception/Art/Frames/";
        private const string Output = "Assets/SHIFT/Perception/Resources/ThirdGear/";
        private const int FramesPerSecond = 8;

        [MenuItem("SHIFT/Perception/Build Sprite Clips")]
        public static void Build()
        {
            var enter = Clip("Enter", 6, false);
            var drift = Clip("Drift", 8, true);
            var recall = Clip("Recall", 6, false);
            string path = Output + "Spirit.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            var enterState = SetState("Enter", enter);
            var driftState = SetState("Drift", drift);
            SetState("Recall", recall);
            machine.defaultState = enterState;
            if (!enterState.transitions.Any(transition => transition.destinationState == driftState))
            {
                var transition = enterState.AddTransition(driftState);
                transition.hasExitTime = true;
                transition.exitTime = 1f;
                transition.duration = 0f;
            }
            EditorUtility.SetDirty(controller);

            var preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = EditorUtility.CreateGameObjectWithHideFlags("SpiritRoot", HideFlags.HideAndDontSave,
                    typeof(SpriteRenderer), typeof(Animator), typeof(Rigidbody2D));
                SceneManager.MoveGameObjectToScene(root, preview);
                root.hideFlags = HideFlags.None;
                root.GetComponent<SpriteRenderer>().sprite = LoadFrame("Enter", 0);
                var animator = root.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var body = root.GetComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                body.gravityScale = 0;
                body.freezeRotation = true;
                PrefabUtility.SaveAsPrefabAsset(root, Output + "SpiritRoot.prefab");
            }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
            AssetDatabase.SaveAssetIfDirty(controller);

            AnimatorState SetState(string name, Motion motion)
            {
                var state = machine.states.FirstOrDefault(item => item.state.name == name).state ?? machine.AddState(name);
                state.motion = motion;
                EditorUtility.SetDirty(state);
                return state;
            }
        }

        private static AnimationClip Clip(string name, int count, bool loop)
        {
            string path = Output + "ghost_" + name.ToLowerInvariant() + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.frameRate = FramesPerSecond;
            var keys = new ObjectReferenceKeyframe[count];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / (float)FramesPerSecond, value = LoadFrame(name, i) };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.SaveAssetIfDirty(clip);
            return clip;
        }

        private static Sprite LoadFrame(string group, int frame)
        {
            string path = $"{Art}{group}/ghost_{group.ToLowerInvariant()}_{frame:00}.png";
            return AssetDatabase.LoadAssetAtPath<Sprite>(path) ??
                throw new System.IO.FileNotFoundException("Missing imported perception frame", path);
        }
    }
}
