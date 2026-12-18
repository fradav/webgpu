struct Bounds {
    minX: f32,
    maxX: f32,
    minY: f32,
    maxY: f32,
};

struct StackEntry {
    px: f32,
    py: f32,
    angle: f32,
    parent: i32,
    parentAngle: f32,
    depth: f32,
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
    angle: f32,
    depth: f32,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

@group(0) @binding(1) var<storage, read_write> bounds: array<Bounds>;
@group(0) @binding(2) var<storage, read_write> bufA: array<u32>;
@group(0) @binding(3) var<storage, read_write> bufB: array<u32>;
@group(0) @binding(4) var<storage, read_write> _meta: array<u32>;
@group(0) @binding(5) var<storage, read_write> segments: array<Segment>;
@group(0) @binding(6) var<storage, read_write> stack: array<StackEntry>;
var<private> wgsl_global_id: vec3<u32>;
var<private> wgsl_local_id: vec3<u32>;
var<private> wgsl_local_index: u32;
var<private> wgsl_workgroup_id: vec3<u32>;
var<private> wgsl_num_workgroups: vec3<u32>;
const wgsl_workgroup_size = vec3<i32>(1, 1, 1);

@compute
@workgroup_size(1, 1, 1)
fn cs_main(@builtin(global_invocation_id) wgsl_global_id_in: vec3<u32>, @builtin(local_invocation_id) wgsl_local_id_in: vec3<u32>, @builtin(local_invocation_index) wgsl_local_index_in: u32, @builtin(workgroup_id) wgsl_workgroup_id_in: vec3<u32>, @builtin(num_workgroups) wgsl_num_workgroups_in: vec3<u32>) {
    wgsl_global_id = wgsl_global_id_in;
    wgsl_local_id = wgsl_local_id_in;
    wgsl_local_index = wgsl_local_index_in;
    wgsl_workgroup_id = wgsl_workgroup_id_in;
    wgsl_num_workgroups = wgsl_num_workgroups_in;
    bufA[0] = 88u;
    var len: i32 = 1;
    var last: i32 = (i32(uniforms.depth) - 1);
    var outLen: i32 = 0;
    for (var g: i32 = 0; (g <= last); g = (g + 1)) {
        outLen = 0;
        for (var i: i32 = 0; (i <= (len - 1)); i = (i + 1)) {
            if ((bufA[i] == 70u)) {
                bufB[outLen] = 70u;
                outLen = (outLen + 1);
                bufB[outLen] = 70u;
                outLen = (outLen + 1);
            } else {
                if ((bufA[i] == 88u)) {
                    bufB[outLen] = 70u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 43u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 91u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 91u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 88u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 93u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 45u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 88u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 93u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 45u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 70u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 91u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 45u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 70u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 88u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 93u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 43u;
                    outLen = (outLen + 1);
                    bufB[outLen] = 88u;
                    outLen = (outLen + 1);
                } else {
                    bufB[outLen] = bufA[i];
                    outLen = (outLen + 1);
                }
            }
        }
        len = outLen;
        for (var i1: i32 = 0; (i1 <= (len - 1)); i1 = (i1 + 1)) {
            bufA[i1] = bufB[i1];
        }
    }
    var minusAngle: f32 = (uniforms.angle * 0.9276812076568604);
    var px: f32 = 0.0;
    var py: f32 = -0.949999988079071;
    var ang: f32 = (1.570796251296997 + minusAngle);
    var parent: i32 = -1;
    var parentAngle: f32 = 1.570796251296997;
    var branchDepth: f32 = 0.0;
    var sp: i32 = 0;
    var segCount: i32 = 0;
    var minX: f32 = 0.0;
    var maxX: f32 = 0.0;
    var minY: f32 = -0.949999988079071;
    var maxY: f32 = -0.949999988079071;
    for (var i2: i32 = 0; (i2 <= (len - 1)); i2 = (i2 + 1)) {
        if ((bufA[i2] == 70u)) {
            if ((segCount < 32768)) {
                segments[segCount] = Segment(px, py, (px + (cos(ang) * 0.07470626384019852)), (py + (sin(ang) * 0.07470626384019852)), parent, (ang - parentAngle), 0.07470626384019852, branchDepth, f32(segCount), select(1, (segments[parent].chain + 1), (parent >= 0)));
                if ((px < minX)) {
                    minX = px;
                }
                if ((px > maxX)) {
                    maxX = px;
                }
                if ((py < minY)) {
                    minY = py;
                }
                if ((py > maxY)) {
                    maxY = py;
                }
                if (((px + (cos(ang) * 0.07470626384019852)) < minX)) {
                    minX = (px + (cos(ang) * 0.07470626384019852));
                }
                if (((px + (cos(ang) * 0.07470626384019852)) > maxX)) {
                    maxX = (px + (cos(ang) * 0.07470626384019852));
                }
                if (((py + (sin(ang) * 0.07470626384019852)) < minY)) {
                    minY = (py + (sin(ang) * 0.07470626384019852));
                }
                if (((py + (sin(ang) * 0.07470626384019852)) > maxY)) {
                    maxY = (py + (sin(ang) * 0.07470626384019852));
                }
                parent = segCount;
                segCount = (segCount + 1);
            }
            px = (px + (cos(ang) * 0.07470626384019852));
            py = (py + (sin(ang) * 0.07470626384019852));
            parentAngle = ang;
        } else {
            if ((bufA[i2] == 43u)) {
                ang = (ang - (uniforms.angle * 1.1583597660064697));
            } else {
                if ((bufA[i2] == 45u)) {
                    ang = (ang + minusAngle);
                } else {
                    if ((bufA[i2] == 91u)) {
                        if ((sp < 256)) {
                            stack[sp] = StackEntry(px, py, ang, parent, parentAngle, branchDepth);
                            sp = (sp + 1);
                            branchDepth = (branchDepth + 1.0);
                        }
                    } else {
                        if ((bufA[i2] == 93u)) {
                            if ((sp > 0)) {
                                sp = (sp - 1);
                                px = stack[sp].px;
                                py = stack[sp].py;
                                ang = stack[sp].angle;
                                parent = stack[sp].parent;
                                parentAngle = stack[sp].parentAngle;
                                branchDepth = stack[sp].depth;
                            }
                        }
                    }
                }
            }
        }
    }
    _meta[0] = u32(segCount);
    bounds[0] = Bounds(minX, maxX, minY, maxY);
}
