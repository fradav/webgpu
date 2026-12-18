namespace Wgsl.Backend

// Port of the internal Analysis module of FShade.WGSL/Assembler.fs
// (lines 26-170). The algorithms are verbatim; only cases for IR nodes our
// pruned Ast.fs does not have are dropped (JOURNAL.md, divergence D5).

open System
open System.Collections.Generic
// PORT-NOTE: the host opened FShade / FShade.Imperative; here the C* IR types
// live in the parent namespace Wgsl (Ast.fs), which F# does not open
// automatically for the nested namespace Wgsl.Backend.
open Wgsl

module Analysis =

    let children (e : CExpr) : list<CExpr> =
        match e with
        | CVar _ | CValue _ -> []
        | CCall(_, args) | CCallIntrinsic(_, _, args) -> Array.toList args
        | CConditional(_, c, i, e) -> [c; i; e]
        | CReadInput(_, _, _, index) -> Option.toList index
        | CNeg(_, v) | CNot(_, v) | CTranspose(_, v) | CBitNot(_, v) | CConvert(_, v)
        | CConvertMatrix(_, v) | CVecLength(_, v) | CVecSwizzle(_, v, _)
        | CField(_, v, _) -> [v]
        // PORT-NOTE: CAddressOf removed from this or-pattern and CDebugPrintf
        // from its own arm: both pruned from the Fable IR subset (D5).
        | CAdd(_, l, r) | CSub(_, l, r) | CMul(_, l, r) | CDiv(_, l, r) | CMod(_, l, r)
        | CMulMatMat(_, l, r) | CMulMatVec(_, l, r) | CMulVecMat(_, l, r)
        | CDot(_, l, r) | CCross(_, l, r) | CVecItem(_, l, r)
        | CBitAnd(_, l, r) | CBitOr(_, l, r) | CBitXor(_, l, r)
        | CLeftShift(_, l, r) | CRightShift(_, l, r)
        | CMatrixRow(_, l, r) | CMatrixCol(_, l, r) | CItem(_, l, r)
        | CAnd(l, r) | COr(l, r)
        | CVecAnyEqual(l, r) | CVecAllNotEqual(l, r) | CVecAnyLess(l, r) | CVecAllLess(l, r)
        | CVecAnyLequal(l, r) | CVecAllLequal(l, r) | CVecAnyGreater(l, r) | CVecAllGreater(l, r)
        | CVecAnyGequal(l, r) | CVecAllGequal(l, r)
        | CLess(l, r) | CLequal(l, r) | CGreater(l, r) | CGequal(l, r) | CEqual(l, r) | CNotEqual(l, r) -> [l; r]
        | CMatrixElement(_, m, r, c) -> [m; r; c]
        | CNewVector(_, es) | CNewMatrix(_, es) | CMatrixFromRows(_, es) | CMatrixFromCols(_, es) | CNewStruct(_, es) -> es

    let rec exists (f : CExpr -> bool) (e : CExpr) =
        f e || (children e |> List.exists (exists f))

    /// True when evaluating the expression may have side effects (it calls a
    /// function of the module).
    let hasCall (e : CExpr) =
        e |> exists (function CCall _ -> true | _ -> false)

    // PORT-NOTE: the source also handled CLVecSwizzle, CLPtr, CLMatrixElement
    // and CLInput here; our Ast.fs CLExpr is CLVar | CLField | CLItem only.
    let rec private lexprs (e : CLExpr) : list<CExpr> =
        match e with
        | CLVar _ -> []
        | CLField(_, t, _) -> lexprs t
        | CLItem(_, t, i) -> [t; i]

    // PORT-NOTE: the CRArray case is gone: CRExpr is the only CRExpr case of
    // the Fable IR subset (D5).
    let private rexprs (e : CRExpr) =
        match e with
        | CRExpr e -> [e]

    /// All expressions that occur directly in the statement (not recursive
    /// into the expressions themselves).
    let rec statementExprs (s : CStatement) : list<CExpr> =
        match s with
        | CNop | CReturn | CBreak | CContinue -> []
        | CDo e | CReturnValue e -> [e]
        | CDeclare(_, r) -> r |> Option.map rexprs |> Option.defaultValue []
        | CWrite(l, v) -> v :: lexprs l
        | CIncrement(_, l) | CDecrement(_, l) -> lexprs l
        | CSequential ss | CIsolated ss -> ss |> List.collect statementExprs
        | CWriteOutput(_, i, v) -> Option.toList i @ rexprs v
        | CFor(i, c, s, b) -> c :: (statementExprs i @ statementExprs s @ statementExprs b)
        | CWhile(g, b) | CDoWhile(g, b) -> g :: statementExprs b
        | CIfThenElse(c, i, e) -> c :: (statementExprs i @ statementExprs e)
        | CSwitch(v, cases) -> v :: (cases |> Array.toList |> List.collect (snd >> statementExprs))

    /// Names of the module functions called by the statement.
    let calledFunctions (s : CStatement) : Set<string> =
        let result = HashSet<string>()
        let rec visit (e : CExpr) =
            match e with
            | CCall(f, _) -> result.Add f.name |> ignore
            | _ -> ()
            children e |> List.iter visit
        statementExprs s |> List.iter visit
        Set.ofSeq result

    let rec private iterStatements (f : CStatement -> unit) (s : CStatement) =
        f s
        match s with
        | CSequential ss | CIsolated ss -> ss |> List.iter (iterStatements f)
        | CFor(i, _, st, b) -> iterStatements f i; iterStatements f st; iterStatements f b
        | CWhile(_, b) | CDoWhile(_, b) -> iterStatements f b
        | CIfThenElse(_, i, e) -> iterStatements f i; iterStatements f e
        | CSwitch(_, cases) -> cases |> Array.iter (snd >> iterStatements f)
        | _ -> ()

    let rec private exprRoot (e : CExpr) =
        match e with
        | CVar v -> Some v.name
        | CField(_, t, _) | CItem(_, t, _) | CVecSwizzle(_, t, _) | CVecItem(_, t, _)
        | CMatrixElement(_, t, _, _) -> exprRoot t
        // PORT-NOTE: CAddressOf removed from the or-pattern (pruned IR, D5).
        | _ -> None

    // PORT-NOTE: CLVecSwizzle, CLMatrixElement, CLPtr and CLInput branches are
    // gone with the corresponding CLExpr cases of the source (our CLExpr is
    // CLVar | CLField | CLItem only).
    let rec private lexprRoot (e : CLExpr) =
        match e with
        | CLVar v -> Some v.name
        | CLField(_, t, _) -> lexprRoot t
        | CLItem(_, t, _) -> exprRoot t

    /// Names of the variables that are modified by the statement: assigned,
    /// or passed to a by-reference parameter.
    let mutatedVariables (s : CStatement) : Set<string> =
        let result = HashSet<string>()
        let add (o : option<string>) = o |> Option.iter (result.Add >> ignore)

        let rec visit (e : CExpr) =
            match e with
            | CCall(f, args) when f.parameters.Length = args.Length ->
                (f.parameters, args) ||> Array.iter2 (fun p a ->
                    if p.modifier <> CParameterModifier.In then add (exprRoot a))
            // PORT-NOTE: the `CAddressOf(_, t) -> add (exprRoot t)` case is
            // gone with CAddressOf (pruned IR, D5).
            | _ -> ()
            children e |> List.iter visit

        s |> iterStatements (fun st ->
            match st with
            | CWrite(l, _) | CIncrement(_, l) | CDecrement(_, l) -> add (lexprRoot l)
            | _ -> ())
        statementExprs s |> List.iter visit
        Set.ofSeq result

    /// Names of the uniforms (including storage buffers) the statement uses.
    let usedUniforms (s : CStatement) : Set<string> =
        let result = HashSet<string>()
        let rec visit (e : CExpr) =
            match e with
            | CReadInput(ParameterKind.Uniform, _, name, _) -> result.Add name |> ignore
            | _ -> ()
            children e |> List.iter visit
        // PORT-NOTE: the source's visitL also matched CLInput uniforms and the
        // CLVecSwizzle/CLMatrixElement cases; all three are absent from the
        // Fable IR subset, so only the CLField recursion remains.
        let rec visitL (l : CLExpr) =
            match l with
            | CLField(_, t, _) -> visitL t
            | _ -> ()
        s |> iterStatements (fun st ->
            match st with
            | CWrite(l, _) | CIncrement(_, l) | CDecrement(_, l) -> visitL l
            | _ -> ())
        statementExprs s |> List.iter visit
        Set.ofSeq result
