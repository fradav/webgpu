diagnostic(off, derivative_uniformity);

struct UniformsData {
    exposure: f32,
    height: f32,
    width: f32,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

@group(0) @binding(1) var<storage, read> pixels: array<vec4<f32>>;

struct vs_main_input {
    @builtin(vertex_index) vertexId: u32,
};

struct vs_main_output {
    @builtin(position) positions: vec4<f32>,
    @location(0) uV: vec2<f32>,
};

@vertex
fn vs_main(wgsl_in: vs_main_input) -> vs_main_output {
    var wgsl_out: vs_main_output;
    var id32: i32 = i32(wgsl_in.vertexId);
    var x: f32 = select(select(-1.0, -1.0, (id32 == 0)), 3.0, (id32 == 1));
    var y: f32 = select(select(3.0, -1.0, (id32 == 0)), -1.0, (id32 == 1));
    wgsl_out.positions = vec4<f32>(x, y, 0.0, 1.0);
    wgsl_out.uV = vec2<f32>(((x + 1.0) * 0.5), ((1.0 - y) * 0.5));
    return wgsl_out;
}

struct fs_main_input {
    @location(0) uV: vec2<f32>,
};

struct fs_main_output {
    @location(0) colors: vec4<f32>,
};

@fragment
fn fs_main(wgsl_in: fs_main_input) -> fs_main_output {
    var wgsl_out: fs_main_output;
    var c: vec3<f32> = (pixels[((min((i32(uniforms.height) - 1), max(0, i32((wgsl_in.uV.y * f32(i32(uniforms.height)))))) * i32(uniforms.width)) + min((i32(uniforms.width) - 1), max(0, i32((wgsl_in.uV.x * f32(i32(uniforms.width)))))))].xyz * uniforms.exposure);
    var mapped: vec3<f32> = vec3<f32>((1.0 - exp((-c.x))), (1.0 - exp((-c.y))), (1.0 - exp((-c.z))));
    wgsl_out.colors = vec4<f32>(sqrt(mapped.x), sqrt(mapped.y), sqrt(mapped.z), 1.0);
    return wgsl_out;
}
