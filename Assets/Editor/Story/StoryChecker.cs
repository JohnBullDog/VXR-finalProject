using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>The "Check story" button: finds mistakes in a story graph and in the open scene's records.</summary>
    public static class StoryChecker
    {
        public struct Issue
        {
            public string message;
            public string stepGuid;
            public bool isError;
        }

        public static List<Issue> Check(StoryGraph graph)
        {
            var list = new List<Issue>();
            void Error(StoryNode n, string m) => list.Add(new Issue { message = Where(n) + m, stepGuid = n?.guid, isError = true });
            void Warn(StoryNode n, string m) => list.Add(new Issue { message = Where(n) + m, stepGuid = n?.guid, isError = false });

            if (graph == null) { Error(null, "No story selected."); return list; }
            var nodes = graph.nodes.Where(n => n != null).ToList();

            var starts = nodes.OfType<StartNode>().ToList();
            if (starts.Count == 0) Error(null, "There's no Start step (right-click the canvas > Add Start).");
            if (starts.Count > 1) Error(starts[1], "There's more than one Start step; only one is used.");
            foreach (var s in starts)
                if (graph.Find(s.next) == null) Error(s, "Start isn't connected to anything.");

            // reachability from Start
            var reached = new HashSet<string>();
            var todo = new Stack<StoryNode>(starts.Take(1));
            while (todo.Count > 0)
            {
                var n = todo.Pop();
                if (n == null || !reached.Add(n.guid)) continue;
                foreach (var next in Outputs(n)) { var t = graph.Find(next); if (t != null) todo.Push(t); }
            }
            foreach (var n in nodes.Where(n => !reached.Contains(n.guid) && !(n is StartNode)))
                Warn(n, "Can't be reached from Start, so it never plays.");

            var usedRecords = new HashSet<StoryRecord>();
            foreach (var p in nodes.OfType<PromptNode>())
            {
                if (p.promptVideo == null) Warn(p, "No prompt video: the computer screen stays off.");
                if (p.choices.Count == 0) Warn(p, "No choices: every record counts as \"Other records\".");
                for (int i = 0; i < p.choices.Count; i++)
                {
                    var c = p.choices[i];
                    string which = $"Choice {i + 1}";
                    if (c.record == null) { Error(p, which + " has no record."); continue; }
                    usedRecords.Add(c.record);
                    if (p.choices.Take(i).Any(o => o.record == c.record))
                        Error(p, $"{which}: \"{c.record.DisplayName}\" is listed twice; only the first one is used.");
                    if (graph.Find(c.next) == null)
                        Warn(p, $"{which} (\"{c.record.DisplayName}\") isn't connected, so it counts as wrong (jumpscare).");
                    if (c.recordingOverride == null && c.record.recording == null)
                        Warn(p, $"{which}: \"{c.record.DisplayName}\" has no recording yet (the robot waits a few seconds in silence).");
                    var clip = c.recordingOverride != null ? c.recordingOverride : c.record.recording;
                    var cues = c.robotCues != null && c.robotCues.Count > 0 ? c.robotCues : c.record.robotCues;
                    CheckAnimations(p, $"{which} (\"{c.record.DisplayName}\")", c.robotAnimation, cues, clip, Warn);
                }
            }
            foreach (var e in nodes.OfType<EndingNode>())
            {
                if (e.finalLine == null) Warn(e, "No final line recording yet.");
                CheckAnimations(e, "Final line", e.robotAnimation, e.robotCues, e.finalLine, Warn);
            }
            foreach (var j in nodes.OfType<JumpscareNode>())
                CheckAnimations(j, "Jumpscare", j.robotAnimation, null, null, Warn);

            // the open scene's records
            var sceneRecords = Object.FindObjectsByType<RecordData>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var r in usedRecords)
                if (!sceneRecords.Any(sr => sr.story == r))
                    Warn(null, $"No record in the open scene is set to \"{r.DisplayName}\". Make one: select a record model > " +
                               "GameObject > VXR > Make Story Record, then set its Story field.");
            foreach (var sr in sceneRecords.Where(sr => sr.story != null && !sr.alwaysAvailable && !usedRecords.Contains(sr.story)))
                Warn(null, $"\"{sr.name}\" isn't in any prompt and isn't 'always available', so it never appears.");
            foreach (var sr in sceneRecords.Where(sr => sr.story == null))
                Warn(null, $"\"{sr.name}\" has no Story record set, so the story ignores it.");

            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (director == null) Warn(null, "The open scene has no Story Director (VXR > Story > Set Up Story In Open Scene).");
            else if (director.story != graph) Warn(null, $"The scene's Story Director plays \"{(director.story ? director.story.name : "nothing")}\", not this story.");
            return list;
        }

        /// <summary>Animation triggers the robot doesn't have, and cues past the end of the recording.</summary>
        static void CheckAnimations(StoryNode n, string what, string start, IList<RobotCue> cues, AudioClip clip,
                                    System.Action<StoryNode, string> warn)
        {
            var triggers = RobotCueDrawer.Triggers();
            if (triggers.Count == 0) return;   // no robot Animator to check against
            if (!string.IsNullOrEmpty(start) && !triggers.Contains(start))
                warn(n, $"{what}: the robot has no animation trigger \"{start}\".");
            if (cues == null) return;
            foreach (var cue in cues.Where(c => c != null))
            {
                if (string.IsNullOrEmpty(cue.trigger)) warn(n, $"{what}: an animation cue at {cue.time:0.#} s has no trigger.");
                else if (!triggers.Contains(cue.trigger)) warn(n, $"{what}: the robot has no animation trigger \"{cue.trigger}\" (cue at {cue.time:0.#} s).");
                if (clip != null && cue.time > clip.length)
                    warn(n, $"{what}: the cue at {cue.time:0.#} s is after the recording ends ({clip.length:0.#} s), so it never plays.");
            }
        }

        static IEnumerable<string> Outputs(StoryNode n)
        {
            switch (n)
            {
                case StartNode s: yield return s.next; break;
                case PromptNode p:
                    foreach (var c in p.choices) yield return c.next;
                    yield return p.otherRecordsNext;
                    break;
            }
        }

        static string Where(StoryNode n) => n == null ? "" : $"[{n.DisplayName}] ";
    }
}
