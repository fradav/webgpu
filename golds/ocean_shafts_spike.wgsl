diagnostic(off, derivative_uniformity);

struct UniformsData {
    camPos: vec3<f32>,
    lightDir: vec3<f32>,
    proj: mat4x4<f32>,
    shaftI: f32,
    time: f32,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

struct vs_main_input {
    @location(0) center: vec3<f32>,
    @location(1) corner: vec2<f32>,
    @location(2) seed: f32,
};

struct vs_main_output {
    @location(0) local: vec2<f32>,
    @builtin(position) positions: vec4<f32>,
    @location(1) seed: f32,
};

@vertex
fn vs_main(wgsl_in: vs_main_input) -> vs_main_output {
    var wgsl_out: vs_main_output;
    var l: vec3<f32> = normalize(uniforms.lightDir);
    var axis: vec3<f32> = normalize(vec3<f32>(l.x, -1.0, l.z));
    var toCam: vec3<f32> = normalize((uniforms.camPos - wgsl_in.center));
    var raw: vec3<f32> = cross(axis, toCam);
    var right: vec3<f32> = normalize(select(raw, vec3<f32>(1.0, 0.0, 0.0), (dot(raw, raw) < 1E-06)));
    var w: f32 = (0.16 + (fract((wgsl_in.seed * 7.3)) * 0.26));
    var pos: vec3<f32> = ((wgsl_in.center + (right * (wgsl_in.corner.x * w))) + (axis * ((wgsl_in.corner.y * 3.5) * 0.5)));
    wgsl_out.local = wgsl_in.corner;
    wgsl_out.positions = ((vec4<f32>(pos.x, pos.y, pos.z, 1.0) * uniforms.view) * uniforms.proj);
    wgsl_out.seed = wgsl_in.seed;
    return wgsl_out;
}

struct fs_main_input {
    @location(0) local: vec2<f32>,
    @location(1) seed: f32,
};

struct fs_main_output {
    @location(0) colors: vec4<f32>,
};

@fragment
fn fs_main(wgsl_in: fs_main_input) -> fs_main_output {
    var wgsl_out: fs_main_output;
    var across: f32 = (1.0 - abs(wgsl_in.local.x));
    var a0: f32 = (across * across);
    var top: f32 = smoothstep(-1.0, 1.0, wgsl_in.local.y);
    var streak: f32 = (0.55 + (0.45 * sin((((wgsl_in.local.x * 3.4) + (wgsl_in.seed * 21.0)) + (uniforms.time * 0.7)))));
    var a: f32 = ((((uniforms.shaftI * 0.24) * a0) * (0.3 + (0.7 * top))) * streak);
    wgsl_out.colors = vec4<f32>((0.62 * a), (0.86 * a), (0.98 * a), a);
    return wgsl_out;
}
