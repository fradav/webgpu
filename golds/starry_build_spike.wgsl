struct Star {
    dir: vec3<f32>,
    radius: f32,
    color: vec3<f32>,
    lum: f32,
};

struct UniformsData {
    count: f32,
    dimension: f32,
    harmonic: f32,
    logLambda: f32,
    rMax: f32,
    rMin: f32,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

@group(0) @binding(1) var<storage, read_write> stars: array<Star>;
var<private> wgsl_global_id: vec3<u32>;
var<private> wgsl_local_id: vec3<u32>;
var<private> wgsl_local_index: u32;
var<private> wgsl_workgroup_id: vec3<u32>;
var<private> wgsl_num_workgroups: vec3<u32>;
const wgsl_workgroup_size = vec3<i32>(64, 1, 1);

@compute
@workgroup_size(64, 1, 1)
fn cs_main(@builtin(global_invocation_id) wgsl_global_id_in: vec3<u32>, @builtin(local_invocation_id) wgsl_local_id_in: vec3<u32>, @builtin(local_invocation_index) wgsl_local_index_in: u32, @builtin(workgroup_id) wgsl_workgroup_id_in: vec3<u32>, @builtin(num_workgroups) wgsl_num_workgroups_in: vec3<u32>) {
    wgsl_global_id = wgsl_global_id_in;
    wgsl_local_id = wgsl_local_id_in;
    wgsl_local_index = wgsl_local_index_in;
    wgsl_workgroup_id = wgsl_workgroup_id_in;
    wgsl_num_workgroups = wgsl_num_workgroups_in;
    var i: i32 = vec3<i32>(wgsl_global_id).x;
    var hi: f32 = max(uniforms.rMax, (uniforms.rMin * 1.001));
    var loD: f32 = pow(uniforms.rMin, uniforms.dimension);
    var hiD: f32 = pow(hi, uniforms.dimension);
    var r: f32 = hi;
    var picked: bool = false;
    var z: f32 = ((2.0 * fract((sin(((f32(i) * 12.9898) + (f32(100) * 78.233))) * 43758.5453))) - 1.0);
    var phi: f32 = (6.2831853 * fract((sin(((f32(i) * 12.9898) + (f32(101) * 78.233))) * 43758.5453)));
    var s: f32 = sqrt(max(0.0, (1.0 - (z * z))));
    var dir: vec3<f32> = vec3<f32>((s * cos(phi)), z, (s * sin(phi)));
    var t: f32 = fract((sin(((f32(i) * 12.9898) + (f32(102) * 78.233))) * 43758.5453));
    var col: vec3<f32> = select(mix(vec3<f32>(1.0, 0.86, 0.64), vec3<f32>(0.68, 0.79, 1.0), ((t - 0.55) / 0.45)), mix(vec3<f32>(1.0, 0.55, 0.28), vec3<f32>(1.0, 0.86, 0.64), (t / 0.55)), (t < 0.55));
    var lum: f32 = ((0.25 + (4.0 * pow(fract((sin(((f32(i) * 12.9898) + (f32(103) * 78.233))) * 43758.5453)), 6.0))) / 0.8214286);
    if ((i < i32(uniforms.count))) {
        for (var k: i32 = 0; (k <= 31); k = (k + 1)) {
            if ((!picked)) {
                if ((fract((sin(((f32(i) * 12.9898) + (f32(((2 * k) + 1)) * 78.233))) * 43758.5453)) <= ((1.0 + (uniforms.harmonic * cos(((6.2831853 * log((pow((loD + (fract((sin(((f32(i) * 12.9898) + (f32((2 * k)) * 78.233))) * 43758.5453)) * (hiD - loD))), (1.0 / uniforms.dimension)) / uniforms.rMin))) / uniforms.logLambda)))) / (1.0 + uniforms.harmonic)))) {
                    r = pow((loD + (fract((sin(((f32(i) * 12.9898) + (f32((2 * k)) * 78.233))) * 43758.5453)) * (hiD - loD))), (1.0 / uniforms.dimension));
                    picked = true;
                }
            }
        }
        stars[i] = Star(dir, r, col, lum);
    }
}
