diagnostic(off, derivative_uniformity);

struct UniformsData {
    proj: mat4x4<f32>,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

struct vs_main_input {
    @location(0) pos: vec3<f32>,
};

struct vs_main_output {
    @builtin(position) positions: vec4<f32>,
};

@vertex
fn vs_main(wgsl_in: vs_main_input) -> vs_main_output {
    var wgsl_out: vs_main_output;
    wgsl_out.positions = ((vec4<f32>(wgsl_in.pos.x, wgsl_in.pos.y, wgsl_in.pos.z, 1.0) * uniforms.view) * uniforms.proj);
    return wgsl_out;
}

struct fs_main_output {
    @location(0) colors: vec4<f32>,
};

@fragment
fn fs_main() -> fs_main_output {
    var wgsl_out: fs_main_output;
    wgsl_out.colors = vec4<f32>(0.165, 0.258, 0.3, 0.3);
    return wgsl_out;
}
