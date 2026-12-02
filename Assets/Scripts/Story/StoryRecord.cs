using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// One record (disk) in the story. Create with right-click > Create > VXR Story > Record.
    /// The record model in the scene points at this asset (Record Data > Story), and the story graph's prompts
    /// list these assets as their choices. That way the graph never needs to know where the record sits in the scene.
    /// </summary>
    [CreateAssetMenu(menuName = "VXR Story/Record", fileName = "New Record", order = 1)]
    public class StoryRecord : ScriptableObject
    {
        [Tooltip("Shown in the story graph and in warnings.")]
        public string title = "Record";

        [Tooltip("The recording of a past event the robot plays when this record is put on the turntable. " +
                 "A prompt can override it for a single choice.")]
        public AudioClip recording;

        [Tooltip("Animator trigger on the robot while this recording plays. Leave empty to use the robot's default talk trigger.")]
        public string robotAnimation;

        [Tooltip("Robot animations at set times during the recording (e.g. 4.2 s: ShakeHead). A prompt's choice can override these.")]
        public System.Collections.Generic.List<RobotCue> robotCues = new System.Collections.Generic.List<RobotCue>();

        [TextArea(2, 6)]
        [Tooltip("Notes for the team (what's on the recording, where the record is placed...). Not shown in game.")]
        public string notes;

        public string DisplayName => string.IsNullOrWhiteSpace(title) ? name : title;
    }
}
