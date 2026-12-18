module Wgsl.Emit

/// Micro-emitter for the phase-0 spike: enough WGSL emission to render and
/// judge the starry background module. The phase-2 work ports the real
/// FShade.WGSL Assembler.fs; this file exists so the spike produces WGSL text
/// that Dawn can actually compile. Deliberately not byte-compatible with the
/// host pipeline; golden-text parity is a phase-2 goal for the real port.

// ------------------------------------------------------------------
// types
// ------------------------------------------------------------------

let rec ofCType (t : CType) : string =
    match t with
    | CType.CBool -> "bool"
    | CType.CVoid -> "void"
    | CType.CInt(true, w) -> sprintf "i%d" w
    | CType.CInt(false, w) -> sprintf "u%d" w
    | CType.CFloat 32 -> "f32"
    | CType.CFloat w -> sprintf "f%d" w
    | CType.CColor(_, d)
    | CType.CVector(_, d) -> sprintf "vec%d<%s>" d (ofCType (elementT t))
    | CType.CMatrix(_, r, c) -> sprintf "mat%dx%d<%s>" r c (ofCType (elementT t))
    | CType.CArray(et, len) -> sprintf "array<%s, %d>" (ofCType et) len
    | CType.CPointer(et) -> sprintf "array<%s>" (ofCType et)
    | CType.CImage -> "texture_2d<f32>"
    | CType.CSampler -> "sampler"
    | CType.CStruct(n, _) -> n

and private elementT (t : CType) : CType =
    match t with
    | CType.CColor(et, _)
    | CType.CVector(et, _)
    | CType.CMatrix(et, _, _)
    | CType.CArray(et, _) -> et
    | _ -> t

// ------------------------------------------------------------------
// names
// ------------------------------------------------------------------

let private lowerFirst (s : string) =
    if System.String.IsNullOrEmpty s then s
    elif System.Char.IsLower s.[0] then s
    else string (System.Char.ToLower(s.[0])) + s.Substring 1

/// struct field name for a semantic; gl_* builtins keep their bare name
let fieldOfSemantic (sem : string) : string =
    if sem.StartsWith "gl_" then lowerFirst (sem.Substring 3)
    else lowerFirst sem

let private builtinOf (sem : string) : Option<string> =
    match sem with
    | "gl_Position" -> Some "position"
    | "gl_FragCoord" -> Some "position"
    | "gl_VertexIndex" -> Some "vertex_index"
    | "gl_InstanceIndex" -> Some "instance_index"
    | "gl_FrontFacing" -> Some "front_facing"
    | "gl_GlobalInvocationID" -> Some "global_invocation_id"
    | _ -> None

// ------------------------------------------------------------------
// expressions
// ------------------------------------------------------------------

type private Env =
    {
        inputField : Map<string, string>
        outField : Map<string, string>
        uniforms : Set<string>
    }

let private fmtFloat (x : float) =
    let s = string x
    if
        s.Contains "." || s.Contains "e" || s.Contains "E"
        || s.Contains "n" || s.Contains "N"
    then
        s
    else
        s + ".0"

let private fmtLiteral (t : CType) (lit : CLiteral) =
    match lit with
    | CLiteral.CBool v -> if v then "true" else "false"
    | CLiteral.CFractional v -> fmtFloat v
    | CLiteral.CIntegral v ->
        match t with
        | CType.CInt(false, _) -> sprintf "%d" v + "u"
        | CType.CInt(true, _) -> sprintf "%d" v + "i"
        | _ -> sprintf "%d" v

/// bases that need no parentheses before a `.` member/swizzle access
let private isAtomicBase (e : CExpr) =
    match e with
    | CVar _ | CField _ | CItem _ | CVecSwizzle _ | CVecItem _ | CReadInput _ -> true
    | _ -> false

let private swizzleName (c : CVecComponent) =
    match c with
    | CVecComponent.X -> "x"
    | CVecComponent.Y -> "y"
    | CVecComponent.Z -> "z"
    | _ -> "w"

let rec private binary (env : Env) (op : string) (l : CExpr) (r : CExpr) =
    sprintf "(%s %s %s)" (expr env l) op (expr env r)

and private call (env : Env) (name : string) (args : list<CExpr>) =
    sprintf "%s(%s)" name (args |> List.map (expr env) |> String.concat ", ")

and private readInput (env : Env) (kind : ParameterKind) (name : string) (index : Option<CExpr>) =
    let bs =
        match kind with
        | ParameterKind.Uniform ->
            if Set.contains name env.uniforms then
                "_params." + name
            else
                failwithf "[Wgsl] read of undeclared uniform %s" name
        | ParameterKind.Input ->
            match Map.tryFind name env.inputField with
            | Some field -> "_in." + field
            | None -> failwithf "[Wgsl] read of undeclared input %s" name
        | ParameterKind.Output ->
            match Map.tryFind name env.outField with
            | Some field -> "_out." + field
            | None -> failwithf "[Wgsl] read of undeclared output %s" name
        | _ -> failwithf "[Wgsl] parameter kind not ported"
    match index with
    | Some i -> sprintf "%s[%s]" bs (expr env i)
    | None -> bs

and private memberAccess (env : Env) (bs : CExpr) (suffix : string) =
    let b = if isAtomicBase bs then expr env bs else "(" + expr env bs + ")"
    b + "." + suffix

and private expr (env : Env) (e : CExpr) : string =
    match e with
    | CVar v -> v.name
    | CValue(t, lit) -> fmtLiteral t lit
    | CCall(f, args) ->
        sprintf "%s(%s)" f.name (args |> List.ofArray |> List.map (expr env) |> String.concat ", ")
    | CCallIntrinsic(_, f, args) ->
        call env f.intrinsicName (List.ofArray args)
    | CConditional(_, cond, ifTrue, ifFalse) ->
        // WGSL select(failValue, successValue, condition)
        call env "select" [ ifFalse; ifTrue; cond ]
    | CReadInput(kind, _, name, index) -> readInput env kind name index

    | CNeg(_, v) -> sprintf "(-%s)" (expr env v)
    | CNot(_, v) -> sprintf "(!%s)" (expr env v)

    | CAdd(_, l, r) -> binary env "+" l r
    | CSub(_, l, r) -> binary env "-" l r
    | CMul(_, l, r) -> binary env "*" l r
    | CDiv(_, l, r) -> binary env "/" l r
    | CMod(_, l, r) -> binary env "%" l r

    | CTranspose(_, v) -> call env "transpose" [ v ]
    | CMulMatMat(_, l, r) -> binary env "*" l r
    | CMulMatVec(_, l, r) -> binary env "*" l r
    | CMulVecMat(_, l, r) -> binary env "*" l r
    | CDot(_, l, r) -> call env "dot" [ l; r ]
    | CCross(_, l, r) -> call env "cross" [ l; r ]
    | CVecSwizzle(_, v, comps) ->
        memberAccess env v (comps |> List.map swizzleName |> String.concat "")
    | CVecItem(_, v, i) -> sprintf "%s[%s]" (expr env v) (expr env i)
    | CMatrixElement(_, m, r, c) ->
        // WGSL matrix member is column[row] — FShade stores row-major views
        sprintf "%s[%s][%s]" (expr env m) (expr env c) (expr env r)
    | CConvertMatrix(t, m) -> sprintf "%s(%s)" (ofCType t) (expr env m)
    | CNewVector(t, comps) -> call env (ofCType t) comps
    | CNewMatrix(t, elems) -> call env (ofCType t) elems
    | CMatrixFromRows(_, _) -> failwith "[Wgsl] CMatrixFromRows not ported"
    | CMatrixFromCols(_, _) -> failwith "[Wgsl] CMatrixFromCols not ported"
    | CMatrixRow(_, m, r) -> sprintf "%s[%s]" (expr env m) (expr env r)
    | CMatrixCol(_, m, c) -> sprintf "%s[%s]" (expr env m) (expr env c)

    | CVecLength(_, v) -> call env "length" [ v ]
    | CConvert(t, v) -> sprintf "%s(%s)" (ofCType t) (expr env v)

    | CAnd(l, r) -> binary env "&&" l r
    | COr(l, r) -> binary env "||" l r
    | CBitAnd(_, l, r) -> binary env "&" l r
    | CBitOr(_, l, r) -> binary env "|" l r
    | CBitXor(_, l, r) -> binary env "^" l r
    | CBitNot(_, v) -> sprintf "(~%s)" (expr env v)
    | CLeftShift(_, l, r) -> binary env "<<" l r
    | CRightShift(_, l, r) -> binary env ">>" l r

    | CLess(l, r) -> binary env "<" l r
    | CLequal(l, r) -> binary env "<=" l r
    | CGreater(l, r) -> binary env ">" l r
    | CGequal(l, r) -> binary env ">=" l r
    | CEqual(l, r) -> binary env "==" l r
    | CNotEqual(l, r) -> binary env "!=" l r

    | CVecAnyEqual _ | CVecAllNotEqual _
    | CVecAnyLess _ | CVecAllLess _
    | CVecAnyLequal _ | CVecAllLequal _
    | CVecAnyGreater _ | CVecAllGreater _
    | CVecAnyGequal _ | CVecAllGequal _ ->
        failwith "[Wgsl] vector reduction cases not ported in the micro-emitter"

    | CField(_, t, name) -> memberAccess env t name
    | CItem(_, t, i) -> sprintf "%s[%s]" (expr env t) (expr env i)

    | CNewStruct(t, args) ->
        sprintf "%s(%s)" (ofCType t) (args |> List.map (expr env) |> String.concat ", ")

// ------------------------------------------------------------------
// statements
// ------------------------------------------------------------------

let rec private assignedNames (acc : Set<string>) (s : CStatement) : Set<string> =
    match s with
    | CWrite(CLVar v, _) -> Set.add v.name acc
    | CSequential xs | CIsolated xs -> Seq.fold assignedNames acc xs
    | CIfThenElse(_, t, e) -> assignedNames (assignedNames acc t) e
    | CFor(init, _, step, body) ->
        assignedNames (assignedNames (assignedNames (assignedNames acc init) step) body) CNop
    | CWhile(_, body) | CDoWhile(_, body) -> assignedNames acc body
    | _ -> acc

let rec private lvalueExpr (env : Env) (l : CLExpr) : CExpr =
    match l with
    | CLVar v -> CVar v
    | CLField(t, inner, name) -> CField(t, lvalueExpr env inner, name)
    | CLItem(t, target, i) -> CItem(t, target, i)

let private lvalue (env : Env) (l : CLExpr) : string =
    expr env (lvalueExpr env l)

let rec private stmts (env : Env) (mutVars : Set<string>) (depth : int) (s : CStatement) : list<string> =
    let pad = "".PadLeft(depth * 2, ' ')
    match s with
    | CNop -> []
    | CDo e -> [ pad + expr env e + ";" ]
    | CDeclare(v, Some(CRExpr rhs)) ->
        let kw = if Set.contains v.name mutVars then "var mut" else "var"
        [ pad + sprintf "%s %s : %s = %s;" kw v.name (ofCType v.ctype) (expr env rhs) ]
    | CDeclare(v, None) ->
        let kw = if Set.contains v.name mutVars then "var mut" else "var"
        [ pad + sprintf "%s %s : %s;" kw v.name (ofCType v.ctype) ]
    | CWrite(l, v) -> [ pad + sprintf "%s = %s;" (lvalue env l) (expr env v) ]

    | CSequential xs | CIsolated xs -> List.collect (stmts env mutVars depth) xs

    | CWriteOutput(sem, _, CRExpr v) ->
        let field =
            match Map.tryFind sem env.outField with
            | Some f -> f
            | None -> failwithf "[Wgsl] write to undeclared output %s" sem
        [ pad + sprintf "_out.%s = %s;" field (expr env v) ]

    | CReturn -> [ pad + "return;" ]
    | CReturnValue v -> [ pad + sprintf "return %s;" (expr env v) ]
    | CBreak -> [ pad + "break;" ]
    | CContinue -> [ pad + "continue;" ]

    | CIfThenElse(cond, ifTrue, ifFalse) ->
        let head = pad + sprintf "if (%s) {" (expr env cond)
        let inner = stmts env mutVars (depth + 1) ifTrue
        match ifFalse with
        | CNop -> [ head ] @ inner @ [ pad + "}" ]
        | _ ->
            [ head ]
            @ inner
            @ [ pad + "} else {" ]
            @ stmts env mutVars (depth + 1) ifFalse
            @ [ pad + "}" ]

    | CFor(init, cond, step, body) ->
        let initS =
            match init with
            | CDeclare(v, Some(CRExpr rhs)) ->
                sprintf "var %s : %s = %s" v.name (ofCType v.ctype) (expr env rhs)
            | _ -> failwith "[Wgsl] CFor: unsupported init"
        let stepS =
            match step with
            | CWrite(CLVar v, value) -> sprintf "%s = %s" v.name (expr env value)
            | _ -> failwith "[Wgsl] CFor: unsupported step"
        [ pad + sprintf "for (%s; %s; %s) {" initS (expr env cond) stepS ]
        @ stmts env mutVars (depth + 1) body
        @ [ pad + "}" ]

    | CSwitch(_, _) -> failwith "[Wgsl] CSwitch not ported"
    | _ -> failwith "[Wgsl] statement case not ported"

// ------------------------------------------------------------------
// entries and module
// ------------------------------------------------------------------

let private stagePrefixOf (entryName : string) =
    if entryName.StartsWith "vs" then "Vs"
    elif entryName.StartsWith "fs" then "Fs"
    elif entryName.StartsWith "cs" then "Cs"
    else failwithf "[Wgsl] entry %s: name must start with vs/fs/cs" entryName

let private emitEntry (uniformNames : Set<string>) (e : CEntryDef) : list<string> =
    let prefix = stagePrefixOf e.cEntryName
    let inField sem = fieldOfSemantic sem
    let env : Env =
        {
            inputField = e.cInputs |> List.map (fun p -> p.cParamSemantic, inField p.cParamSemantic) |> Map.ofList
            outField = e.cOutputs |> List.map (fun p -> p.cParamSemantic, p.cParamName) |> Map.ofList
            uniforms = uniformNames
        }
    let mutVars = assignedNames Set.empty e.cBody

    let emitStruct (name : string) (members : list<CEntryParameter>) : list<string> =
        if List.isEmpty members then []
        else
            let mutable loc = 0
            let fields =
                members
                |> List.map (fun p ->
                    match builtinOf p.cParamSemantic with
                    | Some b ->
                        sprintf "@builtin(%s) %s : %s;" b p.cParamName (ofCType p.cParamType)
                    | None ->
                        let d = sprintf "@location(%d) %s : %s;" loc p.cParamName (ofCType p.cParamType)
                        loc <- loc + 1
                        d
                )
            ("struct " + name + " {") :: List.map (fun f -> "  " + f) fields @ [ "};" ]

    let inStruct = emitStruct (prefix + "In") e.cInputs
    let outStruct = emitStruct (prefix + "Out") e.cOutputs

    let hasInputs = not (List.isEmpty e.cInputs)
    let hasOutputs = not (List.isEmpty e.cOutputs)

    let sigLine =
        if hasInputs && hasOutputs then
            sprintf "fn %s(_in : %sIn) -> %sOut {" e.cEntryName prefix prefix
        elif hasInputs then
            sprintf "fn %s(_in : %sIn) {" e.cEntryName prefix
        elif hasOutputs then
            sprintf "fn %s() -> %sOut {" e.cEntryName prefix
        else
            sprintf "fn %s() {" e.cEntryName

    let body : list<string> =
        let outDecl = if hasOutputs then [ "  var _out : " + prefix + "Out;" ] else []
        let outRet = if hasOutputs then [ "  return _out;" ] else []
        outDecl @ stmts env mutVars 1 e.cBody @ outRet

    inStruct @ outStruct @ [ sigLine ] @ body @ [ "}" ]

let emitModule (m : CModule) : string =
    let uniforms = m.uniforms
    let uniformNames = uniforms |> List.map (fun u -> u.cUniformName) |> Set.ofList

    let lines : list<string> =
        [ "// generated by Wgsl (Fable path, phase-0 micro-emitter)" ]
        @ (if List.isEmpty uniforms then
               []
           else
               ("struct Params {")
               :: List.map
                   (fun (u : CUniform) -> sprintf "  %s : %s;" u.cUniformName (ofCType u.cUniformType))
                   uniforms
               @ [ "};"; "var<uniform> _params : Params;" ])
        @ (m.values
           |> List.collect (fun v ->
               match v with
               | CEntryDef e -> emitEntry uniformNames e
               | CUniformDef _ -> []
               | _ -> failwith "[Wgsl] module value not ported"))

    lines |> String.concat "\n"
