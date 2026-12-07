using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;

namespace VXR.Story
{
    /// <summary>Track mode of the Story Director: plays a <see cref="TrackStory"/> (see that class for the rules).</summary>
    public partial class StoryDirector
    {
        int[] _progress;
        int _lastTrack = -1;
        VideoClip _currentPrompt;
        bool _trackCanContinue;
        float _idle;

        /// <summary>How many records of each track have been played in order (track mode).</summary>
        public int[] TrackProgress => _progress;
        /// <summary>The track the player last moved on (track mode), -1 before the first record.</summary>
        public int LastTrack => _lastTrack;
        /// <summary>True while the story waits for a record to be put on.</summary>
        public bool IsWaitingForRecord => _state == State.WaitingForRecord;
        /// <summary>The story has started and hasn't reached an ending or a fatal jumpscare.</summary>
        public bool IsFinished => _state == State.Finished;

        /// <summary>Something else (the skeleton stalker) caught the player: the same game over as the robot's
        /// jumpscare, fade to black and the end menu (Continue retries from the next record). Its own lunge has
        /// already played.</summary>
        public void GameOverFromElsewhere()
        {
            if (_state == State.Finished) return;
            StartCoroutine(GameOverElsewhere());
        }

        IEnumerator GameOverElsewhere()
        {
            _state = State.Finished;
            SetAccepting(false);
            if (trackStory != null) _trackCanContinue = true;
            onGameOver.Invoke();
            if (fader != null) yield return fader.FadeOut(gameOverFadeSeconds);
            ShowEndMenu(true);
        }

        void StartTracks()
        {
            if (computer != null) computer.manualControl = false;
            recordPlayer.RecordSeated += OnRecordSeated;
            _progress = new int[trackStory.tracks.Count];

            // every record of the story is out in the world from the start (later ones are traps); others hide
            var storyRecords = trackStory.tracks.SelectMany(t => t.steps).Select(s => s.record).Where(r => r != null).ToHashSet();
            _records = FindObjectsByType<RecordData>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
            foreach (var r in _records)
                if (r.story != null) r.gameObject.SetActive(storyRecords.Contains(r.story) || r.alwaysAvailable);

            SetAccepting(false);
            StartCoroutine(TrackBegin());
        }

        IEnumerator TrackBegin()
        {
            // the computer stays quiet until the player comes up to the table (or sits down)
            var area = startArea != null ? startArea : computer != null ? computer.transform : null;
            if (area != null && startWithinMetres > 0f)
            {
                Debug.Log("[Story] tracks: waiting for the player to reach the table", trackStory);
                while (!Seat.PlayerIsSeated)
                {
                    var cam = Camera.main;
                    if (cam != null)
                    {
                        var d = cam.transform.position - area.position; d.y = 0f;
                        if (d.magnitude <= startWithinMetres) break;
                    }
                    yield return null;
                }
            }
            if (trackStory.startDelay > 0) yield return new WaitForSeconds(trackStory.startDelay);
            Debug.Log("[Story] tracks: intro", trackStory);
            onStepStarted.Invoke("Intro");
            ShowPrompt(trackStory.intro);
            WaitForRecord();
        }

        void ShowPrompt(VideoClip clip)
        {
            if (clip != null) _currentPrompt = clip;
            if (computer != null) computer.PlayVideo(_currentPrompt, false);   // plays once, holds its last frame
        }

        void WaitForRecord()
        {
            _state = State.WaitingForRecord;
            _idle = 0f;
            SetAccepting(true);
        }

        void Update()
        {
            if (trackStory == null) return;
            UpdateFireflyHint();
            if (_state != State.WaitingForRecord || trackStory.idleReminder == null) return;
            if (computer != null && computer.IsPlaying) { _idle = 0f; return; }   // still talking
            _idle += Time.deltaTime;
            if (_idle >= trackStory.idleReminderSeconds) { _idle = 0f; StartCoroutine(HandlerSays(trackStory.idleReminder)); }
        }

        bool _hinting, _hintSetting, _hintSettingKnown;

        /// <summary>The next record of track <paramref name="t"/> (the one that moves it on), if it's out in the room; else null.</summary>
        public RecordData NextRecord(int t)
        {
            if (trackStory == null || _progress == null || t < 0 || t >= trackStory.tracks.Count) return null;
            var steps = trackStory.tracks[t].steps;
            if (_progress[t] >= steps.Count) return null;
            var want = steps[_progress[t]].record;
            if (want == null) return null;
            foreach (var r in _records)
                if (r != null && r.story == want && r.gameObject.activeInHierarchy) return r;   // even if it's sitting on the turntable
            return null;
        }

        /// <summary>In the player's hand. A record sitting on the turntable (or in any other socket) is selected by
        /// that socket, which doesn't count: the last record played stays there looping, and counting it as held kept
        /// the firefly wait from ever running.</summary>
        static bool Held(RecordData r)
        {
            var g = r != null ? r.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() : null;
            if (g == null || !g.isSelected) return false;
            foreach (var i in g.interactorsSelecting)
                if (!(i is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor)) return true;
            return false;
        }

        // only on request: switching the firefly hint on (pause menu) while the story is waiting for a record sends a
        // swarm to the next record of every track (each track's swarm has its own slight tint). A swarm scatters while
        // its record is held; all scatter when a record goes on the turntable, and they don't come back by themselves:
        // switch the hint off and on again for another. Switched on at any other time (or already on at the start), nothing.
        void UpdateFireflyHint()
        {
            if (fireflies == null || fireflies.Length == 0) return;
            bool setting = GameSettings.FireflyHints;
            bool switchedOn = setting && !_hintSetting && _hintSettingKnown;
            _hintSetting = setting; _hintSettingKnown = true;
            if (_state != State.WaitingForRecord || !setting)
            {
                if (_hinting) { _hinting = false; foreach (var f in fireflies) if (f != null) f.Hide(); }
                return;
            }
            if (!_hinting)
            {
                if (!switchedOn) return;
                _hinting = true;
                Debug.Log("[Story] firefly hint switched on: fireflies gather at the next record of each track", this);
            }
            for (int t = 0; t < fireflies.Length; t++)
            {
                var swarm = fireflies[t];
                if (swarm == null) continue;
                var next = NextRecord(t);
                if (next == null || Held(next)) { if (swarm.IsShowing) swarm.Hide(); }
                else if (!swarm.IsShowing || swarm.Target != next.transform) swarm.Show(next.transform);
            }
        }

        void OnTrackRecordSeated(RecordData record)
        {
            if (_state != State.WaitingForRecord) return;
            StartCoroutine(PlayTrackRecord(record));
        }

        enum Play { InOrder, Replay, OutOfOrder, Unknown }

        IEnumerator PlayTrackRecord(RecordData record)
        {
            _state = State.RobotPlaying;
            SetAccepting(false);

            // which track / step is it?
            int t = -1, i = -1;
            for (int a = 0; a < trackStory.tracks.Count && t < 0; a++)
            {
                int b = trackStory.tracks[a].steps.FindIndex(s => s.record != null && s.record == record.story);
                if (b >= 0) { t = a; i = b; }
            }
            var track = t >= 0 ? trackStory.tracks[t] : null;
            var step = track != null ? track.steps[i] : null;
            Play kind = t < 0 ? Play.Unknown : i == _progress[t] ? Play.InOrder : i < _progress[t] ? Play.Replay : Play.OutOfOrder;
            bool deadly = kind == Play.OutOfOrder && track.outOfOrder == OutOfOrderRule.Jumpscare;
            bool harmless = kind == Play.Unknown || (kind == Play.OutOfOrder && !deadly);

            AudioClip clip; System.Collections.Generic.IList<RobotCue> cues = null; string anim = null;
            if (kind == Play.OutOfOrder)
            {
                var pool = track.outOfOrderClips?.Where(c => c != null).ToArray();
                clip = pool != null && pool.Length > 0 ? pool[Random.Range(0, pool.Length)] : null;
                anim = harmless && robot != null ? robot.idleTrigger : null;
            }
            else
            {
                clip = record.story != null ? record.story.recording : null;
                cues = record.story != null ? record.story.robotCues : null;
                anim = record.story != null ? record.story.robotAnimation : null;
            }

            bool lockedIn = kind == Play.InOrder && step.lockedIn;
            float window = harmless ? float.PositiveInfinity : lockedIn ? 0f : EscapeWindow(Mistakes + 1);
            if (deadly) Mistakes++;
            string what = t < 0 ? "a record that isn't in the story" : $"{track.name} {i + 1}";
            Debug.Log($"[Story] played {what}: {kind}" + (deadly ? $" (deadly, mistake {Mistakes})" : "") +
                      (float.IsPositiveInfinity(window) ? "" : $", pull window {window:0.##} s") + (lockedIn ? ", locked in" : ""), record);

            Lock(record, window <= 0f);
            if (screenOffWhileRobotTalks && computer != null) computer.TurnOff();

            bool done = false;
            // the robot's speaker plays voices, out-of-order music, or jumpscare stings: follow the matching slider
            if (robot != null)
                SoundVolume.SetKind(robot.voice, kind != Play.OutOfOrder ? SoundKind.Voices : deadly ? SoundKind.Effects : SoundKind.Music);
            var speaking = StartCoroutine(SpeakThen(clip, anim, cues, () => done = true));
            bool locked = window <= 0f;
            for (float time = 0f; !done; time += Time.deltaTime)
            {
                if (!locked && recordPlayer.Playing != record)
                {
                    StopCoroutine(speaking);
                    if (robot != null)
                    {
                        if (harmless) { if (robot.voice != null) robot.voice.Stop(); robot.ResetPose(); }
                        else robot.StopSpeaking(escapeRobotAnimation);
                    }
                    if (!harmless)
                    {
                        if (escapeSound != null) SoundVolume.PlayAt(escapeSound, recordPlayer.transform.position, 0.9f);
                        Debug.Log($"[Story] pulled after {time:0.0} s" + (deadly ? ": jumpscare escaped" : ""), record);
                        onRecordPulled.Invoke(deadly);
                        if (escapeReturnDelay > 0) yield return new WaitForSeconds(escapeReturnDelay);
                        yield return HandlerSays(trackStory.pulledRecord);
                    }
                    ShowPrompt(null);
                    WaitForRecord();
                    yield break;
                }
                if (!locked && time >= window) { Lock(record, true); locked = true; }
                yield return null;
            }
            Lock(record, false);

            if (deadly)
            {
                StartCoroutine(TrackJumpscare());
                yield break;
            }
            if (kind != Play.InOrder)
            {
                ShowPrompt(null);
                WaitForRecord();
                yield break;
            }

            // moved a track on
            bool backOnTrack = t == trackStory.startTrack && _lastTrack >= 0 && _lastTrack != t;
            _progress[t]++;
            _lastTrack = t;
            onStepStarted.Invoke($"{track.name} {i + 1}");
            Debug.Log($"[Story] {track.name}: {_progress[t]}/{track.steps.Count}", trackStory);
            if (_progress[t] >= track.steps.Count)
            {
                StartCoroutine(RunTrackEnding(track));
                yield break;
            }
            yield return HandlerSays(step.handlerReaction);
            if (backOnTrack) yield return HandlerSays(trackStory.backOnTrack);
            ShowPrompt(step.nextPrompt);
            WaitForRecord();
        }

        /// <summary>A line from the handler, through the computer's speaker.</summary>
        internal IEnumerator HandlerSays(AudioClip clip)
        {
            if (clip == null) yield break;
            var src = computer != null ? computer.audioOut : null;
            if (src != null) src.PlayOneShot(clip);
            else SoundVolume.PlayAt(clip, transform.position, 1f, SoundKind.Voices);
            yield return new WaitForSeconds(clip.length);
        }

        IEnumerator TrackJumpscare()
        {
            _state = State.Finished;
            SetAccepting(false);
            _trackCanContinue = true;
            var sound = defaultJumpscareSound != null ? defaultJumpscareSound : PlaceholderScare();
            if (robot != null) yield return robot.Jumpscare(sound, null);
            yield return new WaitForSeconds(1.5f);
            onGameOver.Invoke();
            if (fader != null) yield return fader.FadeOut(gameOverFadeSeconds);
            ShowEndMenu(true);
        }

        IEnumerator TrackRetry()
        {
            if (endMenu != null) endMenu.Hide();
            if (robot != null) robot.ResetPose();
            _trackCanContinue = false;
            ShowPrompt(null);
            WaitForRecord();
            if (fader != null) yield return fader.FadeIn(continueFadeInSeconds);
        }

        IEnumerator RunTrackEnding(StoryTrack track)
        {
            var e = track.ending;
            Debug.Log($"[Story] ending: {e.name}", trackStory);
            onStepStarted.Invoke(e.name);
            _state = State.Finished;
            SetAccepting(false);
            _trackCanContinue = false;
            if (computer != null) computer.TurnOff();
            if (robot != null) SoundVolume.SetKind(robot.voice, SoundKind.Voices);
            var lo = lightsOut != null ? lightsOut : LightsOut.Instance;
            if (e.flickerLightsSeconds > 0 && lo != null) StartCoroutine(lo.Stutter(e.flickerLightsSeconds));

            // the robot clears the way out while it talks (it sets off partway into the line)
            bool clearing = e.robotClearsWay && escapeWay != null;
            if (clearing) StartCoroutine(escapeWay.ClearTheWay());

            bool agentShot = false;
            if (e.agentSilences && agent != null)
            {
                // the line (handler + footsteps) plays from the computer while he comes through the blinks
                StartCoroutine(HandlerSays(e.line));
                yield return agent.Silence(this);
                if (GameSettings.AvoidGuns)
                {
                    // content option: no shot. Fade from his walk-up to the cell: last meal, execution order on the TV
                    if (e.gameOver) onGameOver.Invoke(); else onEnding.Invoke();
                    if (fader != null) yield return fader.FadeOut(gunFreeFadeSeconds);
                    OrientationTV.Epilogue = new OrientationTV.EpilogueRequest
                        { label = e.screenLabel, title = e.screenTitle, text = e.screenText, restartScene = gameObject.scene.name };
                    UnityEngine.SceneManagement.SceneManager.LoadScene(gunFreeEpilogueScene);
                    yield break;
                }
                agentShot = agent.cutToBlack && fader != null;
            }
            else if (e.speaker == EndingSpeaker.Robot && robot != null)
                yield return robot.Speak(e.line, e.robotAnimation, e.robotCues, settle: false);
            else
            {
                if (robot != null && !string.IsNullOrEmpty(e.robotAnimation)) robot.Trigger(e.robotAnimation);
                yield return HandlerSays(e.line);
            }
            if (clearing)   // the line is over: let it finish (it's in the doorway, looking back at the player)
                for (float w = 0f; escapeWay.IsBusy && w < 20f; w += Time.deltaTime) yield return null;
            if (e.robotBreaksOut && rampage != null)
                yield return rampage.Rampage(this);
            else if (e.robotAttacks && robot != null)
            {
                yield return robot.Jumpscare(defaultJumpscareSound != null ? defaultJumpscareSound : PlaceholderScare(), null);
                yield return new WaitForSeconds(1.2f);
            }

            if (e.gameOver) onGameOver.Invoke(); else onEnding.Invoke();
            if (fader != null && !agentShot) yield return fader.FadeOut(e.fadeSeconds);
            if (e.afterFade != null)
            {
                var at = Camera.main != null ? Camera.main.transform.position : transform.position;
                SoundVolume.PlayAt(e.afterFade, at, 1f, SoundKind.Voices);
                yield return new WaitForSeconds(e.afterFade.length);
            }
            ShowEndMenu(e.gameOver, e.screenLabel, e.screenTitle, e.screenText);
        }
    }
}
