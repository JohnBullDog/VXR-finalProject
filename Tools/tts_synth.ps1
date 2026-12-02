# Speaks a list of lines with Windows text-to-speech (used by Tools/MakeTheseusAudio.py).
# Input: a JSON file [{ "id", "voice", "pitch", "rate", "text" }]; output: <OutDir>/<id>.wav (44.1 kHz 16-bit mono).
param([Parameter(Mandatory)][string]$Json, [Parameter(Mandatory)][string]$OutDir)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
New-Item -ItemType Directory -Force $OutDir | Out-Null
$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(44100, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$items = Get-Content -Raw -Encoding UTF8 $Json | ConvertFrom-Json
foreach ($it in $items) {
    $s = New-Object System.Speech.Synthesis.SpeechSynthesizer
    $s.SetOutputToWaveFile((Join-Path $OutDir ($it.id + '.wav')), $fmt)
    $text = [System.Security.SecurityElement]::Escape($it.text)
    $ssml = "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='en-US'>" +
            "<voice name='$($it.voice)'><prosody pitch='$($it.pitch)' rate='$($it.rate)'>$text</prosody></voice></speak>"
    $s.SpeakSsml($ssml)
    $s.Dispose()
}
Write-Output "spoke $($items.Count) lines"
