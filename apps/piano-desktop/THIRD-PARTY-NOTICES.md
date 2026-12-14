# Third-party software

Arsenal Piano and the authored instrument collection are part of Akashic Aurora,
licensed under Apache-2.0. The repository's LICENSE and NOTICE are included.

Runtime dependencies:

| Component | Version | License | Included notice |
| --- | --- | --- | --- |
| .NET / Windows Desktop runtime | 10.0.16 | MIT and third-party licenses | licenses/dotnet-LICENSE.txt; licenses/dotnet-ThirdPartyNotices.txt |
| OpenTK.GLControl | 4.0.2 | MIT | licenses/GLControl-LICENSE.md |
| OpenTK graphics, mathematics, windowing and core | 4.9.3 | MIT and third-party licenses | licenses/OpenTK-LICENSE.md; licenses/OpenTK-THIRD_PARTIES.md |
| GLFW | 3.3.8 (NuGet redist 3.3.8.39) | zlib/libpng | licenses/GLFW-LICENSE.md |
| Vortice Direct3D11, DXGI and DirectX | 3.8.3 | MIT | licenses/Vortice-Windows-LICENSE.txt |
| Vortice Mathematics | 2.1.0 | MIT | licenses/Vortice-Mathematics-LICENSE.txt |
| SharpGen Runtime and COM | 2.4.2-beta | MIT | licenses/SharpGen-LICENSE.txt |

Additional runtime dependencies:

| Component | Version | License | Included notice |
| --- | --- | --- | --- |
| Three.js scene graph, geometry and shader source | 0.186.0 | MIT | licenses/Three-LICENSE.txt |
| Microsoft ClearScript | 7.5.1.1 | MIT | licenses/ClearScript-LICENSE.txt |
| V8 and bundled dependencies | ClearScript 7.5.1.1 package | BSD and third-party licenses | licenses/V8-LICENSES.txt |
| ICU data | ClearScript 7.5.1.1 package | Unicode and third-party licenses | licenses/ICU-LICENSES.txt |
| Newtonsoft.Json | 13.0.3 | MIT | licenses/Newtonsoft-LICENSE.md |

Build-only dependencies include @napi-rs/canvas 0.1.80 (MIT; Canvas-LICENSE.txt)
and esbuild 0.25.12 (MIT; esbuild-LICENSE.md). Package locks record the precise graph.
Windows MIDI is a Windows system API. The release includes original shader source
adapted for desktop OpenGL and the original authored animation modules bundled for
V8; it does not instantiate Three's WebGLRenderer.

No external piano samples, commercial instrument models or web fonts are bundled.
Dynamic labels use Windows Segoe UI; static labels use the build host's available
font fallback. Sound comes from the MIDI output selected by the user or their
existing instrument/DAW. Native lighting is not pixel-identical to the web renderer.
