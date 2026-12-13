# The intro's radio voices, spoken by the Windows voices (no internet, no account): Hawk 4-7 (the pilot) is
# Microsoft Mark, Haven (the base) is Microsoft Zira. Writes the raw takes to Temp/IntroVoices/raw; then run
#   python Tools/Audio/make_intro_radio.py
# to put them through the radio and into Assets/Resources/ZombieRush/Cutscene/Voice.
# The lines must say what IntroConfig.lines shows (Effects/IntroCutscene.cs); a line's `voice` names its file.
# Run from the project folder (Zombie Rush):  powershell -ExecutionPolicy Bypass -File Tools/Audio/intro_voices.ps1

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$out = Join-Path $root 'Temp\IntroVoices\raw'
New-Item -ItemType Directory -Force $out | Out-Null

$pilot = 'Mark'; $base = 'Zira'
$lines = @(
    @{ id = 'hawk_01';      voice = $pilot; rate = '1.2';  pitch = '-6%'; text = 'Haven, Hawk four-seven. Inbound.' },
    @{ id = 'haven_02';     voice = $base;  rate = '1.2';  pitch = '-2%'; text = 'Copy, Hawk. Dead in every street.' },
    @{ id = 'hawk_03_1';    voice = $pilot; rate = '1.15'; pitch = '-6%'; text = 'One replacement aboard.' },
    @{ id = 'hawk_03_2';    voice = $pilot; rate = '1.15'; pitch = '-6%'; text = 'Two replacements aboard.' },
    @{ id = 'hawk_03_3';    voice = $pilot; rate = '1.15'; pitch = '-6%'; text = 'Three replacements aboard.' },
    @{ id = 'hawk_03_4';    voice = $pilot; rate = '1.15'; pitch = '-6%'; text = 'Four replacements aboard.' },
    @{ id = 'haven_04';     voice = $base;  rate = '1.2';  pitch = '-2%'; text = "Pad's clear. Bring them in." },
    @{ id = 'hawk_05';      voice = $pilot; rate = '1.25'; pitch = '-4%'; text = 'Skids down. Go!' }
)

Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
$null = [Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType = WindowsRuntime]
$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
        $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
function Await($op, [Type]$t) { $task = $asTask.MakeGenericMethod($t).Invoke($null, @($op)); $task.Wait(-1) | Out-Null; $task.Result }

$synth = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$voices = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices
foreach ($l in $lines) {
    $v = $voices | Where-Object { $_.DisplayName -like "*$($l.voice)*" } | Select-Object -First 1
    if ($null -eq $v) { throw "Voice '$($l.voice)' is not installed (Settings > Time & language > Speech)." }
    $synth.Voice = $v
    $ssml = "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='en-US'>" +
            "<prosody rate='$($l.rate)' pitch='$($l.pitch)'>$([System.Security.SecurityElement]::Escape($l.text))</prosody></speak>"
    $stream = Await ($synth.SynthesizeSsmlToStreamAsync($ssml)) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
    $reader = New-Object Windows.Storage.Streams.DataReader($stream.GetInputStreamAt(0))
    $size = [uint32]$stream.Size
    $null = Await ($reader.LoadAsync($size)) ([uint32])
    $bytes = New-Object byte[] $size
    $reader.ReadBytes($bytes)
    [System.IO.File]::WriteAllBytes((Join-Path $out "$($l.id).wav"), $bytes)
    "wrote $($l.id).wav ($($v.DisplayName), $size bytes)"
}
$synth.Dispose()
