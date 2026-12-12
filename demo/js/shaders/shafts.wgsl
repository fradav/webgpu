struct GlobalsData {
    camPos: vec3<f32>,
    lightDir: vec3<f32>,
    proj: mat4x4<f32>,
    shaftI: f32,
    time: f32,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> globals: GlobalsData;


struct vs_main_input {
    @location(0) Center: vec3<f32>,
    @location(1) Corner: vec2<f32>,
    @location(2) Seed: f32,
};

struct vs_main_output {
    @location(0) Local: vec2<f32>,
    @builtin(position) Positions: vec4<f32>,
    @location(1) Seed: f32,
};

@vertex
fn vs_main(input: vs_main_input) -> vs_main_output {
    var output: vs_main_output;
    var l: vec3<f32> = normalize(globals.lightDir);
    var axis: vec3<f32> = normalize(vec3<f32>(l.x, -1.0, l.z));
    var raw: vec3<f32> = cross(axis, normalize((globals.camPos - input.Center)));
    output.Local = input.Corner;
    output.Positions = ((vec4<f32>(((input.Center + (normalize(select(raw, vec3<f32>(1.0, 0.0, 0.0), (dot(raw, raw) < 9.999999974752427E-07))) * (input.Corner.x * (0.1599999964237213 + (fract((input.Seed * 7.300000190734863)) * 0.25999999046325684))))) + (axis * ((input.Corner.y * 3.5) * 0.5))), 1.0) * globals.view) * globals.proj);
    output.Seed = input.Seed;
    return output;
}

struct fs_main_input {
    @location(0) Local: vec2<f32>,
    @location(1) Seed: f32,
};

struct fs_main_output {
    @location(0) Colors: vec4<f32>,
};

@fragment
fn fs_main(input: fs_main_input) -> fs_main_output {
    var output: fs_main_output;
    var across: f32 = (1.0 - abs(input.Local.x));
    var a: f32 = ((((globals.shaftI * 0.23999999463558197) * (across * across)) * (0.30000001192092896 + (0.699999988079071 * smoothstep(-1.0, 1.0, input.Local.y)))) * (0.550000011920929 + (0.44999998807907104 * sin((((input.Local.x * 3.4000000953674316) + (input.Seed * 21.0)) + (globals.time * 0.699999988079071))))));
    output.Colors = vec4<f32>((vec3<f32>(0.6200000047683716, 0.8600000143051147, 0.9800000190734863) * a), a);
    return output;
}

