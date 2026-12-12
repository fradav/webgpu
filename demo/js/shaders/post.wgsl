struct GlobalsData {
    outline: f32,
    texelSize: vec2<f32>,
};
@group(0) @binding(0) var<uniform> globals: GlobalsData;

@group(0) @binding(1) var diffuseTEX: texture_2d<f32>;
@group(0) @binding(2) var normalsTEX: texture_2d<f32>;
@group(0) @binding(3) var diffuseSAM: sampler;
@group(0) @binding(4) var normalsSAM: sampler;

struct vs_main_input {
    @builtin(vertex_index) VertexId: u32,
};

struct vs_main_output {
    @builtin(position) Positions: vec4<f32>,
    @location(0) Uv: vec2<f32>,
};

@vertex
fn vs_main(input: vs_main_input) -> vs_main_output {
    var output: vs_main_output;
    var p: vec2<f32> = select(select(vec2<f32>(-1.0, 3.0), vec2<f32>(3.0, -1.0), (i32(input.VertexId) == 1)), vec2<f32>(-1.0, -1.0), (i32(input.VertexId) == 0));
    output.Positions = vec4<f32>(p, 0.0, 1.0);
    output.Uv = vec2<f32>(((p.x * 0.5) + 0.5), (0.5 - (p.y * 0.5)));
    return output;
}

fn ShaderGen_Post_luma_D21MiOzhEBp9EbWoJU5Yb00FUDZo(c: vec3<f32>) -> f32 {
    return dot(c, vec3<f32>(0.29899999499320984, 0.5870000123977661, 0.11400000005960464));
}

fn ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE(uv: vec2<f32>) -> f32 {
    return ShaderGen_Post_luma_D21MiOzhEBp9EbWoJU5Yb00FUDZo(textureSampleLevel(normalsTEX, normalsSAM, uv, 0.0).xyz);
}

struct fs_main_input {
    @location(0) Uv: vec2<f32>,
};

struct fs_main_output {
    @location(0) Colors: vec4<f32>,
};

@fragment
fn fs_main(input: fs_main_input) -> fs_main_output {
    var output: fs_main_output;
    var s00: f32 = ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(-1.0, -1.0))));
    var s20: f32 = ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(1.0, -1.0))));
    var s02: f32 = ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(-1.0, 1.0))));
    var s22: f32 = ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(1.0, 1.0))));
    var gx: f32 = (((s20 + (2.0 * ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(1.0, 0.0)))))) + s22) - ((s00 + (2.0 * ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(-1.0, 0.0)))))) + s02));
    var gy: f32 = (((s02 + (2.0 * ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(0.0, 1.0)))))) + s22) - ((s00 + (2.0 * ShaderGen_Post_nval_UmFxzKJ3sgd21Kzv7JJtTWsvLBE((input.Uv + (globals.texelSize * vec2<f32>(0.0, -1.0)))))) + s20));
    output.Colors = vec4<f32>(mix(textureSampleLevel(diffuseTEX, diffuseSAM, input.Uv, 0.0).xyz, vec3<f32>(0.3199999928474426, 0.11999999731779099, 0.20000000298023224), (smoothstep(0.0, 0.029999999329447746, ((gx * gx) + (gy * gy))) * globals.outline)), 1.0);
    return output;
}

