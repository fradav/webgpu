# Fable.Browser.WebGPU

Fable bindings for the [WebGPU](https://www.w3.org/TR/webgpu/) browser API —
the companion package that completes the
[fable-browser](https://github.com/fable-compiler/fable-browser) family
(`Fable.Browser.WebGL`'s big-graph successor).

Bindings are converted from the canonical
[`@webgpu/types`](https://github.com/gpuweb/types) definitions, following the
fable-browser conventions: types in `Browser.Types`, values in `Browser`.

## Install

The package is published to GitHub Packages. GitHub requires authentication even
for public packages, so register the feed with a personal access token
(`read:packages`) once:

```shell
dotnet nuget add source https://nuget.pkg.github.com/fradav/index.json \
  --name github-fradav \
  --username YOUR_GITHUB_USER \
  --password YOUR_PAT

dotnet add package Fable.Browser.WebGPU
```

## Usage

```fsharp
open Fable.Core
open Fable.Core.JS
open Fable.Core.JsInterop
open Browser
open Browser.Types

// navigator.gpu is exposed as `gpu`
let init (canvas: HTMLCanvasElement) =
    task {
        let! adapter = gpu.requestAdapter()
        let! device = adapter.Value.requestDevice()

        let config = createEmpty<GPUCanvasConfiguration>
        config.device <- device
        config.format <- gpu.getPreferredCanvasFormat()
        config.alphaMode <- Some GPUCanvasAlphaMode.Opaque
        canvas.getContextWebGPU.configure config

        return device
    }
```

Descriptor objects (`GPUBufferDescriptor`, `GPUCanvasConfiguration`, …) are
plain interfaces; build them with `createEmpty` and property assignment, or an
object expression with explicit `get`/`set` members:

```fsharp
let vertexBuffer (device: GPUDevice) (data: float32[]) =
    let d = createEmpty<GPUBufferDescriptor>
    d.size <- float32 data.Length * 4. |> float
    d.usage <- GPUBufferUsage.CopySrc ||| GPUBufferUsage.Vertex
    let buffer = device.createBuffer d
    device.queue.writeBuffer(buffer, 0., !!data)
    buffer
```

`|||` combines the numeric flag constants (`GPUBufferUsage`, `GPUTextureUsage`,
`GPUShaderStage`, `GPUColorWrite`, `GPUMapMode` — all `uint32`-typed aliases).

String-enum members (formats, topologies, filters…) are `[<StringEnum>]` unions
with `RequireQualifiedAccess`, e.g. `GPUTextureFormat.Rgba8UnormSrgb`,
`GPUPrimitiveTopology.TriangleList`, `GPUFeatureName.TimestampQuery`.

## Notes & caveats

- Members of the `Browser` namespace take precedence in name conflicts; if you
  also open `Fable.Dom` canvas helpers, qualify as `Browser.getContextWebGPU`.
- `GPUBufferDescriptor.usage` and friends accept the flag aliases
  (`GPUBufferUsageFlags = uint32`), so raw `uint32` bit-or expressions are
  expected there (matching JS numbers on the wire).
- `ImageBitmap`, `OffscreenCanvas` and `VideoFrame` are minimal placeholders
  (not yet in fable-browser). Remove/rename them here once upstream catches up.
- `GPUCanvasConfigurationOut` is an alias of `GPUCanvasConfiguration` — at
  runtime its optional fields are always present after `configure`.
- The `GPUTextureUsage.TransientAttachment` flag is experimental.
- Verified with `dotnet build` (F# type checking, `netstandard2.0`) and the
  sample in `samples/`. End-to-end Fable→JS emit should be smoke-tested in a
  real app before publishing (see `TODO.md`).

## Layout

```
src/WebGPU/
├── Browser.WebGPU.Enums.fs   // string enums + scalar/flag aliases + numeric flag modules live in Api.fs
├── Browser.WebGPU.Types.fs   // dictionary + object interfaces (one file: cyclic forward refs need the single recursive namespace scope)
└── Browser.WebGPU.Api.fs     // navigator.gpu (as `gpu`), canvas extensions, GPUBufferUsage/… flag constants
samples/
└── GettingStarted.fs         // compiles against the package (dotnet build samples/Samples.fsproj)
```

When contributing to fable-browser, swap the `PackageReference`s in the fsproj
for `ProjectReference`s to `../Dom` and `../Event`, and add `"WebGPU"` to the
package list in `build.fsx` (after `WebGL`).

## Demos

Three WebGPU demos live in `demo/` and are served statically from the repository
root (the docs link into `tools/`, so the root must be the server root). The
built site is also deployed to GitHub Pages:

**<https://fradav.github.io/webgpu/>**

```shell
python3 -m http.server 8123
# http://localhost:8123/demo/index.html       waterfall
# http://localhost:8123/demo/ocean.html       ocean cube
# http://localhost:8123/demo/flower.html      flower
# http://localhost:8123/demo/docs/index.html  documentation
```

Each demo has a didactic write-up explaining the scene and every shader it uses:

| Demo | Documentation |
|------|---------------|
| Waterfall — raw WGSL and GPU physics | [`demo/docs/01-waterfall.html`](demo/docs/01-waterfall.html) |
| Ocean cube — shaders as F# quotations | [`demo/docs/02-ocean-cube.html`](demo/docs/02-ocean-cube.html) |
| Flower — procedural hatch and post-processing | [`demo/docs/03-flower.html`](demo/docs/03-flower.html) |

Only the waterfall demo keeps hand-written WGSL; the ocean cube and the flower
generate every shader from F# with FShade (`tools/ShaderGen`).

The docs are meant to be read in order and share a short WebGPU primer and glossary
in [`demo/docs/index.html`](demo/docs/index.html). Their sources are Quarto
(`demo/docs/*.qmd`); re-render them with:

```shell
quarto render demo/docs
```

## Building from source

The repo uses a [FAKE](https://fake.build/) build, with Paket for build-time
dependencies. The shader sources in `tools/ShaderGen` (F#, via `FShade.WGSL`)
are compiled as a **pre-step** that regenerates `demo/generated/*.fs` and
`demo/js/shaders/*.wgsl` before the demo is compiled and transpiled.

```shell
./build.sh                 # ShaderGen -> BuildRelease -> Fable -> Demo + Docs
./build.sh -t ShaderGen    # regenerate the shaders only
./build.sh -t Fable        # transpile the demos to demo/js
./build.sh -t Docs         # render the Quarto documentation (demo/docs)
./build.sh -t Pack         # pack the library
./build.sh -t Clean
```

The `Docs` target needs the [Quarto CLI](https://quarto.org) on `PATH`; it
renders `demo/docs/*.qmd` to HTML next to the sources.

`build.sh` selects a .NET 10 SDK, because the shader generator references
FShade, whose projects pin the .NET 10 SDK. Override it with `DOTNET_ROOT` if
needed. On Windows, use `build.cmd`.

The FAKE targets live in `Build.fs`; build-time packages are declared in the
`Build` group of `paket.dependencies`. The library, demos and samples still use
NuGet `PackageReference`; the note in the `Main` group of `paket.dependencies`
explains how to move them under Paket as well.
