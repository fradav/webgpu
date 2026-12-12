make a Fable.Browser.WebGPU to complement `https://github.com/fable-compiler/fable-browser` list
Perharps take some hints from `https://github.com/dotnet-websharper/WebGPU`

---

## Status (2026-12-12)

Done:
- package at `src/WebGPU/` (Fable.Browser.WebGPU 0.1.0), bindings converted from
  `@webgpu/types`
- three demos run in Safari/WebGPU; ocean-cube and flower generate every shader
  with FShade, the waterfall stays raw WGSL
- GitHub repository: <https://github.com/fradav/webgpu>
- GitHub Actions: CI (build + Fable + pack), package publish to GitHub Packages
  on `v*` tags, Pages deployment
- published `Fable.Browser.WebGPU 0.1.0` on GitHub Packages
- demos and docs live at <https://fradav.github.io/webgpu/>
- FShade WGSL backend PR: <https://github.com/krauthaufen/FShade/pull/41>

Open:
- upstream contribution to fable-browser: swap NuGet refs for `ProjectReference`s
  to `../Dom` and `../Event` in the fsproj, add `"WebGPU"` to `build.fsx`
  packages list.
- drop the placeholder `ImageBitmap`/`OffscreenCanvas`/`VideoFrame` once
  fable-browser ships them.
- optionally publish the package to nuget.org in addition to GitHub Packages.
