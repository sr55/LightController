# Light Controller (Twinkly LED Christmas Lights) ![Build](https://github.com/sr55/LightController/workflows/Build/badge.svg)

Written in C# utilising .NET Core 10

This is a basic implementation of the private API used to control the device. This is based off the documentation at [https://xled.readthedocs.io/en/latest/](https://xled-docs.readthedocs.io/en/latest/)

#### API Implemented: 
- Authentication and Verification
- Set Mode
- Set Brightness
- Status / Device Name

#### Realtime Modes:
- Send via UDP Packets. 
- Send via HTTP API

#### Light Sets Supported:
- 250 RGBW

#### Notes:
- Make sure official app is not open, and also make sure any connected servies such as Home Assistant have the plugin disabled. 


## Music-reactive Mode

Mode 1 lists the WAV files in the current working directory and prompts for a number before connecting to the lights. Place the desired files in that directory and run the demo from there; subdirectories are not searched. If no WAV files are found, the demo exits.

It analyses the selected file before playback and uses its level and detected transients at the audio output's playback position. Louder audio receives a modest brightness boost, capped at full intensity; manual intensity overrides are unchanged. It does not listen to other system audio. Output/network latency can still affect alignment; UDP normally has less overhead than HTTP. The demo switches to realtime mode after analysis, immediately before playback, to avoid the controller timing out while waiting for frames.

`UdpFrameIntervalMs` controls the minimum delay between UDP frames in the music demo and automatic mapping mode. It defaults to 80 ms when omitted, but `config.json` may override it; increase it if the controller is overloaded, or decrease it for smoother effects. The value must be positive.

`DebugMode` dumps every UDP packet and can slow frame delivery; leave it off during normal playback. 

Set `UdpProtocolVersion` to `3` for generation II lights with firmware 2.4.14 or newer; frames are sent in fragments of up to 900 bytes. Version `1` is the backward-compatible default for generation I lights and supports at most 255 LEDs.

Set `AutoDetectScenes` to `true` to analyse changes in frequency-band energy and rhythmic activity before playback and assign random palettes and effects at likely section boundaries. 
`SceneDetectionSensitivity` is a multiplier from 0.1 to 10.0: higher values detect subtler changes, while lower values require stronger changes. Its default of 1.0 preserves the original threshold. The detector still uses a minimum six-second gap between changes; subtle or gradual transitions may be missed. If no strong change is found, one scene plays throughout. Each run saves and uses a uniquely named `<music filename without extension>.generated-<guid>.txt` in the working directory, without modifying a matching manual profile. When `AutoDetectScenes` is `false` (the default if omitted), the demo requires a matching `.txt` file next to the selected WAV, such as `song.txt` for `song.wav`. If it is missing, playback fails with a file error. To reuse a generated profile, copy or rename it to match the WAV.

Scene profiles contain `seconds,palette,intensity[,effect[,led percentage]]` entries. The entry at or before the playback position applies; times use a decimal point. Three-column entries default to `Sparkle`. An intensity of `-1` or `0` follows the music; `1` to `100` overrides brightness as a percentage. The optional fifth column overrides the LED density for that scene. Density is independently randomized; the enabled set changes every 10 frames while the effects continue updating each frame. `LedPercentage` in `config.json` sets the default density as a percentage from 1 to 100, and profile entries with a fifth column override it. `EffectIntensity` scales the analysed or profile-set level from 0.1 to 3.0 and defaults to 1.25. When the level is positive, selected LEDs have a small minimum brightness, including the background of `Meter`; silence still turns all LEDs off. Effects are `Sparkle`, `Pulse`, `Chase`, and `Meter`; chase and meter follow LED string order, not physical coordinates.

Palettes: 1 white, 2 blue, 3 blue/white, 4 purple/white, 5 red/yellow, 6 warm white, 7 red/green, 8 red/white, 9 blue/cyan, 10 pink/purple, 11 orange/green, 12 red/green/gold, 13 blue/cyan/white, and 14 rainbow.

For example:

```text
0,8,-1,Pulse
20,9,-1,Chase
40,14,75,Sparkle
```

Optionally add `"BeatsPerMinute": 120` and `"BeatOffsetSeconds": 0.5` to `config.json` to align the pulse and chase to a known constant tempo and first beat. The default BPM is 0 (disabled); without it, pulses follow detected transients and chase runs at a fixed speed. BPM is not automatically detected and a fixed grid will drift if the track changes tempo. The audio-derived pulse is still active with a BPM grid.

## Thanks
- [NAudio](https://github.com/naudio/NAudio) MPL
