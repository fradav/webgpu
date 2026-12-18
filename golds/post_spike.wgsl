diagnostic(off, derivative_uniformity);

struct UniformsData {
    outline: f32,
    texelSize: vec2<f32>,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

@group(0) @binding(1) var diffuseTexture: texture_2d<f32>;
@group(0) @binding(2) var normalsTexture: texture_2d<f32>;
@group(0) @binding(3) var diffuseSampler: sampler;
@group(0) @binding(4) var normalsSampler: sampler;
fn luma(c: vec3<f32>) -> f32 {
    return dot(c, vec3<f32>(0.299, 0.587, 0.114));
}

fn nval(uv: vec2<f32>) -> f32 {
    return luma(textureSampleLevel(normalsTexture, normalsSampler, uv, 0.0).xyz);
}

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
    var p: vec2<f32> = select(select(vec2<f32>(-1.0, 3.0), vec2<f32>(3.0, -1.0), (wgsl_in.vertexId == 1u)), vec2<f32>(-1.0, -1.0), (wgsl_in.vertexId == 0u));
    wgsl_out.positions = vec4<f32>(p.x, p.y, 0.0, 1.0);
    wgsl_out.uv = vec2<f32>(((p.x * 0.5) + 0.5), (0.5 - (p.y * 0.5)));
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
    var texel: vec2<f32> = uniforms.texelSize;
    var s00: f32 = nval((wgsl_in.uv + (texel * vec2<f32>(-1.0, -1.0))));
    var s10: f32 = nval((wgsl_in.uv + (texel * vec2<f32>(0.0, -1.0))));
    var s20: f32 = nval((wgsl_in.uv + (texel * vec2<f32>(1.0, -1.0))));
    var s01: f32 = nval((wgsl_in.uv + (texel * vec2<f32>(-1.0, 0.0))));
    var s21: f32 = nval((wgsl_in.uv + (texel * vec2<f32>(1.0, 0.0))));
    var s02: f32 = nval((wgsl_in.uv + (texel * vec2<f32>(-1.0, 1.0))));
    var s12: f32 = nval((wgsl_in.uv + (texel * vec2<f32>(0.0, 1.0))));
    var s22: f32 = nval((wgsl_in.uv + (texel * vec2<f32>(1.0, 1.0))));
    var gx: f32 = (((s20 + (2.0 * s21)) + s22) - ((s00 + (2.0 * s01)) + s02));
    var gy: f32 = (((s02 + (2.0 * s12)) + s22) - ((s00 + (2.0 * s10)) + s20));
    var g: f32 = ((gx * gx) + (gy * gy));
    var edge: f32 = (smoothstep(0.0, 0.03, g) * uniforms.outline);
    var baseCol: vec3<f32> = textureSampleLevel(diffuseTexture, diffuseSampler, wgsl_in.uv, 0.0).xyz;
    var lineColor: vec3<f32> = vec3<f32>(0.32, 0.12, 0.2);
    var out3: vec3<f32> = mix(baseCol, lineColor, edge);
    wgsl_out.colors = vec4<f32>(out3.x, out3.y, out3.z, 1.0);
    return wgsl_out;
}
