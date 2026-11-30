using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>The canvas of the Story Graph window: steps as nodes, story flow as connections.</summary>
    public class StoryGraphView : GraphView
    {
        public StoryGraph Graph { get; private set; }
        SerializedObject _so;
        bool _loading;
        readonly Dictionary<string, StoryNodeView> _views = new Dictionary<string, StoryNodeView>();

        public StoryGraphView()
        {
            style.flexGrow = 1;
            SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());
            var grid = new GridBackground();
            Insert(0, grid);
            grid.StretchToParentSize();
            graphViewChanged = OnGraphViewChanged;
        }

        public void Load(StoryGraph graph)
        {
            Graph = graph;
            if (graph != null && graph.nodes.Count == 0)
            {
                Undo.RecordObject(graph, "Add Start step");
                graph.nodes.Add(new StartNode { position = new Vector2(40, 120) });
                EditorUtility.SetDirty(graph);
            }
            Reload();
            schedule.Execute(() => FrameAll());
        }

        public void ScheduleReload() => schedule.Execute(Reload);

        public void Reload()
        {
            _loading = true;
            DeleteElements(graphElements.ToList());
            _views.Clear();
            if (Graph == null) { _loading = false; return; }

            _so = new SerializedObject(Graph);
            for (int i = 0; i < Graph.nodes.Count; i++)
            {
                if (Graph.nodes[i] == null) continue;
                var view = new StoryNodeView(this, _so, i);
                AddElement(view);
                _views[view.Guid] = view;
            }
            foreach (var view in _views.Values)
                foreach (var port in view.Outputs)
                {
                    string target = _so.FindProperty((string)port.userData).stringValue;
                    if (!string.IsNullOrEmpty(target) && _views.TryGetValue(target, out var to) && to.Input != null)
                        AddElement(port.ConnectTo(to.Input));
                }
            _loading = false;
        }

        GraphViewChange OnGraphViewChanged(GraphViewChange change)
        {
            if (_loading || Graph == null) return change;
            _so.Update();
            bool reload = false;

            if (change.elementsToRemove != null)
            {
                // edges first (their property paths are still valid), then the steps themselves
                foreach (var edge in change.elementsToRemove.OfType<Edge>())
                {
                    if (!(edge.output?.userData is string path)) continue;
                    var link = _so.FindProperty(path);
                    if (link != null && edge.input?.node is StoryNodeView to && link.stringValue == to.Guid)
                        link.stringValue = "";
                }
                var removed = new HashSet<string>(change.elementsToRemove.OfType<StoryNodeView>().Select(v => v.Guid));
                if (removed.Count > 0)
                {
                    var nodes = _so.FindProperty("nodes");
                    for (int i = Graph.nodes.Count - 1; i >= 0; i--)
                        if (Graph.nodes[i] == null || removed.Contains(Graph.nodes[i].guid))
                            nodes.DeleteArrayElementAtIndex(i);
                    reload = true;
                }
            }

            if (change.edgesToCreate != null)
                foreach (var edge in change.edgesToCreate)
                    if (edge.output?.userData is string path && edge.input?.node is StoryNodeView to)
                        _so.FindProperty(path).stringValue = to.Guid;

            if (change.movedElements != null)
                foreach (var view in change.movedElements.OfType<StoryNodeView>())
                    _so.FindProperty(view.Path + ".position").vector2Value = view.GetPosition().position;

            _so.ApplyModifiedProperties();
            if (reload) ScheduleReload();
            return change;
        }

        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter) =>
            ports.ToList().Where(p => p.direction != startPort.direction && p.node != null).ToList();

        public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
        {
            base.BuildContextualMenu(evt);
            if (Graph == null || !(evt.target is GraphView)) return;
            Vector2 pos = contentViewContainer.WorldToLocal(evt.mousePosition);
            evt.menu.AppendSeparator();
            evt.menu.AppendAction("Add Prompt", _ => AddNode(new PromptNode(), pos));
            evt.menu.AppendAction("Add Jumpscare (game over)", _ => AddNode(new JumpscareNode(), pos));
            evt.menu.AppendAction("Add Ending", _ => AddNode(new EndingNode(), pos));
            if (Graph.StartNode == null) evt.menu.AppendAction("Add Start", _ => AddNode(new StartNode(), pos));
        }

        public void AddNodeAtCentre(StoryNode node) =>
            AddNode(node, contentViewContainer.WorldToLocal(worldBound.center) - new Vector2(150, 80));

        public void AddNode(StoryNode node, Vector2 position)
        {
            if (Graph == null) return;
            if (node is StartNode && Graph.StartNode != null)
            {
                EditorUtility.DisplayDialog("Story Graph", "The story already has a Start step.", "OK");
                return;
            }
            Undo.RecordObject(Graph, "Add story step");
            node.position = position;
            Graph.nodes.Add(node);
            EditorUtility.SetDirty(Graph);
            Reload();
        }

        public void Highlight(string guid)
        {
            foreach (var v in _views.Values) v.SetHighlighted(v.Guid == guid);
        }

        public void FrameStep(string guid)
        {
            if (guid == null || !_views.TryGetValue(guid, out var v)) return;
            ClearSelection();
            AddToSelection(v);
            FrameSelection();
        }
    }
}
