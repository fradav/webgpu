namespace Wgsl

/// Eager expression-build frontend: shader bodies are plain F# code executed at
/// scene-build time, building the IR directly. Every type rule is checked here,
/// at construction time, and fails loudly. There is no silent dead-shader path
/// (the failure mode the wombat plugin is known for).
///
/// Design decision D1 (JOURNAL.md): expression handles are runtime-typed (`E`),
/// not SRTP-typed. Compile-time typing with static-resolution shim types stays
/// a phase-3 candidate; the spike measures the writing experience first.
module Dsl =

    // ------------------------------------------------------------------
    // type helpers (before E: the operator static members below call join)
    // ------------------------------------------------------------------

    let private isScalar (t : CType) =
        match t with
        | CVector _ | CMatrix _ | CArray _ -> false
        | _ -> true

    /// result type of a component-wise binary op, with scalar broadcasting.
    let private join (opName : string) (l : CType) (r : CType) : CType =
        match l, r with
        | CVector(e1, d1), CVector(e2, d2) when d1 = d2 ->
            if e1 = e2 then l else failwithf "[Wgsl] %s: mismatched element types" opName
        | CVector _, s when isScalar s -> l
        | s, CVector _ when isScalar s -> r
        | _ when l = r -> l
        | _ ->
            failwithf
                "[Wgsl] %s: incompatible operand types (%s vs %s)"
                opName
                (Emit.ofCType l)
                (Emit.ofCType r)

    // ------------------------------------------------------------------
    // expression handle
    // ------------------------------------------------------------------

    /// typed expression handle; the type lives inside the wrapped CExpr
    type E =
        { e : CExpr }
        member x.ctype = x.e.ctype

        // Symbolic arithmetic (decision D8): the same mechanism Aardvark's V3f
        // uses — overload resolution picks the static member and the eager DSL
        // builds the IR in its body. No quotations, no SRTP, no Fable trait
        // call: Fable emits a plain static call. Shape rules are join's.
        static member (+) (l : E, r : E) : E =
            { e = CAdd(join "add" l.ctype r.ctype, l.e, r.e) }

        static member (-) (l : E, r : E) : E =
            { e = CSub(join "sub" l.ctype r.ctype, l.e, r.e) }

        static member (~-) (v : E) : E =
            { e = CNeg(v.ctype, v.e) }

        static member (/) (l : E, r : E) : E =
            { e = CDiv(join "div" l.ctype r.ctype, l.e, r.e) }

        /// component-wise mul with scalar broadcasting; the matrix cases pick
        /// the dedicated IR nodes so mat*vec keeps FShade's `M * v` intent.
        static member ( * ) (l : E, r : E) : E =
            match l.ctype, r.ctype with
            | CMatrix _, CVector _ -> { e = CMulMatVec(CType.vec4, l.e, r.e) }
            | CVector _, CMatrix _ -> { e = CMulVecMat(CType.vec4, l.e, r.e) }
            | CMatrix _, CMatrix _ -> { e = CMulMatMat(CType.mat44, l.e, r.e) }
            | _ -> { e = CMul(join "mul" l.ctype r.ctype, l.e, r.e) }

    // ------------------------------------------------------------------
    // literals
    // ------------------------------------------------------------------

    let f (x : float) : E = { e = CValue(CType.f32, CLiteral.CFractional x) }
    let i (x : int) : E = { e = CValue(CType.i32, CLiteral.CIntegral(int64 x)) }
    let u (x : uint32) : E = { e = CValue(CType.u32, CLiteral.CIntegral(int64 x)) }
    let b (x : bool) : E = { e = CValue(CType.CBool, CLiteral.CBool x) }

    // ------------------------------------------------------------------
    // constructors
    // ------------------------------------------------------------------

    let vec2E (x : E) (y : E) : E =
        { e = CNewVector(CType.vec2, [ x.e; y.e ]) }

    let vec3E (x : E) (y : E) (z : E) : E =
        { e = CNewVector(CType.vec3, [ x.e; y.e; z.e ]) }

    let vec4E (x : E) (y : E) (z : E) (w : E) : E =
        { e = CNewVector(CType.vec4, [ x.e; y.e; z.e; w.e ]) }

    let v2all (x : float) = vec2E (f x) (f x)
    let v3all (x : float) = vec3E (f x) (f x) (f x)
    let v4all (x : float) = vec4E (f x) (f x) (f x) (f x)

    // ------------------------------------------------------------------
    // word forms: kept as thin aliases so both spellings compile to the
    // same IR (and existing code stays valid)
    // ------------------------------------------------------------------

    let inline add (l : E) (r : E) : E = l + r
    let inline sub (l : E) (r : E) : E = l - r
    let inline div (l : E) (r : E) : E = l / r
    let inline neg (v : E) : E = -v
    let inline mul (l : E) (r : E) : E = l * r

    /// explicit mat*mat, independent of the operand-type dispatch
    let mulMat (l : E) (r : E) : E =
        { e = CMulMatMat(CType.mat44, l.e, r.e) }

    // ------------------------------------------------------------------
    // comparisons / logic
    // ------------------------------------------------------------------

    let lt (l : E) (r : E) : E = { e = CLess(l.e, r.e) }
    let le (l : E) (r : E) : E = { e = CLequal(l.e, r.e) }
    let gt (l : E) (r : E) : E = { e = CGreater(l.e, r.e) }
    let ge (l : E) (r : E) : E = { e = CGequal(l.e, r.e) }
    let eq (l : E) (r : E) : E = { e = CEqual(l.e, r.e) }
    let neq (l : E) (r : E) : E = { e = CNotEqual(l.e, r.e) }

    let andL (l : E) (r : E) : E = { e = CAnd(l.e, r.e) }
    let orL (l : E) (r : E) : E = { e = COr(l.e, r.e) }
    let notL (v : E) : E = { e = CNot(CType.CBool, v.e) }

    // ------------------------------------------------------------------
    // swizzles
    // ------------------------------------------------------------------

    let private swizzle (cs : list<CVecComponent>) (v : E) : E =
        // WGSL semantics: a one-component swizzle is the scalar element,
        // not a one-component vector. The element type comes from the
        // vector, so integer vectors (the compute builtins) stay integers;
        // non-vectors keep the historical f32 fallback.
        let et =
            match v.ctype with
            | CVector(et, _) -> et
            | _ -> CType.f32
        let t =
            match cs with
            | [ _ ] -> et
            | _ -> CVector(et, List.length cs)
        { e = CVecSwizzle(t, v.e, cs) }

    let x = swizzle CVecComponent.x
    let y = swizzle CVecComponent.y
    let z = swizzle CVecComponent.z
    let w = swizzle CVecComponent.w
    let xy = swizzle CVecComponent.xy
    let xyz = swizzle CVecComponent.xyz
    let xyzw = swizzle CVecComponent.xyzw

    // ------------------------------------------------------------------
    // conditionals
    // ------------------------------------------------------------------

    /// ternary expression; emitted as WGSL `select`
    let condE (cond : E) (ifTrue : E) (ifFalse : E) : E =
        { e = CConditional(ifTrue.ctype, cond.e, ifTrue.e, ifFalse.e) }

    // ------------------------------------------------------------------
    // intrinsics (names are already WGSL builtins; the phase-2 port keeps a
    // real name table keyed by the FShade intrinsic ids)
    // ------------------------------------------------------------------

    let private call (name : string) (result : CType) (args : E list) : E =
        { e = CCallIntrinsic(result, { intrinsicName = name }, args |> List.map (fun (a : E) -> a.e) |> List.toArray) }

    let private callSame (name : string) (v : E) : E = call name v.ctype [ v ]

    /// explicit-mip texture read: `textureSampleLevel(tex, samp, uv, lod)` ->
    /// vec4 (the demos only ever need lod 0; D15)
    let sampleLevel (tex : E) (samp : E) (uv : E) (lod : E) : E =
        call "textureSampleLevel" CType.vec4 [ tex; samp; uv; lod ]

    let fract (v : E) = callSame "fract" v
    let floor (v : E) = callSame "floor" v
    let sin (v : E) = callSame "sin" v
    let cos (v : E) = callSame "cos" v
    let sqrt (v : E) = callSame "sqrt" v
    let normalize (v : E) = callSame "normalize" v
    let abs (v : E) = callSame "abs" v

    let pow (v : E) (p : E) : E = call "pow" (join "pow" v.ctype p.ctype) [ v; p ]
    let exp (v : E) = callSame "exp" v
    let log (v : E) = callSame "log" v
    let maxE (l : E) (r : E) : E = call "max" (join "max" l.ctype r.ctype) [ l; r ]
    let minE (l : E) (r : E) : E = call "min" (join "min" l.ctype r.ctype) [ l; r ]

    /// dot product: same-length vectors -> scalar. Emitted as the IR CDot
    /// node, not a name-path intrinsic: the WGSL assembler only lowers CDot
    /// (to the literal WGSL builtin `dot`); there is no "dot" intrinsic name
    /// in its operation table.
    let dot (l : E) (r : E) : E =
        match l.ctype, r.ctype with
        | CVector(e, d1), CVector(_, d2) when d1 = d2 -> { e = CDot(e, l.e, r.e) }
        | _ -> failwithf "[Wgsl] dot: expected same-length vectors"

    /// cross product: vec3 -> vec3 (IR CCross node, same reasoning as dot)
    let cross (l : E) (r : E) : E =
        match l.ctype with
        | CVector(_, 3) -> { e = CCross(CType.vec3, l.e, r.e) }
        | _ -> failwithf "[Wgsl] cross: expected vec3 operands"

    /// WGSL mix(x, y, a) with FShade's lerp(t, a, b) argument order
    let lerp (t : E) (a : E) (b : E) : E =
        call "mix" (join "mix" a.ctype b.ctype) [ a; b; t ]

    /// WGSL clamp(e, lo, hi) with FShade's clamp lo hi e argument order
    let clamp (lo : E) (hi : E) (e : E) : E =
        call "clamp" e.ctype [ e; lo; hi ]

    /// WGSL smoothstep(edge0, edge1, e) with FShade's Smoothstep e edge0 edge1 order
    let smoothstep (lo : E) (hi : E) (e : E) : E =
        call "smoothstep" e.ctype [ lo; hi; e ]

    /// WGSL reflect(incident, normal)
    let reflect (incident : E) (normal : E) : E =
        call "reflect" (join "reflect" incident.ctype normal.ctype) [ incident; normal ]

    /// vector length: the IR CVecLength node (like dot/cross, the host
    /// lowers Vec.Length to this node, not to a named intrinsic)
    let length (v : E) : E = { e = CVecLength(CType.f32, v.e) }

    // ------------------------------------------------------------------
    // scalar conversions (IR CConvert, the node the host compiler emits for
    // float <-> integer casts in shader code)
    // ------------------------------------------------------------------

    let toF32 (v : E) : E = { e = CConvert(CType.f32, v.e) }
    let toI32 (v : E) : E = { e = CConvert(CType.i32, v.e) }
    let toU32 (v : E) : E = { e = CConvert(CType.u32, v.e) }

    // ------------------------------------------------------------------
    // compute builtins: the assembler lowers these names only when the
    // module has a compute entry (ctx.Compute); reading them elsewhere is a
    // loud error. The entry-parameter copy and the `@workgroup_size` line are
    // the backend's job (D14).
    // ------------------------------------------------------------------

    let private ivec3 = CVector(CType.i32, 3)

    let globalInvocationId : E = call "globalInvocationId" ivec3 []
    let localInvocationId : E = call "localInvocationId" ivec3 []
    let workgroupId : E = call "workgroupId" ivec3 []
    let numWorkgroups : E = call "numWorkgroups" ivec3 []
    let localInvocationIndex : E = call "localInvocationIndex" CType.i32 []

    // ------------------------------------------------------------------
    // structs (storage-buffer payloads)
    // ------------------------------------------------------------------

    /// struct constructor expression: emitted with WGSL constructor-call
    /// syntax `Name(a, b, ...)`. `t` must be a type returned by Shader.Struct.
    let ctor (t : CType) (args : E list) : E =
        match t with
        | CStruct(name, fields) ->
            if List.length fields <> List.length args then
                failwithf "[Wgsl] struct %s: %d fields, %d constructor arguments" name (List.length fields) (List.length args)
            { e = CNewStruct(t, args |> List.map (fun a -> a.e)) }
        | _ -> failwithf "[Wgsl] ctor: %s is not a struct type" (Emit.ofCType t)

    /// read one struct field; the field type is looked up in the struct type
    let field (name : string) (v : E) : E =
        match v.ctype with
        | CStruct(_, fields) ->
            match fields |> List.tryPick (fun (ft, fn) -> if fn = name then Some ft else None) with
            | Some ft -> { e = CField(ft, v.e, name) }
            | None -> failwithf "[Wgsl] field %s: struct has no such field" name
        | t -> failwithf "[Wgsl] field %s: %s is not a struct" name (Emit.ofCType t)

    /// handle on a storage buffer declared by `Storage` / `StorageRW`; reads
    /// go through `storageAt`, writes through `storagePut`.
    type SRef =
        {
            name : string
            elemType : CType
        }

    /// read one element: `stars[i]` in the emitted WGSL (the layout resolves
    /// the name through its storageExpr map).
    let storageAt (s : SRef) (index : E) : E =
        { e = CReadInput(ParameterKind.Uniform, s.elemType, s.name, Some index.e) }

    /// assign one element: `stars[i] = value;` in the emitted WGSL
    let storagePut (s : SRef) (index : E) (value : E) : CStatement =
        if value.ctype <> s.elemType then
            failwithf
                "[Wgsl] storage %s holds %s, cannot write %s"
                s.name
                (Emit.ofCType s.elemType)
                (Emit.ofCType value.ctype)
        CWrite(CLItem(s.elemType, CVar { name = s.name; ctype = CPointer s.elemType }, index.e), value.e)

    // ------------------------------------------------------------------
    // module / entry builder
    // ------------------------------------------------------------------

    /// builds one CModule by running the stage bodies eagerly. Statement order
    /// is the order in which the combinators are called inside an entry body.
    type Shader(name : string) =
        let uniforms = System.Collections.Generic.List<_>()
        let uniformTypes = System.Collections.Generic.Dictionary<string, CType>()
        let types = System.Collections.Generic.List<CTypeDef>()
        let funcs = System.Collections.Generic.List<CFunctionSignature * CStatement>()
        let entries = System.Collections.Generic.List<CEntryDef>()

        let mutable curName = ""
        let curInputs = System.Collections.Generic.List<CEntryParameter>()
        let curOutputs = System.Collections.Generic.List<CEntryParameter>()
        let curStmts = System.Collections.Generic.List<CStatement>()
        let names = System.Collections.Generic.Dictionary<string, int>()

        member _.Name = name

        member _.Uniform(uname : string, ctype : CType) : E =
            match uniformTypes.TryGetValue uname with
            | true, t when t <> ctype ->
                failwithf
                    "[Wgsl] uniform %s re-declared with type %s"
                    uname
                    (Emit.ofCType t)
            | _ -> ()
            if not (uniformTypes.ContainsKey uname) then
                uniforms.Add { cUniformType = ctype; cUniformName = uname; cUniformBuffer = None; cUniformAccess = None }
                uniformTypes.[uname] <- ctype
            { e = CReadInput(ParameterKind.Uniform, ctype, uname, None) }

        /// declare a module struct type (emitted in the module header) and
        /// return its CType handle for fields, storage payloads and `ctor`.
        member _.Struct(sname : string, fields : list<CType * string>) : CType =
            if types |> Seq.exists (function CStructDef(n, _) -> n = sname) then
                failwithf "[Wgsl] struct %s declared twice" sname
            types.Add(CStructDef(sname, fields))
            CStruct(sname, fields)

        member private m.DeclareStorage(uname : string, elemType : CType, access : CStorageAccess) : SRef =
            let ptrType = CPointer elemType
            match uniformTypes.TryGetValue uname with
            | true, t when t <> ptrType ->
                failwithf "[Wgsl] uniform %s re-declared with type %s" uname (Emit.ofCType t)
            | _ -> ()
            if not (uniformTypes.ContainsKey uname) then
                uniforms.Add
                    {
                        cUniformType = ptrType
                        cUniformName = uname
                        cUniformBuffer = Some "StorageBuffer"
                        cUniformAccess = Some access
                    }
                uniformTypes.[uname] <- ptrType
            { name = uname; elemType = elemType }

        /// `var name: texture_2d<f32>` binding (D15); reads go through
        /// `sampleLevel`. Bindings are numbered after the uniform buffers and
        /// the storage buffers, sorted by name within the kind.
        member _.Texture(tname : string) : E =
            if not (uniformTypes.ContainsKey tname) then
                uniforms.Add
                    {
                        cUniformType = CImage
                        cUniformName = tname
                        cUniformBuffer = Some "WGSLTexture"
                        cUniformAccess = None
                    }
                uniformTypes.[tname] <- CImage
            { e = CReadInput(ParameterKind.Uniform, CImage, tname, None) }

        /// `var name: sampler` binding (D15); filter and address modes are the
        /// host bind group's business, they never cross the IR.
        member _.Sampler(sname : string) : E =
            if not (uniformTypes.ContainsKey sname) then
                uniforms.Add
                    {
                        cUniformType = CSampler
                        cUniformName = sname
                        cUniformBuffer = Some "WGSLSampler"
                        cUniformAccess = None
                    }
                uniformTypes.[sname] <- CSampler
            { e = CReadInput(ParameterKind.Uniform, CSampler, sname, None) }

        /// module-level function (D15): emitted before the entries, callable
        /// from any stage body. The body runs in its own declaration scope
        /// (Declare/Fresh included) and must end with `Ret`. Returns an F#
        /// function building the call expression.
        member m.Fn(fname : string, ret : CType, ps : list<CType * string>, body : E list -> CStatement) : (E list -> E) =
            if funcs |> Seq.exists (fun (s : CFunctionSignature, _) -> s.name = fname) then
                failwithf "[Wgsl] function %s declared twice" fname
            let sig_ =
                {
                    name = fname
                    returnType = ret
                    parameters =
                        ps
                        |> List.map (fun (t, n) -> { name = n; ctype = t; modifier = CParameterModifier.In })
                        |> List.toArray
                }
            m.Open(fname)
            let paramEs = ps |> List.map (fun (t, n) -> { e = CVar { name = n; ctype = t } })
            m.Add(body paramEs)
            funcs.Add(sig_, CSequential(List.ofSeq curStmts))
            fun (args : E list) ->
                { e = CCall(sig_, args |> List.map (fun (a : E) -> a.e) |> List.toArray) }

        /// `var<storage, read>` binding (read in any stage)
        member m.Storage(uname : string, elemType : CType) : SRef =
            m.DeclareStorage(uname, elemType, CStorageAccess.Read)

        /// `var<storage, read_write>` binding (compute stages only: the
        /// assembler already rejects writable storage reached from a vertex
        /// stage, same rule as the host)
        member m.StorageRW(uname : string, elemType : CType) : SRef =
            m.DeclareStorage(uname, elemType, CStorageAccess.Write)

        member private m.Fresh(bs : string) =
            let n =
                match names.TryGetValue bs with
                | true, k -> k + 1
                | _ -> 0
            names.[bs] <- n
            if n = 0 then bs else sprintf "%s_%d" bs n

        member _.Input(semantic : string, ctype : CType) : E =
            match curInputs |> Seq.tryFind (fun p -> p.cParamSemantic = semantic) with
            | Some p when p.cParamType <> ctype ->
                failwithf "[Wgsl] input %s already declared with another type" semantic
            | Some _ -> ()
            | None ->
                curInputs.Add
                    {
                        cParamType = ctype
                        cParamName = Emit.fieldOfSemantic semantic
                        cParamSemantic = semantic
                    }
            { e = CReadInput(ParameterKind.Input, ctype, semantic, None) }

        member m.Declare(bs : string, rhs : E) : E =
            let v = { name = m.Fresh(bs); ctype = rhs.ctype }
            curStmts.Add(CDeclare(v, Some(CRExpr rhs.e)))
            { e = CVar v }

        member m.WriteOut(semantic : string, ctype : CType, value : E) =
            curStmts.Add(m.Out(semantic, ctype, value))

        /// like WriteOut but returns the statement instead of appending it,
        /// so a conditional output can be written inside an If branch while
        /// the output parameter is still declared on first use
        member _.Out(semantic : string, ctype : CType, value : E) : CStatement =
            match curOutputs |> Seq.tryFind (fun p -> p.cParamSemantic = semantic) with
            | Some p when p.cParamType <> ctype ->
                failwithf "[Wgsl] output %s already declared with another type" semantic
            | Some _ -> ()
            | None ->
                curOutputs.Add
                    {
                        cParamType = ctype
                        cParamName = Emit.fieldOfSemantic semantic
                        cParamSemantic = semantic
                    }
            CWriteOutput(semantic, None, CRExpr value.e)

        member _.Add(stmt : CStatement) = curStmts.Add stmt
        member _.Nop : CStatement = CNop

        /// fragment discard; the assembler only accepts it in fragment stages
        member _.Discard() : CStatement =
            CDo(CCallIntrinsic(CType.CVoid, { intrinsicName = "discard" }, [||]))

        member _.Seq (stmts : list<CStatement>) : CStatement = CSequential stmts

        member _.If(cond : E, ifTrue : CStatement, ifFalse : CStatement) : CStatement =
            CIfThenElse(cond.e, ifTrue, ifFalse)

        /// i32 loop with inclusive upper bound and unit step (for k in 0..n);
        /// the body receives the loop variable handle.
        member m.ForVar(bs : string, fromE : E, bound : E, body : E -> CStatement) : CStatement =
            let v = { name = m.Fresh(bs); ctype = CType.i32 }
            let vexpr = { e = CVar v }
            let stmt = body vexpr
            CFor(
                CDeclare(v, Some(CRExpr fromE.e)),
                (le vexpr bound).e,
                CWrite(CLVar v, CAdd(CType.i32, CVar v, CValue(CType.i32, CLiteral.CIntegral 1L))),
                stmt
            )

        /// body-free variant of ForVar
        member m.For(bs : string, fromE : E, bound : E, body : CStatement) : CStatement =
            m.ForVar(bs, fromE, bound, fun _ -> body)

        /// assignment to a previously declared variable: `r = value;`
        member _.Assign(v : E, value : E) : CStatement =
            match v.e with
            | CVar cv when cv.ctype = value.ctype -> CWrite(CLVar cv, value.e)
            | CVar cv ->
                failwithf
                    "[Wgsl] assign %s (%s) from %s"
                    cv.name
                    (Emit.ofCType cv.ctype)
                    (Emit.ofCType value.ctype)
            | _ -> failwith "[Wgsl] assign target must be a declared variable"

        member _.Return() : CStatement = CReturn

        /// return a value (module functions only; entries write outputs with
        /// `WriteOut` and return void)
        member _.Ret(v : E) : CStatement = CReturnValue v.e

        /// runs the body eagerly, then freezes the entry. All entries of the
        /// module return their outputs struct; the emitter closes with
        /// `return _out`.
        member m.Entry(entryName : string, body : unit -> unit) =
            m.Open(entryName)
            body()
            m.Close(entryName, [])

        /// compute entry: carries the host's EntryDecoration.LocalSize, which
        /// the assembler emits as `@compute @workgroup_size(x, y, z)`; the
        /// entry name must use the cs_ prefix (D10).
        member m.Compute(entryName : string, sizeX : int, sizeY : int, sizeZ : int, body : unit -> unit) =
            m.Open(entryName)
            body()
            m.Close(entryName, [ EntryDecoration.LocalSize(sizeX, sizeY, sizeZ) ])

        member private m.Open(entryName : string) =
            curName <- entryName
            curInputs.Clear()
            curOutputs.Clear()
            curStmts.Clear()
            names.Clear()

        member private m.Close(entryName : string, decos : list<EntryDecoration>) =
            entries.Add
                {
                    cEntryName = entryName
                    cInputs = List.ofSeq curInputs
                    cOutputs = List.ofSeq curOutputs
                    cArguments = []
                    cReturnType = CType.CVoid
                    cBody = CSequential(List.ofSeq curStmts)
                    cDecorations = decos
                }

        member _.Build() : CModule =
            {
                types = List.ofSeq types
                values =
                    CUniformDef(List.ofSeq uniforms)
                    :: List.map (fun (s, b) -> CFunctionDef(s, b)) (List.ofSeq funcs)
                    @ List.map CEntryDef (List.ofSeq entries)
            }
