using SHIFT.Journal;
using Shift.F06;
using Shift.Investigation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameOff
{
    internal enum ExplorationSound
    {
        Scan, Punch, Mechanical, Gear, NotebookClose, NotebookClick, ObstacleBreak, NotebookOpen, TimelineUpdated,
        ThoughtBubbleClick
    }

    internal sealed class ExplorationAudio : MonoBehaviour
    {
        private enum MusicMode { Exploration, Tactical, Ending, CaseReturn }

        private const string ScenePath = "Assets/GameOff/Scenes/RightWalkDemo.scene";
        private const string ResourceRoot = "ExplorationAudio/";
        private const float StepDistance = .92f;
        private const float MusicGain = .28f;
        private const float InvestigationFadeSeconds = .8f;
        private static readonly (string clip, float gain)[] Effects =
        {
            ("GearTwoScan", .55f), ("GearOnePunch", .67f), ("MechanicalInteraction", .54f),
            ("GearShift", .52f), ("NotebookClose", .46f), ("NotebookClick", .38f), ("ObstacleBreak", .66f),
            ("NotebookOpen", .46f), ("TimelineUpdated", .52f), ("ThoughtBubbleClick", .50f)
        };
        private static ExplorationAudio instance;

        private readonly AudioClip[] clips = new AudioClip[Effects.Length];
        private AudioSource music, investigationMusic, footsteps, effects;
        private AudioClip explorationTrack;
        private JournalUIController journal;
        private PlayerMoveRight player;
        private Rigidbody2D body;
        private Vector2 lastPosition;
        private float distanceToStep = .12f;
        private MusicMode musicMode;
        private float investigationMix;
        private bool investigationStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAudio()
        {
            instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install(scene);

        private static void Install(Scene scene)
        {
            if (scene.path != ScenePath || instance != null) return;
            var root = new GameObject("ExplorationAudio");
            SceneManager.MoveGameObjectToScene(root, scene);
            instance = root.AddComponent<ExplorationAudio>();
            instance.Initialize();
        }

        private void Initialize()
        {
            player = FindObjectOfType<PlayerMoveRight>();
            if (player != null && player.TryGetComponent(out body)) lastPosition = body.position;
            journal = FindObjectOfType<JournalUIController>();
            music = CreateSource("Music");
            music.loop = true;
            explorationTrack = Resources.Load<AudioClip>(ResourceRoot + "The Last Echo");
            investigationMusic = CreateSource("InvestigationMusic");
            investigationMusic.clip = Resources.Load<AudioClip>(ResourceRoot + "InvestigationTheme");
            investigationMusic.loop = true;
            investigationMusic.mute = !Menus.ShiftMenuAudio.AmbientEnabled;
            ApplyInvestigationVolumes();
            PlayTrack(explorationTrack);

            footsteps = CreateSource("Footsteps");
            footsteps.clip = Resources.Load<AudioClip>(ResourceRoot + "Footstep");
            footsteps.volume = .48f;
            effects = CreateSource("ActionEffects");
            for (int i = 0; i < clips.Length; i++)
                clips[i] = Resources.Load<AudioClip>(ResourceRoot + Effects[i].clip);
        }

        private AudioSource CreateSource(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        internal static void SetAmbientEnabled(bool enabled)
        {
            if (instance == null) return;
            if (instance.investigationMusic != null) instance.investigationMusic.mute = !enabled;
            if (instance.music != null && instance.musicMode == MusicMode.Exploration) instance.music.mute = !enabled;
        }

        internal static void PlayTacticalMusic() => SwitchMusic("TacticalTheme", MusicMode.Tactical);

        internal static void SetTacticalMusicGain(float gain)
        {
            if (instance == null || instance.musicMode != MusicMode.Tactical) return;
            instance.music.volume = MusicGain * Mathf.Clamp01(gain);
        }

        internal static void SilenceForCaseReturn()
        {
            if (instance == null || instance.musicMode != MusicMode.Exploration) return;
            instance.musicMode = MusicMode.CaseReturn;
            instance.music.Pause();
            instance.investigationMusic.Pause();
        }

        internal static void EndCaseReturnSilence()
        {
            // If the board opened, its own theme has already replaced the paused exploration music.
            if (instance == null || instance.musicMode != MusicMode.CaseReturn) return;
            instance.musicMode = MusicMode.Exploration;
            instance.music.mute = !Menus.ShiftMenuAudio.AmbientEnabled;
        }

        internal static void StopTacticalMusic()
        {
            if (instance == null || instance.musicMode != MusicMode.Tactical) return;
            instance.musicMode = MusicMode.Exploration;
            instance.PlayTrack(instance.explorationTrack);
        }

        internal static void PlayEndingMusic() => SwitchMusic("EndingTheme", MusicMode.Ending);

        private static void SwitchMusic(string resource, MusicMode next)
        {
            if (instance == null || instance.music == null || instance.musicMode == next ||
                instance.musicMode == MusicMode.Ending) return;
            var clip = Resources.Load<AudioClip>(ResourceRoot + resource);
            if (clip == null)
            {
                Debug.LogError("[SHIFT] Missing music: " + resource);
                return;
            }

            instance.musicMode = next;
            instance.investigationMusic.Pause();
            instance.investigationMix = 0f;
            instance.ApplyInvestigationVolumes();
            instance.PlayTrack(clip);
        }

        private void LateUpdate()
        {
            if (musicMode != MusicMode.Exploration || investigationMusic.clip == null) return;
            bool focused = ScratchWorkbench.AnyOpen || TimelineCinematicReplay.IsPlaying ||
                (journal != null && (journal.IsNotebookOrTimelineOpen || journal.HasActiveProgramming));
            UpdateInvestigationMix(focused, Time.unscaledDeltaTime);
        }

        private void UpdateInvestigationMix(bool focused, float delta)
        {
            if (focused && !investigationMusic.isPlaying)
            {
                if (investigationStarted) investigationMusic.UnPause();
                else
                {
                    investigationMusic.Play();
                    investigationStarted = true;
                }
            }
            else if (!focused && !music.isPlaying) music.UnPause();

            float next = Mathf.MoveTowards(investigationMix, focused ? 1f : 0f, delta / InvestigationFadeSeconds);
            if (next != investigationMix)
            {
                investigationMix = next;
                ApplyInvestigationVolumes();
            }

            if (focused && investigationMix >= 1f && music.isPlaying) music.Pause();
            if (!focused && investigationMix <= 0f && investigationMusic.isPlaying) investigationMusic.Pause();
        }

        private void ApplyInvestigationVolumes()
        {
            music.volume = MusicGain * Mathf.Sqrt(1f - investigationMix);
            investigationMusic.volume = MusicGain * Mathf.Sqrt(investigationMix);
        }

        private void PlayTrack(AudioClip clip)
        {
            music.Stop();
            music.clip = clip;
            music.mute = musicMode == MusicMode.Exploration && !Menus.ShiftMenuAudio.AmbientEnabled;
            if (clip != null) music.Play();
        }

        internal static void StopEndingMusic()
        {
            if (instance == null || instance.musicMode != MusicMode.Ending) return;
            instance.music.Stop();
            instance.musicMode = MusicMode.Exploration;
        }

        internal static void Play(ExplorationSound sound)
        {
            if (instance == null || instance.effects == null) return;
            int index = (int)sound;
            var clip = instance.clips[index];
            if (clip != null) instance.effects.PlayOneShot(clip, Effects[index].gain);
        }

        private void FixedUpdate()
        {
            if (player == null || body == null || footsteps.clip == null) return;
            Vector2 position = body.position;
            float distance = Vector2.Distance(position, lastPosition);
            lastPosition = position;
            // Ignore teleports; input held against a wall consumes no walking distance.
            if (!player.HasWalkInput || distance > .5f)
            {
                distanceToStep = .12f;
                if (footsteps.isPlaying) footsteps.Stop();
                return;
            }
            distanceToStep -= distance;
            if (distanceToStep > 0f) return;
            footsteps.Play();
            distanceToStep += StepDistance;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
