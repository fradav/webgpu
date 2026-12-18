namespace Wgsl.Backend

// Port of the internal Emit module of FShade.WGSL/Assembler.fs
// (lines 419-1445). Every emitted string, format and emission order is
// verbatim. Deleted parts are listed in file-local PORT-NOTEs: sampler /
// texture emission (emitTextureCall, samplerPair, the intrinsic-tag dispatch)
// and the IR cases pruned by JOURNAL.md D5 (CAddressOf, CDebugPrintf, CRArray,
// CLiteral.Null/CString, CLPtr/CLVecSwizzle/CLMatrixElement/CLInput).

open System
open System.Globalization
open System.Text
open System.Text.RegularExpressions
// PORT-NOTE: the host opened FShade / FShade.Imperative / Aardvark.Base; here
// the C* IR types live in the parent namespace Wgsl (Ast.fs), which F# does not
// open automatically for the nested namespace Wgsl.Backend. No Aardvark.Base
// substitution is needed in this module (the source used none of it here).
open Wgsl

module Emit =

    let indent (s : string) =
        if s = "" then ""
        else
            s.Split('\n')
            |> Array.map (fun l -> if l.Length > 0 then "    " + l else l)
            |> String.concat "\n"

    let private swizzle (c : list<CVecComponent>) =
        c |> List.map (fun c ->
            match c with
            | CVecComponent.X -> "x"
            | CVecComponent.Y -> "y"
            | CVecComponent.Z -> "z"
            | _ -> "w") |> String.concat ""

    let wty (t : CType) = WGSLType.ofCType t
    let private tname (t : CType) = WGSLType.name (WGSLType.ofCType t)

    // PORT-NOTE: isSamplerType is dropped: our CType has no CIntrinsic case,
    // so no value can be a sampler type. Its two call sites in the source
    // (CCall argument mapping, the uniform-read guard) collapse accordingly
    // and are marked there.

    // PORT-NOTE: the host passed RegexOptions.Compiled; Fable's regex shim
    // does not implement it. It is a JIT-cache hint only (no match semantics),
    // and the pattern is valid ECMAScript regex, so dropping it preserves
    // behaviour on both paths.
    let private simple = Regex(@"^[A-Za-z_][A-Za-z0-9_.]*$|^-?[0-9][0-9A-Za-z.+-]*$")

    /// Makes sure the expression can be used several times without being
    /// evaluated several times.
    let private once (s : Scope) (text : string) =
        if simple.IsMatch text then text
        else
            let t = s.ctx.Fresh()
            s.ctx.Hoist(sprintf "let %s = %s;" t text)
            t

    // -- type helpers ---------------------------------------------------------

    let private withScalar (scalar : WGSLScalar) (t : WGSLType) =
        match t with
        | Scalar _ -> Scalar scalar
        | Vector(d, _) -> Vector(d, scalar)
        | t -> t

    let private scalarOf (t : WGSLType) =
        match t with
        | Scalar s | Vector(_, s) -> Some s
        | _ -> None

    let private isNumeric (t : WGSLType) =
        match t with
        | Scalar s | Vector(_, s) -> s <> WGSLScalar.Bool
        | _ -> false

    let private isFloat (t : WGSLType) = scalarOf t = Some WGSLScalar.F32
    let private isInt (t : WGSLType) = (match scalarOf t with Some (WGSLScalar.I32 | WGSLScalar.U32) -> true | _ -> false)

    /// Converts a value of type `from` to `target` (WGSL has no implicit
    /// conversions). Scalars are splatted to vectors.
    let private conv (target : WGSLType) (from : WGSLType) (text : string) =
        if target = from then text
        else
            match target, from with
            | Vector(_, ts), Scalar fs when ts <> fs ->
                sprintf "%s(%s(%s))" (WGSLType.name target) (WGSLType.scalarName ts) text
            | (Scalar _ | Vector _), (Scalar _ | Vector _) ->
                sprintf "%s(%s)" (WGSLType.name target) text
            | _ ->
                failwithf "[WGSL] cannot convert %A to %A" from target

    /// The widest shape among the given types (a vector if there is one).
    let private widest (types : seq<WGSLType>) =
        types
        |> Seq.tryFind (function Vector _ -> true | _ -> false)
        |> Option.defaultWith (fun () -> Seq.head types)

    // -- literals -------------------------------------------------------------

    let private formatFloat (s : Scope) (v : float) =
        // WGSL rejects constant expressions that evaluate to NaN or infinity,
        // so these values are produced at runtime.
        let bits (name : string) (pattern : string) =
            let fn =
                s.ctx.Helper(name, fun () ->
                    sprintf "fn %s() -> f32 {\n    var bits = %s;\n    return bitcast<f32>(bits);\n}" name pattern)
            fn + "()"

        if Double.IsNaN v then bits "wgsl_nan" "0x7fc00000u"
        elif Double.IsPositiveInfinity v then bits "wgsl_inf" "0x7f800000u"
        elif Double.IsNegativeInfinity v then bits "wgsl_neg_inf" "0xff800000u"
        else
            // PORT-NOTE: verbatim from the host source. Byte-fidelity risk under
            // Fable: the shim for Double.ToString may not honour the "R"
            // round-trip format exactly; verify against the hosted golden corpus.
            let str = v.ToString("R", CultureInfo.InvariantCulture)
            if str.Contains "." || str.Contains "e" || str.Contains "E" then str
            else str + ".0"

    let private emitLiteral (s : Scope) (t : CType) (l : CLiteral) =
        match l with
        | CLiteral.CBool v -> if v then "true" else "false"
        // PORT-NOTE: the CLiteral.Null and CLiteral.CString arms are gone with
        // the pruned literal cases (JOURNAL.md D5).
        | CLiteral.CIntegral v ->
            match t with
            | CType.CInt(false, _) -> sprintf "%du" v
            | CType.CFloat _ -> formatFloat s (float v)
            | _ -> string v
        | CLiteral.CFractional v -> formatFloat s v

    // -- helper functions -----------------------------------------------------

    let private inverseHelper (s : Scope) (dim : int) =
        let name = sprintf "wgsl_inverse%d" dim
        s.ctx.Helper(name, fun () ->
            match dim with
            | 2 ->
                "fn wgsl_inverse2(m: mat2x2<f32>) -> mat2x2<f32> {\n" +
                "    let d = 1.0 / determinant(m);\n" +
                "    return mat2x2<f32>(m[1][1] * d, -m[0][1] * d, -m[1][0] * d, m[0][0] * d);\n" +
                "}"
            | 3 ->
                "fn wgsl_inverse3(m: mat3x3<f32>) -> mat3x3<f32> {\n" +
                "    let a = cross(m[1], m[2]);\n" +
                "    let b = cross(m[2], m[0]);\n" +
                "    let c = cross(m[0], m[1]);\n" +
                "    let d = 1.0 / dot(m[0], a);\n" +
                "    return transpose(mat3x3<f32>(a * d, b * d, c * d));\n" +
                "}"
            | 4 ->
                "fn wgsl_inverse4(m: mat4x4<f32>) -> mat4x4<f32> {\n" +
                "    let a = m[0].xyz;\n" +
                "    let b = m[1].xyz;\n" +
                "    let c = m[2].xyz;\n" +
                "    let d = m[3].xyz;\n" +
                "    let x = m[0].w;\n" +
                "    let y = m[1].w;\n" +
                "    let z = m[2].w;\n" +
                "    let w = m[3].w;\n" +
                "    var s = cross(a, b);\n" +
                "    var t = cross(c, d);\n" +
                "    var u = a * y - b * x;\n" +
                "    var v = c * w - d * z;\n" +
                "    let invDet = 1.0 / (dot(s, v) + dot(t, u));\n" +
                "    s *= invDet;\n" +
                "    t *= invDet;\n" +
                "    u *= invDet;\n" +
                "    v *= invDet;\n" +
                "    let r0 = cross(b, v) + t * y;\n" +
                "    let r1 = cross(v, a) - t * x;\n" +
                "    let r2 = cross(d, u) + s * w;\n" +
                "    let r3 = cross(u, c) - s * z;\n" +
                "    return transpose(mat4x4<f32>(\n" +
                "        vec4<f32>(r0, -dot(b, t)),\n" +
                "        vec4<f32>(r1, dot(a, t)),\n" +
                "        vec4<f32>(r2, -dot(d, s)),\n" +
                "        vec4<f32>(r3, dot(c, s))));\n" +
                "}"
            | d -> failwithf "[WGSL] invalid matrix dimension %d" d)

    /// WGSL has no matrix-to-matrix constructors. Missing elements are taken
    /// from the identity matrix (like the GLSL constructors do).
    let private matrixConvertHelper (s : Scope) (fromCols : int, fromRows : int) (toCols : int, toRows : int) =
        let name = sprintf "wgsl_mat%dx%d_from_mat%dx%d" toCols toRows fromCols fromRows
        s.ctx.Helper(name, fun () ->
            let columns =
                List.init toCols (fun c ->
                    let comps =
                        List.init toRows (fun r ->
                            if c < fromCols && r < fromRows then sprintf "m[%d][%d]" c r
                            elif c = r then "1.0"
                            else "0.0")
                    sprintf "vec%d<f32>(%s)" toRows (String.concat ", " comps))
            sprintf "fn %s(m: mat%dx%d<f32>) -> mat%dx%d<f32> {\n    return mat%dx%d<f32>(%s);\n}"
                name fromCols fromRows toCols toRows toCols toRows (String.concat ", " columns))

    let private matrixEqualHelper (s : Scope) (cols : int, rows : int) =
        let name = sprintf "wgsl_mat%dx%d_equal" cols rows
        s.ctx.Helper(name, fun () ->
            let checks = List.init cols (fun c -> sprintf "all(a[%d] == b[%d])" c c) |> String.concat " && "
            sprintf "fn %s(a: mat%dx%d<f32>, b: mat%dx%d<f32>) -> bool {\n    return %s;\n}" name cols rows cols rows checks)

    // -- expressions ----------------------------------------------------------

    let rec emitExpr (s : Scope) (e : CExpr) : string =
        match e with
        | CVar v ->
            let name = Keywords.sanitize v.name
            if Set.contains v.name s.pointers then sprintf "(*%s)" name else name

        | CValue(t, lit) -> emitLiteral s t lit

        | CCall(f, args) ->
            let args = Array.toList args
            let byRef =
                if f.parameters.Length = args.Length then
                    f.parameters |> Array.toList |> List.map (fun p -> p.modifier <> CParameterModifier.In)
                else
                    args |> List.map (fun _ -> false)

            // PORT-NOTE: the source built `values : CExpr option list` to mark
            // sampler arguments (None). Without sampler types every argument
            // keeps its value (the CAddressOf unwrap of by-ref arguments is gone
            // with CAddressOf, D5), so the option disappears and `texts` is just
            // the emission of all arguments, which is what the host did for
            // sampler-free calls.
            let texts = emitArgs s args

            let mutable remaining = texts
            let mutable writeBack = []

            let argTexts =
                (args, byRef) ||> List.map2 (fun arg byRef ->
                    let text = List.head remaining
                    remaining <- List.tail remaining
                    if not byRef then
                        [text]
                    else
                        match arg with
                        | CVar v when Set.contains v.name s.pointers ->
                            // already a pointer: pass it on
                            [Keywords.sanitize v.name]
                        | CVar v when not (Set.contains v.name s.valueParams) ->
                            ["&" + text]
                        | _ ->
                            // WGSL only accepts pointers to whole local
                            // variables. Everything else is copied in and
                            // out, which is what GLSL does for `inout`.
                            let tmp = s.ctx.Fresh()
                            s.ctx.Hoist(sprintf "var %s: %s = %s;" tmp (tname arg.ctype) text)
                            writeBack <- sprintf "%s = %s;" text tmp :: writeBack
                            ["&" + tmp])
                |> List.concat

            let call = sprintf "%s(%s)" (Keywords.sanitize f.name) (String.concat ", " argTexts)

            match List.rev writeBack with
            | [] -> call
            | writeBack ->
                let result =
                    if f.returnType = CType.CVoid then
                        s.ctx.Hoist(call + ";")
                        ""
                    else
                        let r = s.ctx.Fresh()
                        s.ctx.Hoist(sprintf "let %s = %s;" r call)
                        r
                for w in writeBack do s.ctx.Hoist w
                result

        | CReadInput(kind, t, name, index) ->
            let indexed (target : string) =
                match index with
                | Some i -> sprintf "%s[%s]" target (emitExpr s i)
                | None -> target

            match kind with
            | ParameterKind.Input ->
                match Map.tryFind name s.inputExpr with
                | Some e -> indexed e
                | None -> failwithf "[WGSL] unknown input '%s'" name

            | ParameterKind.Output ->
                match Map.tryFind name s.outputExpr with
                | Some (Some (e, _)) -> indexed e
                | Some None -> unsupported "the output '%s' does not exist in WebGPU and cannot be read" name
                | None -> failwithf "[WGSL] unknown output '%s'" name

            | ParameterKind.Uniform ->
                // PORT-NOTE: the source's "sampler used as a value" guard is
                // dropped with isSamplerType (no sampler types in the IR subset).
                let layout = s.ctx.Layout
                match Map.tryFind name layout.uniformExpr with
                | Some e -> indexed e
                | None ->
                    match Map.tryFind name layout.storageExpr with
                    | Some e -> indexed e
                    | None ->
                        // D15: texture and sampler bindings read as themselves
                        match Map.tryFind name layout.textureExpr with
                        | Some e -> e
                        | None ->
                            match Map.tryFind name layout.samplerExpr with
                            | Some e -> e
                            | None ->
                                let available =
                                    (layout.uniformExpr |> Map.toList |> List.map fst)
                                    @ (layout.storageExpr |> Map.toList |> List.map fst)
                                    @ (layout.textureExpr |> Map.toList |> List.map fst)
                                    @ (layout.samplerExpr |> Map.toList |> List.map fst)
                                    |> String.concat ", "
                                failwithf "[WGSL] unknown uniform '%s' (available: %s)" name available

            | k -> unsupported "parameters of kind %A are not available in WGSL" k

        | CCallIntrinsic(ret, f, args) -> emitIntrinsic s ret f args

        | CConditional(t, cond, i, e) ->
            let cond = emitExpr s cond
            let (it, ipre) = s.ctx.Capture(fun () -> emitExpr s i)
            let (et, epre) = s.ctx.Capture(fun () -> emitExpr s e)
            let ty = wty t

            let selectable = (match ty with Scalar _ | Vector _ -> true | _ -> false)

            // `select` evaluates both operands, so it is only used when that
            // cannot be observed. Everything else becomes an if/else.
            if selectable && List.isEmpty ipre && List.isEmpty epre && not (Analysis.hasCall i) && not (Analysis.hasCall e) then
                sprintf "select(%s, %s, %s)" et it cond
            else
                let tmp = s.ctx.Fresh()
                let branch (pre : list<string>) (value : string) =
                    pre @ [ sprintf "%s = %s;" tmp value ] |> String.concat "\n" |> indent
                s.ctx.Hoist(sprintf "var %s: %s;" tmp (WGSLType.name ty))
                s.ctx.Hoist(sprintf "if (%s) {\n%s\n} else {\n%s\n}" cond (branch ipre it) (branch epre et))
                tmp

        | CNeg(_, v) -> sprintf "(-%s)" (emitExpr s v)
        | CNot(_, v) -> sprintf "(!%s)" (emitExpr s v)

        | CAdd(_, l, r) -> binary s "+" l r
        | CSub(_, l, r) -> binary s "-" l r
        | CMul(_, l, r) -> binary s "*" l r
        | CDiv(_, l, r) -> binary s "/" l r

        | CMod(t, l, r) ->
            match wty t with
            | ty when isInt ty -> binary s "%" l r
            | _ ->
                // Same result as the GLSL backend: `mod` is floored, whereas
                // the WGSL `%` operator truncates.
                match emitArgs s [l; r] with
                | [l; r] ->
                    let l = once s l
                    let r = once s r
                    sprintf "(%s - %s * floor(%s / %s))" l r l r
                | _ -> failwith "unreachable"

        | CMulMatMat(_, l, r) | CMulMatVec(_, l, r) | CMulVecMat(_, l, r) ->
            // FShade matrices are row-major and are uploaded as they are, so
            // WGSL sees the transposed matrix and the operands swap.
            match emitArgs s [l; r] with
            | [l; r] -> sprintf "(%s * %s)" r l
            | _ -> failwith "unreachable"

        | CMatrixElement(_, m, r, c) ->
            match emitArgs s [m; r; c] with
            | [m; r; c] -> sprintf "%s[%s][%s]" m r c
            | _ -> failwith "unreachable"

        | CConvertMatrix(t, m) ->
            match wty t, wty m.ctype with
            | Matrix(tc, tr), Matrix(fc, fr) ->
                if (tc, tr) = (fc, fr) then emitExpr s m
                else sprintf "%s(%s)" (matrixConvertHelper s (fc, fr) (tc, tr)) (emitExpr s m)
            | a, b -> failwithf "[WGSL] invalid matrix conversion from %A to %A" b a

        | CTranspose(_, m) -> sprintf "transpose(%s)" (emitExpr s m)

        | CDot(_, l, r) -> call s "dot" [l; r]
        | CCross(_, l, r) -> call s "cross" [l; r]

        | CVecSwizzle(_, v, comps) -> sprintf "%s.%s" (emitExpr s v) (swizzle comps)
        | CVecItem(_, v, i) ->
            match emitArgs s [v; i] with
            | [v; i] -> sprintf "%s[%s]" v i
            | _ -> failwith "unreachable"

        | CNewVector(t, components) ->
            let ty = wty t
            let elem = scalarOf ty |> Option.get
            let texts = emitArgs s components
            let dim = (match ty with Vector(d, _) -> d | _ -> 1)
            match components, texts with
            | [ c ], [ text ] when (match wty c.ctype with Vector(d, _) -> d > dim | _ -> false) ->
                // a larger vector is truncated
                let ct = wty c.ctype
                let text = sprintf "%s.%s" text ("xyzw".Substring(0, dim))
                conv ty (Vector(dim, scalarOf ct |> Option.get)) text
            | _ ->
                let args =
                    (components, texts) ||> List.map2 (fun c text ->
                        let ct = wty c.ctype
                        conv (withScalar elem ct) ct text)
                sprintf "%s(%s)" (WGSLType.name ty) (String.concat ", " args)

        | CNewMatrix(t, elements) ->
            match wty t with
            | Matrix(cols, rows) ->
                match elements with
                | [ m ] when (match wty m.ctype with Matrix _ -> true | _ -> false) ->
                    emitExpr s (CConvertMatrix(t, m))
                | _ ->
                let ty = wty t
                let f32 = Scalar WGSLScalar.F32
                let texts =
                    (elements, emitArgs s elements) ||> List.map2 (fun e text -> conv f32 (wty e.ctype) text)
                match texts with
                | [ single ] when cols * rows > 1 ->
                    // a single value fills the diagonal
                    let v = once s single
                    let elems = List.init (cols * rows) (fun i -> if i / rows = i % rows then v else "0.0")
                    sprintf "%s(%s)" (WGSLType.name ty) (String.concat ", " elems)
                | _ ->
                    // The elements are given row by row, and a WGSL column
                    // holds a row of the matrix.
                    sprintf "%s(%s)" (WGSLType.name ty) (String.concat ", " texts)
            | ty -> failwithf "[WGSL] invalid matrix type %A" ty

        | CMatrixFromRows(t, rows) ->
            sprintf "%s(%s)" (tname t) (emitArgs s rows |> String.concat ", ")

        | CMatrixFromCols(t, cols) ->
            match wty t with
            | Matrix(c, r) ->
                sprintf "transpose(mat%dx%d<f32>(%s))" r c (emitArgs s cols |> String.concat ", ")
            | ty -> failwithf "[WGSL] invalid matrix type %A" ty

        | CMatrixRow(_, m, row) ->
            match emitArgs s [m; row] with
            | [m; row] -> sprintf "%s[%s]" m row
            | _ -> failwith "unreachable"

        | CMatrixCol(_, m, col) ->
            match emitArgs s [m; col] with
            | [m; col] -> sprintf "transpose(%s)[%s]" m col
            | _ -> failwith "unreachable"

        | CVecLength(_, v) -> sprintf "length(%s)" (emitExpr s v)

        | CConvert(t, v) ->
            let ty = wty t
            match ty with
            | Scalar _ | Vector _ -> conv ty (wty v.ctype) (emitExpr s v)
            | _ -> unsupported "conversions to %s are not available in WGSL" (WGSLType.name ty)

        | CAnd(l, r) -> shortCircuit s true l r
        | COr(l, r) -> shortCircuit s false l r

        | CBitAnd(_, l, r) -> binary s "&" l r
        | CBitOr(_, l, r) -> binary s "|" l r
        | CBitXor(_, l, r) -> binary s "^" l r
        | CBitNot(_, v) -> sprintf "(~%s)" (emitExpr s v)
        | CLeftShift(_, l, r) -> shift s "<<" l r
        | CRightShift(_, l, r) -> shift s ">>" l r

        | CVecAnyEqual(l, r) -> compare s "any" "==" l r
        | CVecAllNotEqual(l, r) -> compare s "all" "!=" l r
        | CVecAnyLess(l, r) -> compare s "any" "<" l r
        | CVecAllLess(l, r) -> compare s "all" "<" l r
        | CVecAnyLequal(l, r) -> compare s "any" "<=" l r
        | CVecAllLequal(l, r) -> compare s "all" "<=" l r
        | CVecAnyGreater(l, r) -> compare s "any" ">" l r
        | CVecAllGreater(l, r) -> compare s "all" ">" l r
        | CVecAnyGequal(l, r) -> compare s "any" ">=" l r
        | CVecAllGequal(l, r) -> compare s "all" ">=" l r

        | CLess(l, r) -> binary s "<" l r
        | CLequal(l, r) -> binary s "<=" l r
        | CGreater(l, r) -> binary s ">" l r
        | CGequal(l, r) -> binary s ">=" l r
        | CEqual(l, r) -> equality s true l r
        | CNotEqual(l, r) -> equality s false l r

        // PORT-NOTE: the CAddressOf arm ("&" + operand) and the CDebugPrintf arm
        // ("Debug.Printf is not available in WGSL") are gone with the pruned
        // expression cases (JOURNAL.md D5). By-reference calls now never carry
        // explicit address-of nodes; the CCall by-ref logic above covers them.

        | CField(_, target, name) -> sprintf "%s.%s" (emitExpr s target) (Keywords.sanitize name)
        | CItem(_, target, index) ->
            match emitArgs s [target; index] with
            | [target; index] -> sprintf "%s[%s]" target index
            | _ -> failwith "unreachable"

        | CNewStruct(t, args) ->
            sprintf "%s(%s)" (tname t) (emitArgs s args |> String.concat ", ")

    /// Emits the operands of an expression in order. When a later operand
    /// hoists statements, earlier operands with side effects are evaluated
    /// into temporaries first so that the evaluation order is preserved.
    and emitArgs (s : Scope) (args : list<CExpr>) : list<string> =
        let emitted = args |> List.map (fun a -> a, s.ctx.Capture(fun () -> emitExpr s a))

        let lastHoisting =
            emitted |> List.tryFindIndexBack (fun (_, (_, pre)) -> not (List.isEmpty pre)) |> Option.defaultValue -1

        emitted |> List.mapi (fun i (arg, (text, pre)) ->
            for p in pre do s.ctx.Hoist p
            if i < lastHoisting && Analysis.hasCall arg then
                let t = s.ctx.Fresh()
                s.ctx.Hoist(sprintf "let %s = %s;" t text)
                t
            else
                text)

    and private binary (s : Scope) (op : string) (l : CExpr) (r : CExpr) =
        match emitArgs s [l; r] with
        | [l; r] -> sprintf "(%s %s %s)" l op r
        | _ -> failwith "unreachable"

    and private call (s : Scope) (name : string) (args : list<CExpr>) =
        sprintf "%s(%s)" name (emitArgs s args |> String.concat ", ")

    and private compare (s : Scope) (reduce : string) (op : string) (l : CExpr) (r : CExpr) =
        match emitArgs s [l; r] with
        | [l; r] -> sprintf "%s(%s %s %s)" reduce l op r
        | _ -> failwith "unreachable"

    /// WGSL compares vectors component-wise and has no matrix comparison.
    and private equality (s : Scope) (equal : bool) (l : CExpr) (r : CExpr) =
        match wty l.ctype with
        | Vector _ ->
            if equal then compare s "all" "==" l r
            else compare s "any" "!=" l r
        | Matrix(cols, rows) ->
            let text = call s (matrixEqualHelper s (cols, rows)) [l; r]
            if equal then text else sprintf "(!%s)" text
        | Struct _ | Array _ ->
            unsupported "structs and arrays cannot be compared in WGSL"
        | _ ->
            binary s (if equal then "==" else "!=") l r

    /// The shift amount has to be unsigned in WGSL.
    and private shift (s : Scope) (op : string) (l : CExpr) (r : CExpr) =
        match emitArgs s [l; r] with
        | [lt; rt] ->
            let amount = withScalar WGSLScalar.U32 (wty l.ctype)
            sprintf "(%s %s %s)" lt op (conv amount (wty r.ctype) rt)
        | _ -> failwith "unreachable"

    /// `&&` and `||`: when the right operand needs statements, they must only
    /// run if the left operand does not decide the result.
    and private shortCircuit (s : Scope) (isAnd : bool) (l : CExpr) (r : CExpr) =
        let lt = emitExpr s l
        let (rt, rpre) = s.ctx.Capture(fun () -> emitExpr s r)
        if List.isEmpty rpre then
            sprintf "(%s %s %s)" lt (if isAnd then "&&" else "||") rt
        else
            let tmp = s.ctx.Fresh()
            let body = rpre @ [ sprintf "%s = %s;" tmp rt ] |> String.concat "\n" |> indent
            s.ctx.Hoist(sprintf "var %s: bool = %s;" tmp lt)
            s.ctx.Hoist(sprintf "if (%s%s) {\n%s\n}" (if isAnd then "" else "!") tmp body)
            tmp

    // -- intrinsics -----------------------------------------------------------

    // PORT-NOTE: the source dispatched on `f.tag`: `:? WGSLTextureCall` went to
    // emitTextureCall, a string tag was the [<WGSLIntrinsic("...")>] format
    // string (Regex.Replace over {n}), a null tag with an intrinsicName went to
    // emitOperation. Our CIntrinsic only carries intrinsicName (JOURNAL.md D3)
    // and textures/samplers are out of the phase-2 subset, so emitTextureCall
    // and the format-string path are dropped and the name path is kept. The
    // source's format-string regex machinery (Regex \{(\d+)\}) is unused here.
    and private emitIntrinsic (s : Scope) (ret : CType) (f : CIntrinsic) (args : CExpr[]) : string =
        emitOperation s ret f.intrinsicName (Array.toList args)

    and private emitOperation (s : Scope) (ret : CType) (name : string) (args : list<CExpr>) : string =
        let texts = emitArgs s args
        let types = args |> List.map (fun a -> wty a.ctype)
        let rt = wty ret
        let arg i = List.item i texts
        let argType i = List.item i types

        let requireCompute () =
            if not s.ctx.Compute then unsupported "%s is only available in compute shaders" name

        /// Converts the natural result of the operation to the expected type.
        let result (natural : WGSLType) (text : string) =
            if natural = rt || not (isNumeric rt) then text
            elif isFloat natural && isInt rt then conv rt natural (sprintf "round(%s)" text)
            else conv rt natural text

        /// Float-only functions: all arguments are converted to floats of the
        /// widest shape.
        let floatFn (wgslName : string) =
            let w = withScalar WGSLScalar.F32 (widest types)
            let args = (types, texts) ||> List.map2 (conv w)
            result w (sprintf "%s(%s)" wgslName (String.concat ", " args))

        /// Functions that work on any numeric type: all arguments are
        /// converted to the result type.
        let sameTypeFn (wgslName : string) =
            let t = if isNumeric rt then rt else widest types
            let args = (types, texts) ||> List.map2 (conv t)
            sprintf "%s(%s)" wgslName (String.concat ", " args)

        let bitTest (cmp : string) (pattern : string) =
            let w = withScalar WGSLScalar.F32 (argType 0)
            let u = withScalar WGSLScalar.U32 w
            let un = WGSLType.name u
            sprintf "((bitcast<%s>(%s) & %s(0x7fffffffu)) %s %s(%s))" un (conv w (argType 0) (arg 0)) un cmp un pattern

        match name with
        | "degrees" | "radians" | "sin" | "cos" | "tan" | "asin" | "acos" | "sinh" | "cosh" | "tanh"
        | "asinh" | "acosh" | "atanh" | "exp" | "exp2" | "log" | "log2" | "sqrt"
        | "floor" | "trunc" | "round" | "ceil" | "fract"
        | "pow" | "step" | "smoothstep" | "fma" | "normalize" | "reflect"
        | "dpdx" | "dpdy" | "dpdxFine" | "dpdyFine" | "dpdxCoarse" | "dpdyCoarse" ->
            floatFn name

        // D15: the only texture op in the port subset; arguments are not
        // numeric, so they are emitted verbatim (the sampleLevel helper in
        // the DSL guarantees the (texture, sampler, coords, lod) shape).
        | "textureSampleLevel" ->
            sprintf "textureSampleLevel(%s)" (String.concat ", " texts)

        | "atan" ->
            floatFn (if args.Length = 2 then "atan2" else "atan")

        | "cbrt" ->
            let w = withScalar WGSLScalar.F32 (argType 0)
            result w (sprintf "pow(%s, %s(1.0 / 3.0))" (conv w (argType 0) (arg 0)) (WGSLType.name w))

        | "distance" ->
            let w = withScalar WGSLScalar.F32 (widest types)
            let args = (types, texts) ||> List.map2 (conv w)
            result (Scalar WGSLScalar.F32) (sprintf "distance(%s)" (String.concat ", " args))

        | "refract" ->
            let w = withScalar WGSLScalar.F32 (widest [argType 0; argType 1])
            let eta = conv (Scalar WGSLScalar.F32) (argType 2) (arg 2)
            result w (sprintf "refract(%s, %s, %s)" (conv w (argType 0) (arg 0)) (conv w (argType 1) (arg 1)) eta)

        | "mix" ->
            // mix(x, y, a): `a` may be a scalar for vector operands
            let w = withScalar WGSLScalar.F32 (widest [argType 0; argType 1])
            let a = conv (withScalar WGSLScalar.F32 (argType 2)) (argType 2) (arg 2)
            result w (sprintf "mix(%s, %s, %s)" (conv w (argType 0) (arg 0)) (conv w (argType 1) (arg 1)) a)

        | "abs" | "sign" ->
            result (argType 0) (sprintf "%s(%s)" name (arg 0))

        | "min" | "max" | "clamp" ->
            sameTypeFn name

        | "saturate" ->
            let t = argType 0
            if isFloat t then result t (sprintf "saturate(%s)" (arg 0))
            else
                let n = WGSLType.name t
                result t (sprintf "clamp(%s, %s(0), %s(1))" (arg 0) n n)

        | "isnan" -> bitTest ">" "0x7f800000u"
        | "isnan_any" -> sprintf "any(%s)" (bitTest ">" "0x7f800000u")
        | "isnan_all" -> sprintf "all(%s)" (bitTest ">" "0x7f800000u")
        | "isinf" -> bitTest "==" "0x7f800000u"
        | "isinf_any" -> sprintf "any(%s)" (bitTest "==" "0x7f800000u")
        | "isinf_all" -> sprintf "all(%s)" (bitTest "==" "0x7f800000u")

        | "determinant" ->
            sprintf "determinant(%s)" (arg 0)

        | "inverse" ->
            match argType 0 with
            | Matrix(c, r) when c = r -> sprintf "%s(%s)" (inverseHelper s c) (arg 0)
            | t -> unsupported "only square matrices can be inverted (%s)" (WGSLType.name t)

        | "extractBits" ->
            let u32 = Scalar WGSLScalar.U32
            sprintf "extractBits(%s, %s, %s)" (arg 0) (conv u32 (argType 1) (arg 1)) (conv u32 (argType 2) (arg 2))

        | "insertBits" ->
            let u32 = Scalar WGSLScalar.U32
            sprintf "insertBits(%s, %s, %s, %s)" (arg 0) (conv (argType 0) (argType 1) (arg 1)) (conv u32 (argType 2) (arg 2)) (conv u32 (argType 3) (arg 3))

        | "reverseBits" | "countOneBits" | "firstLeadingBit" | "firstTrailingBit" ->
            result (argType 0) (sprintf "%s(%s)" name (arg 0))

        | "floatBitsToInt" | "floatBitsToUint" | "intBitsToFloat" | "uintBitsToFloat" ->
            sprintf "bitcast<%s>(%s)" (WGSLType.name rt) (arg 0)

        | "pack2x16unorm" | "pack2x16snorm" | "pack4x8unorm" | "pack4x8snorm"
        | "unpack2x16unorm" | "unpack2x16snorm" | "unpack4x8unorm" | "unpack4x8snorm" ->
            sprintf "%s(%s)" name (arg 0)

        | "discard" ->
            failwith "[WGSL] internal error: discard is a statement"

        | "workgroupBarrier" ->
            requireCompute ()
            "workgroupBarrier()"

        | "globalInvocationId" -> requireCompute (); "vec3<i32>(wgsl_global_id)"
        | "localInvocationId" -> requireCompute (); "vec3<i32>(wgsl_local_id)"
        | "workgroupId" -> requireCompute (); "vec3<i32>(wgsl_workgroup_id)"
        | "numWorkgroups" -> requireCompute (); "vec3<i32>(wgsl_num_workgroups)"
        | "localInvocationIndex" -> requireCompute (); "i32(wgsl_local_index)"
        | "workgroupSize" -> requireCompute (); "wgsl_workgroup_size"

        | "atomicAdd" | "atomicMin" | "atomicMax" | "atomicAnd" | "atomicOr" | "atomicXor"
        | "atomicExchange" | "atomicCompSwap" ->
            unsupported "atomic operations are not supported by the WGSL backend"

        | "unsupported:geometry" ->
            unsupported "WebGPU has no geometry shader stage"

        | "unsupported:raytracing" ->
            unsupported "WebGPU has no raytracing pipeline"

        | name ->
            failwithf "[WGSL] unknown intrinsic '%s'" name

    // PORT-NOTE: samplerPair and emitTextureCall (the WGSLTextureCall dispatch
    // for Sample/SampleLevel/Gather/Read/get_Size/…) are dropped: samplers and
    // textures are not in the Fable port subset, and their inputs
    // (CIntrinsic.tag with a WGSLTextureCall / CReadInput of sampler type)
    // cannot be constructed from this IR.

    and emitRExpr (s : Scope) (r : CRExpr) : string =
        match r with
        | CRExpr e -> emitExpr s e
        // PORT-NOTE: the CRArray arm is gone with the pruned CRExpr case (D5).

    and emitLExpr (s : Scope) (e : CLExpr) : string =
        match e with
        | CLVar v ->
            let name = Keywords.sanitize v.name
            if Set.contains v.name s.pointers then sprintf "(*%s)" name else name
        | CLField(_, target, name) -> sprintf "%s.%s" (emitLExpr s target) (Keywords.sanitize name)
        | CLItem(_, target, index) -> sprintf "%s[%s]" (emitExpr s target) (emitExpr s index)
        // PORT-NOTE: the CLPtr, CLVecSwizzle, CLMatrixElement and CLInput arms
        // are gone with the corresponding CLExpr cases absent from the Fable IR
        // subset.

    // -- statements -----------------------------------------------------------

    /// Emits a statement together with the statements its expressions hoist.
    let private withHoisted (s : Scope) (emit : unit -> string) =
        let (text, pre) = s.ctx.Capture emit
        pre @ [ text ] |> List.filter (fun l -> l <> "") |> String.concat "\n"

    // PORT-NOTE: the source additionally required `isNull f.tag`; our
    // CIntrinsic has no tag field (JOURNAL.md D3), the name alone identifies
    // the discard intrinsic.
    let private isDiscard (e : CExpr) =
        match e with
        | CCallIntrinsic(_, f, _) -> f.intrinsicName = "discard"
        | _ -> false

    let rec emitStatement (s : Scope) (st : CStatement) : string =
        let block (st : CStatement) = indent (emitStatement s st)

        match st with
        | CNop -> ""

        | CDo e ->
            if isDiscard e then
                if s.implicitLod <> Some true then unsupported "discard is only available in fragment shaders"
                "discard;"
            else
                withHoisted s (fun () ->
                    // WGSL has no expression statements, and the results of
                    // builtin functions must not be ignored
                    match e with
                    | CCall _ ->
                        // when the call itself had to be hoisted, only its
                        // (unused) result is left
                        match emitExpr s e with
                        | call when call.EndsWith ")" -> call + ";"
                        | _ -> ""
                    | CCallIntrinsic(CType.CVoid, _, _) -> emitExpr s e + ";"
                    | _ -> sprintf "_ = %s;" (emitExpr s e))

        | CDeclare(v, rhs) ->
            withHoisted s (fun () ->
                let ty = tname v.ctype
                let name = Keywords.sanitize v.name
                match rhs with
                | Some r -> sprintf "var %s: %s = %s;" name ty (emitRExpr s r)
                | None -> sprintf "var %s: %s;" name ty)

        | CWrite(lhs, value) ->
            withHoisted s (fun () ->
                let l = emitLExpr s lhs
                sprintf "%s = %s;" l (emitExpr s value))

        | CIncrement(_, v) ->
            // `++` and `--` only exist for integers
            withHoisted s (fun () ->
                if (match wty v.ctype with Scalar (WGSLScalar.I32 | WGSLScalar.U32) -> true | _ -> false) then sprintf "%s++;" (emitLExpr s v)
                else sprintf "%s += 1.0;" (emitLExpr s v))

        | CDecrement(_, v) ->
            withHoisted s (fun () ->
                if (match wty v.ctype with Scalar (WGSLScalar.I32 | WGSLScalar.U32) -> true | _ -> false) then sprintf "%s--;" (emitLExpr s v)
                else sprintf "%s -= 1.0;" (emitLExpr s v))

        | CSequential statements ->
            statements |> List.map (emitStatement s) |> List.filter (fun s -> s <> "") |> String.concat "\n"

        | CIsolated statements ->
            let inner = statements |> List.map (emitStatement s) |> List.filter (fun s -> s <> "") |> String.concat "\n"
            sprintf "{\n%s\n}" (indent inner)

        | CReturn ->
            match s.outputVar with
            | Some o -> sprintf "return %s;" o
            | None -> "return;"

        | CReturnValue v ->
            withHoisted s (fun () -> sprintf "return %s;" (emitExpr s v))

        | CWriteOutput(name, index, value) ->
            withHoisted s (fun () ->
                match Map.tryFind name s.outputExpr with
                | Some (Some (target, targetType)) ->
                    match index, value with
                    | None, CRExpr e ->
                        let text = emitExpr s e
                        let valueType = wty e.ctype
                        let text =
                            match targetType, valueType with
                            | (Scalar _ | Vector _), (Scalar _ | Vector _) -> conv targetType valueType text
                            | _ -> text
                        sprintf "%s = %s;" target text
                    // PORT-NOTE: the `None, CRArray(_, values)` arm is gone
                    // with the pruned CRArray case (D5).
                    | Some _, _ ->
                        unsupported "indexed outputs (arrays of varyings) are not available in WGSL"
                | Some None ->
                    // the output does not exist in WebGPU: evaluate and drop it
                    // PORT-NOTE: the CRArray arm is gone (D5); value is always
                    // a single CRExpr.
                    match value with
                    | CRExpr e -> sprintf "_ = %s;" (emitExpr s e)
                | None ->
                    failwithf "[WGSL] unknown output semantic '%s'" name)

        | CBreak -> "break;"
        | CContinue -> "continue;"

        | CFor(init, cond, step, body) ->
            let init = emitStatement s init
            let (cond, condPre) = s.ctx.Capture(fun () -> emitExpr s cond)
            let stepText = emitStatement s step
            let body = block body

            let inlineHeader =
                List.isEmpty condPre && not (init.Contains "\n") && not (stepText.Contains "\n")

            if inlineHeader then
                sprintf "for (%s; %s; %s) {\n%s\n}" (init.TrimEnd ';') cond (stepText.TrimEnd ';') body
            else
                // general form: a loop with the condition at the top and the
                // step in the `continuing` block (so `continue` still runs it)
                let test = condPre @ [ sprintf "if (!(%s)) { break; }" cond ] |> String.concat "\n"
                let continuing = if stepText = "" then "" else sprintf "\n    continuing {\n%s\n    }" (indent (indent stepText))
                let loop = sprintf "loop {\n%s\n%s%s\n}" (indent test) body continuing
                sprintf "{\n%s\n}" (indent ([ init; loop ] |> List.filter (fun l -> l <> "") |> String.concat "\n"))

        | CWhile(guard, body) ->
            let (guard, pre) = s.ctx.Capture(fun () -> emitExpr s guard)
            if List.isEmpty pre then
                sprintf "while (%s) {\n%s\n}" guard (block body)
            else
                let test = pre @ [ sprintf "if (!(%s)) { break; }" guard ] |> String.concat "\n"
                sprintf "loop {\n%s\n%s\n}" (indent test) (block body)

        | CDoWhile(guard, body) ->
            // the guard lives in the `continuing` block so that `continue`
            // evaluates it as well
            let (guard, pre) = s.ctx.Capture(fun () -> emitExpr s guard)
            let test = pre @ [ sprintf "break if (!(%s));" guard ] |> String.concat "\n"
            sprintf "loop {\n%s\n    continuing {\n%s\n    }\n}" (block body) (indent (indent test))

        | CIfThenElse(cond, i, CNop) ->
            withHoisted s (fun () -> sprintf "if (%s) {\n%s\n}" (emitExpr s cond) (block i))

        | CIfThenElse(cond, CNop, e) ->
            withHoisted s (fun () -> sprintf "if (!(%s)) {\n%s\n}" (emitExpr s cond) (block e))

        | CIfThenElse(cond, i, e) ->
            withHoisted s (fun () -> sprintf "if (%s) {\n%s\n} else {\n%s\n}" (emitExpr s cond) (block i) (block e))

        | CSwitch(value, cases) ->
            withHoisted s (fun () ->
                let unsigned = (match value.ctype with CType.CInt(false, _) -> true | _ -> false)
                // PORT-NOTE: the source marked `CLiteral.Null` cases as
                // `default`, sorted them last, and only appended its own
                // default clause when none was present. Null is pruned from the
                // Fable IR subset, so no case can be a default (the sort over a
                // single key is dropped as well) and the WGSL-required default
                // clause is always appended.
                let cases =
                    cases
                    |> Array.toList
                    |> List.map (fun (lit, body) ->
                        let label =
                            match lit with
                            | CLiteral.CIntegral v -> if unsigned then sprintf "case %du" v else sprintf "case %d" v
                            | _ -> unsupported "switch cases have to be integers in WGSL (%A)" lit
                        sprintf "%s: {\n%s\n}" label (block body))
                // WGSL requires a default clause
                let cases = cases @ [ "default: {\n}" ]
                sprintf "switch (%s) {\n%s\n}" (emitExpr s value) (indent (String.concat "\n" cases)))
