namespace Wgsl

/// IR types ported from FShade.Imperative.Ast, pruned to the subset the Fable
/// path needs and stripped of every reflection dependency. Divergences from the
/// source are tracked in JOURNAL.md. The shape stays intentionally close to
/// FShade so the phase-2 golden tests can compare emitted WGSL against the
/// FShade.WGSL assembler.

/// represents a type available in C-style languages
type CType =
    | CBool
    | CVoid
    | CInt of signed : bool * width : int
    | CFloat of width : int

    | CColor of elementType : CType * dim : int
    | CVector of elementType : CType * dim : int
    | CMatrix of elementType : CType * rows : int * cols : int

    | CArray of elementType : CType * length : int

    /// runtime-sized pointer carrier for storage-buffer uniforms: the WGSL
    /// backend lowers it to a runtime-sized `array<T>` (host parity arm
    /// `CPointer(_, et) -> Array(ofCType et, None)`). The host wraps the
    /// element in a CPointerModifier, which the port drops because the WGSL
    /// emission ignores it (JOURNAL.md, divergence D14).
    | CPointer of elementType : CType

    /// sampled 2D texture carrier: the WGSL backend binds it as
    /// `var name: texture_2d<f32>` and reads go through `textureSampleLevel`
    /// (JOURNAL.md, divergence D15: only the f32 2d sampled case the demos
    /// need; the host's sampler-state encoding lives host-side in the bind
    /// group, so no sampler descriptor crosses the IR).
    | CImage

    /// plain sampler binding `var name: sampler` (D15)
    | CSampler

    | CStruct of name : string * fields : list<CType * string>

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module CType =
    let f32 = CFloat 32
    let i32 = CInt(true, 32)
    let u32 = CInt(false, 32)
    let vec2 = CVector(f32, 2)
    let vec3 = CVector(f32, 3)
    let vec4 = CVector(f32, 4)
    let mat44 = CMatrix(f32, 4, 4)

type CVecComponent =
    | X = 0
    | Y = 1
    | Z = 2
    | W = 3

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module CVecComponent =
    let x = [ CVecComponent.X ]
    let y = [ CVecComponent.Y ]
    let z = [ CVecComponent.Z ]
    let w = [ CVecComponent.W ]
    let xy = [ CVecComponent.X; CVecComponent.Y ]
    let xyz = [ CVecComponent.X; CVecComponent.Y; CVecComponent.Z ]
    let xyzw = [ CVecComponent.X; CVecComponent.Y; CVecComponent.Z; CVecComponent.W ]

/// represents a function-parameter modifier
type CParameterModifier =
    | In
    | ByRef
    | Out

/// represents a parameter for a function
type CParameter =
    {
        name : string
        ctype : CType
        modifier : CParameterModifier
    }

/// represents a function signature
type CFunctionSignature =
    {
        name : string
        returnType : CType
        parameters : CParameter[]
    }

/// represents a variable
type CVar =
    {
        name : string
        ctype : CType
    }

/// represents a literal primitive value
type CLiteral =
    | CBool of bool
    | CIntegral of int64
    | CFractional of float

type ParameterKind =
    | Input = 0
    | Output = 1
    | Uniform = 2
    | Argument = 3

/// intrinsic identity: the WGSL backend owns the name table, so the obj-based
/// tag/additional fields of FShade are dropped (see JOURNAL.md, divergence D3).
type CIntrinsic =
    {
        intrinsicName : string
    }

/// represents a c-style expression
type CExpr =
    | CVar of CVar
    | CValue of CType * CLiteral
    | CCall of func : CFunctionSignature * args : CExpr[]
    | CCallIntrinsic of t : CType * func : CIntrinsic * args : CExpr[]
    | CConditional of ctype : CType * cond : CExpr * ifTrue : CExpr * ifFalse : CExpr

    | CReadInput of kind : ParameterKind * ctype : CType * name : string * index : Option<CExpr>

    | CNeg of CType * CExpr
    | CNot of CType * CExpr

    | CAdd of CType * CExpr * CExpr
    | CSub of CType * CExpr * CExpr
    | CMul of CType * CExpr * CExpr
    | CDiv of CType * CExpr * CExpr
    | CMod of CType * CExpr * CExpr

    | CTranspose of CType * CExpr
    | CMulMatMat of CType * CExpr * CExpr
    | CMulMatVec of CType * CExpr * CExpr
    | CMulVecMat of CType * CExpr * CExpr
    | CDot of CType * CExpr * CExpr
    | CCross of CType * CExpr * CExpr
    | CVecSwizzle of CType * CExpr * list<CVecComponent>
    | CVecItem of CType * CExpr * CExpr
    | CMatrixElement of t : CType * m : CExpr * r : CExpr * c : CExpr
    | CConvertMatrix of t : CType * m : CExpr
    | CNewVector of t : CType * components : list<CExpr>

    | CNewMatrix of t : CType * elements : list<CExpr>
    | CMatrixFromRows of t : CType * rows : list<CExpr>
    | CMatrixFromCols of t : CType * cols : list<CExpr>
    | CMatrixRow of t : CType * mat : CExpr * row : CExpr
    | CMatrixCol of t : CType * mat : CExpr * col : CExpr

    | CVecLength of t : CType * v : CExpr

    | CConvert of CType * CExpr

    | CAnd of CExpr * CExpr
    | COr of CExpr * CExpr
    | CBitAnd of CType * CExpr * CExpr
    | CBitOr of CType * CExpr * CExpr
    | CBitXor of CType * CExpr * CExpr
    | CBitNot of CType * CExpr

    | CLeftShift of CType * CExpr * CExpr
    | CRightShift of CType * CExpr * CExpr

    | CVecAnyEqual of CExpr * CExpr
    | CVecAllNotEqual of CExpr * CExpr
    | CVecAnyLess of CExpr * CExpr
    | CVecAllLess of CExpr * CExpr
    | CVecAnyLequal of CExpr * CExpr
    | CVecAllLequal of CExpr * CExpr
    | CVecAnyGreater of CExpr * CExpr
    | CVecAllGreater of CExpr * CExpr
    | CVecAnyGequal of CExpr * CExpr
    | CVecAllGequal of CExpr * CExpr

    | CLess of CExpr * CExpr
    | CLequal of CExpr * CExpr
    | CGreater of CExpr * CExpr
    | CGequal of CExpr * CExpr
    | CEqual of CExpr * CExpr
    | CNotEqual of CExpr * CExpr

    | CField of t : CType * target : CExpr * fieldName : string
    | CItem of t : CType * target : CExpr * index : CExpr

    | CNewStruct of t : CType * args : list<CExpr>

    member x.ctype =
        match x with
        | CVar v -> v.ctype
        | CValue(t, _) -> t
        | CCall(f, _) -> f.returnType
        | CCallIntrinsic(t, _, _) -> t
        | CConditional(t, _, _, _) -> t
        | CReadInput(_, t, _, _) -> t
        | CNeg(t, _) -> t
        | CNot(t, _) -> t
        | CAdd(t, _, _) -> t
        | CSub(t, _, _) -> t
        | CMul(t, _, _) -> t
        | CDiv(t, _, _) -> t
        | CMod(t, _, _) -> t
        | CConvert(t, _) -> t
        | CAnd _ | COr _ -> CType.CBool
        | CBitAnd(t, _, _) -> t
        | CBitOr(t, _, _) -> t
        | CBitXor(t, _, _) -> t
        | CBitNot(t, _) -> t
        | CLeftShift(t, _, _) -> t
        | CRightShift(t, _, _) -> t

        | CVecAnyLess _ | CVecAllLess _
        | CVecAnyLequal _ | CVecAllLequal _
        | CVecAnyGreater _ | CVecAllGreater _
        | CVecAnyGequal _ | CVecAllGequal _
        | CVecAnyEqual _ | CVecAllNotEqual _ -> CType.CBool

        | CLess _ | CLequal _ | CGreater _ | CGequal _ -> CType.CBool
        | CEqual _ | CNotEqual _ -> CType.CBool

        | CTranspose(t, _) -> t
        | CMulMatMat(t, _, _) -> t
        | CMulMatVec(t, _, _) -> t
        | CMulVecMat(t, _, _) -> t
        | CDot(t, _, _) -> t
        | CCross(t, _, _) -> t
        | CVecSwizzle(t, _, _) -> t
        | CVecItem(t, _, _) -> t
        | CMatrixElement(t, _, _, _) -> t
        | CConvertMatrix(t, _) -> t
        | CNewVector(t, _) -> t

        | CNewMatrix(t, _) -> t
        | CMatrixFromRows(t, _) -> t
        | CMatrixFromCols(t, _) -> t
        | CMatrixRow(t, _, _) -> t
        | CMatrixCol(t, _, _) -> t

        | CVecLength(t, _) -> t

        | CField(t, _, _) -> t
        | CItem(t, _, _) -> t

        | CNewStruct(t, _) -> t

/// r-value wrapper, as in FShade
type CRExpr =
    | CRExpr of CExpr

    member x.ctype =
        match x with
        | CRExpr e -> e.ctype

/// l-value, as in FShade
type CLExpr =
    | CLVar of CVar
    | CLField of CType * CLExpr * string
    | CLItem of CType * CExpr * CExpr

    member x.ctype =
        match x with
        | CLVar v -> v.ctype
        | CLField(t, _, _) -> t
        | CLItem(t, _, _) -> t

type CStatement =
    | CNop
    | CDo of CExpr
    | CDeclare of var : CVar * rhs : Option<CRExpr>
    | CWrite of lhs : CLExpr * value : CExpr

    | CIncrement of pre : bool * CLExpr
    | CDecrement of pre : bool * CLExpr

    | CSequential of list<CStatement>
    | CIsolated of list<CStatement>
    | CReturn

    | CWriteOutput of string * Option<CExpr> * CRExpr

    | CReturnValue of CExpr
    | CBreak
    | CContinue
    | CFor of init : CStatement * cond : CExpr * step : CStatement * body : CStatement
    | CWhile of guard : CExpr * body : CStatement
    | CDoWhile of guard : CExpr * body : CStatement
    | CIfThenElse of cond : CExpr * ifTrue : CStatement * ifFalse : CStatement
    | CSwitch of value : CExpr * cases : array<CLiteral * CStatement>

type EntryDecoration =
    | LocalSize of x : int * y : int * z : int

type CEntryParameter =
    {
        cParamType : CType
        cParamName : string
        cParamSemantic : string
    }

type CEntryDef =
    {
        cEntryName : string
        cInputs : list<CEntryParameter>
        cOutputs : list<CEntryParameter>
        cArguments : list<CEntryParameter>
        cReturnType : CType
        cBody : CStatement
        cDecorations : list<EntryDecoration>
    }

/// subset of the host StorageAccess flags: the WGSL assembler only
/// distinguishes read-only storage from writable storage, exactly as the
/// host's `Some BufferAccess.Read -> "read" | _ -> "read_write"` rule does.
type CStorageAccess =
    | Read
    | Write

/// the uniform carrier mirrors the host CUniform for address-space routing
/// (JOURNAL.md D14 overrides D4 for storage buffers only): cUniformBuffer is
/// the host's address-space marker ("StorageBuffer"; "SharedMemory" is not
/// ported and is rejected by the layout) and cUniformAccess replaces the
/// host's UniformDecoration.BufferAccess list, which carried nothing else
/// meaningful to WGSL. Uniform decorations remain pruned.
type CUniform =
    {
        cUniformType : CType
        cUniformName : string
        cUniformBuffer : string option
        cUniformAccess : CStorageAccess option
    }

type CValueDef =
    | CConstant of ctype : CType * name : string * init : CRExpr
    | CFunctionDef of signature : CFunctionSignature * body : CStatement
    | CEntryDef of CEntryDef
    | CUniformDef of list<CUniform>

type CTypeDef =
    | CStructDef of name : string * fields : list<CType * string>

type CModule =
    {
        types : list<CTypeDef>
        values : list<CValueDef>
    }
    member x.uniforms =
        let rec allUniforms (c : CValueDef) =
            match c with
            | CUniformDef us -> [ us ]
            | _ -> []

        x.values
        |> List.collect allUniforms
        |> List.concat
        |> List.distinctBy (fun u -> u.cUniformName)
        |> List.sortBy (fun u -> u.cUniformName)

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module CModule =
    let empty = { types = []; values = [] }
