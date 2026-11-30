# Generates PLACEHOLDER media for a test run of the story (no downloads):
#  - recordings of "past events" and robot lines: Windows text-to-speech, filtered with ffmpeg to sound like old tape
#  - prompt videos for the computer screen: green terminal text, rendered with ffmpeg
# Output: Assets/Story/Test/Audio and Assets/Story/Test/Video. Then in Unity: VXR > Story > Test > Build Test Story.
# Requires ffmpeg on PATH.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
$root  = Split-Path $PSScriptRoot -Parent
$audio = Join-Path $root 'Assets\Story\Test\Audio'
$video = Join-Path $root 'Assets\Story\Test\Video'
$tmp   = Join-Path $env:TEMP 'vxr_story_tts'
New-Item -ItemType Directory -Force $audio, $video, $tmp | Out-Null

# name, voice, kind (tape = old recording of a past event, robot = robot's own line), text
$lines = @(
    @('Rec_PhoneCall', 'Microsoft Zira Desktop',  'tape',  'November third. Eleven forty P M. The phone rang twice. Then nothing. Nobody picked up.'),
    @('Rec_Accident',  'Microsoft David Desktop', 'tape',  'Headlights in the rain. A truck that did not stop. Then every light in the hallway went out.'),
    @('Rec_Argument',  'Microsoft Zira Desktop',  'tape',  'You promised you would stay. You said it was over. Then the door slammed, and you were gone.'),
    @('Rec_Static',    'Microsoft David Desktop', 'tape',  'This tape is blank. Only static. Try another record.'),
    @('End_A_Line',    'Microsoft David Desktop', 'robot', 'You remembered the call. That is enough for tonight. Ending A.'),
    @('End_B_Line',    'Microsoft David Desktop', 'robot', 'So it was the argument after all. I will keep this one. Ending B.')
)

foreach ($l in $lines) {
    $name, $voice, $kind, $text = $l
    $raw = Join-Path $tmp "$name.wav"
    $s = New-Object System.Speech.Synthesis.SpeechSynthesizer
    $s.SelectVoice($voice)
    $s.Rate = if ($kind -eq 'robot') { -2 } else { -1 }
    $s.SetOutputToWaveFile($raw)
    $s.Speak($text)
    $s.Dispose()

    $out = Join-Path $audio "$name.wav"
    if ($kind -eq 'tape') {
        # old tape: narrow band, a little warble, hiss underneath, half a second of hiss before and after
        $filter = '[0:a]adelay=500|500,apad=pad_dur=0.6,highpass=f=280,lowpass=f=3200,vibrato=f=0.8:d=0.04,volume=1.6[v];' +
                  'anoisesrc=color=pink:amplitude=0.035:r=22050[n];[v][n]amix=inputs=2:duration=first:normalize=0[o]'
    } else {
        # robot: slightly metallic
        $filter = '[0:a]apad=pad_dur=0.4,asetrate=22050*0.92,aresample=22050,aecho=0.8:0.7:12:0.45,highpass=f=150,volume=1.4[o]'
    }
    & ffmpeg -hide_banner -loglevel error -y -i $raw -filter_complex $filter -map '[o]' -ar 22050 -ac 1 $out
    Write-Output "audio: $out"
}

# prompt videos: 640x480 (fits the CRT), 6 s, loops cleanly (fade in / hold / fade out), with a blinking cursor
$font = 'C\:/Windows/Fonts/consola.ttf'
$prompts = @(
    @('Prompt_1', 'PROMPT 1', 'WHO CALLED THAT NIGHT?', 'HINT: IT RANG TWICE.'),
    @('Prompt_2', 'PROMPT 2', 'WHAT HAPPENED AFTER THE CALL?', 'TWO ANSWERS. TWO STORIES.')
)
foreach ($p in $prompts) {
    $name, $head, $q, $hint = $p | ForEach-Object { $_.Replace(':', '\:').Replace("'", '') }   # ':' separates ffmpeg options
    $name = $p[0]
    $txt = "fontfile='$font':fontcolor=0x5CFF7A"
    $vf = @(
        "drawtext=$($txt):fontsize=26:x=40:y=60:text='$head'",
        "drawtext=$($txt):fontsize=34:x=40:y=190:text='$q'",
        "drawtext=$($txt):fontsize=26:x=40:y=260:text='$hint':enable='gte(t,1.2)'",
        "drawtext=$($txt):fontsize=34:x=40:y=320:text='_':enable='lt(mod(t,1),0.5)'",
        "drawtext=fontfile='$font':fontcolor=0x2E7A3D:fontsize=16:x=40:y=440:text='TEST PLACEHOLDER'",
        "noise=alls=8:allf=t,fade=t=in:st=0:d=0.4,fade=t=out:st=5.6:d=0.4"
    ) -join ','
    $out = Join-Path $video "$name.mp4"
    & ffmpeg -hide_banner -loglevel error -y -f lavfi -i 'color=c=0x050A06:s=640x480:d=6:r=30' -vf $vf `
        -c:v libx264 -crf 30 -pix_fmt yuv420p -profile:v baseline -movflags +faststart $out
    Write-Output "video: $out"
}
