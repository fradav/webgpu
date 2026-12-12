struct GlobalsData {
    dirI: f32,
    exposure: f32,
    groundColor: vec3<f32>,
    hemiI: f32,
    lightDir: vec3<f32>,
    noiseSize: vec2<f32>,
    proj: mat4x4<f32>,
    resolution: vec2<f32>,
    scale: f32,
    skyColor: vec3<f32>,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> globals: GlobalsData;

@group(0) @binding(1) var noiseTEX: texture_2d<f32>;
@group(0) @binding(2) var noiseSAM: sampler;

struct vs_main_input {
    @location(0) Nrm: vec3<f32>,
    @location(1) Pos: vec3<f32>,
};

struct vs_main_output {
    @location(0) Nrm: vec3<f32>,
    @builtin(position) Positions: vec4<f32>,
    @location(1) ViewPos: vec3<f32>,
};

@vertex
fn vs_main(input: vs_main_input) -> vs_main_output {
    var output: vs_main_output;
    var vp: vec4<f32> = (vec4<f32>(input.Pos, 1.0) * globals.view);
    output.Nrm = (vec4<f32>(input.Nrm, 0.0) * globals.view).xyz;
    output.Positions = (vp * globals.proj);
    output.ViewPos = vp.xyz;
    return output;
}

fn ShaderGen_Flower_uvSmooth_M4MzhW7xNR_QJK0O1x3mgsnXrMo(uv: vec2<f32>, res: vec2<f32>) -> vec2<f32> {
    return (uv + (((0.6000000238418579 * vec2<f32>(sin(((uv.x * res.x) * 6.2831854820251465)), sin(((uv.y * res.y) * 6.2831854820251465)))) / 6.2831854820251465) / res));
}

fn ShaderGen_Flower_getRand_zqfNXFhqjrpwXr6XFwEmZAPoUpo(pos: vec2<f32>) -> vec4<f32> {
    return textureSampleLevel(noiseTEX, noiseSAM, ShaderGen_Flower_uvSmooth_M4MzhW7xNR_QJK0O1x3mgsnXrMo((pos / globals.noiseSize), globals.noiseSize), 0.0);
}

fn ShaderGen_Flower_texh_Y7FrH_JWv75nRy2MwzxU7PmdbWA(p: vec2<f32>, lum: f32) -> f32 {
    var sq: f32 = sqrt((globals.resolution.x / 300.0));
    var t: f32 = ((1.0 - lum) * 5.0);
    var nIter: i32 = select(select(5, 4, (t < 3.0)), 3, (t < 2.0));
    var hatch: f32 = 0.0;
    var hatch2: f32 = 0.0;
    for (var i: i32 = 0; (i < nIter); i++) {
        var fi: f32 = f32(i);
        var ang: f32 = (-0.5 - ((0.07999999821186066 * fi) * fi));
        var c0: vec2<f32> = vec2<f32>(cos(ang), cos((ang - 1.600000023841858)));
        var c1: vec2<f32> = vec2<f32>((-c0.y), c0.x);
        var pp: vec2<f32> = (p / sq);
        var uvh: vec2<f32> = ((vec2<f32>(((c0.x * pp.x) + (c1.x * pp.y)), ((c0.y * pp.x) + (c1.y * pp.y))) * vec2<f32>(0.05000000074505806, 1.0)) * 1.2999999523162842);
        var term: f32 = ((1.0 - smoothstep(0.5, 1.5, (ShaderGen_Flower_getRand_zqfNXFhqjrpwXr6XFwEmZAPoUpo((uvh + vec2<f32>(sin(uvh.y), 0.0))).x + lum))) - (0.30000001192092896 * abs((ShaderGen_Flower_getRand_zqfNXFhqjrpwXr6XFwEmZAPoUpo(((p * 1.2000000476837158) / sq)) - ShaderGen_Flower_getRand_zqfNXFhqjrpwXr6XFwEmZAPoUpo((((p * 1.2000000476837158) / sq) + vec2<f32>(1.5, -1.5)))).z)));
        hatch = (hatch + term);
        hatch2 = max(hatch2, term);
    }
    return (1.0 - clamp(mix((hatch / f32(nIter)), hatch2, 0.5), 0.0, 1.0));
}

fn ShaderGen_Flower_texcube_F5VjGQzHPB4dkk_OIofkLIQmqkk(p: vec3<f32>, n: vec3<f32>, lum: f32, a: f32) -> f32 {
    var s: f32 = sin(a);
    var c: f32 = cos(a);
    var v: vec3<f32> = vec3<f32>(ShaderGen_Flower_texh_Y7FrH_JWv75nRy2MwzxU7PmdbWA(vec2<f32>(p.y, p.z), lum), ShaderGen_Flower_texh_Y7FrH_JWv75nRy2MwzxU7PmdbWA(vec2<f32>(((c * p.z) + (s * p.x)), (((-s) * p.z) + (c * p.x))), lum), ShaderGen_Flower_texh_Y7FrH_JWv75nRy2MwzxU7PmdbWA(vec2<f32>(((c * p.x) + (s * p.y)), (((-s) * p.x) + (c * p.y))), lum));
    return dot(v, vec3<f32>((n.x * n.x), (n.y * n.y), (n.z * n.z)));
}

struct fs_main_input {
    @location(0) Nrm: vec3<f32>,
    @location(1) ViewPos: vec3<f32>,
};

struct fs_main_output {
    @location(0) Colors: vec4<f32>,
};

@fragment
fn fs_main(input: fs_main_input) -> fs_main_output {
    var output: fs_main_output;
    var n: vec3<f32> = normalize(input.Nrm);
    var line: f32 = ShaderGen_Flower_texcube_F5VjGQzHPB4dkk_OIofkLIQmqkk((globals.scale * input.ViewPos), n, (3.0 * dot(((((mix(globals.groundColor, globals.skyColor, ((0.5 * dot(n, normalize((vec4<f32>(0.0, 1.0, 0.0, 0.0) * globals.view).xyz))) + 0.5)) * globals.hemiI) + vec3<f32>((max(0.0, dot(n, normalize((vec4<f32>(globals.lightDir, 0.0) * globals.view).xyz))) * globals.dirI))) * 0.06869126856327057) * globals.exposure), vec3<f32>(0.29899999499320984, 0.5870000123977661, 0.11400000005960464))), 0.39269909262657166);
    output.Colors = vec4<f32>(line, line, line, 1.0);
    return output;
}

