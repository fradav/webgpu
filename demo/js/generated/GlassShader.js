
import { ofList } from "../fable_modules/fable-library-js.5.28.0/Map.js";
import { empty, ofArray } from "../fable_modules/fable-library-js.5.28.0/List.js";
import { comparePrimitives } from "../fable_modules/fable-library-js.5.28.0/Util.js";

export const code = "\nstruct GlobalsData {\n    camPos: vec3<f32>,\n    proj: mat4x4<f32>,\n    view: mat4x4<f32>,\n};\n@group(0) @binding(0) var<uniform> globals: GlobalsData;\n\n\nstruct vs_main_input {\n    @location(0) Nrm: vec3<f32>,\n    @location(1) Pos: vec3<f32>,\n    @location(2) Uv: vec2<f32>,\n};\n\nstruct vs_main_output {\n    @location(0) Nrm: vec3<f32>,\n    @builtin(position) Positions: vec4<f32>,\n    @location(1) Uv: vec2<f32>,\n    @location(2) World: vec3<f32>,\n};\n\n@vertex\nfn vs_main(input: vs_main_input) -> vs_main_output {\n    var output: vs_main_output;\n    output.Nrm = input.Nrm;\n    output.Positions = ((vec4<f32>(input.Pos, 1.0) * globals.view) * globals.proj);\n    output.Uv = input.Uv;\n    output.World = input.Pos;\n    return output;\n}\n\nstruct fs_main_input {\n    @location(0) Nrm: vec3<f32>,\n    @location(1) Uv: vec2<f32>,\n    @location(2) World: vec3<f32>,\n};\n\nstruct fs_main_output {\n    @location(0) Colors: vec4<f32>,\n};\n\n@fragment\nfn fs_main(input: fs_main_input) -> fs_main_output {\n    var output: fs_main_output;\n    var ndv: f32 = dot(normalize(input.Nrm), normalize((globals.camPos - input.World)));\n    if ((ndv <= 0.0)) {\n        discard;\n    }\n    var fres: f32 = pow((1.0 - ndv), 4.0);\n    var rim: f32 = smoothstep(0.9879999756813049, 1.0, max(abs(((input.Uv.x * 2.0) - 1.0)), abs(((input.Uv.y * 2.0) - 1.0))));\n    output.Colors = vec4<f32>(((vec3<f32>(0.550000011920929, 0.75, 0.8999999761581421) * (0.05999999865889549 + (0.5 * fres))) + ((vec3<f32>(0.8199999928474426, 0.9399999976158142, 1.0) * rim) * 1.2000000476837158)), clamp(((0.014999999664723873 + (0.1599999964237213 * fres)) + (rim * 0.44999998807907104)), 0.0, 0.8500000238418579));\n    return output;\n}\n\n\n";

export const group = 0;

export const binding = 0;

export const bufferSize = 144;

export const vertexEntry = "vs_main";

export const fragmentEntry = "fs_main";

export const offsets = ofList(ofArray([["camPos", 0], ["proj", 16], ["view", 80]]), {
    Compare: (x, y) => (comparePrimitives(x, y) | 0),
});

export const textures = empty();

export const samplers = empty();

