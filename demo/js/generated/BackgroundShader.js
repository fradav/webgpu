
import { empty } from "../fable_modules/fable-library-js.5.28.0/Map.js";
import { comparePrimitives } from "../fable_modules/fable-library-js.5.28.0/Util.js";
import { empty as empty_1 } from "../fable_modules/fable-library-js.5.28.0/List.js";

export const code = "\nstruct vs_main_input {\n    @builtin(vertex_index) VertexId: u32,\n};\n\nstruct vs_main_output {\n    @builtin(position) Positions: vec4<f32>,\n    @location(0) Uv: vec2<f32>,\n};\n\n@vertex\nfn vs_main(input: vs_main_input) -> vs_main_output {\n    var output: vs_main_output;\n    var p: vec2<f32> = select(select(vec2<f32>(3.0, 1.0), vec2<f32>(-1.0, 1.0), (i32(input.VertexId) == 1)), vec2<f32>(-1.0, -3.0), (i32(input.VertexId) == 0));\n    output.Positions = vec4<f32>(p, 0.0, 1.0);\n    output.Uv = ((p * 0.5) + vec2<f32>(0.5, 0.5));\n    return output;\n}\n\nstruct fs_main_input {\n    @location(0) Uv: vec2<f32>,\n};\n\nstruct fs_main_output {\n    @location(0) Colors: vec4<f32>,\n};\n\n@fragment\nfn fs_main(input: fs_main_input) -> fs_main_output {\n    var output: fs_main_output;\n    output.Colors = vec4<f32>((mix(vec3<f32>(0.10499999672174454, 0.14000000059604645, 0.16500000655651093), vec3<f32>(0.03999999910593033, 0.06199999898672104, 0.08500000089406967), smoothstep(0.0, 1.0, input.Uv.y)) + (vec3<f32>(0.07000000029802322, 0.14000000059604645, 0.17499999701976776) * (1.0 - smoothstep(0.0, 0.6000000238418579, length(((input.Uv - vec2<f32>(0.5, 0.5400000214576721)) * vec2<f32>(1.0, 1.5499999523162842))))))), 1.0);\n    return output;\n}\n\n\n";

export const group = 0;

export const binding = 0;

export const bufferSize = 0;

export const vertexEntry = "vs_main";

export const fragmentEntry = "fs_main";

export const offsets = empty({
    Compare: (x, y) => (comparePrimitives(x, y) | 0),
});

export const textures = empty_1();

export const samplers = empty_1();

