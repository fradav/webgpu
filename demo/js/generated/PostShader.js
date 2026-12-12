
import { ofList } from "../fable_modules/fable-library-js.5.28.0/Map.js";
import { ofArray } from "../fable_modules/fable-library-js.5.28.0/List.js";
import { comparePrimitives } from "../fable_modules/fable-library-js.5.28.0/Util.js";

export const code = "\nstruct GlobalsData {\n    outline: f32,\n    texelSize: vec2<f32>,\n};\n@group(0) @binding(0) var<uniform> globals: GlobalsData;\n\n@group(0) @binding(1) var diffuseTEX: texture_2d<f32>;\n@group(0) @binding(2) var normalsTEX: texture_2d<f32>;\n@group(0) @binding(3) var diffuseSAM: sampler;\n@group(0) @binding(4) var normalsSAM: sampler;\n\nstruct vs_main_input {\n    @builtin(vertex_index) VertexId: u32,\n};\n\nstruct vs_main_output {\n    @builtin(position) Positions: vec4<f32>,\n    @location(0) Uv: vec2<f32>,\n};\n\n@vertex\nfn vs_main(input: vs_main_input) -> vs_main_output {\n    var output: vs_main_output;\n    var p: vec2<f32> = select(select(vec2<f32>(-1.0, 3.0), vec2<f32>(3.0, -1.0), (i32(input.VertexId) == 1)), vec2<f32>(-1.0, -1.0), (i32(input.VertexId) == 0));\n    output.Positions = vec4<f32>(p, 0.0, 1.0);\n    output.Uv = vec2<f32>(((p.x * 0.5) + 0.5), (0.5 - (p.y * 0.5)));\n    return output;\n}\n\nfn ShaderGen_Post_luma_D21MiOzhEBp9EbWoJU5Yb00FUDZo(c: vec3<f32>) -> f32 {\n    return dot(c, vec3<f32>(0.29899999499320984, 0.5870000123977661, 0.11400000005960464));\n}\n\nfn ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE(uv: vec2<f32>) -> f32 {\n    return ShaderGen_Post_luma_D21MiOzhEBp9EbWoJU5Yb00FUDZo(textureSampleLevel(normalsTEX, normalsSAM, uv, 0.0).xyz);\n}\n\nstruct fs_main_input {\n    @location(0) Uv: vec2<f32>,\n};\n\nstruct fs_main_output {\n    @location(0) Colors: vec4<f32>,\n};\n\n@fragment\nfn fs_main(input: fs_main_input) -> fs_main_output {\n    var output: fs_main_output;\n    var s00: f32 = ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(-1.0, -1.0))));\n    var s20: f32 = ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(1.0, -1.0))));\n    var s02: f32 = ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(-1.0, 1.0))));\n    var s22: f32 = ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(1.0, 1.0))));\n    var gx: f32 = (((s20 + (2.0 * ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(1.0, 0.0)))))) + s22) - ((s00 + (2.0 * ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(-1.0, 0.0)))))) + s02));\n    var gy: f32 = (((s02 + (2.0 * ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(0.0, 1.0)))))) + s22) - ((s00 + (2.0 * ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(0.0, -1.0)))))) + s20));\n    output.Colors = vec4<f32>(mix(textureSampleLevel(diffuseTEX, diffuseSAM, input.Uv, 0.0).xyz, vec3<f32>(0.3199999928474426, 0.11999999731779099, 0.20000000298023224), (smoothstep(0.0, 0.029999999329447746, ((gx * gx) + (gy * gy))) * globals.outline)), 1.0);\n    return output;\n}\n\n\n";

export const group = 0;

export const binding = 0;

export const bufferSize = 16;

export const vertexEntry = "vs_main";

export const fragmentEntry = "fs_main";

export const offsets = ofList(ofArray([["outline", 0], ["texelSize", 8]]), {
    Compare: (x, y) => (comparePrimitives(x, y) | 0),
});

export const textures = ofArray([["diffuseTEX", 0, 1], ["normalsTEX", 0, 2]]);

export const samplers = ofArray([["diffuseSAM", 0, 3], ["normalsSAM", 0, 4]]);

