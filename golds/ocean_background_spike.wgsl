diagnostic(off, derivative_uniformity);

struct vs_main_input {
    @builtin(vertex_index) vertexId: u32,
};

struct vs_main_output {
    @builtin(position) positions: vec4<f32>,
    @location(0) uv: vec2<f32>,
};

@vertex
fn vs_main(wgsl_in: vs_main_input) -> vs_main_output {
    var wgsl_out: vs_main_output;
    var p: vec2<f32> = select(select(vec2<f32>(3.0, 1.0), vec2<f32>(-1.0, 1.0), (wgsl_in.vertexId == 1u)), vec2<f32>(-1.0, -3.0), (wgsl_in.vertexId == 0u));
    wgsl_out.positions = vec4<f32>(p.x, p.y, 0.0, 1.0);
    wgsl_out.uv = ((p * 0.5) + vec2<f32>(0.5, 0.5));
    return wgsl_out;
}

struct fs_main_input {
    @location(0) uv: vec2<f32>,
};

struct fs_main_output {
    @location(0) colors: vec4<f32>,
};

@fragment
fn fs_main(wgsl_in: fs_main_input) -> fs_main_output {
    var wgsl_out: fs_main_output;
    var d: vec2<f32> = ((wgsl_in.uv - vec2<f32>(0.5, 0.54)) * vec2<f32>(1.0, 1.55));
    var col: vec3<f32> = mix(vec3<f32>(0.105, 0.14, 0.165), vec3<f32>(0.04, 0.062, 0.085), smoothstep(0.0, 1.0, wgsl_in.uv.y));
    var glow: f32 = (1.0 - smoothstep(0.0, 0.6, length(d)));
    wgsl_out.colors = vec4<f32>((col.x + (0.07 * glow)), (col.y + (0.14 * glow)), (col.z + (0.175 * glow)), 1.0);
    return wgsl_out;
}
