make a Fable.Browser.WebGPU to complement `https://github.com/fable-compiler/fable-browser` list
Perharps take some hints from `https://github.com/dotnet-websharper/WebGPU`

---

## Status (2026-12-11)

Done: package scaffolded at `src/WebGPU/` (Fable.Browser.WebGPU 0.1.0), bindings
converted from `@webgpu/types`, `dotnet build` clean, sample compiles against it
(`samples/`). See `README.md` for design notes and caveats.

Open:
- Smoke-test the Fable→JS emit in a real app (triangle example) before publishing.
- When contributing upstream: swap NuGet refs for `ProjectReference`s to `../Dom`
  and `../Event` in the fsproj, add `"WebGPU"` to `build.fsx` packages list.
- Drop the placeholder `ImageBitmap`/`OffscreenCanvas`/`VideoFrame` once
  fable-browser ships them.
