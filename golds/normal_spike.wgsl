diagnostic(off, derivative_uniformity);

struct UniformsData {
    proj: mat4x4<f32>,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

struct vs_main_input {
    @location(0) nrm: vec3<f32>,
    @location(1) pos: vec3<f32>,
};

struct vs_main_output {
    @location(0) nrm: vec3<f32>,
    @builtin(position) positions: vec4<f32>,
};

@vertex
fn vs_main(wgsl_in: vs_main_input) -> vs_main_output {
    var wgsl_out: vs_main_output;
    var vp: vec4<f32> = (vec4<f32>(wgsl_in.pos.x, wgsl_in.pos.y, wgsl_in.pos.z, 1.0) * uniforms.view);
    wgsl_out.nrm = (vec4<f32>(wgsl_in.nrm.x, wgsl_in.nrm.y, wgsl_in.nrm.z, 0.0) * uniforms.view).xyz;
    wgsl_out.positions = (vp * uniforms.proj);
    return wgsl_out;
}

struct fs_main_input {
    @location(0) nrm: vec3<f32>,
};

struct fs_main_output {
    @location(0) colors: vec4<f32>,
};

@fragment
fn fs_main(wgsl_in: fs_main_input) -> fs_main_output {
    var wgsl_out: fs_main_output;
    var n: vec3<f32> = normalize(wgsl_in.nrm);
    var c: vec3<f32> = ((n * 0.5) + vec3<f32>(0.5, 0.5, 0.5));
    wgsl_out.colors = vec4<f32>(c.x, c.y, c.z, 1.0);
    return wgsl_out;
}
