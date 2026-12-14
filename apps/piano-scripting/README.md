# Instrument scripting adapter

`V8SceneRuntime` runs the existing instrument logic without OpenGL, D3D, a window
or a MIDI device. Hosts provide a resource-opening function, `NoteEngine`, settings,
harmony and a `SceneCamera`; it returns validated scene deltas in `Piano.Core`.

The adapter keeps baked initial assets because the script's canvas shim cannot
encode initial PNG textures. `nativeInit` resets simulation state but does not
replace those assets. Live preview retains its existing execution watchdog and
full-reload recovery. A failed script frame faults the adapter: consumed buffer
versions and canvas commands cannot safely be resumed after a rejected delta.

This assembly targets `net10.0`, but that is **not an Android V8 implementation**.
Each executable must supply a compatible native ClearScript library. Current
Windows hosts reference `Microsoft.ClearScript.V8.Native.win-x64`; an Android host
needs a supported VM adapter or a native implementation of instrument simulation.

Run actual collection/transition and rejection checks without a GPU context:

```powershell
dotnet run --project apps/piano-scripting/Tests/Piano.Scripting.Tests.csproj -c Release -- apps/piano-desktop/Assets
```
