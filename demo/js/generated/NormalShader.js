
import { ofList } from "../fable_modules/fable-library-js.5.28.0/Map.js";
import { empty, ofArray } from "../fable_modules/fable-library-js.5.28.0/List.js";
import { comparePrimitives } from "../fable_modules/fable-library-js.5.28.0/Util.js";

export const code = "\nstruct GlobalsData {\n    proj: mat4x4<f32>,\n    view: mat4x4<f32>,\n};\n@group(0) @binding(0) var<uniform> globals: GlobalsData;\n\n\nstruct vs_main_input {\n    @location(0) Nrm: vec3<f32>,\n    @location(1) Pos: vec3<f32>,\n};\n\nstruct vs_main_output {\n    @location(0) Nrm: vec3<f32>,\n    @builtin(position) Positions: vec4<f32>,\n};\n\n@vertex\nfn vs_main(input: vs_main_input) -> vs_main_output {\n    var output: vs_main_output;\n    output.Nrm = (vec4<f32>(input.Nrm, 0.0) * globals.view).xyz;\n    output.Positions = ((vec4<f32>(input.Pos, 1.0) * globals.view) * globals.proj);\n    return output;\n}\n\nstruct fs_main_input {\n    @location(0) Nrm: vec3<f32>,\n};\n\nstruct fs_main_output {\n    @location(0) Colors: vec4<f32>,\n};\n\n@fragment\nfn fs_main(input: fs_main_input) -> fs_main_output {\n    var output: fs_main_output;\n    output.Colors = vec4<f32>(((normalize(input.Nrm) * 0.5) + vec3<f32>(0.5, 0.5, 0.5)), 1.0);\n    return output;\n}\n\n\n";

export const group = 0;

export const binding = 0;

export const bufferSize = 128;

export const vertexEntry = "vs_main";

export const fragmentEntry = "fs_main";

export const offsets = ofList(ofArray([["proj", 0], ["view", 64]]), {
    Compare: (x, y) => (comparePrimitives(x, y) | 0),
});

export const textures = empty();

export const samplers = empty();

