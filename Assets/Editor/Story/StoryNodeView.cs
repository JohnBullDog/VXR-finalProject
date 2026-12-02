using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>One story step in the Story Graph window. Its fields are the step's own serialized fields (with undo).</summary>
    public class StoryNodeView : Node
    {
        public StoryNode Node { get; }
        public string Guid => Node.guid;
        /// <summary>Property path of this step in the graph asset ("nodes.Array.data[i]").</summary>
        public string Path { get; }
        public Port Input { get; private set; }
        /// <summary>Output ports; each port's userData is the property path of the string field holding its target's guid.</summary>
        public readonly List<Port> Outputs = new List<Port>();

        readonly StoryGraphView _graphView;
        readonly SerializedObject _so;

        static readonly Color StartColor = new Color(0.20f, 0.45f, 0.25f);
        static readonly Color PromptColor = new Color(0.20f, 0.33f, 0.55f);
        static readonly Color JumpscareColor = new Color(0.60f, 0.16f, 0.16f);
        static readonly Color EndingColor = new Color(0.42f, 0.25f, 0.55f);

        public StoryNodeView(StoryGraphView graphView, SerializedObject so, int index)
        {
            _graphView = graphView;
            _so = so;
            Node = graphView.Graph.nodes[index];
            var prop = so.FindProperty("nodes").GetArrayElementAtIndex(index);
            Path = prop.propertyPath;
            viewDataKey = Node.guid;
            title = Node.DisplayName;
            style.width = Node is PromptNode ? 340 : 280;

            titleContainer.style.backgroundColor = Node switch
            {
                StartNode _ => StartColor,
                PromptNode _ => PromptColor,
                JumpscareNode _ => JumpscareColor,
                _ => EndingColor,
            };

            if (!(Node is StartNode))
            {
                Input = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(StoryNode));
                Input.portName = "In";
                inputContainer.Add(Input);
            }

            var body = new VisualElement();
            body.style.paddingLeft = body.style.paddingRight = 6;
            body.style.paddingTop = body.style.paddingBottom = 4;
            body.style.backgroundColor = new Color(0.17f, 0.17f, 0.17f, 0.96f);
            extensionContainer.Add(body);

            body.Add(Help(Node switch
            {
                StartNode _ => "The story begins here when the scene loads.",
                PromptNode _ => "The computer loops the video until the player puts a record on. " +
                                "Each choice: which record, what the robot plays (and how it moves), and where it leads. " +
                                "A choice that isn't connected counts as wrong (jumpscare); the player can still " +
                                "escape it by pulling the record in time.",
                JumpscareNode _ => "The robot lunges at the player, then the screen fades to black (game over).",
                _ => "The robot plays a final line, then the screen fades to black and stays there.",
            }));

            var labelField = Field(body, prop, "label", "Step name");
            labelField.RegisterValueChangeCallback(e => title = string.IsNullOrWhiteSpace(e.changedProperty.stringValue)
                ? Node.KindName : e.changedProperty.stringValue);

            switch (Node)
            {
                case StartNode _:
                    Field(body, prop, "delay", "Delay (seconds)");
                    AddOutput(prop, "next", "Begin");
                    break;

                case PromptNode p:
                    Field(body, prop, "promptVideo", "Prompt video");
                    BuildChoices(body, prop, p);
                    break;

                case JumpscareNode _:
                    Field(body, prop, "sound", "Sound (optional)");
                    Field(body, prop, "robotAnimation", "Robot animation (optional)");
                    Field(body, prop, "holdSeconds", "Hold before fade (s)");
                    break;

                case EndingNode _:
                    Field(body, prop, "finalLine", "Robot's final line");
                    Field(body, prop, "robotAnimation", "Robot animation (optional)");
                    Field(body, prop, "robotCues", "Animations during line");
                    Field(body, prop, "fadeSeconds", "Fade to black (s)");
                    break;
            }
            Field(body, prop, "notes", "Notes");

            this.Bind(so);
            RefreshExpandedState();
            RefreshPorts();
            expanded = true;
            SetPosition(new Rect(Node.position, Vector2.zero));
        }

        void BuildChoices(VisualElement body, SerializedProperty prop, PromptNode p)
        {
            var choices = prop.FindPropertyRelative("choices");
            for (int j = 0; j < choices.arraySize; j++)
            {
                int index = j;
                var c = choices.GetArrayElementAtIndex(j);
                var box = new VisualElement();
                box.style.marginTop = 6;
                box.style.paddingLeft = box.style.paddingRight = box.style.paddingTop = box.style.paddingBottom = 4;
                box.style.borderTopWidth = box.style.borderBottomWidth = box.style.borderLeftWidth = box.style.borderRightWidth = 1;
                box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = new Color(0.32f, 0.32f, 0.32f);

                var header = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
                header.Add(new Label($"Choice {j + 1}") { style = { unityFontStyleAndWeight = FontStyle.Bold } });
                header.Add(new Button(() => RemoveChoice(index)) { text = "Remove", tooltip = "Remove this choice" });
                box.Add(header);

                var port = AddOutput(c, "next", ChoicePortName(j, p.choices[j].record));
                var recordField = Field(box, c, "record", "Record");
                recordField.RegisterValueChangeCallback(e =>
                    port.portName = ChoicePortName(index, e.changedProperty.objectReferenceValue as StoryRecord));
                Field(box, c, "recordingOverride", "Recording override");
                Field(box, c, "robotAnimation", "Robot animation");
                Field(box, c, "robotCues", "Animations during recording");
                body.Add(box);
            }

            body.Add(new Button(AddChoice) { text = "+ Add choice", style = { marginTop = 6 } });
            AddOutput(prop, "otherRecordsNext", "Other records");
            body.Add(Help("\"Other records\" = any record this prompt doesn't list. Leave it unconnected for " +
                          "jumpscare, connect it back to this prompt to just play it and keep waiting, or anywhere else."));
        }

        static string ChoicePortName(int j, StoryRecord r) => $"{j + 1}: {(r != null ? r.DisplayName : "(pick a record)")}";

        void AddChoice()
        {
            _so.Update();
            var choices = _so.FindProperty(Path + ".choices");
            choices.arraySize++;
            var c = choices.GetArrayElementAtIndex(choices.arraySize - 1);
            c.FindPropertyRelative("record").objectReferenceValue = null;
            c.FindPropertyRelative("recordingOverride").objectReferenceValue = null;
            c.FindPropertyRelative("robotAnimation").stringValue = "";
            c.FindPropertyRelative("robotCues").arraySize = 0;
            c.FindPropertyRelative("next").stringValue = "";
            _so.ApplyModifiedProperties();
            _graphView.ScheduleReload();
        }

        void RemoveChoice(int j)
        {
            _so.Update();
            _so.FindProperty(Path + ".choices").DeleteArrayElementAtIndex(j);
            _so.ApplyModifiedProperties();
            _graphView.ScheduleReload();
        }

        Port AddOutput(SerializedProperty owner, string field, string name)
        {
            var port = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Single, typeof(StoryNode));
            port.portName = name;
            port.userData = owner.FindPropertyRelative(field).propertyPath;
            outputContainer.Add(port);
            Outputs.Add(port);
            return port;
        }

        static PropertyField Field(VisualElement parent, SerializedProperty owner, string field, string label)
        {
            var pf = new PropertyField(owner.FindPropertyRelative(field), label);
            parent.Add(pf);
            return pf;
        }

        static Label Help(string text) => new Label(text)
        {
            style = { whiteSpace = WhiteSpace.Normal, fontSize = 11, color = new Color(0.72f, 0.72f, 0.72f), marginBottom = 4 }
        };

        public void SetHighlighted(bool on)
        {
            var c = on ? new Color(1f, 0.8f, 0.2f) : Color.clear;
            float w = on ? 3 : 0;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = c;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = w;
        }
    }
}
