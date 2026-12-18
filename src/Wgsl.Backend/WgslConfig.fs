namespace Wgsl.Backend

// Port of the Config type of FShade.WGSL/Assembler.fs (lines 13-24), verbatim.

/// Configuration of the WGSL backend.
type Config =
    {
        /// Bind group receiving every binding of the generated module. WGSL
        /// requires an explicit group for each binding; using a single group
        /// keeps the host code (and the `GPUBindGroupLayout`) simple.
        group : int
    }

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Config =
    let defaultConfig = { group = 0 }
