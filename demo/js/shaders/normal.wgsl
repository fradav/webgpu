struct GlobalsData {
    proj: mat4x4<f32>,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> globals: GlobalsData;


struct vs_main_input {
    @location(0) Nrm: vec3<f32>,
    @location(1) Pos: vec3<f32>,
};

struct vs_main_output {
    @location(0) Nrm: vec3<f32>,
    @builtin(position) Positions: vec4<f32>,
};

@vertex
fn vs_main(input: vs_main_input) -> vs_main_output {
    var output: vs_main_output;
    output.Nrm = (vec4<f32>(input.Nrm, 0.0) * globals.view).xyz;
    output.Positions = ((vec4<f32>(input.Pos, 1.0) * globals.view) * globals.proj);
    return output;
}

struct fs_main_input {
    @location(0) Nrm: vec3<f32>,
};

struct fs_main_output {
    @location(0) Colors: vec4<f32>,
};

@fragment
fn fs_main(input: fs_main_input) -> fs_main_output {
    var output: fs_main_output;
    output.Colors = vec4<f32>(((normalize(input.Nrm) * 0.5) + vec3<f32>(0.5, 0.5, 0.5)), 1.0);
    return output;
}

