diagnostic(off, derivative_uniformity);

struct UniformsData {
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
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

@group(0) @binding(1) var noiseTexture: texture_2d<f32>;
@group(0) @binding(2) var noiseSampler: sampler;
fn uvSmooth(uv: vec2<f32>, res: vec2<f32>) -> vec2<f32> {
    return (uv + (((0.6 * vec2<f32>(sin(((uv.x * res.x) * 6.28318530718)), sin(((uv.y * res.y) * 6.28318530718)))) / 6.28318530718) / res));
}

fn getRand(pos: vec2<f32>) -> vec4<f32> {
    return textureSampleLevel(noiseTexture, noiseSampler, uvSmooth((pos / uniforms.noiseSize), uniforms.noiseSize), 0.0);
}

fn texh(p: vec2<f32>, lum: f32) -> f32 {
    var sq: f32 = sqrt((uniforms.resolution.x / 300.0));
    var r: vec4<f32> = (getRand(((p * 1.2) / sq)) - getRand((((p * 1.2) / sq) + (vec2<f32>(1.0, -1.0) * 1.5))));
    var t: f32 = ((1.0 - lum) * 5.0);
    var nIter: i32 = select(select(5, 4, (t < 3.0)), 3, (t < 2.0));
    var hatch: f32 = 0.0;
    var hatch2: f32 = 0.0;
    var fi: f32 = 0.0;
    var ang: f32 = 0.0;
    var c0: vec2<f32> = vec2<f32>(0.0, 0.0);
    var c1: vec2<f32> = vec2<f32>(0.0, 0.0);
    var pp: vec2<f32> = vec2<f32>(0.0, 0.0);
    var mp: vec2<f32> = vec2<f32>(0.0, 0.0);
    var uvh: vec2<f32> = vec2<f32>(0.0, 0.0);
    var rh: vec4<f32> = vec4<f32>(0.0, 0.0, 0.0, 0.0);
    var term: f32 = 0.0;
    for (var i: i32 = 0; (i <= (nIter - 1)); i = (i + 1)) {
        fi = f32(i);
        ang = (-0.5 - ((0.08 * fi) * fi));
        c0 = vec2<f32>(cos(ang), cos((ang - 1.6)));
        c1 = vec2<f32>((-c0.y), c0.x);
        pp = (p / sq);
        mp = vec2<f32>(((c0.x * pp.x) + (c1.x * pp.y)), ((c0.y * pp.x) + (c1.y * pp.y)));
        uvh = ((mp * vec2<f32>(0.05, 1.0)) * 1.3);
        rh = getRand((uvh + vec2<f32>(sin(uvh.y), 0.0)));
        term = ((1.0 - smoothstep(0.5, 1.5, (rh.x + lum))) - (0.3 * abs(r.z)));
        hatch = (hatch + term);
        hatch2 = max(hatch2, term);
    }
    return (1.0 - clamp(mix((hatch / f32(nIter)), hatch2, 0.5), 0.0, 1.0));
}

fn texcube(p: vec3<f32>, n: vec3<f32>, lum: f32, a: f32) -> f32 {
    return dot(vec3<f32>(texh(vec2<f32>(p.y, p.z), lum), texh(vec2<f32>(((cos(a) * p.z) + (sin(a) * p.x)), (((-sin(a)) * p.z) + (cos(a) * p.x))), lum), texh(vec2<f32>(((cos(a) * p.x) + (sin(a) * p.y)), (((-sin(a)) * p.x) + (cos(a) * p.y))), lum)), vec3<f32>((n.x * n.x), (n.y * n.y), (n.z * n.z)));
}

struct vs_main_input {
    @location(0) nrm: vec3<f32>,
    @location(1) pos: vec3<f32>,
};

struct vs_main_output {
    @location(0) nrm: vec3<f32>,
    @builtin(position) positions: vec4<f32>,
    @location(1) viewPos: vec3<f32>,
};

@vertex
fn vs_main(wgsl_in: vs_main_input) -> vs_main_output {
    var wgsl_out: vs_main_output;
    var vp: vec4<f32> = (vec4<f32>(wgsl_in.pos.x, wgsl_in.pos.y, wgsl_in.pos.z, 1.0) * uniforms.view);
    wgsl_out.nrm = (vec4<f32>(wgsl_in.nrm.x, wgsl_in.nrm.y, wgsl_in.nrm.z, 0.0) * uniforms.view).xyz;
    wgsl_out.positions = (vp * uniforms.proj);
    wgsl_out.viewPos = vp.xyz;
    return wgsl_out;
}

struct fs_main_input {
    @location(0) nrm: vec3<f32>,
    @location(1) viewPos: vec3<f32>,
};

struct fs_main_output {
    @location(0) colors: vec4<f32>,
};

@fragment
fn fs_main(wgsl_in: fs_main_input) -> fs_main_output {
    var wgsl_out: fs_main_output;
    var n: vec3<f32> = normalize(wgsl_in.nrm);
    var upV: vec3<f32> = normalize((vec4<f32>(0.0, 1.0, 0.0, 0.0) * uniforms.view).xyz);
    var lV: vec3<f32> = normalize((vec4<f32>(uniforms.lightDir.x, uniforms.lightDir.y, uniforms.lightDir.z, 0.0) * uniforms.view).xyz);
    var ndl: f32 = max(0.0, dot(n, lV));
    var w: f32 = ((0.5 * dot(n, upV)) + 0.5);
    var hemi: vec3<f32> = (mix(uniforms.groundColor, uniforms.skyColor, w) * uniforms.hemiI);
    var dir: vec3<f32> = vec3<f32>((ndl * uniforms.dirI), (ndl * uniforms.dirI), (ndl * uniforms.dirI));
    var lit: vec3<f32> = (((hemi + dir) * 0.06869126856327057) * uniforms.exposure);
    var luma: f32 = dot(lit, vec3<f32>(0.299, 0.587, 0.114));
    var lum: f32 = (3.0 * luma);
    var line: f32 = texcube((uniforms.scale * wgsl_in.viewPos), n, lum, 0.39269909262657166);
    wgsl_out.colors = vec4<f32>(line, line, line, 1.0);
    return wgsl_out;
}
