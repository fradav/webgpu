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
    var p: vec2<f32> = select(select(vec2<f32>(3.0, 1.0), vec2<f32>(-1.0, 1.0), (i32(input.VertexId) == 1)), vec2<f32>(-1.0, -3.0), (i32(input.VertexId) == 0));
    output.Positions = vec4<f32>(p, 0.0, 1.0);
    output.Uv = ((p * 0.5) + vec2<f32>(0.5, 0.5));
    return output;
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
    output.Colors = vec4<f32>((mix(vec3<f32>(0.10499999672174454, 0.14000000059604645, 0.16500000655651093), vec3<f32>(0.03999999910593033, 0.06199999898672104, 0.08500000089406967), smoothstep(0.0, 1.0, input.Uv.y)) + (vec3<f32>(0.07000000029802322, 0.14000000059604645, 0.17499999701976776) * (1.0 - smoothstep(0.0, 0.6000000238418579, length(((input.Uv - vec2<f32>(0.5, 0.5400000214576721)) * vec2<f32>(1.0, 1.5499999523162842))))))), 1.0);
    return output;
}

