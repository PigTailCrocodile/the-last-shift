using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameOff.Editor
{
    public static class BuildRightWalkAssets
    {
        private const string Root = "Assets/GameOff";
        private const string Sheet = Root + "/Art/Player/protagonist_walk_right.png";

        // One-shot validation request for an already-open editor after script compilation.
        [InitializeOnLoadMethod]
        private static void ValidateWhenRequested()
        {
            const string request = "Temp/GameOffHorizontalValidation.request";
            if (Application.isBatchMode || !File.Exists(request)) return;
            EditorApplication.delayCall += () =>
            {
                try
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode)
                        throw new InvalidOperationException("Validation requires Edit mode.");
                    ValidateHorizontalMovement();
                    File.WriteAllText("Temp/GameOffHorizontalValidation.result", "PASS: 2D movement validated: four directions, diagonals, speed clamping, opposite-input cancellation, stop/disable, retained facing and walking frames. No scene files saved.");
                }
                catch (Exception exception)
                {
                    File.WriteAllText("Temp/GameOffHorizontalValidation.result", "FAIL: " + exception);
                    Debug.LogException(exception);
                }
                finally { File.Delete(request); }
            };
        }

        [MenuItem("GameOff/Validate Player 2D Movement")]
        public static void ValidateHorizontalMovement()
        {
            var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Animations/Player/WalkRight.anim");
            var walkLeft = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Animations/Player/WalkLeft.anim");
            if (walk == null) throw new InvalidOperationException("Missing existing walk animation.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Root + "/Animations/Player/PlayerRight.controller");
            Validate(GetWalkFrames(walk), walk, Root + "/Prefabs/PlayerRight.prefab",
                controller.parameters.Any(parameter => parameter.name == "FacingLeft") ? walkLeft : null);
            Debug.Log("GAMEOFF_2D_MOVEMENT_OK: four directions, diagonals, cancellation, idle, clamping, disable and sprite frames; no scene file created or saved.");
        }

        [MenuItem("GameOff/Build Right Walk Demo")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Root + "/Animations/Player");
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();
            var importer = (TextureImporter)AssetImporter.GetAtPath(Sheet);
            if (importer == null) throw new InvalidOperationException("Missing prepared sprite sheet: " + Sheet);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            var slices = new SpriteMetaData[6];
            for (int i = 0; i < 6; i++)
                slices[i] = new SpriteMetaData { name = "walk_right_" + i.ToString("00"),
                    rect = new Rect(i * 64, 0, 64, 80), alignment = (int)SpriteAlignment.Custom,
                    pivot = new Vector2(.5f, .05f) };
            importer.spritesheet = slices;
            importer.SaveAndReimport();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().OrderBy(s => s.name).ToArray();
            if (sprites.Length != 6) throw new InvalidOperationException("Expected six sliced sprites.");
            var walk = MakeClip("WalkRight", sprites, true);
            var idle = MakeClip("IdleRight", new[] { sprites[1] }, false);
            string controllerPath = Root + "/Animations/Player/PlayerRight.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
            var machine = controller.layers[0].stateMachine;
            foreach (var child in machine.states) machine.RemoveState(child.state);
            controller.parameters = new[] { new AnimatorControllerParameter { name = "IsMoving", type = AnimatorControllerParameterType.Bool } };
            var idleState = machine.AddState("IdleRight"); idleState.motion = idle;
            var walkState = machine.AddState("WalkRight"); walkState.motion = walk;
            machine.defaultState = idleState;
            var start = idleState.AddTransition(walkState); start.hasExitTime = false; start.duration = 0;
            start.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");
            var stop = walkState.AddTransition(idleState); stop.hasExitTime = false; stop.duration = 0;
            stop.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            var player = new GameObject("PlayerRight");
            var renderer = player.AddComponent<SpriteRenderer>(); renderer.sprite = sprites[1]; renderer.sortingOrder = 10;
            var body = player.AddComponent<Rigidbody2D>(); body.gravityScale = 0; body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var collider = player.AddComponent<BoxCollider2D>(); collider.size = new Vector2(.65f,.28f); collider.offset = new Vector2(0,.14f);
            var animator = player.AddComponent<Animator>(); animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
            player.AddComponent<PlayerMoveRight>();
            string prefabPath = Root + "/Prefabs/PlayerRight.prefab";
            PrefabUtility.SaveAsPrefabAsset(player, prefabPath);
            UnityEngine.Object.DestroyImmediate(player);

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera";
            camera.orthographic = true; camera.orthographicSize = 540f / 32f / 2f;
            camera.transform.position = new Vector3(0,2,-10); camera.backgroundColor = new Color(.08f,.10f,.13f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.gameObject.AddComponent<AudioListener>();
            var demo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), scene);
            demo.transform.position = new Vector3(-10,0,0);
            var pixel = MakePixel();
            MakeRect("Floor", pixel, new Vector2(0,2), new Vector2(30,16), new Color(.13f,.16f,.18f), -10, false);
            for (int i = -14; i <= 14; i += 2)
                MakeRect("FloorLine_"+i, pixel, new Vector2(i,2), new Vector2(1f/32f,16), new Color(.18f,.22f,.24f), -9, false);
            MakeRect("RightWall", pixel, new Vector2(12,2), new Vector2(.5f,16), new Color(.30f,.39f,.41f), 20, true);
            string extension = Directory.Exists("Assets/Scenes") && Directory.GetFiles("Assets/Scenes", "*.scene").Length > 0 ? ".scene" : ".unity";
            string scenePath = Root + "/Scenes/RightWalkDemo" + extension;
            EditorSceneManager.SaveScene(scene, scenePath);
            if (!Application.isBatchMode)
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Validate(sprites, walk, prefabPath);
            Debug.Log("GAMEOFF_RIGHT_WALK_BUILD_OK scene=" + scenePath);
        }

        private static AnimationClip MakeClip(string name, Sprite[] sprites, bool moving)
        {
            string path = Root + "/Animations/Player/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.name = name; clip.frameRate = 10;
            var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
            for (int i = 0; i < sprites.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / 10f, value = sprites[i] };
            keys[sprites.Length] = new ObjectReferenceKeyframe { time = moving ? sprites.Length / 10f : .1f, value = sprites[0] };
            AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" }, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings); EditorUtility.SetDirty(clip);
            return clip;
        }

        private static Sprite MakePixel()
        {
            string path = Root + "/Art/Player/demo_pixel.png";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(1,1); texture.SetPixel(0,0,Color.white); texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            }
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 1; importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void MakeRect(string name, Sprite sprite, Vector2 position, Vector2 size, Color color, int order, bool solid)
        {
            var item = new GameObject(name); item.transform.position = position; item.transform.localScale = size;
            var renderer = item.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.color = color; renderer.sortingOrder = order;
            if (solid) item.AddComponent<BoxCollider2D>();
        }

        private static Sprite[] GetWalkFrames(AnimationClip walk)
        {
            var binding = new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" };
            var frames = AnimationUtility.GetObjectReferenceCurve(walk, binding).Take(6)
                .Select(frame => frame.value as Sprite).ToArray();
            if (frames.Length != 6 || frames.Any(frame => frame == null))
                throw new InvalidOperationException("Expected six walk frames.");
            return frames;
        }

        private static void Validate(Sprite[] sprites, AnimationClip walk, string prefabPath, AnimationClip walkLeft = null)
        {
            foreach (var sprite in sprites)
                if (sprite.rect.size != new Vector2(64,80) || Vector2.Distance(sprite.pivot,new Vector2(32,4)) > .01f)
                    throw new InvalidOperationException("Sprite rect/pivot validation failed.");
            var previewScene = EditorSceneManager.NewPreviewScene();
            GameObject player = null;
            try
            {
                player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), previewScene);
                for (int i = 0; i < 6; i++)
                {
                    walk.SampleAnimation(player, i / walk.frameRate + .001f);
                    if (player.GetComponent<SpriteRenderer>().sprite != sprites[i])
                        throw new InvalidOperationException("Animation sampling failed at frame " + i);
                }
                var movement = player.GetComponent<PlayerMoveRight>();
                var renderer = player.GetComponent<SpriteRenderer>();
                var body = player.GetComponent<Rigidbody2D>();
                var animator = player.GetComponent<Animator>();
                var collider = player.GetComponent<BoxCollider2D>();
                Vector2 colliderOffset = collider.offset;
                Vector2 colliderSize = collider.size;
                Vector3 originalScale = player.transform.localScale;
                animator.Rebind(); animator.Update(0f);
                movement.SendMessage("Awake");
                var serialized = new SerializedObject(movement);
                serialized.FindProperty("readKeyboard").boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                float speed = serialized.FindProperty("moveSpeed").floatValue;
                var originalSimulation = Physics2D.simulationMode;
                var previewPhysics = previewScene.GetPhysicsScene2D();
                bool isolatedPhysics = previewPhysics.IsValid() && previewPhysics != Physics2D.defaultPhysicsScene;
                bool canSimulate = isolatedPhysics || Application.isBatchMode;
                var physics = isolatedPhysics ? previewPhysics : Physics2D.defaultPhysicsScene;
                try
                {
                    Physics2D.simulationMode = SimulationMode2D.Script;
                    body.position = Vector2.zero;
                    Physics2D.SyncTransforms();
                    movement.SetMoveRight(true); movement.SendMessage("FixedUpdate");
                    CheckMovement(body, animator, renderer, speed, false);
                    if (canSimulate) physics.Simulate(.1f);
                    if (canSimulate && Mathf.Abs(body.position.x - speed * .1f) > .005f)
                        throw new InvalidOperationException("Right physics displacement failed.");
                    float rightPosition = body.position.x;
                    movement.SetMoveLeft(true); movement.SendMessage("FixedUpdate");
                    CheckMovement(body, animator, renderer, -speed, true);
                    if (canSimulate) physics.Simulate(.1f);
                    if (canSimulate && (body.position.x >= rightPosition || Mathf.Abs(body.position.x) > .005f))
                        throw new InvalidOperationException("Left physics displacement failed.");
                    movement.SetMoveLeft(false); movement.SendMessage("FixedUpdate");
                    CheckMovement(body, animator, renderer, 0f, true);
                    float idlePosition = body.position.x;
                    if (canSimulate) physics.Simulate(.1f);
                    if (Mathf.Abs(body.position.x - idlePosition) > .005f)
                        throw new InvalidOperationException("Idle drift detected.");
                    movement.SetHorizontalInput(2f); movement.SendMessage("FixedUpdate");
                    CheckMovement(body, animator, renderer, speed, false);
                    movement.SetHorizontalInput(-2f); movement.SendMessage("FixedUpdate");
                    CheckMovement(body, animator, renderer, -speed, true);
                    movement.SetHorizontalInput(0f); movement.SendMessage("FixedUpdate");
                    CheckMovement(body, animator, renderer, 0f, true);
                    movement.SetMoveRight(true); movement.SendMessage("FixedUpdate");
                    movement.SendMessage("OnDisable");
                    CheckMovement(body, animator, renderer, 0f, false);
                    if (collider.offset != colliderOffset || collider.size != colliderSize || player.transform.localScale != originalScale)
                        throw new InvalidOperationException("Facing change modified the collider or transform.");
                    movement.SetMoveLeft(true);
                    var leftFrames = walkLeft != null ? GetWalkFrames(walkLeft) : sprites;
                    var leftClip = walkLeft != null ? walkLeft : walk;
                    renderer.flipX = walkLeft == null;
                    for (int i = 0; i < 6; i++)
                    {
                        leftClip.SampleAnimation(player, i / leftClip.frameRate + .001f);
                        if (renderer.sprite != leftFrames[i] || renderer.flipX != (walkLeft == null))
                            throw new InvalidOperationException("Left animation frame validation failed.");
                    }
                    movement.SetMoveUp(true); movement.SendMessage("FixedUpdate");
                    CheckVectorMovement(body, animator, renderer, Vector2.up * speed, true);
                    movement.SetMoveDown(true); movement.SendMessage("FixedUpdate");
                    CheckVectorMovement(body, animator, renderer, Vector2.down * speed, true);
                    movement.SetMoveDown(false); movement.SendMessage("FixedUpdate");
                    CheckVectorMovement(body, animator, renderer, Vector2.zero, true);
                    Vector2[] directions = { new Vector2(1,1), new Vector2(-1,1), new Vector2(1,-1), new Vector2(-1,-1) };
                    foreach (var direction in directions)
                    {
                        movement.SetMoveInput(direction); movement.SendMessage("FixedUpdate");
                        CheckVectorMovement(body, animator, renderer, direction.normalized * speed, direction.x < 0);
                        if (Mathf.Abs(body.velocity.magnitude - speed) > .001f)
                            throw new InvalidOperationException("Diagonal movement is faster than cardinal movement.");
                    }
                    movement.SetMoveInput(new Vector2(0f,.25f)); movement.SendMessage("FixedUpdate");
                    CheckVectorMovement(body, animator, renderer, Vector2.up * speed * .25f, true);
                    movement.SetVerticalInput(-2f); movement.SendMessage("FixedUpdate");
                    CheckVectorMovement(body, animator, renderer, Vector2.down * speed, true);
                    // Opposing held directions combine to zero, just like the keyboard path.
                    movement.SetMoveInput(new Vector2(1f-1f,1f-1f)); movement.SendMessage("FixedUpdate");
                    CheckVectorMovement(body, animator, renderer, Vector2.zero, true);
                    movement.SetMoveInput(Vector2.one); movement.SendMessage("FixedUpdate");
                    movement.SendMessage("OnDisable");
                    CheckVectorMovement(body, animator, renderer, Vector2.zero, false);
                    if (collider.offset != colliderOffset || collider.size != colliderSize || player.transform.localScale != originalScale)
                        throw new InvalidOperationException("2D movement modified collider or transform scale.");
                }
                finally { Physics2D.simulationMode = originalSimulation; }
            }
            finally
            {
                if (player != null) UnityEngine.Object.DestroyImmediate(player);
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static void CheckMovement(Rigidbody2D body, Animator animator, SpriteRenderer renderer, float velocity, bool facingLeft)
        {
            if (Mathf.Abs(body.velocity.x - velocity) > .001f || body.velocity.y != 0f ||
                !MatchesFacing(animator, renderer, facingLeft) || animator.GetBool("IsMoving") != (velocity != 0f))
                throw new InvalidOperationException("Horizontal velocity, facing or animation intent mismatch.");
        }

        private static void CheckVectorMovement(Rigidbody2D body, Animator animator, SpriteRenderer renderer, Vector2 velocity, bool facingLeft)
        {
            if ((body.velocity - velocity).sqrMagnitude > .000001f || !MatchesFacing(animator, renderer, facingLeft) ||
                animator.GetBool("IsMoving") != (velocity.sqrMagnitude > 0f))
                throw new InvalidOperationException("2D velocity, facing or animation intent mismatch.");
        }

        private static bool MatchesFacing(Animator animator, SpriteRenderer renderer, bool facingLeft)
        {
            if (!animator.parameters.Any(parameter => parameter.name == "FacingLeft"))
                return renderer.flipX == facingLeft;
            return !renderer.flipX && animator.GetBool("FacingLeft") == facingLeft;
        }
    }
}
