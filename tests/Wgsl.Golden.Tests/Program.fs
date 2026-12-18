/// Phase-2 golden tests: the same module IR hand-built once as
/// FShade.Imperative AST (emitted by the host FShade.WGSL assembler, called
/// through reflection because the Assemble module is internal) and once as
/// Wgsl.Ast (emitted by the ported assembler). Both texts must be
/// byte-identical. Fixtures obey the entry-naming contract D10: the host
/// spells the stage in EntryDecoration.Stages with the bare name "main",
/// the port carries it in the cEntryName prefix ("vs_main"/"fs_main").
module WgslGolden

open Expecto
open System
open System.Reflection

// ---------------------------------------------------------------------------
// host side: FShade.Imperative IR + internal FShade.WGSL Assemble.assemble
// ---------------------------------------------------------------------------
module Host =
    open FShade
    open FShade.Imperative

    let f32 = CType.CFloat 32
    let u32 = CType.CInt(false, 32)
    let vec2 = CType.CVector(f32, 2)
    let vec4 = CType.CVector(f32, 4)

    let v (x : float) = CValue(f32, CLiteral.CFractional x)

    let param (t : CType) (n : string) (sem : string) : CEntryParameter =
        {
            cParamType = t
            cParamName = n
            cParamSemantic = sem
            cParamDecorations = Set.empty
        }

    let uniform (n : string) (t : CType) : CUniform =
        {
            cUniformType = t
            cUniformName = n
            cUniformDecorations = []
            cUniformBuffer = None
        }

    let moduleOf (values : list<CValueDef>) : CModule =
        { cuserData = null; types = []; values = values }

    let stages (p : ShaderStage option) (s : ShaderStage) (n : ShaderStage option) =
        EntryDecoration.Stages(ShaderStageDescription.Graphics { prev = p; self = s; next = n })

    /// Fixture 1: uniform block, builtin vertex input, written varyings that
    /// the fragment stage consumes (vertexOutputs location path), swizzles.
    let trivial () : CModule =
        moduleOf [
            CUniformDef [ uniform "time" f32 ]
            CEntryDef {
                cEntryName = "main"
                cInputs = [ param u32 "vi" "VertexId" ]
                cOutputs = [ param vec4 "pos" "Positions"; param vec2 "ndc" "Ndc" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    CSequential [
                        CWriteOutput("Positions", None,
                            CRExpr(CNewVector(vec4, [ v 0.0; v 0.0; v 0.0; v 1.0 ])))
                        CWriteOutput("Ndc", None,
                            CRExpr(CNewVector(vec2, [ v 0.5; v -0.5 ])))
                    ]
                cDecorations = [ stages None ShaderStage.Vertex (Some ShaderStage.Fragment) ]
            }
            CEntryDef {
                cEntryName = "main"
                cInputs = [ param vec2 "ndc" "Ndc" ]
                cOutputs = [ param vec4 "col" "out_color" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    let ndc = CReadInput(ParameterKind.Input, vec2, "Ndc", None)
                    CSequential [
                        CDeclare({ name = "c"; ctype = vec4 },
                            Some(CRExpr(CNewVector(vec4, [
                                CVecSwizzle(f32, ndc, CVecComponent.x)
                                CVecSwizzle(f32, ndc, CVecComponent.y)
                                CReadInput(ParameterKind.Uniform, f32, "time", None)
                                v 1.0
                            ]))))
                        CWriteOutput("out_color", None, CRExpr(CVar { name = "c"; ctype = vec4 }))
                    ]
                cDecorations = [ stages (Some ShaderStage.Vertex) ShaderStage.Fragment None ]
            }
        ]

    /// Fixture 2: module-level function called from an entry (function
    /// emission, CCall argument order, arithmetic operators).
    let arith () : CModule =
        let sig_ =
            {
                name = "muladd"
                returnType = f32
                parameters =
                    [|
                        { name = "a"; ctype = f32; modifier = CParameterModifier.In }
                        { name = "b"; ctype = f32; modifier = CParameterModifier.In }
                    |]
            }

        let body =
            CSequential [
                CReturnValue(
                    CAdd(f32,
                        CMul(f32, CVar { name = "a"; ctype = f32 }, CVar { name = "b"; ctype = f32 }),
                        CVar { name = "a"; ctype = f32 }))
            ]

        moduleOf [
            CUniformDef [ uniform "time" f32 ]
            CFunctionDef(sig_, body)
            CEntryDef {
                cEntryName = "main"
                cInputs = []
                cOutputs = [ param vec4 "col" "out_color" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    CSequential [
                        CDeclare({ name = "f"; ctype = f32 },
                            Some(CRExpr(CCall(sig_,
                                [|
                                    CReadInput(ParameterKind.Uniform, f32, "time", None)
                                    v 2.0
                                |]))))
                        CWriteOutput("out_color", None,
                            CRExpr(CNewVector(vec4, [
                                CVar { name = "f"; ctype = f32 }
                                CVar { name = "f"; ctype = f32 }
                                CVar { name = "f"; ctype = f32 }
                                v 1.0
                            ])))
                    ]
                cDecorations = [ stages None ShaderStage.Fragment None ]
            }
        ]

    /// Fixture 3: named intrinsic call + if statement over outputs.
    let intrinsicOps () : CModule =
        let time = CReadInput(ParameterKind.Uniform, f32, "time", None)
        let clamp =
            CCallIntrinsic(f32,
                { intrinsicName = "clamp"; tag = null; arguments = None; additional = null; isSamplerFunction = false },
                [| time; v 0.0; v 1.0 |])

        moduleOf [
            CUniformDef [ uniform "time" f32 ]
            CEntryDef {
                cEntryName = "main"
                cInputs = []
                cOutputs = [ param vec4 "col" "out_color" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    CSequential [
                        CDeclare({ name = "c"; ctype = f32 }, Some(CRExpr clamp))
                        CWriteOutput("out_color", None,
                            CRExpr(CNewVector(vec4, [
                                CVar { name = "c"; ctype = f32 }
                                CVar { name = "c"; ctype = f32 }
                                CVar { name = "c"; ctype = f32 }
                                v 1.0
                            ])))
                        CIfThenElse(
                            CLess(CVar { name = "c"; ctype = f32 }, v 0.5),
                            CWriteOutput("out_color", None,
                                CRExpr(CNewVector(vec4, [ v 0.0; v 0.0; v 0.0; v 1.0 ]))),
                            CNop)
                    ]
                cDecorations = [ stages None ShaderStage.Fragment None ]
            }
        ]

    /// Fixture 4: for loop over an accumulator, switch on an integer uniform,
    /// matrix uniform through CMulMatVec, discard statement, vec3 normalize.
    let flow () : CModule =
        let i32 = CType.CInt(true, 32)
        let vec3 = CType.CVector(f32, 3)
        let mat44 = CType.CMatrix(f32, 4, 4)
        let k = { name = "k"; ctype = i32 }
        let acc = { name = "acc"; ctype = f32 }
        let iv (x : int) = CValue(i32, CLiteral.CIntegral(int64 x))

        moduleOf [
            CUniformDef [
                uniform "time" f32
                uniform "mode" i32
                uniform "m" mat44
            ]
            CEntryDef {
                cEntryName = "main"
                cInputs = []
                cOutputs = [ param vec4 "col" "out_color" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    let time = CReadInput(ParameterKind.Uniform, f32, "time", None)
                    let mode = CReadInput(ParameterKind.Uniform, i32, "mode", None)
                    let m = CReadInput(ParameterKind.Uniform, mat44, "m", None)
                    CSequential [
                        CDeclare(acc, Some(CRExpr(v 0.0)))
                        CFor(
                            CDeclare(k, Some(CRExpr(iv 0))),
                            CLequal(CVar k, iv 3),
                            CIncrement(true, CLVar k),
                            CWrite(CLVar acc, CAdd(f32, CVar acc, time)))
                        CSwitch(mode, [| (CLiteral.CIntegral 0L,
                            CWriteOutput("out_color", None,
                                CRExpr(CNewVector(vec4, [ CVar acc; v 0.0; v 0.0; v 1.0 ]))));
                            (CLiteral.CIntegral 1L,
                            CWriteOutput("out_color", None,
                                CRExpr(CNewVector(vec4, [ time; time; time; v 1.0 ])))) |])
                        CIfThenElse(
                            CLess(CVar acc, v 0.0),
                            CDo(CCallIntrinsic(CType.CVoid,
                                { intrinsicName = "discard"; tag = null; arguments = None; additional = null; isSamplerFunction = false },
                                [||])),
                            CNop)
                        CDeclare({ name = "p"; ctype = vec4 },
                            Some(CRExpr(CMulMatVec(vec4, m,
                                CNewVector(vec4, [ CVar acc; v 1.0; v 0.0; v 1.0 ])))))
                        CDeclare({ name = "n"; ctype = vec3 },
                            Some(CRExpr(CCallIntrinsic(vec3,
                                { intrinsicName = "normalize"; tag = null; arguments = None; additional = null; isSamplerFunction = false },
                                [| CVecSwizzle(vec3, CVar { name = "p"; ctype = vec4 }, CVecComponent.xyz) |]))))
                        CWriteOutput("out_color", None,
                            CRExpr(CNewVector(vec4, [
                                CVecSwizzle(f32, CVar { name = "n"; ctype = vec3 }, CVecComponent.x)
                                CVecSwizzle(f32, CVar { name = "n"; ctype = vec3 }, CVecComponent.y)
                                CVecSwizzle(f32, CVar { name = "n"; ctype = vec3 }, CVecComponent.z)
                                v 1.0
                            ])))
                    ]
                cDecorations = [ stages None ShaderStage.Fragment None ]
            }
        ]

    /// Fixture 6 (D14): compute entry with a workgroup size, a runtime-sized
    /// storage buffer written through globalInvocationId indexing and read
    /// back through the storage expression path, an f32 uniform guarding the
    /// write. Host shape: CPointer storage type, no BufferAccess decoration
    /// (host default read_write), Stages Compute + LocalSize decorations.
    let computeStorage () : CModule =
        let i32 = CType.CInt(true, 32)
        let vec3 = CType.CVector(f32, 3)
        let vec3i32 = CType.CVector(i32, 3)
        let ptrVec3 = CType.CPointer(CPointerModifier.None, vec3)

        let op (name : string) (t : CType) (args : CExpr[]) =
            CCallIntrinsic(t, { intrinsicName = name; tag = null; arguments = None; additional = null; isSamplerFunction = false }, args)

        let gid = op "globalInvocationId" vec3i32 [||]
        let ivar = CVar { name = "i"; ctype = i32 }

        moduleOf [
            CUniformDef [
                uniform "count" f32
                { uniform "data" ptrVec3 with cUniformBuffer = Some "StorageBuffer" }
            ]
            CEntryDef {
                cEntryName = "main"
                cInputs = []
                cOutputs = []
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    CSequential [
                        CDeclare({ name = "i"; ctype = i32 },
                            Some(CRExpr(CVecSwizzle(i32, gid, CVecComponent.x))))
                        CIfThenElse(
                            CLess(ivar, CConvert(i32, CReadInput(ParameterKind.Uniform, f32, "count", None))),
                            CWrite(
                                CLInput(ParameterKind.Uniform, vec3, "data", Some ivar),
                                CNewVector(vec3, [
                                    CAdd(f32,
                                        CVecSwizzle(f32,
                                            CReadInput(ParameterKind.Uniform, vec3, "data", Some ivar),
                                            CVecComponent.x),
                                        v 1.0)
                                    v 2.0
                                    CConvert(f32, ivar)
                                ])),
                            CNop)
                    ]
                cDecorations =
                    [
                        EntryDecoration.Stages ShaderStageDescription.Compute
                        EntryDecoration.LocalSize(Aardvark.Base.V3i(64, 1, 1))
                    ]
            }
        ]

// ---------------------------------------------------------------------------
// port side: Wgsl.Ast IR, same structure (minus the pruned decoration fields)
// ---------------------------------------------------------------------------
module Port =
    open Wgsl

    let f32 = CType.f32
    let u32 = CType.u32
    let vec2 = CType.vec2
    let vec4 = CType.vec4

    let v (x : float) = CValue(f32, CLiteral.CFractional x)

    let param (t : CType) (n : string) (sem : string) : CEntryParameter =
        { cParamType = t; cParamName = n; cParamSemantic = sem }

    let uniform (n : string) (t : CType) : CUniform =
        { cUniformType = t; cUniformName = n; cUniformBuffer = None; cUniformAccess = None }

    let moduleOf (values : list<CValueDef>) : CModule =
        { types = []; values = values }

    let trivial () : CModule =
        moduleOf [
            CUniformDef [ uniform "time" f32 ]
            CEntryDef {
                cEntryName = "vs_main"
                cInputs = [ param u32 "vi" "VertexId" ]
                cOutputs = [ param vec4 "pos" "Positions"; param vec2 "ndc" "Ndc" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    CSequential [
                        CWriteOutput("Positions", None,
                            CRExpr(CNewVector(vec4, [ v 0.0; v 0.0; v 0.0; v 1.0 ])))
                        CWriteOutput("Ndc", None,
                            CRExpr(CNewVector(vec2, [ v 0.5; v -0.5 ])))
                    ]
                cDecorations = []
            }
            CEntryDef {
                cEntryName = "fs_main"
                cInputs = [ param vec2 "ndc" "Ndc" ]
                cOutputs = [ param vec4 "col" "out_color" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    let ndc = CReadInput(ParameterKind.Input, vec2, "Ndc", None)
                    CSequential [
                        CDeclare({ name = "c"; ctype = vec4 },
                            Some(CRExpr(CNewVector(vec4, [
                                CVecSwizzle(f32, ndc, CVecComponent.x)
                                CVecSwizzle(f32, ndc, CVecComponent.y)
                                CReadInput(ParameterKind.Uniform, f32, "time", None)
                                v 1.0
                            ]))))
                        CWriteOutput("out_color", None, CRExpr(CVar { name = "c"; ctype = vec4 }))
                    ]
                cDecorations = []
            }
        ]

    let arith () : CModule =
        let sig_ =
            {
                name = "muladd"
                returnType = f32
                parameters =
                    [|
                        { name = "a"; ctype = f32; modifier = CParameterModifier.In }
                        { name = "b"; ctype = f32; modifier = CParameterModifier.In }
                    |]
            }

        let body =
            CSequential [
                CReturnValue(
                    CAdd(f32,
                        CMul(f32, CVar { name = "a"; ctype = f32 }, CVar { name = "b"; ctype = f32 }),
                        CVar { name = "a"; ctype = f32 }))
            ]

        moduleOf [
            CUniformDef [ uniform "time" f32 ]
            CFunctionDef(sig_, body)
            CEntryDef {
                cEntryName = "fs_main"
                cInputs = []
                cOutputs = [ param vec4 "col" "out_color" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    CSequential [
                        CDeclare({ name = "f"; ctype = f32 },
                            Some(CRExpr(CCall(sig_,
                                [|
                                    CReadInput(ParameterKind.Uniform, f32, "time", None)
                                    v 2.0
                                |]))))
                        CWriteOutput("out_color", None,
                            CRExpr(CNewVector(vec4, [
                                CVar { name = "f"; ctype = f32 }
                                CVar { name = "f"; ctype = f32 }
                                CVar { name = "f"; ctype = f32 }
                                v 1.0
                            ])))
                    ]
                cDecorations = []
            }
        ]

    let intrinsicOps () : CModule =
        let time = CReadInput(ParameterKind.Uniform, f32, "time", None)
        let clamp =
            CCallIntrinsic(f32, { intrinsicName = "clamp" },
                [| time; v 0.0; v 1.0 |])

        moduleOf [
            CUniformDef [ uniform "time" f32 ]
            CEntryDef {
                cEntryName = "fs_main"
                cInputs = []
                cOutputs = [ param vec4 "col" "out_color" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    CSequential [
                        CDeclare({ name = "c"; ctype = f32 }, Some(CRExpr clamp))
                        CWriteOutput("out_color", None,
                            CRExpr(CNewVector(vec4, [
                                CVar { name = "c"; ctype = f32 }
                                CVar { name = "c"; ctype = f32 }
                                CVar { name = "c"; ctype = f32 }
                                v 1.0
                            ])))
                        CIfThenElse(
                            CLess(CVar { name = "c"; ctype = f32 }, v 0.5),
                            CWriteOutput("out_color", None,
                                CRExpr(CNewVector(vec4, [ v 0.0; v 0.0; v 0.0; v 1.0 ]))),
                            CNop)
                    ]
                cDecorations = []
            }
        ]

    /// Mirror of Host.flow with the ported IR (intrinsic carries only the
    /// name, entries carry their stage prefix).
    let flow () : CModule =
        let i32 = CType.i32
        let vec3 = CType.vec3
        let mat44 = CType.mat44
        let k = { name = "k"; ctype = i32 }
        let acc = { name = "acc"; ctype = f32 }
        let iv (x : int) = CValue(i32, CLiteral.CIntegral(int64 x))

        moduleOf [
            CUniformDef [
                uniform "time" f32
                uniform "mode" i32
                uniform "m" mat44
            ]
            CEntryDef {
                cEntryName = "fs_main"
                cInputs = []
                cOutputs = [ param vec4 "col" "out_color" ]
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    let time = CReadInput(ParameterKind.Uniform, f32, "time", None)
                    let mode = CReadInput(ParameterKind.Uniform, i32, "mode", None)
                    let m = CReadInput(ParameterKind.Uniform, mat44, "m", None)
                    CSequential [
                        CDeclare(acc, Some(CRExpr(v 0.0)))
                        CFor(
                            CDeclare(k, Some(CRExpr(iv 0))),
                            CLequal(CVar k, iv 3),
                            CIncrement(true, CLVar k),
                            CWrite(CLVar acc, CAdd(f32, CVar acc, time)))
                        CSwitch(mode, [| (CLiteral.CIntegral 0L,
                            CWriteOutput("out_color", None,
                                CRExpr(CNewVector(vec4, [ CVar acc; v 0.0; v 0.0; v 1.0 ]))));
                            (CLiteral.CIntegral 1L,
                            CWriteOutput("out_color", None,
                                CRExpr(CNewVector(vec4, [ time; time; time; v 1.0 ])))) |])
                        CIfThenElse(
                            CLess(CVar acc, v 0.0),
                            CDo(CCallIntrinsic(CType.CVoid, { intrinsicName = "discard" }, [||])),
                            CNop)
                        CDeclare({ name = "p"; ctype = vec4 },
                            Some(CRExpr(CMulMatVec(vec4, m,
                                CNewVector(vec4, [ CVar acc; v 1.0; v 0.0; v 1.0 ])))))
                        CDeclare({ name = "n"; ctype = vec3 },
                            Some(CRExpr(CCallIntrinsic(vec3, { intrinsicName = "normalize" },
                                [| CVecSwizzle(vec3, CVar { name = "p"; ctype = vec4 }, CVecComponent.xyz) |]))))
                        CWriteOutput("out_color", None,
                            CRExpr(CNewVector(vec4, [
                                CVecSwizzle(f32, CVar { name = "n"; ctype = vec3 }, CVecComponent.x)
                                CVecSwizzle(f32, CVar { name = "n"; ctype = vec3 }, CVecComponent.y)
                                CVecSwizzle(f32, CVar { name = "n"; ctype = vec3 }, CVecComponent.z)
                                v 1.0
                            ])))
                    ]
                cDecorations = []
            }
        ]

    /// Mirror of Host.computeStorage: the storage write uses the lvalue the
    /// ported IR can express (CLItem over the storage CVar, which the emitter
    /// renders as the module-scope binding name); the host reaches the same
    /// text through its CLInput arm.
    let computeStorage () : CModule =
        let i32 = CType.i32
        let vec3 = CType.vec3
        let vec3i32 = CVector(i32, 3)
        let ptrVec3 = CPointer vec3

        let gid = CCallIntrinsic(vec3i32, { intrinsicName = "globalInvocationId" }, [||])
        let ivar = CVar { name = "i"; ctype = i32 }

        moduleOf [
            CUniformDef [
                uniform "count" f32
                {
                    cUniformType = ptrVec3
                    cUniformName = "data"
                    cUniformBuffer = Some "StorageBuffer"
                    cUniformAccess = Some CStorageAccess.Write
                }
            ]
            CEntryDef {
                cEntryName = "cs_main"
                cInputs = []
                cOutputs = []
                cArguments = []
                cReturnType = CType.CVoid
                cBody =
                    CSequential [
                        CDeclare({ name = "i"; ctype = i32 },
                            Some(CRExpr(CVecSwizzle(i32, gid, CVecComponent.x))))
                        CIfThenElse(
                            CLess(ivar, CConvert(i32, CReadInput(ParameterKind.Uniform, f32, "count", None))),
                            CWrite(
                                CLItem(vec3, CVar { name = "data"; ctype = ptrVec3 }, ivar),
                                CNewVector(vec3, [
                                    CAdd(f32,
                                        CVecSwizzle(f32,
                                            CReadInput(ParameterKind.Uniform, vec3, "data", Some ivar),
                                            CVecComponent.x),
                                        v 1.0)
                                    v 2.0
                                    CConvert(f32, ivar)
                                ])),
                            CNop)
                    ]
                cDecorations = [ EntryDecoration.LocalSize(64, 1, 1) ]
            }
        ]

// ---------------------------------------------------------------------------
// runners
// ---------------------------------------------------------------------------

/// The host assembler module is internal; reach it through reflection on the
/// public assembly of WGSLShader.
let private runHost (m : FShade.Imperative.CModule) : string =
    let asm = typeof<FShade.WGSL.WGSLShader>.Assembly
    let assembleTy =
        match asm.GetType("FShade.WGSL.Assemble") with
        | null -> failwith "FShade.WGSL.Assemble type not found: is the local FShade clone on the WGSL backend commit?"
        | t -> t
    let meth =
        assembleTy.GetMethod("assemble", BindingFlags.NonPublic ||| BindingFlags.Static)
    match meth with
    | null -> failwith "internal assemble not found"
    | _ ->
        let res = meth.Invoke(null, [| box FShade.WGSL.Config.defaultConfig; box m |])
        (res :?> FShade.WGSL.WGSLShader).code

let private runPort (m : Wgsl.CModule) : string =
    (Wgsl.Backend.Assemble.assemble Wgsl.Backend.Config.defaultConfig m).code

let private golden name (h : unit -> FShade.Imperative.CModule) (p : unit -> Wgsl.CModule) =
    testCase name <| fun () ->
        let hc = runHost (h ())
        let pc = runPort (p ())
        if hc <> pc then
            printfn "================= host =================\n%s\n================= port =================\n%s" hc pc
        Expect.equal pc hc (name + ": ported assembler must emit byte-identical WGSL")

// ---------------------------------------------------------------------------
// starry oracle: the DSL-built starry background emitted by the port on
// .NET, committed under golds/. Not a host-parity test (the spike IR is
// hand-built in the DSL, not lowered from an effect): it is the .NET oracle
// that -t Spike byte-compares the in-browser (Fable) emission against.
// Regenerate with WGSL_GOLDEN_UPDATE=1 dotnet test ...
// ---------------------------------------------------------------------------
let private goldsDir =
    System.IO.Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "golds")

let private portGolden name (file : string) (p : unit -> Wgsl.CModule) =
    testCase name <| fun () ->
        let pc = runPort (p ())
        let path = System.IO.Path.Combine(goldsDir, file)
        if Environment.GetEnvironmentVariable "WGSL_GOLDEN_UPDATE" = "1" then
            System.IO.Directory.CreateDirectory goldsDir |> ignore
            System.IO.File.WriteAllText(path, pc)
        Expect.isTrue (System.IO.File.Exists path)
            (name + ": gold file missing; regenerate with WGSL_GOLDEN_UPDATE=1")
        let gold = System.IO.File.ReadAllText path
        if gold <> pc then
            printfn "================= gold =================\n%s\n================= port =================\n%s" gold pc
        Expect.equal pc gold (name + ": emission must stay byte-identical to the committed gold")

[<Tests>]
let tests =
    testList "wgsl golden" [
        golden "trivial vs+fs (uniform block, builtins, varyings, swizzles)" Host.trivial Port.trivial
        golden "module function + arithmetic call" Host.arith Port.arith
        golden "named intrinsic + if over outputs" Host.intrinsicOps Port.intrinsicOps
        golden "flow: loop, switch, discard, matrix uniform, normalize" Host.flow Port.flow
        golden "compute + storage: workgroup size, storage write via globalInvocationId" Host.computeStorage Port.computeStorage
        portGolden "starry background spike builder" "starry_spike.wgsl"
            (fun () -> StarryBackground.buildStarryBackground ())
        portGolden "starry build spike builder" "starry_build_spike.wgsl"
            (fun () -> StarryBuild.buildStarryBuild ())
        portGolden "starry stars spike builder" "starry_stars_spike.wgsl"
            (fun () -> StarryStars.buildStarryStars ())
        portGolden "ocean background spike builder" "ocean_background_spike.wgsl"
            (fun () -> OceanShaders.buildBackground ())
        portGolden "ocean lines spike builder" "ocean_lines_spike.wgsl"
            (fun () -> OceanShaders.buildLines ())
        portGolden "ocean surface spike builder" "ocean_surface_spike.wgsl"
            (fun () -> OceanShaders.buildSurface ())
        portGolden "ocean interior spike builder" "ocean_interior_spike.wgsl"
            (fun () -> OceanShaders.buildInterior ())
        portGolden "ocean glass spike builder" "ocean_glass_spike.wgsl"
            (fun () -> OceanShaders.buildGlass ())
        portGolden "ocean shafts spike builder" "ocean_shafts_spike.wgsl"
            (fun () -> OceanShaders.buildShafts ())
        portGolden "lsystem build spike builder" "lsystem_build_spike.wgsl"
            (fun () -> LSystemShaders.buildLSystemBuild ())
        portGolden "lsystem animate spike builder" "lsystem_animate_spike.wgsl"
            (fun () -> LSystemShaders.buildLSystemAnimate ())
        portGolden "lsystem render spike builder" "lsystem_spike.wgsl"
            (fun () -> LSystemShaders.buildLSystem ())
        portGolden "flower spike builder" "flower_spike.wgsl"
            (fun () -> FlowerShaders.buildFlower ())
        portGolden "normal spike builder" "normal_spike.wgsl"
            (fun () -> FlowerShaders.buildNormal ())
        portGolden "post spike builder" "post_spike.wgsl"
            (fun () -> FlowerShaders.buildPost ())
        portGolden "raytrace spike builder" "raytrace_spike.wgsl"
            (fun () -> RaytraceShaders.buildRaytrace ())
        portGolden "raytrace present spike builder" "raytrace_present_spike.wgsl"
            (fun () -> RaytraceShaders.buildPresent ())
        portGolden "raytrace present hdr spike builder" "raytrace_hdr_spike.wgsl"
            (fun () -> RaytraceShaders.buildPresentHdr ())
    ]
