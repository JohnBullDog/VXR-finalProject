using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// One robot animation cue on one line: seconds + a dropdown of the robot's Animator triggers
    /// (from the open scene's Story Robot, else Assets/Characters/Robot/Robot.controller).
    /// </summary>
    [CustomPropertyDrawer(typeof(RobotCue))]
    public class RobotCueDrawer : PropertyDrawer
    {
        const string DefaultController = "Assets/Characters/Robot/Robot.controller";

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect r, SerializedProperty property, GUIContent label)
        {
            var time = property.FindPropertyRelative("time");
            var trigger = property.FindPropertyRelative("trigger");
            EditorGUI.BeginProperty(r, label, property);

            var timeRect = new Rect(r.x, r.y, 78, r.height);
            var restRect = new Rect(r.x + 82, r.y, r.width - 82, r.height);
            float old = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 14;
            time.floatValue = Mathf.Max(0f, EditorGUI.FloatField(timeRect, new GUIContent("@", "Seconds into the recording"), time.floatValue));
            EditorGUIUtility.labelWidth = old;

            // the trigger name (typeable) + a dropdown of the robot's triggers next to it
            var names = Triggers();
            bool missing = names.Count > 0 && !string.IsNullOrEmpty(trigger.stringValue) && !names.Contains(trigger.stringValue);
            var textRect = new Rect(restRect.x, restRect.y, restRect.width - 24, restRect.height);
            var prev = GUI.color;
            if (missing) GUI.color = new Color(1f, 0.6f, 0.5f);
            trigger.stringValue = EditorGUI.TextField(textRect, GUIContent.none, trigger.stringValue);
            GUI.color = prev;
            if (missing) GUI.Label(textRect, new GUIContent("", "The robot's Animator has no trigger with this name."));
            using (new EditorGUI.DisabledScope(names.Count == 0))
            {
                int pick = EditorGUI.Popup(new Rect(textRect.xMax + 2, restRect.y, 22, restRect.height), -1, names.ToArray());
                if (pick >= 0) trigger.stringValue = names[pick];
            }
            EditorGUI.EndProperty();
        }

        static List<string> _cache;
        static double _cacheTime;

        /// <summary>The robot's trigger names (cached for a second).</summary>
        public static List<string> Triggers()
        {
            if (_cache != null && EditorApplication.timeSinceStartup - _cacheTime < 1.0) return _cache;
            _cacheTime = EditorApplication.timeSinceStartup;
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            var controller = robot != null && robot.animator != null ? robot.animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null) controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(DefaultController);
            _cache = controller == null ? new List<string>()
                   : controller.parameters.Where(p => p.type == AnimatorControllerParameterType.Trigger).Select(p => p.name).ToList();
            return _cache;
        }
    }
}
