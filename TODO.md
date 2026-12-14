make a Fable.Browser.WebGPU to complement `https://github.com/fable-compiler/fable-browser` list
Perharps take some hints from `https://github.com/dotnet-websharper/WebGPU`

---

## Status (2026-12-12)

Done:
- package at `src/WebGPU/` (Fable.Browser.WebGPU 0.1.0), bindings converted from
  `@webgpu/types`
- five demos run in Safari/WebGPU; every demo except the waterfall generates
  every shader with FShade, the waterfall stays raw WGSL **by design** (it is
  the reference implementation and is not part of the conversion)
- GPU L-system demo: the grammar expansion, turtle and per-frame wind/growth
  animation run in compute shaders; the sliders only update uniforms
  (`demos/LSystemDemo.fs`, `tools/ShaderGen/LSystem.fs`)
- software ray-tracing demo: one ray per pixel in a compute shader, with shadow
  rays and iterative reflections (`demos/RaytraceDemo.fs`,
  `tools/ShaderGen/Raytrace.fs`)
- WebGPU has no geometry/tessellation/ray-tracing stages. The FShade WGSL
  backend rejects geometry and tessellation shaders with actionable messages;
  ray tracing is demonstrated through compute shaders instead
- F#-first WebGPU course chapter ported to the `{fable}` Quarto engine
  (`quarto-engines/fable-engine/fable/webgpu.qmd`): live Fable cells and
  FShade-generated vertex, fragment and compute shaders (Game of Life)
- FShade WGSL backend now compiles compute shaders (`@compute`,
  `@workgroup_size`, compute builtins, `barrier()`, `allocateShared`); the
  Quarto chapter uses it for the Game of Life simulation
- GitHub repository: <https://github.com/fradav/webgpu>
- GitHub Actions: CI (build + Fable + pack), package publish to GitHub Packages
  on `v*` tags, Pages deployment
- published `Fable.Browser.WebGPU 0.1.0` on GitHub Packages
- demos and docs live at <https://fradav.github.io/webgpu/>
- FShade WGSL backend merged upstream: <https://github.com/krauthaufen/FShade/pull/41>
  (maintainer revisions: backend independent of FShade.GLSL, type-driven
  intrinsics, own sampler splitting, Dawn-validated tests; integrated and the
  demos re-verified against the merged code)

Open:
- upstream contribution to fable-browser: swap NuGet refs for `ProjectReference`s
  to `../Dom` and `../Event` in the fsproj, add `"WebGPU"` to `build.fsx`
  packages list.
- drop the placeholder `ImageBitmap`/`OffscreenCanvas`/`VideoFrame` once
  fable-browser ships them.
- optionally publish the package to nuget.org in addition to GitHub Packages.

---

## Status (2026-12-13)

Done:
- Poststack demo accepted: an HDR effects rack over the raytracer where an
  `Effect.compose`-fused multi-effect fragment chain is benchmarked against
  hand-rolled ping-pong composition from the *same* F# effect sources. Modes:
  fused / ping-pong rgba16f / ping-pong rgba8, chain length 0..9, GPU times via
  `timestamp-query`, banding magnifier, merged-uniform byte-map panel.
- Poststack build-out finished (`demos/PoststackDemo.fs`,
  `tools/ShaderGen/Poststack.fs`):
  - the ray tracer now writes linear HDR radiance; a separate
    `presentHdrFragment` copy pass feeds the chain, and the standalone page
    keeps its look with its own tone-map present pass
  - nine effects (pixelate, bloom, grade, tonemap, chroma, scanlines, vignette,
    grain, dither), 20 fused prefix variants (`poststack-0-0` ..
    `poststack-1-9`) and nine single-effect modules for ping-pong
  - the host drives all variants from the reflected metadata (bindings, buffer
    sizes, field offsets), rebuilds the byte-map panel per variant, resolves
    two timestamps per pass, and offers a 4x pixelated zoom
  - `chroma` applies its offsets relative to the centre sample, so grade/tone
    map/bloom survive the fused chain; the reorder toggle now changes the fused
    image at full chain length
  - verification: chain 0 is identical in all modes; full chain fused differs
    from ping-pong; 8-bit intermediates keep ~166 green levels vs ~237 for 16f
    in the test scene
- fs+fs composition prototype verified (`tools/ShaderGen/Poststack.fs`):
  `Effect.compose` folds the rack into one `fs_main`, threads Colors through
  registers (no intermediate texture), and merges the `uniform?Post` fields
  into a single reflected UBO with byte offsets.
- Starry-night demo: Nottale-inspired fractal star distribution (`D`, `r₀`/`r₁`
  transition scales, log-periodic harmonic, Big Bang horizon, Olbers-integral
  HUD) with a K41 swirl; compute generation and the sky/star passes are all
  FShade-generated (`demos/StarryDemo.fs`, `tools/ShaderGen/Starry.fs`).

Open:
- prototype gotchas, port to FShade docs / AGENTS "Common Failures":
  - composed fragment effects must carry the color semantic under the
    render-target output name (`"Colors"`); any other name makes the linker
    pass the target straight through and the optimizer deletes the effect
    bodies silently (tell: uniforms missing from the emitted layout log)
  - record types constructed inside FShade quotations must not be `[<Struct>]`
    (FS3155 in ShaderGen)

## Manually added items 
- [x] `/Users/fradav/Documents/Dev/dotnet/F#/webgpu/_site/img/starry.png` desktop screenshot not of the demo
- [x] `/Users/fradav/Documents/Dev/dotnet/F#/webgpu/_site/img/flower.png`
`/Users/fradav/Documents/Dev/dotnet/F#/webgpu/_site/img/ocean-cube.png`, better framing around the flower, remove the lil-ui
- [x] main index.qmd, use a quarto grid listing with vignettes for the demos
- [x] Starry night, with the turbulence paramater, stars are moving very unaturraly fast. Either use this parameter with no orbital rotation to explain something like "stars moving in a very time accelerated fashion ~ 1 million year/second, to scale time"
- [x] (poststack and raytracer) the checker board in raytracer and poststack demos got very ugly artifacts near the horizon, unbearable when moving (orbital)
- [x] (poststack) add a fov, bokeh, cellshading effects to poststack
- [ ] (poststack) add the possibility to reorganize the order of shaders in the ui
- [ ] (poststack and raytracer) better bouncing physics, not realistic currently
- [x] (poststack) I really like the pixelate effect, is it possible to make it like like rough brushstrokes, when several "pixel" are linked together ?
- [ ] (raytracer) add radiosity
- [x] starry night : stars are not very differentiated, three or two sized points, they should have different halos and size, as they are from different distance, lighting power and light emmiting sphere radius
- [x] starry night : remove the default turbulent move of the stars, so that it should just like a sky with fixed stars, but enable the turbulent move in the UI

### Manual items — what was done (2026-12-13, later)

- **Starry PSF**: sub-pixel Gaussian core (σ ≈ 0.3–0.4 device px), a two-scale
  halo, and thin spikes on the brightest stars only; the star quad half-width is
  `max 4 (3.5σ, 3σ_halo, 3σ_outer, 3L_spike)` so the widest wing is not clipped.
  Stars now read as pinpoints instead of saturated disks.
- **Starry time scale**: the K41 swirl temporal frequencies were divided by 4
  (a swirl period is ~80 s) and the HUD now reads `time-lapse 1 s ≈ 10⁶ yr`;
  the chapter explains the convention.
- **Checkerboard**: `hitPlane` box-filters the two square waves with the pixel
  footprint (`t · pixelAngle / |rd.y|`), so the checker fades to its average
  0.39 before it can alias near the horizon. Verified in both the raytracer
  and poststack pages.
- **Poststack**: added `fov` (lens warp), `bokeh` (12-tap bright-weighted disc
  blur) and `cellshading` (posterised luminance + relative-gradient outline).
  The rack is now 12 effects, 26 fused variants (`order * 13 + chain`), 12
  single-effect modules; full `Post` UBO is 88 bytes. `fov` and `bokeh` use the
  same difference form as `chroma`, so they preserve upstream effects in the
  fused chain.
- **Raytracer regression fix**: the HDR split moved `exposure` into the present
  shader's UBO, but `RaytraceDemo.fs` still wrote it to the trace UBO (where
  the optimizer had dropped it), so the frame loop threw and the canvas kept
  the previous page. Exposure is now written to `presentData`.
- **Docs images**: recaptured `starry`, `raytrace`, `poststack`, `flower` and
  `ocean-cube` from the live demos with the GUI and the macOS automation
  banner removed (screen-region capture starting below the banner);
  `index.qmd` is now a 3-column Quarto grid listing with the seven vignettes.
- **Starry default**: the K41 turbulence now starts at 0, so the stars stay
  fixed relative to each other; the **turbulence (K41)** slider turns the swirl
  on. The sky instead turns about a fixed celestial pole like the night sky —
  a **sky rotation (°/s)** slider (default 0.25, ≈60× the sidereal 15°/h, one
  turn in ~24 min; 0–2 range), applied to the stars and the background with a
  host-wrapped angle. Auto-orbit keeps its 0.25 default, so the page also has
  a slow camera drift. The chapter's hero image is the calm sky, and §3 keeps
  the swirl as a second figure plus a sidereal-rotation subsection.
- **Poststack brush**: the `pixelate` effect can now chain its cells into
  rough brush dabs. A smooth value-noise field sets a stroke direction that
  neighbouring cells share, `brushLength` elongates the cells along it, and a
  second noise warps both cell coordinates so the stroke sides are wavy and the
  ends ragged; a per-cell hash jitters the sample along the stroke. `brush = 0`
  reduces exactly to the old square pixelate. Three new sliders (brush strokes,
  stroke length, stroke roughness) and three `Post` fields (UBO 88 → 104
  bytes).
- **Star-to-star differentiation**: the core stays a sub-pixel point for every
  star (σ 0.30–0.39 device px); a hash-based physical-radius class and the
  brightness set a two-scale halo — a compact inner glow (σ 0.4–3 px, amplitude
  0.03–0.4 of the core) and a faint wide wing (σ up to 7.5 px, amplitude
  0.01–0.1) — so stars have different wings but never become disks. The
  inverse-square radiance is compressed (`2.5·flux/(2.5+flux)`) before the PSF,
  otherwise the nearest stars saturate their whole halo into a white disk.
  Spikes remain on the brightest stars only. A **halo strength** slider (0–3,
  default 1, `haloGain` uniform) scales both halo amplitudes live.
