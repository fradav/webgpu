
import { ofList } from "../fable_modules/fable-library-js.5.28.0/Map.js";
import { empty, ofArray } from "../fable_modules/fable-library-js.5.28.0/List.js";
import { comparePrimitives } from "../fable_modules/fable-library-js.5.28.0/Util.js";

export const code = "\nstruct GlobalsData {\n    camPos: vec3<f32>,\n    lightDir: vec3<f32>,\n    proj: mat4x4<f32>,\n    shaftI: f32,\n    time: f32,\n    view: mat4x4<f32>,\n};\n@group(0) @binding(0) var<uniform> globals: GlobalsData;\n\n\nstruct vs_main_input {\n    @location(0) Center: vec3<f32>,\n    @location(1) Corner: vec2<f32>,\n    @location(2) Seed: f32,\n};\n\nstruct vs_main_output {\n    @location(0) Local: vec2<f32>,\n    @builtin(position) Positions: vec4<f32>,\n    @location(1) Seed: f32,\n};\n\n@vertex\nfn vs_main(input: vs_main_input) -> vs_main_output {\n    var output: vs_main_output;\n    var l: vec3<f32> = normalize(globals.lightDir);\n    var axis: vec3<f32> = normalize(vec3<f32>(l.x, -1.0, l.z));\n    var raw: vec3<f32> = cross(axis, normalize((globals.camPos - input.Center)));\n    output.Local = input.Corner;\n    output.Positions = ((vec4<f32>(((input.Center + (normalize(select(raw, vec3<f32>(1.0, 0.0, 0.0), (dot(raw, raw) < 9.999999974752427E-07))) * (input.Corner.x * (0.1599999964237213 + (fract((input.Seed * 7.300000190734863)) * 0.25999999046325684))))) + (axis * ((input.Corner.y * 3.5) * 0.5))), 1.0) * globals.view) * globals.proj);\n    output.Seed = input.Seed;\n    return output;\n}\n\nstruct fs_main_input {\n    @location(0) Local: vec2<f32>,\n    @location(1) Seed: f32,\n};\n\nstruct fs_main_output {\n    @location(0) Colors: vec4<f32>,\n};\n\n@fragment\nfn fs_main(input: fs_main_input) -> fs_main_output {\n    var output: fs_main_output;\n    var across: f32 = (1.0 - abs(input.Local.x));\n    var a: f32 = ((((globals.shaftI * 0.23999999463558197) * (across * across)) * (0.30000001192092896 + (0.699999988079071 * smoothstep(-1.0, 1.0, input.Local.y)))) * (0.550000011920929 + (0.44999998807907104 * sin((((input.Local.x * 3.4000000953674316) + (input.Seed * 21.0)) + (globals.time * 0.699999988079071))))));\n    output.Colors = vec4<f32>((vec3<f32>(0.6200000047683716, 0.8600000143051147, 0.9800000190734863) * a), a);\n    return output;\n}\n\n\n";

export const group = 0;

export const binding = 0;

export const bufferSize = 176;

export const vertexEntry = "vs_main";

export const fragmentEntry = "fs_main";

export const offsets = ofList(ofArray([["camPos", 0], ["lightDir", 16], ["proj", 32], ["shaftI", 96], ["time", 100], ["view", 112]]), {
    Compare: (x, y) => (comparePrimitives(x, y) | 0),
});

export const textures = empty();

export const samplers = empty();

