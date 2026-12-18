diagnostic(off, derivative_uniformity);

struct UniformsData {
    camPos: vec3<f32>,
    proj: mat4x4<f32>,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

struct vs_main_input {
    @location(0) nrm: vec3<f32>,
    @location(1) pos: vec3<f32>,
    @location(2) uv: vec2<f32>,
};

struct vs_main_output {
    @builtin(position) positions: vec4<f32>,
    @location(0) nrm: vec3<f32>,
    @location(1) uv: vec2<f32>,
    @location(2) world: vec3<f32>,
};

@vertex
fn vs_main(wgsl_in: vs_main_input) -> vs_main_output {
    var wgsl_out: vs_main_output;
    wgsl_out.positions = ((vec4<f32>(wgsl_in.pos.x, wgsl_in.pos.y, wgsl_in.pos.z, 1.0) * uniforms.view) * uniforms.proj);
    wgsl_out.nrm = wgsl_in.nrm;
    wgsl_out.uv = wgsl_in.uv;
    wgsl_out.world = wgsl_in.pos;
    return wgsl_out;
}

struct fs_main_input {
    @location(0) nrm: vec3<f32>,
    @location(1) uv: vec2<f32>,
    @location(2) world: vec3<f32>,
};

struct fs_main_output {
    @location(0) colors: vec4<f32>,
};

@fragment
fn fs_main(wgsl_in: fs_main_input) -> fs_main_output {
    var wgsl_out: fs_main_output;
    var viewDir: vec3<f32> = normalize((uniforms.camPos - wgsl_in.world));
    var n: vec3<f32> = normalize(wgsl_in.nrm);
    var ndv: f32 = dot(n, viewDir);
    if ((ndv <= 0.0)) {
        discard;
    }
    var fres: f32 = pow((1.0 - ndv), 4.0);
    var e: f32 = max(abs(((wgsl_in.uv.x * 2.0) - 1.0)), abs(((wgsl_in.uv.y * 2.0) - 1.0)));
    var rim: f32 = smoothstep(0.988, 1.0, e);
    var col: vec3<f32> = ((vec3<f32>(0.55, 0.75, 0.9) * (0.06 + (0.5 * fres))) + ((vec3<f32>(0.82, 0.94, 1.0) * rim) * 1.2));
    var a: f32 = ((0.015 + (0.16 * fres)) + (rim * 0.45));
    wgsl_out.colors = vec4<f32>(col.x, col.y, col.z, clamp(a, 0.0, 0.85));
    return wgsl_out;
}
