using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VXR.Story
{
    /// <summary>
    /// Plays the story graph in the scene:
    /// the computer shows a prompt (looping video) -> the player puts a record on the turntable -> the record locks in
    /// place and the robot plays its recording -> the story follows that choice: the next prompt, a jumpscare
    /// (game over) or an ending. Set up with VXR > Story > Set Up Story In Open Scene.
    /// </summary>
    public partial class StoryDirector : MonoBehaviour
    {
        [Tooltip("The story to play (double-click it to edit).")]
        public StoryGraph story;
        [Tooltip("Optional: a story told as parallel tracks of records (e.g. the Theseus story). When set, it's played instead of the Story graph.")]
        public TrackStory trackStory;

        [Header("Scene")]
        public RecordPlayer recordPlayer;
        [Tooltip("The computer screen that shows the prompt videos.")]
        public VideoScreen computer;
        public StoryRobot robot;
        [Tooltip("The agent for track endings with Agent Silences ticked (the Silenced ending).")]
        public StoryAgent agent;
        [Tooltip("Content option (no guns): the scene the Silenced ending fades to after the agent's walk-up (the cell, with the execution order).")]
        public string gunFreeEpilogueScene = "Cell";
        public float gunFreeFadeSeconds = 2f;
        [Tooltip("The robot's break-out through the window, for track endings with Robot Breaks Out ticked (the Rampage ending).")]
        public RobotRampage rampage;
        [Tooltip("The robot clearing the table out of the side hallway's doorway, for track endings with Robot Clears The Way ticked (the Escape ending).")]
        public EscapeWay escapeWay;
        [Tooltip("Lights-out event (blinks, flickers). Empty = the scene's one, if any.")]
        public LightsOut lightsOut;
        public ScreenFader fader;
        [Tooltip("One firefly swarm per track (same order as the Track Story's tracks): when the player switches the firefly " +
                 "hint on while the story is waiting for a record, each gathers around its track's next record. Empty = no hint.")]
        public FireflyHint[] fireflies;
        [Tooltip("Unused: the fireflies come only when the player switches the hint on (they don't come back by themselves).")]
        public float fireflyHintSeconds = 90f;

        [Header("Start")]
        [Tooltip("The intro (and the first request) waits until the player is this close (metres, across the floor) to the " +
                 "computer, or sits down. 0 = start straight away.")]
        public float startWithinMetres = 2.5f;
        [Tooltip("Where the player has to come to. Empty = the computer.")]
        public Transform startArea;
        [Tooltip("Restart / Continue menu shown on black after a game over or an ending. Empty = a default one is made at runtime.")]
        public StoryEndMenu endMenu;

        [Header("Settings")]
        [Tooltip("Used by Jumpscare steps that don't set their own sound. Empty = a generated placeholder noise burst.")]
        public AudioClip defaultJumpscareSound;
        [Tooltip("Switch the computer screen off while the robot plays a recording.")]
        public bool screenOffWhileRobotTalks = true;
        [Tooltip("Seconds of fade to black after a jumpscare.")]
        public float gameOverFadeSeconds = 1.5f;
        [Tooltip("Seconds to fade back in when the player presses Continue.")]
        public float continueFadeInSeconds = 1f;

        [Header("Pull the record to escape")]
        [Tooltip("For a moment after a record goes on, the player can pull it off again. Pulling a wrong one " +
                 "(one that leads to a jumpscare) in time cancels the jumpscare and the prompt comes back. Any record " +
                 "can be pulled in that window, so the lock doesn't give the answer away. Nothing on screen shows the window.")]
        public bool allowEscape = true;
        [Tooltip("Seconds to pull the record on the first mistake.")]
        public float firstEscapeWindow = 5f;
        [Tooltip("The window shrinks evenly with each mistake and is gone at this mistake.")]
        public int mistakesUntilNoWindow = 5;
        [Tooltip("Played at the turntable when a record is pulled while the robot plays it (e.g. a record scratch).")]
        public AudioClip escapeSound;
        [Tooltip("Optional robot Animator trigger when its recording is cut off (e.g. a glitch). Empty = Idle.")]
        public string escapeRobotAnimation;
        [Tooltip("Seconds before the prompt comes back after a pulled record.")]
        public float escapeReturnDelay = 1.2f;

        /// <summary>Wrong records played so far (pulled in time or not). Kept through Continue, reset by Restart.</summary>
        public int Mistakes { get; private set; }

        /// <summary>Seconds the player has to pull a record when it would be mistake number <paramref name="mistake"/>.</summary>
        public float EscapeWindow(int mistake)
        {
            int last = Mathf.Max(2, mistakesUntilNoWindow);
            if (!allowEscape || mistake >= last) return 0f;
            return firstEscapeWindow * (last - Mathf.Max(1, mistake)) / (last - 1f);
        }

        [Header("Events (optional, for extra effects)")]
        [Tooltip("Fires with the step's label whenever a new step starts.")]
        public UnityEvent<string> onStepStarted = new UnityEvent<string>();
        public UnityEvent onGameOver = new UnityEvent();
        public UnityEvent onEnding = new UnityEvent();
        [Tooltip("Fires when the player pulls a record in time; true if it was a wrong one (a jumpscare escaped).")]
        public UnityEvent<bool> onRecordPulled = new UnityEvent<bool>();

        enum State { NotStarted, WaitingForRecord, RobotPlaying, Finished }
        State _state;
        List<RecordData> _records = new List<RecordData>();
        readonly SocketOnlyFilter _lock = new SocketOnlyFilter();

        /// <summary>The step that's running (the Story Graph window highlights it in Play mode).</summary>
        public StoryNode Current { get; private set; }

        void Start()
        {
            if (trackStory != null && recordPlayer != null) { StartTracks(); return; }
            if (story == null || recordPlayer == null)
            {
                Debug.LogError("[Story] The Story Director needs a Story and a Record Player.", this);
                enabled = false;
                return;
            }
            if (computer != null) computer.manualControl = false;
            recordPlayer.RecordSeated += OnRecordSeated;

            // records not marked "always available" stay hidden until a prompt that lists them comes up
            _records = FindObjectsByType<RecordData>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
            foreach (var r in _records)
                if (!r.alwaysAvailable && r.story != null && recordPlayer.Playing != r)
                    r.gameObject.SetActive(false);

            SetAccepting(false);
            var start = story.StartNode;
            if (start == null) { Debug.LogError("[Story] The story has no Start step.", story); return; }
            StartCoroutine(Begin(start));
        }

        void OnDestroy()
        {
            if (recordPlayer != null) recordPlayer.RecordSeated -= OnRecordSeated;
        }

        IEnumerator Begin(StartNode start)
        {
            Enter(start);
            if (start.delay > 0) yield return new WaitForSeconds(start.delay);
            Go(start.next, start);
        }

        void Enter(StoryNode node)
        {
            Current = node;
            Debug.Log($"[Story] {node.DisplayName}", story);
            onStepStarted.Invoke(node.DisplayName);
        }

        // follow an output; an unconnected output counts as a wrong answer
        void Go(string guid, StoryNode from)
        {
            var node = story.Find(guid);
            if (node == null)
            {
                Debug.LogWarning($"[Story] \"{from.DisplayName}\" leads nowhere, so it counts as wrong: jumpscare.", story);
                StartCoroutine(RunJumpscare(null));
                return;
            }
            switch (node)
            {
                case PromptNode p: StartPrompt(p); break;
                case JumpscareNode j: StartCoroutine(RunJumpscare(j)); break;
                case EndingNode e: StartCoroutine(RunEnding(e)); break;
                case StartNode s: StartCoroutine(Begin(s)); break;
            }
        }

        void StartPrompt(PromptNode p)
        {
            Enter(p);
            _lastPrompt = p;
            foreach (var c in p.choices)
                if (c.record != null)
                    foreach (var r in _records.Where(r => r != null && r.story == c.record))
                        r.gameObject.SetActive(true);
            if (computer != null) computer.PlayVideo(p.promptVideo, true);
            _state = State.WaitingForRecord;
            SetAccepting(true);
        }

        void OnRecordSeated(RecordData record)
        {
            if (trackStory != null) { OnTrackRecordSeated(record); return; }
            if (_state != State.WaitingForRecord || !(Current is PromptNode p)) return;
            StartCoroutine(PlayChoice(p, record));
        }

        IEnumerator PlayChoice(PromptNode prompt, RecordData record)
        {
            _state = State.RobotPlaying;
            SetAccepting(false);
            Lock(record, true);

            var choice = record.story == null ? null : prompt.choices.FirstOrDefault(c => c.record == record.story);
            AudioClip clip = choice != null && choice.recordingOverride != null ? choice.recordingOverride
                           : record.story != null ? record.story.recording : null;
            string anim = !string.IsNullOrEmpty(choice?.robotAnimation) ? choice.robotAnimation
                        : record.story != null ? record.story.robotAnimation : null;
            var cues = choice != null && choice.robotCues != null && choice.robotCues.Count > 0 ? choice.robotCues
                     : record.story != null ? record.story.robotCues : null;
            string next = choice != null ? choice.next : prompt.otherRecordsNext;
            bool wrong = LeadsToJumpscare(next);
            float window = EscapeWindow(Mistakes + 1);   // same window for right and wrong records: no tells
            if (wrong) Mistakes++;
            Debug.Log($"[Story] played \"{(record.story != null ? record.story.DisplayName : record.name)}\" " +
                      (choice != null ? "(listed choice)" : "(not listed: Other records)") +
                      (wrong ? $", wrong: mistake {Mistakes}" : "") + $", pull window {window:0.##} s", record);

            if (window <= 0f) Lock(record, true);
            else Lock(record, false);

            if (screenOffWhileRobotTalks && computer != null) computer.TurnOff();
            bool done = false;
            var speaking = StartCoroutine(SpeakThen(clip, anim, cues, () => done = true));

            bool locked = window <= 0f;
            for (float t = 0f; !done; t += Time.deltaTime)
            {
                if (!locked && recordPlayer.Playing != record)
                {
                    // pulled off in time: cut the robot off and give the prompt back
                    StopCoroutine(speaking);
                    if (robot != null) robot.StopSpeaking(escapeRobotAnimation);
                    if (escapeSound != null) SoundVolume.PlayAt(escapeSound, recordPlayer.transform.position, 0.9f);
                    Debug.Log($"[Story] record pulled after {t:0.0} s" + (wrong ? ": jumpscare escaped" : ""), record);
                    onRecordPulled.Invoke(wrong);
                    if (escapeReturnDelay > 0) yield return new WaitForSeconds(escapeReturnDelay);
                    StartPrompt(prompt);
                    yield break;
                }
                if (!locked && t >= window) { Lock(record, true); locked = true; }
                yield return null;
            }

            Lock(record, false);
            Go(next, prompt);
        }

        IEnumerator SpeakThen(AudioClip clip, string anim, IList<RobotCue> cues, System.Action whenDone)
        {
            if (robot != null) yield return robot.Speak(clip, anim, cues);
            else if (clip != null) yield return new WaitForSeconds(clip.length);
            whenDone();
        }

        /// <summary>A wrong answer: the output goes to a Jumpscare step, or nowhere (which also means jumpscare).</summary>
        bool LeadsToJumpscare(string guid)
        {
            var node = story.Find(guid);
            return node == null || node is JumpscareNode;
        }

        IEnumerator RunJumpscare(JumpscareNode j)
        {
            if (j != null) Enter(j);
            _state = State.Finished;
            SetAccepting(false);
            var sound = j != null && j.sound != null ? j.sound
                      : defaultJumpscareSound != null ? defaultJumpscareSound : PlaceholderScare();
            if (robot != null) yield return robot.Jumpscare(sound, j?.robotAnimation);
            else SoundVolume.PlayAt(sound, Camera.main ? Camera.main.transform.position : transform.position);
            yield return new WaitForSeconds(j != null ? j.holdSeconds : 1.5f);
            onGameOver.Invoke();
            if (fader != null) yield return fader.FadeOut(gameOverFadeSeconds);
            ShowEndMenu(true);
        }

        // ---------------------------------------------------------------- Restart / Continue

        PromptNode _lastPrompt;

        void ShowEndMenu(bool gameOver, string label = null, string title = null, string text = null)
        {
            if (endMenu == null) endMenu = StoryEndMenu.CreateDefault();
            bool canContinue = gameOver && (trackStory != null ? _trackCanContinue : _lastPrompt != null);
            endMenu.Show(gameOver, Restart, canContinue ? Continue : (System.Action)null, label, title, text);
        }

        /// <summary>Reloads the scene: the story starts again from Start.</summary>
        public void Restart()
        {
            if (endMenu != null) endMenu.Hide();
            var scene = gameObject.scene;
            if (scene.buildIndex >= 0) UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
            else UnityEngine.SceneManagement.SceneManager.LoadScene(scene.name);
        }

        /// <summary>After a game over: fade back in and retry the prompt the player got wrong.</summary>
        public void Continue()
        {
            if (trackStory != null) { StopAllCoroutines(); StartCoroutine(TrackRetry()); return; }
            if (_lastPrompt == null) { Restart(); return; }
            StopAllCoroutines();
            StartCoroutine(RetryPrompt());
        }

        IEnumerator RetryPrompt()
        {
            if (endMenu != null) endMenu.Hide();
            if (robot != null) robot.ResetPose();
            StartPrompt(_lastPrompt);
            if (fader != null) yield return fader.FadeIn(continueFadeInSeconds);
        }

        IEnumerator RunEnding(EndingNode e)
        {
            Enter(e);
            _state = State.Finished;
            SetAccepting(false);
            if (computer != null) computer.TurnOff();
            if (robot != null) yield return robot.Speak(e.finalLine, e.robotAnimation, e.robotCues);
            else if (e.finalLine != null) yield return new WaitForSeconds(e.finalLine.length);
            onEnding.Invoke();
            if (fader != null) yield return fader.FadeOut(e.fadeSeconds);
            ShowEndMenu(false);
        }

        void SetAccepting(bool on)
        {
            var socket = recordPlayer != null ? recordPlayer.Socket : null;
            if (socket != null) socket.acceptRecords = on;
        }

        // while the robot plays, only the turntable may hold the record: hands and rays can't take it off
        void Lock(RecordData record, bool locked)
        {
            var grab = record != null ? record.GetComponent<XRGrabInteractable>() : null;
            if (grab == null) return;
            if (locked) grab.selectFilters.Add(_lock);
            else grab.selectFilters.Remove(_lock);
        }

        class SocketOnlyFilter : IXRSelectFilter
        {
            public bool canProcess => true;
            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) =>
                interactor is XRSocketInteractor;
        }

        static AudioClip _placeholderScare;
        static AudioClip PlaceholderScare()
        {
            if (_placeholderScare != null) return _placeholderScare;
            const int rate = 44100;
            int n = (int)(rate * 1.2f);
            var data = new float[n];
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 2.2f);
                float noise = (float)(rng.NextDouble() * 2 - 1);
                float screech = Mathf.Sin(2 * Mathf.PI * (900f + 600f * Mathf.Sin(t * 37f)) * t);
                float thud = Mathf.Sin(2 * Mathf.PI * 55f * t);
                data[i] = Mathf.Clamp((noise * 0.5f + screech * 0.35f + thud * 0.5f) * env, -1f, 1f);
            }
            _placeholderScare = AudioClip.Create("Placeholder Jumpscare", n, 1, rate, false);
            _placeholderScare.SetData(data, 0);
            return _placeholderScare;
        }
    }
}
