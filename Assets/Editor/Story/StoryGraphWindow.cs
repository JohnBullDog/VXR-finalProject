using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Story Graph Editor (or double-click a Story Graph asset).
    /// Right-click the canvas to add steps; drag from an output (right side) to a step's "In" (left side) to connect.
    /// In Play mode the step that's running is outlined in yellow.
    /// </summary>
    public class StoryGraphWindow : EditorWindow
    {
        [SerializeField] StoryGraph graph;
        StoryGraphView _view;
        ObjectField _graphField;
        VisualElement _issues;
        double _nextPoll;
        string _highlighted;

        [MenuItem("VXR/Story/Story Graph Editor", false, 0)]
        public static void OpenWindow() => GetWindow<StoryGraphWindow>("Story Graph");

        public static void Open(StoryGraph g)
        {
            var w = GetWindow<StoryGraphWindow>("Story Graph");
            w.SetGraph(g);
        }

        [OnOpenAsset]
        static bool OnOpenAsset(int instanceID, int line)
        {
            if (!(EditorUtility.InstanceIDToObject(instanceID) is StoryGraph g)) return false;
            Open(g);
            return true;
        }

        void CreateGUI()
        {
            var toolbar = new Toolbar();
            _graphField = new ObjectField("Story") { objectType = typeof(StoryGraph), allowSceneObjects = false, value = graph };
            _graphField.style.minWidth = 260;
            _graphField.RegisterValueChangedCallback(e => SetGraph(e.newValue as StoryGraph));
            toolbar.Add(_graphField);
            toolbar.Add(new ToolbarSpacer());
            toolbar.Add(new ToolbarButton(() => _view.AddNodeAtCentre(new PromptNode())) { text = "+ Prompt" });
            toolbar.Add(new ToolbarButton(() => _view.AddNodeAtCentre(new JumpscareNode())) { text = "+ Jumpscare" });
            toolbar.Add(new ToolbarButton(() => _view.AddNodeAtCentre(new EndingNode())) { text = "+ Ending" });
            toolbar.Add(new ToolbarSpacer { flex = true });
            toolbar.Add(new ToolbarButton(RunCheck) { text = "Check story", tooltip = "List problems: missing records, loose connections, unreachable steps..." });
            toolbar.Add(new ToolbarButton(() => _view.FrameAll()) { text = "Frame all" });
            rootVisualElement.Add(toolbar);

            _view = new StoryGraphView();
            rootVisualElement.Add(_view);

            _issues = new ScrollView { style = { maxHeight = 160, display = DisplayStyle.None } };
            rootVisualElement.Add(_issues);

            _hint = new Label("Pick a Story above, or create one: right-click in the Project window > Create > VXR Story > Story Graph.")
            { style = { position = Position.Absolute, left = 12, top = 12, color = new Color(0.75f, 0.75f, 0.75f) } };
            _view.Add(_hint);
            if (graph != null) SetGraph(graph);
        }

        Label _hint;

        void OnEnable() => Undo.undoRedoPerformed += OnUndoRedo;
        void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;
        void OnUndoRedo() { if (_view != null && graph != null) _view.Reload(); }

        void SetGraph(StoryGraph g)
        {
            graph = g;
            if (_graphField != null) _graphField.SetValueWithoutNotify(g);
            if (_view == null) return;
            if (_hint != null) _hint.style.display = g == null ? DisplayStyle.Flex : DisplayStyle.None;
            _view.Load(g);
            HideIssues();
        }

        void Update()
        {
            if (_view == null || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.25;
            string guid = null;
            if (EditorApplication.isPlaying)
            {
                var director = FindFirstObjectByType<StoryDirector>();
                if (director != null && director.story == graph && director.Current != null) guid = director.Current.guid;
            }
            if (guid == _highlighted) return;
            _highlighted = guid;
            _view.Highlight(guid);
        }

        void RunCheck()
        {
            _issues.Clear();
            var found = StoryChecker.Check(graph);
            _issues.style.display = DisplayStyle.Flex;
            var header = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
            header.Add(new Label(found.Count == 0 ? "No problems found." : $"{found.Count} thing(s) to look at (click one to jump to it):")
            { style = { unityFontStyleAndWeight = FontStyle.Bold, marginLeft = 4, marginTop = 2 } });
            header.Add(new Button(HideIssues) { text = "Close" });
            _issues.Add(header);
            foreach (var issue in found)
            {
                var b = new Button(() => _view.FrameStep(issue.stepGuid))
                {
                    text = (issue.isError ? "ERROR: " : "Warning: ") + issue.message,
                    style = { unityTextAlign = TextAnchor.MiddleLeft, whiteSpace = WhiteSpace.Normal,
                              color = issue.isError ? new Color(1f, 0.55f, 0.5f) : new Color(1f, 0.85f, 0.45f) }
                };
                _issues.Add(b);
            }
        }

        void HideIssues()
        {
            if (_issues == null) return;
            _issues.Clear();
            _issues.style.display = DisplayStyle.None;
        }
    }

    [CustomEditor(typeof(StoryGraph))]
    public class StoryGraphInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            var g = (StoryGraph)target;
            EditorGUILayout.HelpBox("Edit this story in the Story Graph window.", MessageType.Info);
            if (GUILayout.Button("Open Story Graph Editor", GUILayout.Height(28))) StoryGraphWindow.Open(g);
            EditorGUILayout.LabelField("Steps", g.nodes.Count(n => n != null).ToString());
        }
    }
}
