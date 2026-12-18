namespace Wgsl.Backend

// Port of the internal Assemble module of FShade.WGSL/Assembler.fs
// (lines 1447-2053). `assemble` is public in this port (rule: no `internal`).
// Emitted strings and emission order are verbatim; sampler/texture bindings and
// the decoration carriers absent from the Fable IR subset (JOURNAL.md D3/D4/D5)
// are dropped at the marked PORT-NOTE sites.

open System
open System.Collections.Generic
open System.Text
// PORT-NOTE: the host opened FShade / FShade.Imperative / Aardvark.Base; here
// the C* IR types live in the parent namespace Wgsl (Ast.fs), which F# does not
// open automatically for the nested namespace Wgsl.Backend. The only
// Aardvark.Base use in the source (V3i local sizes) is replaced by int tuples
// at the marked sites below.
open Wgsl

module Assemble =

    type private Builtin =
        {
            attribute : string
            wgslType  : WGSLType
        }

    let private u32 = Scalar WGSLScalar.U32

    // PORT-NOTE: the source reads the stage from EntryDecoration.Stages
    // (a ShaderStageDescription payload), which our pruned Ast.fs does not
    // carry (JOURNAL.md D4: no decorations). The stage is derived from the
    // entry-name prefix vs/fs/cs, the convention already used by the spike's
    // micro-emitter (src/Wgsl/Emit.fs, stagePrefixOf).
    let private stageOf (e : CEntryDef) =
        if e.cEntryName.StartsWith "vs" then ShaderStage.Vertex
        elif e.cEntryName.StartsWith "fs" then ShaderStage.Fragment
        elif e.cEntryName.StartsWith "cs" then ShaderStage.Compute
        else failwithf "[WGSL] entry %s: name must start with vs/fs/cs" e.cEntryName

    /// The WGSL builtin for a semantic. `Some None`: the value does not exist
    /// in WebGPU but can be ignored (outputs only).
    let private builtin (stage : ShaderStage) (kind : ParameterKind) (semantic : string) : option<option<Builtin>> =
        let some attribute wgslType = Some (Some { attribute = attribute; wgslType = wgslType })
        let missing (what : string) : option<option<Builtin>> = unsupported "%s (%s) is not available in WebGPU" what semantic

        match kind, stage, semantic with
        | ParameterKind.Input, ShaderStage.Vertex, "VertexId" -> some "vertex_index" u32
        | ParameterKind.Input, ShaderStage.Vertex, "InstanceId" -> some "instance_index" u32
        | ParameterKind.Input, ShaderStage.Fragment, "FragCoord" -> some "position" (Vector(4, WGSLScalar.F32))
        | ParameterKind.Input, ShaderStage.Fragment, "FrontFacing" -> some "front_facing" (Scalar WGSLScalar.Bool)
        | ParameterKind.Input, ShaderStage.Fragment, "SampleId" -> some "sample_index" u32
        | ParameterKind.Input, ShaderStage.Fragment, "SampleMask" -> some "sample_mask" u32
        | ParameterKind.Input, ShaderStage.Fragment, "PointCoord" -> missing "the point coordinate"
        | ParameterKind.Input, ShaderStage.Fragment, "PrimitiveId" -> missing "the primitive index"
        | ParameterKind.Input, ShaderStage.Fragment, "SamplePosition" -> missing "the sample position"
        | ParameterKind.Input, ShaderStage.Fragment, ("Layer" | "ViewportIndex" | "ClipDistance") -> missing "this builtin"
        | ParameterKind.Output, ShaderStage.Vertex, "Positions" -> some "position" (Vector(4, WGSLScalar.F32))
        // WebGPU always rasterizes points with a size of one pixel
        | ParameterKind.Output, ShaderStage.Vertex, "PointSize" -> Some None
        | ParameterKind.Output, ShaderStage.Vertex, ("ClipDistance" | "Layer" | "ViewportIndex") -> missing "this builtin"
        | ParameterKind.Output, ShaderStage.Fragment, "Depth" -> some "frag_depth" (Scalar WGSLScalar.F32)
        | ParameterKind.Output, ShaderStage.Fragment, "SampleMask" -> some "sample_mask" u32
        | _ -> None

    let private checkVarying (semantic : string) (ty : WGSLType) =
        match ty with
        | Scalar WGSLScalar.Bool | Vector(_, WGSLScalar.Bool) ->
            unsupported "booleans cannot be passed between shader stages in WGSL ('%s')" semantic
        | Scalar _ | Vector _ -> ()
        | ty ->
            unsupported "values of type %s cannot be passed between shader stages in WGSL ('%s')" (WGSLType.name ty) semantic

    // PORT-NOTE: interpolationOf read `ParameterDecoration.Interpolation` from
    // the entry parameters and `interpolation` honoured the InterpolationMode
    // flags (NoPerspective / Sample / Centroid). Our CEntryParameter carries no
    // decorations (JOURNAL.md D4), so the decoration lookup is gone and only
    // the decoration-independent WGSL rule remains: integers cannot be
    // interpolated and become `@interpolate(flat)`; everything else keeps the
    // WGSL default (perspective/center) and emits no attribute.
    let private interpolation (ty : WGSLType) =
        let isIntegral = (match ty with Scalar (WGSLScalar.I32 | WGSLScalar.U32) | Vector(_, (WGSLScalar.I32 | WGSLScalar.U32)) -> true | _ -> false)
        if isIntegral then Some "flat" else None

    let private alwaysReturns (st : CStatement) =
        let rec go st =
            match st with
            | CReturn | CReturnValue _ -> true
            | CSequential xs | CIsolated xs -> xs |> List.exists go
            | CIfThenElse(_, i, e) -> go i && go e
            | _ -> false
        go st

    /// Information the stages of one module share.
    // PORT-NOTE: the source also carried `varyings` (semantic -> interpolated
    // mode between vertex and fragment); it is dropped with the interpolation
    // decorations above.
    type private Interface =
        {
            /// semantic -> location of the vertex outputs (when there is a vertex stage)
            mutable vertexOutputs : option<Map<string, int>>
        }

    let private computeBuiltins =
        [
            "wgsl_global_id", "global_invocation_id", "vec3<u32>"
            "wgsl_local_id", "local_invocation_id", "vec3<u32>"
            "wgsl_local_index", "local_invocation_index", "u32"
            "wgsl_workgroup_id", "workgroup_id", "vec3<u32>"
            "wgsl_num_workgroups", "num_workgroups", "vec3<u32>"
        ]

    let private emitEntry (ctx : Context) (iface : Interface) (e : CEntryDef) =
        let stage = stageOf e
        let isCompute = stage = ShaderStage.Compute

        if not isCompute && not e.cArguments.IsEmpty then
            failwith "[WGSL] entry point arguments are only available in compute stages"

        // PORT-NOTE: the source used Aardvark.Base's V3i for the local size;
        // our EntryDecoration.LocalSize carries three int fields (x, y, z), so
        // the decoration is destructured to a tuple and the default is
        // (1, 1, 1) instead of V3i(1, 1, 1).
        let localSize =
            e.cDecorations
            |> List.tryPick (function EntryDecoration.LocalSize(x, y, z) -> Some(x, y, z) | _ -> None)
            |> Option.defaultValue (1, 1, 1)

        let entryName =
            let prefix =
                match stage with
                | ShaderStage.Vertex -> "vs"
                | ShaderStage.Fragment -> "fs"
                | ShaderStage.Compute -> "cs"
                | s -> failwithf "[WGSL] no entry prefix for stage %A" s
            // PORT-NOTE (D10): in this port the stage prefix travels inside
            // cEntryName ("vs_main") because stage decorations were pruned
            // (D4) and stageOf reads the prefix back. The host keeps the stage
            // in EntryDecoration.Stages and names the entry from the bare
            // cEntryName, so the emitted name only matches when the port
            // strips its prefix here: "vs_main" -> prefix "vs" + "main".
            let baseName =
                if e.cEntryName.StartsWith prefix && e.cEntryName.Length > prefix.Length then
                    e.cEntryName.Substring(prefix.Length).TrimStart('_')
                else
                    e.cEntryName
            prefix + "_" + Keywords.sanitize baseName

        let inVar = "wgsl_in"
        let outVar = "wgsl_out"

        // PORT-NOTE: the source consulted iface.varyings (cross-stage
        // interpolation decorations) before the parameter's own decoration;
        // both are absent from the Fable IR subset (see `interpolation`).
        let varyingInterpolation (ty : WGSLType) =
            interpolation ty

        // ---- inputs ----
        let mutable location = 0
        let inputs =
            e.cInputs |> List.map (fun p ->
                let semantic = p.cParamSemantic
                let field = Keywords.sanitize p.cParamName
                let ty = WGSLType.ofCType p.cParamType
                match builtin stage ParameterKind.Input semantic with
                | Some (Some b) ->
                    let read =
                        let raw = inVar + "." + field
                        match b.wgslType, ty with
                        | bt, ty when bt = ty -> raw
                        | (Scalar _ | Vector _), (Scalar _ | Vector _) -> sprintf "%s(%s)" (WGSLType.name ty) raw
                        | _ -> unsupported "the builtin '%s' cannot be read as %s" semantic (WGSLType.name ty)
                    let attr =
                        { name = field; semantic = semantic; location = -1; typeName = WGSLType.name b.wgslType; ctype = p.cParamType; interpolation = None }
                    attr, sprintf "@builtin(%s)" b.attribute, read
                | _ ->
                    checkVarying semantic ty
                    let loc =
                        match stage, iface.vertexOutputs with
                        | ShaderStage.Fragment, Some outputs ->
                            // The clip-space position is passed to the fragment
                            // shader as an additional varying.
                            let key = if semantic = Intrinsics.Position then Intrinsics.FragmentPosition else semantic
                            match Map.tryFind key outputs with
                            | Some l -> l
                            | None -> unsupported "the fragment shader input '%s' is not written by the vertex shader" semantic
                        | _ ->
                            let l = location
                            location <- location + 1
                            l
                    let interp = if stage = ShaderStage.Fragment then varyingInterpolation ty else None
                    let attr =
                        { name = field; semantic = semantic; location = loc; typeName = WGSLType.name ty; ctype = p.cParamType; interpolation = interp }
                    let decl =
                        match interp with
                        | Some i -> sprintf "@location(%d) @interpolate(%s)" loc i
                        | None -> sprintf "@location(%d)" loc
                    attr, decl, inVar + "." + field)

        // ---- outputs ----
        let mutable outLocation = 0
        let outputs =
            e.cOutputs |> List.map (fun p ->
                let semantic = p.cParamSemantic
                let field = Keywords.sanitize p.cParamName
                let ty = WGSLType.ofCType p.cParamType
                match builtin stage ParameterKind.Output semantic with
                | Some (Some b) ->
                    let attr =
                        { name = field; semantic = semantic; location = -1; typeName = WGSLType.name b.wgslType; ctype = p.cParamType; interpolation = None }
                    semantic, Some (attr, sprintf "@builtin(%s)" b.attribute, b.wgslType)
                | Some None ->
                    semantic, None
                | None ->
                    checkVarying semantic ty
                    // PORT-NOTE: the source let fragment outputs override the
                    // running location via `ParameterDecoration.Slot`; without
                    // parameter decorations (D4) every stage uses outLocation,
                    // which is the source's default for non-fragment stages.
                    let loc = outLocation
                    outLocation <- max (loc + 1) outLocation
                    let interp = if stage = ShaderStage.Vertex then varyingInterpolation ty else None
                    let attr =
                        { name = field; semantic = semantic; location = loc; typeName = WGSLType.name ty; ctype = p.cParamType; interpolation = interp }
                    let decl =
                        match interp with
                        | Some i -> sprintf "@location(%d) @interpolate(%s)" loc i
                        | None -> sprintf "@location(%d)" loc
                    semantic, Some (attr, decl, ty))

        if stage = ShaderStage.Vertex then
            iface.vertexOutputs <-
                outputs
                |> List.choose (fun (semantic, o) ->
                    match o with
                    | Some (attr, _, _) when attr.location >= 0 -> Some (semantic, attr.location)
                    | _ -> None)
                |> Map.ofList
                |> Some

        let declaredOutputs = outputs |> List.choose snd

        let scope =
            {
                ctx         = ctx
                implicitLod = Some (stage = ShaderStage.Fragment)
                inputExpr   = inputs |> List.map (fun (attr, _, read) -> attr.semantic, read) |> Map.ofList
                outputExpr  =
                    outputs
                    |> List.map (fun (semantic, o) ->
                        semantic, o |> Option.map (fun (attr, _, ty) -> outVar + "." + attr.name, ty))
                    |> Map.ofList
                outputVar   = if declaredOutputs.IsEmpty then None else Some outVar
                pointers    = Set.empty
                valueParams = Set.empty
            }

        let body = Emit.emitStatement scope e.cBody

        let inStructName = entryName + "_input"
        let outStructName = entryName + "_output"

        let text = StringBuilder()

        if not inputs.IsEmpty then
            text.AppendLine(sprintf "struct %s {" inStructName) |> ignore
            for (attr, decl, _) in inputs do
                text.AppendLine(sprintf "    %s %s: %s," decl attr.name attr.typeName) |> ignore
            text.AppendLine "};" |> ignore
            text.AppendLine() |> ignore

        if not declaredOutputs.IsEmpty then
            text.AppendLine(sprintf "struct %s {" outStructName) |> ignore
            for (attr, decl, _) in declaredOutputs do
                text.AppendLine(sprintf "    %s %s: %s," decl attr.name attr.typeName) |> ignore
            text.AppendLine "};" |> ignore
            text.AppendLine() |> ignore

        let bodyText =
            if isCompute then
                // WGSL exposes the compute builtins as entry-point parameters.
                // They are copied to module-level `var<private>` globals so
                // that helper functions can read them as well.
                let prologue =
                    computeBuiltins
                    |> List.map (fun (g, _, _) -> sprintf "%s = %s_in;" g g)
                    |> String.concat "\n"
                if body = "" then prologue else prologue + "\n" + body
            else
                match scope.outputVar with
                | Some o ->
                    let decl = sprintf "var %s: %s;" o outStructName
                    [
                        decl
                        body
                        (if alwaysReturns e.cBody then "" else sprintf "return %s;" o)
                    ]
                    |> List.filter (fun l -> l <> "")
                    |> String.concat "\n"
                | None -> body

        let param =
            if isCompute then
                computeBuiltins
                |> List.map (fun (g, b, t) -> sprintf "@builtin(%s) %s_in: %s" b g t)
                |> String.concat ", "
                |> sprintf "(%s)"
            elif inputs.IsEmpty then "()"
            else sprintf "(%s: %s)" inVar inStructName

        let ret =
            if isCompute || declaredOutputs.IsEmpty then ""
            else sprintf " -> %s" outStructName

        match stage with
        | ShaderStage.Vertex -> text.AppendLine "@vertex" |> ignore
        | ShaderStage.Fragment -> text.AppendLine "@fragment" |> ignore
        | ShaderStage.Compute ->
            text.AppendLine "@compute" |> ignore
            let (lsX, lsY, lsZ) = localSize
            text.AppendLine(sprintf "@workgroup_size(%d, %d, %d)" lsX lsY lsZ) |> ignore
        | s -> failwithf "[WGSL] no entry attribute for stage %A" s

        text.AppendLine(sprintf "fn %s%s%s {" entryName param ret) |> ignore
        if bodyText <> "" then text.AppendLine(Emit.indent bodyText) |> ignore
        text.AppendLine "}" |> ignore

        let info =
            {
                stage   = stage
                entry   = entryName
                inputs  = inputs |> List.map (fun (attr, _, _) -> attr)
                outputs = declaredOutputs |> List.map (fun (attr, _, _) -> attr)
            }

        text.ToString(), info

    let private emitStructDef (name : string, fields : list<CType * string>) =
        let sb = StringBuilder()
        sb.AppendLine(sprintf "struct %s {" (Keywords.sanitize name)) |> ignore
        for (t, n) in fields do
            let ty = WGSLType.ofCType t
            sb.AppendLine(sprintf "    %s%s: %s," (WGSLType.memberAttributes ty) (Keywords.sanitize n) (WGSLType.name ty)) |> ignore
        sb.AppendLine "};" |> ignore
        sb.ToString()

    let private emitUniformBuffer (b : WGSLUniformBuffer) =
        let sb = StringBuilder()
        sb.AppendLine(sprintf "struct %s {" b.name) |> ignore
        for f in b.fields do
            // the attributes of a member precede its name
            let i = f.typeName.LastIndexOf(") ")
            let attributes, ty = if i >= 0 then f.typeName.Substring(0, i + 2), f.typeName.Substring(i + 2) else "", f.typeName
            sb.AppendLine(sprintf "    %s%s: %s," attributes f.name ty) |> ignore
        sb.AppendLine "};" |> ignore
        sb.AppendLine(sprintf "@group(%d) @binding(%d) var<uniform> %s: %s;" b.group b.binding b.varName b.name) |> ignore
        sb.ToString()

    // PORT-NOTE: isSamplerParameter and the sampler parameter expansion
    // (texture + sampler pair) are dropped with the sampler IR carriers.
    let private emitFunction (ctx : Context) (implicitLod : option<bool>) (signature : CFunctionSignature) (body : CStatement) =
        let pointers =
            signature.parameters
            |> Array.choose (fun p ->
                match p.modifier with
                | CParameterModifier.In -> None
                | _ -> Some p.name)
            |> Set.ofArray

        // Parameters are immutable in WGSL. The ones the function modifies
        // are copied into variables.
        let mutated = Analysis.mutatedVariables body
        let copied =
            signature.parameters
            |> Array.toList
            |> List.filter (fun p -> p.modifier = CParameterModifier.In && Set.contains p.name mutated)

        let isCopied (p : CParameter) = copied |> List.exists (fun c -> c.name = p.name)
        let parameterName (p : CParameter) = "wgsl_p_" + Keywords.sanitize p.name

        let parameters =
            signature.parameters |> Array.toList |> List.map (fun p ->
                let name = if isCopied p then parameterName p else Keywords.sanitize p.name
                let ty = WGSLType.name (WGSLType.ofCType p.ctype)
                match p.modifier with
                | CParameterModifier.In -> sprintf "%s: %s" name ty
                | _ -> sprintf "%s: ptr<function, %s>" name ty)

        let copies =
            copied |> List.map (fun p ->
                sprintf "var %s: %s = %s;" (Keywords.sanitize p.name) (WGSLType.name (WGSLType.ofCType p.ctype)) (parameterName p))

        let scope =
            {
                ctx         = ctx
                implicitLod = implicitLod
                inputExpr   = Map.empty
                outputExpr  = Map.empty
                outputVar   = None
                pointers    = pointers
                valueParams =
                    signature.parameters
                    |> Array.filter (fun p -> p.modifier = CParameterModifier.In && not (isCopied p))
                    |> Array.map (fun p -> p.name)
                    |> Set.ofArray
            }

        let body = copies @ [ Emit.emitStatement scope body ] |> List.filter (fun l -> l <> "") |> String.concat "\n"
        let ret = WGSLType.ofCType signature.returnType
        let retText =
            if ret = WGSLType.Void then "" else sprintf " -> %s" (WGSLType.name ret)

        let sb = StringBuilder()
        sb.AppendLine(sprintf "fn %s(%s)%s {" (Keywords.sanitize signature.name) (String.concat ", " parameters) retText) |> ignore
        if body <> "" then sb.AppendLine(Emit.indent body) |> ignore
        sb.AppendLine "}" |> ignore
        sb.ToString()

    let private emitConstant (ctx : Context) (t : CType) (name : string) (init : CRExpr) =
        let scope =
            {
                ctx         = ctx
                implicitLod = None
                inputExpr   = Map.empty
                outputExpr  = Map.empty
                outputVar   = None
                pointers    = Set.empty
                valueParams = Set.empty
            }
        let (text, pre) = ctx.Capture(fun () -> Emit.emitRExpr scope init)
        if not (List.isEmpty pre) then
            unsupported "the constant '%s' cannot be expressed as a WGSL constant expression" name
        // PORT-NOTE: the source emitted an untyped `const x = init;` for
        // CPointer constants (array length from the initializer); CPointer is
        // pruned from the Fable IR subset, so the typed form always applies.
        sprintf "const %s: %s = %s;" (Keywords.sanitize name) (WGSLType.name (WGSLType.ofCType t)) text

    // PORT-NOTE: the source's textureInfos read the bound sampler states from
    // `m.cuserData` (EffectInputLayout / Effect / ComputeShader), types of the
    // hosted FShade runtime that do not exist on the Fable side. Textures and
    // samplers are out of the phase-2 subset, so the function and its use as
    // the third Layout.build argument are dropped.

    let assemble (config : Config) (m : CModule) : WGSLShader =
        // PORT-NOTE: the source flattened CConditionalDef definitions before
        // emitting; our CValueDef has no conditional definitions (D5), so the
        // value list is used as is.
        let values = m.values

        let entries = values |> List.choose (function CEntryDef e -> Some e | _ -> None)
        let computeEntries = entries |> List.filter (fun e -> stageOf e = ShaderStage.Compute)
        let compute = not computeEntries.IsEmpty
        let hasFragment = entries |> List.exists (fun e -> stageOf e = ShaderStage.Fragment)

        let layout = Layout.build config m.uniforms
        let ctx = Context(layout, compute)

        // ---- which stages reach each function? ----
        let functions =
            values |> List.choose (function CFunctionDef(s, b) -> Some (s.name, b) | _ -> None) |> Map.ofList

        let reachable (body : CStatement) =
            let seen = HashSet<string>()
            let rec visit (body : CStatement) =
                for f in Analysis.calledFunctions body do
                    if seen.Add f then
                        match Map.tryFind f functions with
                        | Some b -> visit b
                        | None -> ()
            visit body
            seen

        let functionStages = Dictionary<string, HashSet<bool>>()
        for e in entries do
            let isFragment = stageOf e = ShaderStage.Fragment
            for f in reachable e.cBody do
                match functionStages.TryGetValue f with
                | (true, set) -> set.Add isFragment |> ignore
                | _ -> functionStages.[f] <- HashSet [ isFragment ]

        // Vertex shaders can only read storage buffers in WebGPU, and a
        // buffer has a single access mode for the whole module.
        let writable = layout.storageBuffers |> List.filter (fun b -> b.access <> "read") |> List.map (fun b -> b.name) |> Set.ofList
        if not (Set.isEmpty writable) then
            for e in entries do
                if stageOf e = ShaderStage.Vertex then
                    let bodies = e.cBody :: (reachable e.cBody |> Seq.choose (fun f -> Map.tryFind f functions) |> Seq.toList)
                    for name in bodies |> List.map Analysis.usedUniforms |> Set.unionMany do
                        match Map.tryFind name layout.storageExpr with
                        | Some v when Set.contains v writable ->
                            unsupported "the storage buffer '%s' is written by the module and used in the vertex shader: vertex shaders can only use read-only storage buffers in WebGPU" name
                        | _ -> ()

        let implicitLodOf (name : string) =
            match functionStages.TryGetValue name with
            | (true, set) when set.Count = 1 -> Some (Seq.head set)
            | (true, _) -> None
            | _ -> Some hasFragment

        // PORT-NOTE: the source grouped the vertex outputs and fragment inputs
        // into `varyings` (semantic -> interpolation decoration) to make the
        // two stages agree. Interpolation decorations are absent from the Fable
        // IR subset, so nothing remains to share beyond the vertex output map.
        let iface = { vertexOutputs = None }

        // ---- declarations ----
        let sb = StringBuilder()

        if hasFragment then
            // GLSL semantics: derivatives in non-uniform control flow are
            // undefined, but not an error.
            sb.AppendLine "diagnostic(off, derivative_uniformity);" |> ignore
            sb.AppendLine() |> ignore

        for t in m.types do
            match t with
            | CStructDef(name, fields) ->
                sb.AppendLine(emitStructDef (name, fields)) |> ignore

        for b in layout.uniformBuffers do
            sb.AppendLine(emitUniformBuffer b) |> ignore

        for b in layout.storageBuffers do
            sb.AppendLine(sprintf "@group(%d) @binding(%d) var<storage, %s> %s: %s;" b.group b.binding b.access b.name b.typeName) |> ignore

        // D15: sampled-texture and plain-sampler declarations (the host's
        // textureInfos-driven variants are not in the port subset).
        for b in layout.textures do
            sb.AppendLine(sprintf "@group(%d) @binding(%d) var %s: texture_2d<f32>;" b.group b.binding b.name) |> ignore

        for b in layout.samplers do
            sb.AppendLine(sprintf "@group(%d) @binding(%d) var %s: sampler;" b.group b.binding b.name) |> ignore

        for w in layout.workgroupVars do
            sb.AppendLine(sprintf "var<workgroup> %s: %s;" w.name w.typeName) |> ignore

        if compute then
            for (name, _, ty) in computeBuiltins do
                sb.AppendLine(sprintf "var<private> %s: %s;" name ty) |> ignore

            let localSize =
                let sizes =
                    computeEntries
                    |> List.choose (fun e ->
                        e.cDecorations |> List.tryPick (function EntryDecoration.LocalSize(x, y, z) -> Some(x, y, z) | _ -> None))
                    |> List.distinct

                // PORT-NOTE: the source defaulted to Aardvark.Base's V3i.One;
                // our LocalSize carries an (x, y, z) int tuple (see emitEntry).
                match sizes with
                | [] -> (1, 1, 1)
                | [s] -> s
                | _ -> unsupported "compute entry points with different workgroup sizes (%A) cannot share one module" sizes

            let (lsX, lsY, lsZ) = localSize
            sb.AppendLine(sprintf "const wgsl_workgroup_size = vec3<i32>(%d, %d, %d);" lsX lsY lsZ) |> ignore

        // PORT-NOTE: the source's condition also summed layout.textures.Length
        // and layout.samplers.Length, which do not exist in this port.
        if layout.storageBuffers.Length + layout.workgroupVars.Length > 0 || compute then
            sb.AppendLine() |> ignore

        let mutable stages = []

        // The vertex stage is emitted first: the fragment inputs use the
        // locations of its outputs.
        let ordered =
            let isVertex = function CEntryDef e -> stageOf e = ShaderStage.Vertex | _ -> false
            let isEntry = function CEntryDef _ -> true | _ -> false
            let others, entryDefs = values |> List.partition (isEntry >> not)
            let vertex, rest = entryDefs |> List.partition isVertex
            others @ vertex @ rest

        for v in ordered do
            match v with
            | CConstant(t, name, init) ->
                sb.AppendLine(emitConstant ctx t name init) |> ignore

            | CFunctionDef(signature, body) ->
                sb.AppendLine(emitFunction ctx (implicitLodOf signature.name) signature body) |> ignore

            | CEntryDef e ->
                let text, info = emitEntry ctx iface e
                sb.AppendLine(text) |> ignore
                stages <- info :: stages

            // PORT-NOTE: the source's CConditionalDef ("internal error:
            // conditional definition was not flattened") and CRaytracingDataDef
            // ("WebGPU has no raytracing pipeline" when non-empty) arms are gone
            // with those pruned CValueDef cases (JOURNAL.md D5).

            | CUniformDef _ ->
                ()

        for h in ctx.Helpers do
            sb.AppendLine(h) |> ignore
            sb.AppendLine() |> ignore

        let iface =
            {
                stages         = List.rev stages
                uniformBuffers = layout.uniformBuffers
                storageBuffers = layout.storageBuffers
                // PORT-NOTE: the source also set `textures` and `samplers` from
                // the layout; those interface fields are dropped together with
                // WGSLTextureBinding / WGSLSamplerBinding in the ported types.
            }

        { code = sb.ToString().TrimEnd() + "\n"; iface = iface }
