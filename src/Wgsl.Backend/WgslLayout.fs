namespace Wgsl.Backend

// Port of the binding-layout section of FShade.WGSL/Assembler.fs
// (lines 172-419): WGSLWorkgroupVar, the Layout record and module, and the
// Context and Scope types that sit between Layout and Emit in the source file
// (they belong here by the source line range and are shared by Emit/Assemble).

open System
open System.Collections.Generic
// PORT-NOTE: F# does not open the parent namespace Wgsl (Ast.fs) for
// Wgsl.Backend; the host source relied on same-namespace visibility instead.
open Wgsl

/// A `var<workgroup>` declaration backing an `allocateShared` buffer.
type WGSLWorkgroupVar =
    {
        name     : string
        typeName : string
    }

type Layout =
    {
        uniformBuffers : WGSLUniformBuffer list
        /// uniform field name -> WGSL expression reading it (e.g. "globals.view")
        uniformExpr    : Map<string, string>
        storageBuffers : WGSLStorageBuffer list
        storageExpr    : Map<string, string>
        // D15: the texture/sampler partitions are back, carrying the plain
        // var bindings the demos sample with. Divergence from the source: no
        // samplerExpr (the port never passes a sampler as a first-class value;
        // sampleLevel receives the read directly) and no textureInfos.
        textures       : WGSLTextureBinding list
        textureExpr    : Map<string, string>
        samplers       : WGSLSamplerBinding list
        samplerExpr    : Map<string, string>
        /// workgroup-address-space declarations (`allocateShared`)
        workgroupVars  : WGSLWorkgroupVar list
    }

module Layout =

    let private lowerFirst (s : string) =
        if s.Length = 0 then "u"
        else string (Char.ToLowerInvariant s.[0]) + s.Substring 1

    // PORT-NOTE: textureVar / samplerVar and the SamplerUniform active pattern
    // are dropped: samplers and textures are not in the Fable port subset.

    // PORT-NOTE: the source took a `compute` flag and a `textureInfos` map and
    // split uniforms into sampler / storage / shared / uniform-buffer classes
    // via `u.cUniformBuffer` and `u.cUniformDecorations`. With D14 the storage
    // partition is restored verbatim through CUniform.cUniformBuffer /
    // cUniformAccess; remaining divergences:
    //   - the sampler partition is gone (dead: no CIntrinsic sampler type);
    //   - `Some "SharedMemory"` is rejected instead of becoming a workgroup
    //     variable (allocateShared is not in the Fable port subset);
    //   - uniform decorations remain pruned (D4), so the BufferAccess lookup
    //     reads the single cUniformAccess field.
    // The groupBy/sortBy structure is kept verbatim so the emitted struct
    // order and binding numbering match the host.
    let build (config : Config) (uniforms : CUniform list) : Layout =
        let mutable binding = 0
        let nextBinding () =
            let b = binding
            binding <- binding + 1
            b

        for u in uniforms do
            if u.cUniformBuffer = Some "SharedMemory" then
                unsupported "'%s' uses workgroup memory, which is not available in the Fable port" u.cUniformName

        let storage =
            uniforms
            |> List.filter (fun u -> u.cUniformBuffer = Some "StorageBuffer")
            |> List.sortBy (fun u -> u.cUniformName)

        // D15 partitions; sorted by name like the source's textureInfos walk.
        let textureUniforms =
            uniforms
            |> List.filter (fun u -> u.cUniformBuffer = Some "WGSLTexture")
            |> List.sortBy (fun u -> u.cUniformName)

        let samplerUniforms =
            uniforms
            |> List.filter (fun u -> u.cUniformBuffer = Some "WGSLSampler")
            |> List.sortBy (fun u -> u.cUniformName)

        let bufferFields =
            uniforms
            |> List.filter (fun u ->
                u.cUniformBuffer <> Some "StorageBuffer"
                && u.cUniformBuffer <> Some "SharedMemory"
                && u.cUniformBuffer <> Some "WGSLTexture"
                && u.cUniformBuffer <> Some "WGSLSampler")
            |> List.groupBy (fun u -> Option.defaultValue "Uniforms" u.cUniformBuffer)
            |> List.sortBy fst

        let mutable uniformExpr = Map.empty

        let workgroupVars = []

        let uniformBuffers =
            bufferFields |> List.map (fun (scope, fields) ->
                let sanitizedScope = Keywords.sanitize scope
                let structName = sanitizedScope + "Data"
                let varName =
                    let v = lowerFirst sanitizedScope
                    if v = sanitizedScope || Keywords.isReserved v then v + "Buf" else v

                // `bool` is not host-shareable: store it as `u32`.
                let typed =
                    fields |> List.map (fun u ->
                        match WGSLType.ofCType u.cUniformType with
                        | Scalar WGSLScalar.Bool -> u, Scalar WGSLScalar.U32, true
                        | t -> u, t, false)

                for (u, t, _) in typed do WGSLType.validateUniform u.cUniformName t

                let wfields = typed |> List.map (fun (u, t, _) -> Keywords.sanitize u.cUniformName, t)
                let laidOut = WGSLType.structFields wfields

                let fields' =
                    (typed, laidOut) ||> List.map2 (fun (u, t, isBool) (n, _, offset, size) ->
                        let read = varName + "." + n
                        uniformExpr <- Map.add u.cUniformName (if isBool then sprintf "(%s != 0u)" read else read) uniformExpr
                        { name = n; ctype = u.cUniformType; typeName = WGSLType.memberAttributes t + WGSLType.name t; offset = offset; size = size })

                {
                    group   = config.group
                    binding = nextBinding ()
                    name    = structName
                    varName = varName
                    scope   = Some scope
                    fields  = fields'
                    size    = WGSLType.size (WGSLType.Struct(structName, wfields))
                })

        let mutable storageExpr = Map.empty

        let storageBuffers =
            storage |> List.map (fun u ->
                let binding = nextBinding ()
                let ty =
                    match u.cUniformType with
                    | CType.CPointer _ | CType.CArray _ -> WGSLType.ofCType u.cUniformType
                    | t -> failwithf "[WGSL] '%s' is not a valid storage buffer type (%A)" u.cUniformName t

                // host rule: an explicit Read decoration is "read", anything
                // else (including no decoration) is "read_write".
                let access =
                    match u.cUniformAccess with
                    | Some CStorageAccess.Read -> "read"
                    | _ -> "read_write"

                let name = Keywords.sanitize u.cUniformName
                storageExpr <- Map.add u.cUniformName name storageExpr

                {
                    group    = config.group
                    binding  = binding
                    name     = name
                    typeName = WGSLType.name ty
                    access   = access
                })

        // D15: sampled-texture then sampler declarations, bindings after the
        // storage buffers (host order for the flower/post demos).
        let mutable textureExpr = Map.empty
        let textureBindings : WGSLTextureBinding list =
            textureUniforms |> List.map (fun u ->
                let name = Keywords.sanitize u.cUniformName
                textureExpr <- Map.add u.cUniformName name textureExpr
                { group = config.group; binding = nextBinding (); name = name })

        let mutable samplerExpr = Map.empty
        let samplerBindings : WGSLSamplerBinding list =
            samplerUniforms |> List.map (fun u ->
                let name = Keywords.sanitize u.cUniformName
                samplerExpr <- Map.add u.cUniformName name samplerExpr
                { group = config.group; binding = nextBinding (); name = name })

        {
            uniformBuffers = uniformBuffers
            uniformExpr    = uniformExpr
            storageBuffers = storageBuffers
            storageExpr    = storageExpr
            textures       = textureBindings
            textureExpr    = textureExpr
            samplers       = samplerBindings
            samplerExpr    = samplerExpr
            workgroupVars  = workgroupVars
        }

// ---------------------------------------------------------------------------
// Expression / statement emission (shared mutable state)
// ---------------------------------------------------------------------------

/// Mutable state shared by everything that is emitted for one module.
type Context(layout : Layout, compute : bool) =
    let helperNames = HashSet<string>()
    let helpers = List<string>()
    let mutable pre = List<string>()
    let mutable temp = 0

    member x.Layout = layout
    member x.Compute = compute

    /// Module-level helper functions (emitted once, at the end of the module).
    member x.Helpers = helpers

    member x.Helper(name : string, code : unit -> string) =
        if helperNames.Add name then helpers.Add(code ())
        name

    member x.Fresh() =
        let n = temp
        temp <- temp + 1
        sprintf "wgsl_t%d" n

    /// Adds a statement that has to run before the statement that contains
    /// the expression which is currently emitted.
    member x.Hoist(statement : string) =
        pre.Add statement

    /// Runs the action and returns the statements it hoisted.
    member x.Capture(action : unit -> 'a) : 'a * list<string> =
        let old = pre
        pre <- List<string>()
        try
            let res = action ()
            res, Seq.toList pre
        finally
            pre <- old

type Scope =
    {
        ctx         : Context
        /// Some true: implicit derivatives are available (fragment stage only)
        /// Some false: never reached from a fragment stage
        /// None: reached from fragment and other stages
        implicitLod : option<bool>
        /// semantic -> expression reading the entry point input
        inputExpr   : Map<string, string>
        /// semantic -> (lvalue, WGSL type) for the entry point output; None
        /// for outputs WebGPU does not have (their value is discarded)
        outputExpr  : Map<string, option<string * WGSLType>>
        outputVar   : string option
        /// parameters declared as `ptr<function, T>` (FShade by-ref parameters)
        pointers    : Set<string>
        /// parameters passed by value: they are immutable in WGSL, so their
        /// address cannot be taken
        valueParams : Set<string>
    }
