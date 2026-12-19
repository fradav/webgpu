open Fake.Core
open Fake.DotNet
open Fake.IO
open Fake.IO.Globbing.Operators
open Fake.Core.TargetOperators
open System
open System.IO

// ——— Context & paths ———
// This repository is the Fable WebGPU bindings library (src/WebGPU) plus a
// minimal getting-started sample. The demo applications and the Quarto site
// live in the playground repositories (Sites/webgpu-playground for the
// FShade.WGSL demo line, webgpu-playground-wombat for the pure-Fable twin).
let repoRoot = __SOURCE_DIRECTORY__
let solution = Path.Combine(repoRoot, "src.slnx")
let libraryProject = Path.Combine(repoRoot, "src/WebGPU/Browser.WebGPU.fsproj")
/// Everything published on nuget.org as a Fable source package.
let packProjects =
    [ libraryProject
      Path.Combine(repoRoot, "src/Wgsl/Wgsl.fsproj")
      Path.Combine(repoRoot, "src/Wgsl.Backend/Wgsl.Backend.fsproj") ]
let nupkgDir = Path.Combine(repoRoot, "nupkg")

// Initialize FAKE execution context (required for dedicated build projects).
// Array.skip 1 drops argv[0] (the Build.dll path) so -t/--target parse correctly.
Context.setExecutionContext (
    Context.RuntimeContext.Fake(
        Context.FakeExecutionContext.Create false "Build.fs" (Environment.GetCommandLineArgs() |> Array.skip 1 |> Array.toList)
    )
)

/// Run a dotnet CLI command from the repo root and fail on a non-zero exit code.
let private dotnet (command : string) (args : string) =
    Trace.log (sprintf "dotnet %s %s" command args)
    let result =
        DotNet.exec (fun p -> { p with WorkingDirectory = repoRoot }) command args
    if not result.OK then
        failwithf "dotnet %s %s failed with exit code %d" command args result.ExitCode
    result

let private version () =
    match Environment.GetEnvironmentVariable "PACK_VERSION" with
    | null | "" -> "0.1.0"
    | v -> v

// ——— Targets ———

Target.create "Clean" (fun _ ->
    dotnet "clean" (sprintf "\"%s\"" solution) |> ignore
    Trace.log "Clean done")

Target.create "BuildRelease" (fun _ ->
    dotnet "build" (sprintf "\"%s\" -c Release" solution) |> ignore
    Trace.log "BuildRelease done")

Target.create "Test" (fun _ ->
    // No test projects yet; runs any that appear under src/**.
    let tests = !!"src/**/*.Tests.fsproj" |> Seq.toList
    if tests.IsEmpty then
        Trace.log "No test projects found (src/**/*.Tests.fsproj)."
    else
        for proj in tests do
            dotnet "test" (sprintf "\"%s\" -c Debug" proj) |> ignore
    Trace.log "Test done")

/// Phase-0 spike of the 100%-Fable WGSL generator (src/Wgsl + spike/): transpile
/// with Fable and run the emitted module through deno. Kill-criterion harness,
/// see src/Wgsl/JOURNAL.md. Not wired into Default/Pack.
Target.create "Spike" (fun _ ->
    dotnet "fable" (sprintf "\"%s\" -o \"%s\"" (Path.Combine(repoRoot, "spike")) (Path.Combine(repoRoot, "build/spike")))
    |> ignore
    let proc =
        System.Diagnostics.Process.Start(
            "deno",
            sprintf "run --allow-read --allow-write \"%s\"" (Path.Combine(repoRoot, "build/spike/StarryBackgroundSpike.js")))
    proc.WaitForExit()
    if proc.ExitCode <> 0 then
        failwithf "spike run failed with exit code %d" proc.ExitCode
    // Phase-3 gate: the in-browser emission must be byte-identical to the
    // .NET oracle committed under golds/ (produced by tests/Wgsl.Golden.Tests).
    let pairs =
        [ "starry_fable.wgsl", "starry_spike.wgsl"
          "starry_build_fable.wgsl", "starry_build_spike.wgsl"
          "starry_stars_fable.wgsl", "starry_stars_spike.wgsl"
          "ocean_background_fable.wgsl", "ocean_background_spike.wgsl"
          "ocean_lines_fable.wgsl", "ocean_lines_spike.wgsl"
          "ocean_surface_fable.wgsl", "ocean_surface_spike.wgsl"
          "ocean_interior_fable.wgsl", "ocean_interior_spike.wgsl"
          "ocean_glass_fable.wgsl", "ocean_glass_spike.wgsl"
          "ocean_shafts_fable.wgsl", "ocean_shafts_spike.wgsl"
          "lsystem_build_fable.wgsl", "lsystem_build_spike.wgsl"
          "lsystem_animate_fable.wgsl", "lsystem_animate_spike.wgsl"
          "lsystem_fable.wgsl", "lsystem_spike.wgsl"
          "flower_fable.wgsl", "flower_spike.wgsl"
          "normal_fable.wgsl", "normal_spike.wgsl"
          "post_fable.wgsl", "post_spike.wgsl"
          "raytrace_fable.wgsl", "raytrace_spike.wgsl"
          "raytrace_present_fable.wgsl", "raytrace_present_spike.wgsl"
          "raytrace_hdr_fable.wgsl", "raytrace_hdr_spike.wgsl" ]
    for fableName, goldName in pairs do
        let gold = File.ReadAllText (Path.Combine(repoRoot, "golds", goldName))
        let fableOut = File.ReadAllText (Path.Combine(repoRoot, "build/spike", fableName))
        if gold <> fableOut then
            let rec firstDiff i =
                if i >= min gold.Length fableOut.Length then i else
                if gold.[i] <> fableOut.[i] then i else firstDiff (i + 1)
            let d = firstDiff 0
            failwithf "Fable emission differs from golds/%s at char %d (.NET %d chars vs Fable %d chars)" goldName d gold.Length fableOut.Length
    Trace.log "Spike done: Fable emission byte-identical to all golds/ spikes")

/// Phase-2 golden tests: the same module IR through the host FShade.WGSL
/// assembler and through the ported Wgsl.Backend assembler, byte-compared
/// (see src/Wgsl/JOURNAL.md). Requires the FShade clone checked out next to
/// this repo; not wired into Default/Test/Pack.
Target.create "Golden" (fun _ ->
    // FSHADE_ROOT overrides the default sibling-checkout location of FShade
    // (used by the publish workflow, which checks the repository out where
    // Actions puts it and passes the path here).
    let rootArg =
        match Environment.GetEnvironmentVariable "FSHADE_ROOT" with
        | null | "" -> ""
        | root -> sprintf " -p:FShadeRoot=\"%s\"" root
    dotnet "test"
        (sprintf "\"%s\"%s" (Path.Combine(repoRoot, "tests/Wgsl.Golden.Tests/Wgsl.Golden.Tests.fsproj")) rootArg)
    |> ignore
    Trace.log "Golden done")

Target.create "Pack" (fun _ ->
    let v = version ()
    if not (Directory.Exists nupkgDir) then
        Directory.CreateDirectory nupkgDir |> ignore

    for proj in packProjects do
        Trace.log (sprintf "Packing %s (version %s)" proj v)
        dotnet "pack" (
            sprintf
                "\"%s\" -c Release -o \"%s\" -p:PackageVersion=%s -p:Version=%s -p:IsPacking=true --no-build --no-restore"
                proj nupkgDir v v)
        |> ignore
    Trace.log "Pack done")

Target.create "Publish" (fun _ ->
    let source =
        match Environment.GetEnvironmentVariable "GITHUB_PACKAGES_URL" with
        | null | "" -> failwith "GITHUB_PACKAGES_URL environment variable not set"
        | v -> v

    let apiKey =
        match Environment.GetEnvironmentVariable "GITHUB_TOKEN" with
        | null | "" -> failwith "GITHUB_TOKEN environment variable not set"
        | v -> v

    Directory.GetFiles(nupkgDir, "*.nupkg")
    |> Array.iter (fun nupkg ->
        dotnet "nuget" (sprintf "push \"%s\" --source \"%s\" --api-key \"%s\" --skip-duplicate" nupkg source apiKey)
        |> ignore)
    Trace.log "Publish done")

Target.create "Default" ignore

// ——— Dependencies ———
"BuildRelease" ==> "Default" |> ignore
"BuildRelease" ==> "Pack" ==> "Publish" |> ignore
"Clean" ==> "Test" |> ignore

Target.runOrDefaultWithArguments "Default"
