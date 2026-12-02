using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;

namespace VXR.Story
{
    /// <summary>
    /// The whole story as a graph of steps. Create with right-click > Create > VXR Story > Story Graph,
    /// then double-click it to edit it in the Story Graph window (VXR > Story > Story Graph Editor).
    ///
    /// Steps (nodes):
    ///  - Start: where the story begins when the scene loads.
    ///  - Prompt: the computer plays a video (looped) and the player picks a record. Each choice says which
    ///    record, which recording the robot plays, and where the story goes next. "Other records" covers any
    ///    record the prompt doesn't list.
    ///    Records and choices can cue robot animations at set times during the recording.
    ///    A record that leads to a jumpscare can be pulled off the turntable in time to escape it (see the
    ///    Story Director's escape window).
    ///  - Jumpscare: the robot lunges, then the game is over (fade to black).
    ///  - Ending: the robot plays a final line, then the game fades to black and stays there.
    /// A choice or "Other records" output that isn't connected to anything counts as wrong (jumpscare + game over).
    /// </summary>
    [CreateAssetMenu(menuName = "VXR Story/Story Graph", fileName = "New Story", order = 0)]
    public class StoryGraph : ScriptableObject
    {
        [SerializeReference] public List<StoryNode> nodes = new List<StoryNode>();

        public StoryNode Find(string guid) =>
            string.IsNullOrEmpty(guid) ? null : nodes.FirstOrDefault(n => n != null && n.guid == guid);

        public StartNode StartNode => nodes.OfType<StartNode>().FirstOrDefault();
    }

    [Serializable]
    public abstract class StoryNode
    {
        [HideInInspector] public string guid = Guid.NewGuid().ToString("N");
        [HideInInspector] public Vector2 position;

        [Tooltip("A name for this step, shown on the node (e.g. \"Prompt 3: the phone call\").")]
        public string label;

        [TextArea(2, 6)]
        [Tooltip("Notes for the team. Not shown in game.")]
        public string notes;

        public abstract string KindName { get; }
        public string DisplayName => string.IsNullOrWhiteSpace(label) ? KindName : label;
    }

    [Serializable]
    public class StartNode : StoryNode
    {
        [Tooltip("Seconds after the scene loads before the first step starts.")]
        public float delay = 2f;
        [HideInInspector] public string next;
        public override string KindName => "Start";
    }

    /// <summary>"At this many seconds into the recording, fire this Animator trigger on the robot."</summary>
    [Serializable]
    public class RobotCue
    {
        [Tooltip("Seconds into the recording.")]
        public float time;
        [Tooltip("Animator trigger on the robot (each animation in Characters/Robot/Animations has one).")]
        public string trigger;
    }

    [Serializable]
    public class StoryChoice
    {
        [Tooltip("The record that picks this choice.")]
        public StoryRecord record;
        [Tooltip("Optional: play this recording instead of the record's own one, for this prompt only.")]
        public AudioClip recordingOverride;
        [Tooltip("Optional: robot animation trigger for this choice (otherwise the record's, otherwise the robot's default).")]
        public string robotAnimation;
        [Tooltip("Optional: robot animations during the recording, for this choice only (otherwise the record's own).")]
        public List<RobotCue> robotCues = new List<RobotCue>();
        [HideInInspector] public string next;
    }

    [Serializable]
    public class PromptNode : StoryNode
    {
        [Tooltip("Plays on the computer screen, looping, until the player puts a record on.")]
        public VideoClip promptVideo;
        [Tooltip("The records that mean something at this step. Their records appear in the scene when this step starts.")]
        public List<StoryChoice> choices = new List<StoryChoice>();
        [HideInInspector] public string otherRecordsNext;
        public override string KindName => "Prompt";
    }

    [Serializable]
    public class JumpscareNode : StoryNode
    {
        [Tooltip("Optional: the scream/sting. Empty = the Story Director's default jumpscare sound.")]
        public AudioClip sound;
        [Tooltip("Optional: robot animation trigger. Empty = the robot's default jumpscare trigger.")]
        public string robotAnimation;
        [Tooltip("Seconds the jumpscare holds before the screen fades to black (game over).")]
        public float holdSeconds = 1.5f;
        public override string KindName => "Jumpscare (game over)";
    }

    [Serializable]
    public class EndingNode : StoryNode
    {
        [Tooltip("The robot's final recording.")]
        public AudioClip finalLine;
        [Tooltip("Optional: robot animation trigger while the final line plays.")]
        public string robotAnimation;
        [Tooltip("Optional: robot animations during the final line.")]
        public List<RobotCue> robotCues = new List<RobotCue>();
        [Tooltip("Seconds to fade to black after the final line. The game then stays on black.")]
        public float fadeSeconds = 3f;
        public override string KindName => "Ending";
    }
}
