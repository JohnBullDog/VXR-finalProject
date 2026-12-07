using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace VXR.Story
{
    /// <summary>
    /// A story told as parallel tracks of records instead of one graph (the Theseus story: Comply / Entity / Truth).
    ///
    /// Each track is a chain of records. Playing the <b>next</b> record of any track moves that track on; the screen
    /// then shows that step's prompt (what the next record of that track is, and where it is). The first track to
    /// finish its last record plays its ending.
    /// A record played out of order does what its track says: harmless music, or a jumpscare (which the player can
    /// escape by pulling the record within the Story Director's escape window). A record already played just replays.
    /// Put it on the Story Director's "Track Story" field; it is used instead of the story graph.
    /// </summary>
    [CreateAssetMenu(menuName = "VXR Story/Track Story", fileName = "New Track Story", order = 2)]
    public class TrackStory : ScriptableObject
    {
        [Tooltip("Played on the screen when the story starts (e.g. the court order + the first request).")]
        public VideoClip intro;
        [Tooltip("Seconds after the scene loads before the intro plays.")]
        public float startDelay = 2f;
        [Tooltip("The track the player is on at the start (index into Tracks). Its first record is what the intro asks for.")]
        public int startTrack;
        public List<StoryTrack> tracks = new List<StoryTrack>();

        [Header("Handler (plays from the computer)")]
        [Tooltip("When the player goes back to the start track's records after straying.")]
        public AudioClip backOnTrack;
        [Tooltip("When the player pulls a record off while it plays.")]
        public AudioClip pulledRecord;
        [Tooltip("Reminder when nothing happens for a while at a prompt.")]
        public AudioClip idleReminder;
        public float idleReminderSeconds = 60f;

        [TextArea(3, 10)] public string notes;
    }

    public enum OutOfOrderRule
    {
        [Tooltip("Plays the out-of-order music and nothing happens.")] PlayMusic,
        [Tooltip("Plays a sting, then the robot attacks (escapable by pulling the record in time).")] Jumpscare,
    }

    public enum EndingSpeaker { Computer, Robot }

    [Serializable]
    public class StoryTrack
    {
        public string name = "Track";
        [Tooltip("What a record of this track does when it's played out of order.")]
        public OutOfOrderRule outOfOrder = OutOfOrderRule.PlayMusic;
        [Tooltip("PlayMusic: the music. Jumpscare: stings, one picked at random, before the attack.")]
        public AudioClip[] outOfOrderClips;
        public List<TrackStep> steps = new List<TrackStep>();
        public TrackEnding ending = new TrackEnding();
    }

    [Serializable]
    public class TrackStep
    {
        [Tooltip("The record for this step.")]
        public StoryRecord record;
        [Tooltip("Handler line from the computer after this record has played (e.g. reacting to an off-track record).")]
        public AudioClip handlerReaction;
        [Tooltip("What the screen shows after this step: the prompt for this track's next record. " +
                 "Empty on the last step (the ending follows).")]
        public VideoClip nextPrompt;
        [Tooltip("Locked in: once it's on it can't be pulled off (no escape window).")]
        public bool lockedIn;
    }

    [Serializable]
    public class TrackEnding
    {
        public string name = "Ending";
        [Tooltip("The ending's audio (dialogue / sound).")]
        public AudioClip line;
        [Tooltip("Where the line plays from.")]
        public EndingSpeaker speaker = EndingSpeaker.Computer;
        [Tooltip("Robot Animator trigger when the ending starts (e.g. Stand).")]
        public string robotAnimation;
        public List<RobotCue> robotCues = new List<RobotCue>();
        [Tooltip("The robot attacks the player after the line (the jumpscare).")]
        public bool robotAttacks;
        [Tooltip("The AAD agent (Story Director > Agent) comes for the player: he appears in the blinks of the lights " +
                 "while the line plays, walks up, talks to the handler and shoots (StoryAgent).")]
        public bool agentSilences;
        [Tooltip("After the line the robot roars, runs past the player and crashes out through a window " +
                 "(Story Director > Rampage, RobotRampage). Used instead of Robot Attacks.")]
        public bool robotBreaksOut;
        [Tooltip("While the line plays the robot walks to the table barricading the side hallway and shoves it out of the " +
                 "doorway (Story Director > Escape Way, EscapeWay). The fade waits until it's done.")]
        public bool robotClearsWay;
        [Tooltip("The lights flicker hard for this many seconds as the ending starts (Lights Out). 0 = no flicker.")]
        public float flickerLightsSeconds;
        [Tooltip("Plays over black after the fade.")]
        public AudioClip afterFade;
        public float fadeSeconds = 2.5f;
        [Tooltip("Counts as a game over on the end menu (otherwise it's an ending).")]
        public bool gameOver;

        [Header("End screen")]
        [Tooltip("Small line above the title, e.g. ENDING 1 / 3. Empty = none.")]
        public string screenLabel;
        [Tooltip("The ending's title on the end screen. Empty = GAME OVER / THE END.")]
        public string screenTitle;
        [Tooltip("The closing passage under the title.")]
        [TextArea(3, 8)] public string screenText;
    }
}
