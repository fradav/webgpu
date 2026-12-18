/// Spike runner: assemble the whole starry scene (background + build compute
/// pass + star pass) through the ported backend. This is the phase-3 gate:
/// the generator (DSL builders + assembler) must run under Fable and emit
/// byte-identical WGSL to the .NET oracle. The runner writes each module text
/// next to the other spike artifacts; the -t Spike target byte-compares them
/// against the committed golds/ produced by tests/Wgsl.Golden.Tests.
///
/// Run (from webgpu/): dotnet run --project Build.fsproj -- -t Spike
module StarryBackgroundSpike

open Wgsl

#if FABLE_COMPILER
[<Fable.Core.Emit("Deno.writeTextFileSync($0, $1)")>]
let private writeText (path : string) (text : string) : unit = failwith "native"
#else
let private writeText (path : string) (text : string) : unit =
    System.IO.File.WriteAllText(path, text)
#endif

/// Assemble one builder, print its shape and write the WGSL next to the
/// other spike artifacts. Returns entry/uniform/char counts for the summary.
let private runOne (name : string) (gold : string) (build : unit -> CModule) =
    let built = build ()
    let shader = Wgsl.Backend.Assemble.assemble Wgsl.Backend.Config.defaultConfig built
    let wgsl = shader.code
    writeText gold wgsl

    let entryCount =
        built.values
        |> List.filter (fun v -> match v with CEntryDef _ -> true | _ -> false)
        |> List.length

    printfn "%-14s ok: entries=%d uniforms=%d wgsl_chars=%d"
        name entryCount (List.length built.uniforms) wgsl.Length

runOne "background" "build/spike/starry_fable.wgsl" StarryBackground.buildStarryBackground
runOne "build"      "build/spike/starry_build_fable.wgsl" StarryBuild.buildStarryBuild
runOne "stars"      "build/spike/starry_stars_fable.wgsl" StarryStars.buildStarryStars
runOne "ocean-bg"   "build/spike/ocean_background_fable.wgsl" OceanShaders.buildBackground
runOne "ocean-line" "build/spike/ocean_lines_fable.wgsl" OceanShaders.buildLines
runOne "ocean-surf" "build/spike/ocean_surface_fable.wgsl" OceanShaders.buildSurface
runOne "ocean-int"  "build/spike/ocean_interior_fable.wgsl" OceanShaders.buildInterior
runOne "ocean-glass" "build/spike/ocean_glass_fable.wgsl" OceanShaders.buildGlass
runOne "ocean-shaft" "build/spike/ocean_shafts_fable.wgsl" OceanShaders.buildShafts
runOne "lsys-build" "build/spike/lsystem_build_fable.wgsl" LSystemShaders.buildLSystemBuild
runOne "lsys-animate" "build/spike/lsystem_animate_fable.wgsl" LSystemShaders.buildLSystemAnimate
runOne "lsys-render" "build/spike/lsystem_fable.wgsl" LSystemShaders.buildLSystem
runOne "flower" "build/spike/flower_fable.wgsl" FlowerShaders.buildFlower
runOne "normal" "build/spike/normal_fable.wgsl" FlowerShaders.buildNormal
runOne "post" "build/spike/post_fable.wgsl" FlowerShaders.buildPost
runOne "raytrace" "build/spike/raytrace_fable.wgsl" RaytraceShaders.buildRaytrace
runOne "ray-present" "build/spike/raytrace_present_fable.wgsl" RaytraceShaders.buildPresent
runOne "ray-hdr" "build/spike/raytrace_hdr_fable.wgsl" RaytraceShaders.buildPresentHdr
