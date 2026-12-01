# Player 2D movement

## Run

Open `Assets/GameOff/Scenes/RightWalkDemo.scene` in this Tuanjie project and press Play.
Hold **D / Right Arrow** to walk right or **A / Left Arrow** to walk left.
Hold **W / Up Arrow** to move up or **S / Down Arrow** to move down.
Combine horizontal and vertical keys for diagonal movement; diagonal speed is clamped
to the same maximum as movement on one axis. Analog vectors below unit length retain their strength.
Opposing directions cancel each other. Release to stop, keeping the last facing direction.
Left movement reuses the same six-frame walk/idle clips with SpriteRenderer.flipX;
the collider, feet pivot and transform scale do not flip.
Vertical movement currently reuses the existing side-view walking clip and preserves the last
lateral facing. Front/back artwork has not been generated or installed; no rotation or vertical
flip is used to pretend the side-view sprite is a new view.
The wall at the right edge stops the Rigidbody2D. Click the Game view before testing keys.

For other scenes, drag `Assets/GameOff/Prefabs/PlayerRight.prefab` into the scene.
The prefab includes SpriteRenderer, Rigidbody2D (zero gravity), foot collider, Animator,
and `PlayerMoveRight` (Inspector menu: Player Movement 2D). The historical class,
prefab and animation names are retained for reference compatibility. Existing instances
gain all four directions from the same script. Adjust **Move Speed** (default 3 units/second).
Use an orthographic camera. The demo camera frames a 960x540 reference area at 32 PPU;
configure the Game view as 960x540 or 16:9. It does not install Pixel Perfect Camera.

## Assets

- `Art/Player/protagonist_walk_right.png`: 384x80, six 64x80 frames.
- Sprite pivot: (32,4) pixels measured from bottom-left; 32 pixels per unit.
- `Animations/Player/WalkRight.anim`: 10 FPS, looping six-frame cycle.
- `Animations/Player/IdleRight.anim`: held single frame.
- `Animations/Player/PlayerRight.controller`: bool parameter `IsMoving` switches idle/walk.
- `Scripts/PlayerMoveRight.cs`: legacy `UnityEngine.Input`, matching the project's current Input setting.

The source generated image is preserved at `assets/characters/protagonist_walk_right_reference.png`
in the workspace root. Conversion uses a shared scale, torso/foot alignment, opaque-alpha cleanup,
nearest-neighbor downsampling and a shared 32-colour palette. This is a prototype conversion;
small limb/garment variations from image generation can still benefit from manual pixel cleanup.
An enlarged animated preview and six individual PNGs are in `assets/characters/walk_right/`.

## Regenerate

From the workspace root run `python tools/prepare_walk_animation.py` (requires Pillow).
In the editor choose **GameOff > Build Right Walk Demo** to regenerate the animation,
controller, prefab and separate demo scene. This command replaces its own generated assets;
it prompts to save existing unsaved scenes first. Do not put manual animation edits in those assets.

The editor builder automatically uses `.scene` for this Tuanjie project, or `.unity` in a
standard Unity project. Asset setup targets Unity 2022.3-compatible APIs.

For UI/AI control, disable **Read Keyboard** and call `SetMoveInput(Vector2)` with combined
horizontal/vertical held states. `Vector2.zero` stops movement and preserves lateral facing.
`SetHorizontalInput`, `SetVerticalInput` and `SetMoveRight/Left/Up/Down` are one-axis convenience
wrappers: each replaces the entire movement vector. Use SetMoveInput for diagonals and multiple
UI buttons so releasing one cannot cancel a still-held different direction.
The script uses Rigidbody2D movement in FixedUpdate, with animation intent updated immediately.

Use **GameOff > Validate Player 2D Movement** to check all directions and the
existing animation/prefab without generating or saving a scene. The old demo builder remains
an explicit rebuild command; it is not needed to enable left movement.

## Verification

The installed Tuanjie editor generated the original assets successfully in batch mode.
The 2D movement update was compiled and validated in the already-open editor:
four cardinal directions, all four diagonal directions at the same maximum speed,
analog input magnitude, opposing-input cancellation, stopping, direction reversal,
input clamping, disable cleanup, retained lateral facing, unchanged collider/transform,
and all six shared/mirrored animation frames.
Validation ran in a temporary preview scene; existing scene-file hashes stayed unchanged.
Physical keyboard interaction and a rendered Play-mode session have not been manually tested.
The existing project's package resolver reported `The "path" argument must be of type string`;
batch generation used `-noUpm` with cached dependencies and did not change the package manifest.
The 2022.3-compatible slicing API emits an obsolete-API warning; generated slices were validated.
