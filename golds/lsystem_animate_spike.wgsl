struct Bounds {
    minX: f32,
    maxX: f32,
    minY: f32,
    maxY: f32,
};

struct AnimSegment {
    ax: f32,
    ay: f32,
    bx: f32,
    by: f32,
    depth: f32,
    order: f32,
};

struct Segment {
    ax: f32,
    ay: f32,
    bx: f32,
    by: f32,
    parent: i32,
    restAngle: f32,
    length: f32,
    depth: f32,
    order: f32,
    chain: i32,
};

struct UniformsData {
    growth: f32,
    time: f32,
    wind: f32,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

@group(0) @binding(1) var<storage, read_write> animated: array<AnimSegment>;
@group(0) @binding(2) var<storage, read> bounds: array<Bounds>;
@group(0) @binding(3) var<storage, read> _meta: array<u32>;
@group(0) @binding(4) var<storage, read> segments: array<Segment>;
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
    var count: i32 = i32(_meta[0]);
    var seg: Segment = segments[i];
    var b: Bounds = bounds[0];
    var j: i32 = i;
    var m01: f32 = 0.0;
    var m11: f32 = 1.0;
    var tx: f32 = 0.0;
    var ty: f32 = 0.0;
    var m01n: f32 = 0.0;
    var m11n: f32 = 0.0;
    var txn: f32 = 0.0;
    var typ: f32 = 0.0;
    if ((i < count)) {
        for (var k: i32 = 0; (k <= (seg.chain - 1)); k = (k + 1)) {
            if ((j >= 0)) {
                m01n = ((cos(segments[j].restAngle) * m01) - (sin(segments[j].restAngle) * m11));
                m11n = ((sin(segments[j].restAngle) * m01) + (cos(segments[j].restAngle) * m11));
                txn = ((cos(segments[j].restAngle) * tx) - (sin(segments[j].restAngle) * ty));
                typ = (((sin(segments[j].restAngle) * tx) + (cos(segments[j].restAngle) * ty)) + select(0.0, (segments[segments[j].parent].length * clamp(((uniforms.growth * f32(count)) - segments[segments[j].parent].order), 0.0, 1.0)), (segments[j].parent >= 0)));
                m01 = m01n;
                m11 = m11n;
                tx = txn;
                ty = typ;
                j = segments[j].parent;
            }
        }
        animated[i] = AnimSegment((tx + (((((uniforms.wind * 0.05) * max(0.001, (b.maxY - b.minY))) * sin((uniforms.time * 1.1))) * clamp((((ty + -0.949999988079071) - b.minY) / max(0.001, (b.maxY - b.minY))), 0.0, 1.0)) * clamp((((ty + -0.949999988079071) - b.minY) / max(0.001, (b.maxY - b.minY))), 0.0, 1.0))), (ty + -0.949999988079071), ((tx + ((m01 * seg.length) * clamp(((uniforms.growth * f32(count)) - seg.order), 0.0, 1.0))) + (((((uniforms.wind * 0.05) * max(0.001, (b.maxY - b.minY))) * sin((uniforms.time * 1.1))) * clamp(((((ty + -0.949999988079071) + ((m11 * seg.length) * clamp(((uniforms.growth * f32(count)) - seg.order), 0.0, 1.0))) - b.minY) / max(0.001, (b.maxY - b.minY))), 0.0, 1.0)) * clamp(((((ty + -0.949999988079071) + ((m11 * seg.length) * clamp(((uniforms.growth * f32(count)) - seg.order), 0.0, 1.0))) - b.minY) / max(0.001, (b.maxY - b.minY))), 0.0, 1.0))), ((ty + -0.949999988079071) + ((m11 * seg.length) * clamp(((uniforms.growth * f32(count)) - seg.order), 0.0, 1.0))), seg.depth, seg.order);
    } else {
        animated[i] = AnimSegment(0.0, 0.0, 0.0, 0.0, 0.0, 1000000000.0);
    }
}
