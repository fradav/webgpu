struct GlobalsData {
    proj: mat4x4<f32>,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> globals: GlobalsData;


struct vs_main_input {
    @location(0) Pos: vec3<f32>,
};

struct vs_main_output {
    @builtin(position) Positions: vec4<f32>,
};

@vertex
fn vs_main(input: vs_main_input) -> vs_main_output {
    var output: vs_main_output;
    output.Positions = ((vec4<f32>(input.Pos, 1.0) * globals.view) * globals.proj);
    return output;
}

struct fs_main_output {
    @location(0) Colors: vec4<f32>,
};

@fragment
fn fs_main() -> fs_main_output {
    var output: fs_main_output;
    output.Colors = vec4<f32>(0.16500000655651093, 0.2580000162124634, 0.30000001192092896, 0.30000001192092896);
    return output;
}

