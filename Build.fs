open Fake.Core
open Fake.DotNet
open Fake.IO
open Fake.IO.Globbing.Operators
open Fake.Core.TargetOperators
open System
open System.IO

// ——— Context & paths ———
let repoRoot = __SOURCE_DIRECTORY__
let solution = Path.Combine(repoRoot, "src.slnx")
let shaderGenProject = Path.Combine(repoRoot, "tools/ShaderGen/ShaderGen.fsproj")
let demoProject = Path.Combine(repoRoot, "demos/OceanCube.fsproj")
let waterProject = Path.Combine(repoRoot, "demos/WaterDemo.fsproj")
let flowerProject = Path.Combine(repoRoot, "demos/FlowerDemo.fsproj")
let lsystemProject = Path.Combine(repoRoot, "demos/LSystemDemo.fsproj")
let raytraceProject = Path.Combine(repoRoot, "demos/RaytraceDemo.fsproj")
let starryProject = Path.Combine(repoRoot, "demos/StarryDemo.fsproj")
let poststackProject = Path.Combine(repoRoot, "demos/PoststackDemo.fsproj")
let libraryProject = Path.Combine(repoRoot, "src/WebGPU/Browser.WebGPU.fsproj")
let fshadeWgslProject =
    Path.GetFullPath(Path.Combine(repoRoot, "../FShade/src/Libs/FShade.WGSL/FShade.WGSL.fsproj"))
let siteDir = Path.Combine(repoRoot, "_site")
let demoJsDir = Path.Combine(siteDir, "demos/js")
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

/// Run an external tool from the repo root and fail on a non-zero exit code.
let private run (exe : string) (args : string) =
    Trace.log (sprintf "%s %s" exe args)
    try
        let psi = System.Diagnostics.ProcessStartInfo(exe, args)
        psi.WorkingDirectory <- repoRoot
        psi.UseShellExecute <- false
        let p = System.Diagnostics.Process.Start psi
        p.WaitForExit()
        if p.ExitCode <> 0 then
            failwithf "%s %s failed with exit code %d" exe args p.ExitCode
    with :? System.ComponentModel.Win32Exception ->
        failwithf "could not start '%s'. Is it installed and on PATH?" exe

/// Copy a directory recursively, skipping .NET build artifacts.
let rec private copyDir (src : string) (dst : string) =
    Directory.CreateDirectory dst |> ignore
    for f in Directory.GetFiles src do
        File.Copy(f, Path.Combine(dst, Path.GetFileName f), true)
    for d in Directory.GetDirectories src do
        let name = Path.GetFileName d
        if name <> "bin" && name <> "obj" then
            copyDir d (Path.Combine(dst, name))

let private version () =
    match Environment.GetEnvironmentVariable "PACK_VERSION" with
    | null | "" -> "0.1.0"
    | v -> v

// ——— Targets ———

Target.create "Clean" (fun _ ->
    dotnet "clean" (sprintf "\"%s\"" solution) |> ignore
    Trace.log "Clean done")

Target.create "ShaderGen" (fun _ ->
    // Pre-step: regenerate demos/generated/*.fs and _site/demos/js/shaders/*.wgsl from
    // the F# shader sources in tools/ShaderGen (via FShade.WGSL).
    // The generated files are committed, so a standalone checkout (CI) without
    // the sibling FShade repository can still build the demos.
    if File.Exists fshadeWgslProject then
        dotnet "run" (sprintf "--project \"%s\" -- demos" shaderGenProject) |> ignore
        Trace.log "ShaderGen done"
    else
        Trace.log
            "Skipping ShaderGen: sibling FShade checkout not found. Using the committed demos/generated/*.fs and _site/demos/js/shaders/*.wgsl.")

Target.create "BuildRelease" (fun _ ->
    dotnet "build" (sprintf "\"%s\" -c Release" solution) |> ignore
    Trace.log "BuildRelease done")

Target.create "Fable" (fun _ ->
    dotnet "fable" (sprintf "\"%s\" -o \"%s\"" demoProject demoJsDir) |> ignore
    dotnet "fable" (sprintf "\"%s\" -o \"%s\"" waterProject demoJsDir) |> ignore
    dotnet "fable" (sprintf "\"%s\" -o \"%s\"" flowerProject demoJsDir) |> ignore
    dotnet "fable" (sprintf "\"%s\" -o \"%s\"" lsystemProject demoJsDir) |> ignore
    dotnet "fable" (sprintf "\"%s\" -o \"%s\"" raytraceProject demoJsDir) |> ignore
    dotnet "fable" (sprintf "\"%s\" -o \"%s\"" starryProject demoJsDir) |> ignore
    dotnet "fable" (sprintf "\"%s\" -o \"%s\"" poststackProject demoJsDir) |> ignore
    Trace.log "Fable done")

Target.create "Docs" (fun _ ->
    // Assemble the complete site in _site/:
    //   _site/          - Quarto docs (index.html, chapters, img/, site_libs/)
    //   _site/demos/    - demo pages, Fable output (js/), vendor/, assets/
    //   _site/tools/    - ShaderGen sources, linked from the docs
    let siteDemos = Path.Combine(siteDir, "demos")
    Directory.CreateDirectory siteDemos |> ignore
    for f in Directory.GetFiles(Path.Combine(repoRoot, "demos/site")) do
        File.Copy(f, Path.Combine(siteDemos, Path.GetFileName f), true)
    copyDir (Path.Combine(repoRoot, "demos/site/vendor")) (Path.Combine(siteDemos, "vendor"))
    copyDir (Path.Combine(repoRoot, "demos/site/assets")) (Path.Combine(siteDemos, "assets"))
    for f in Directory.GetFiles(Path.Combine(repoRoot, "demos"), "*.fs") do
        File.Copy(f, Path.Combine(siteDemos, Path.GetFileName f), true)
    copyDir (Path.Combine(repoRoot, "tools/ShaderGen")) (Path.Combine(siteDir, "tools/ShaderGen"))
    run "quarto" "render demos/docs"
    Trace.log "Docs done")

Target.create "Test" (fun _ ->
    // No test projects yet; runs any that appear under src/**.
    let tests = !!"src/**/*.Tests.fsproj" |> Seq.toList
    if tests.IsEmpty then
        Trace.log "No test projects found (src/**/*.Tests.fsproj)."
    else
        for proj in tests do
            dotnet "test" (sprintf "\"%s\" -c Debug" proj) |> ignore
    Trace.log "Test done")

Target.create "Pack" (fun _ ->
    let v = version ()
    if not (Directory.Exists nupkgDir) then
        Directory.CreateDirectory nupkgDir |> ignore

    Trace.log (sprintf "Packing %s (version %s)" libraryProject v)
    dotnet "pack" (
        sprintf
            "\"%s\" -c Release -o \"%s\" -p:PackageVersion=%s -p:Version=%s -p:IsPacking=true --no-build --no-restore"
            libraryProject nupkgDir v v)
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

Target.create "Demo" ignore
Target.create "Default" ignore

// ——— Dependencies ———
// ShaderGen must run before the demo projects are compiled (they include the
// generated F# shader modules) and before Fable emits JS. Docs assembles the
// static demo pages and renders the Quarto site into _site/.
"ShaderGen" ==> "BuildRelease" ==> "Fable" ==> "Docs" ==> "Demo" |> ignore
"Demo" ==> "Default" |> ignore
"BuildRelease" ==> "Pack" ==> "Publish" |> ignore
"Clean" ==> "Test" |> ignore

Target.runOrDefaultWithArguments "Default"
