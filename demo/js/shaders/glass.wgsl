struct GlobalsData {
    camPos: vec3<f32>,
    proj: mat4x4<f32>,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> globals: GlobalsData;


struct vs_main_input {
    @location(0) Nrm: vec3<f32>,
    @location(1) Pos: vec3<f32>,
    @location(2) Uv: vec2<f32>,
};

struct vs_main_output {
    @location(0) Nrm: vec3<f32>,
    @builtin(position) Positions: vec4<f32>,
    @location(1) Uv: vec2<f32>,
    @location(2) World: vec3<f32>,
};

@vertex
fn vs_main(input: vs_main_input) -> vs_main_output {
    var output: vs_main_output;
    output.Nrm = input.Nrm;
    output.Positions = ((vec4<f32>(input.Pos, 1.0) * globals.view) * globals.proj);
    output.Uv = input.Uv;
    output.World = input.Pos;
    return output;
}

struct fs_main_input {
    @location(0) Nrm: vec3<f32>,
    @location(1) Uv: vec2<f32>,
    @location(2) World: vec3<f32>,
};

struct fs_main_output {
    @location(0) Colors: vec4<f32>,
};

@fragment
fn fs_main(input: fs_main_input) -> fs_main_output {
    var output: fs_main_output;
    var ndv: f32 = dot(normalize(input.Nrm), normalize((globals.camPos - input.World)));
    if ((ndv <= 0.0)) {
        discard;
    }
    var fres: f32 = pow((1.0 - ndv), 4.0);
    var rim: f32 = smoothstep(0.9879999756813049, 1.0, max(abs(((input.Uv.x * 2.0) - 1.0)), abs(((input.Uv.y * 2.0) - 1.0))));
    output.Colors = vec4<f32>(((vec3<f32>(0.550000011920929, 0.75, 0.8999999761581421) * (0.05999999865889549 + (0.5 * fres))) + ((vec3<f32>(0.8199999928474426, 0.9399999976158142, 1.0) * rim) * 1.2000000476837158)), clamp(((0.014999999664723873 + (0.1599999964237213 * fres)) + (rim * 0.44999998807907104)), 0.0, 0.8500000238418579));
    return output;
}

