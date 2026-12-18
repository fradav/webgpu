struct Hit {
    t: f32,
    p: vec3<f32>,
    n: vec3<f32>,
    albedo: vec3<f32>,
    metal: f32,
};

struct UniformsData {
    bounces: f32,
    camDistance: f32,
    camPitch: f32,
    camYaw: f32,
    height: f32,
    lightAzimuth: f32,
    lightElevation: f32,
    sphereSpeed: f32,
    targetX: f32,
    targetY: f32,
    targetZ: f32,
    time: f32,
    width: f32,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

@group(0) @binding(1) var<storage, read_write> pixels: array<vec4<f32>>;
var<private> wgsl_global_id: vec3<u32>;
var<private> wgsl_local_id: vec3<u32>;
var<private> wgsl_local_index: u32;
var<private> wgsl_workgroup_id: vec3<u32>;
var<private> wgsl_num_workgroups: vec3<u32>;
const wgsl_workgroup_size = vec3<i32>(8, 8, 1);

fn triangle(x: f32) -> f32 {
    return (1.0 - (4.0 * abs((fract(x) - 0.5))));
}

fn filteredSquare(x: f32, w: f32) -> f32 {
    var h: f32 = (0.5 * w);
    if ((w < 0.0001)) {
        return select(-1.0, 1.0, (fract(x) < 0.5));
    } else {
        return ((triangle((x + h)) - triangle((x - h))) / (4.0 * w));
    }
}

fn sphereT(ro: vec3<f32>, rd: vec3<f32>, c: vec3<f32>, r: f32) -> f32 {
    var oc: vec3<f32> = (ro - c);
    var b: f32 = dot(oc, rd);
    var disc: f32 = ((b * b) - (dot(oc, oc) - (r * r)));
    var sq: f32 = sqrt(disc);
    var t0: f32 = ((-b) - sq);
    var t1: f32 = ((-b) + sq);
    if ((disc < 0.0)) {
        return -1.0;
    } else {
        if ((t0 > 0.002)) {
            return t0;
        } else {
            if ((t1 > 0.002)) {
                return t1;
            } else {
                return -1.0;
            }
        }
    }
}

fn hitPlane(ro: vec3<f32>, rd: vec3<f32>) -> Hit {
    var t: f32 = select(-1.0, ((-ro.y) / rd.y), (rd.y < -0.001));
    var p: vec3<f32> = (ro + (rd * t));
    var w: f32 = (((t * (1.56 / max(1.0, uniforms.height))) / max(0.05, (-rd.y))) * 0.75);
    var cx: f32 = filteredSquare((p.x * 0.75), w);
    var cz: f32 = filteredSquare((p.z * 0.75), w);
    if ((t > 0.002)) {
        return Hit(t, p, vec3<f32>(0.0, 1.0, 0.0), vec3<f32>((0.39 - ((0.23 * cx) * cz)), (0.39 - ((0.23 * cx) * cz)), (0.39 - ((0.23 * cx) * cz))), 0.65);
    } else {
        return Hit(1E+30, vec3<f32>(0.0, 0.0, 0.0), vec3<f32>(0.0, 0.0, 0.0), vec3<f32>(0.0, 0.0, 0.0), 0.0);
    }
}

fn hitSphere(ro: vec3<f32>, rd: vec3<f32>, c: vec3<f32>, r: f32, albedo: vec3<f32>, metal: f32) -> Hit {
    var t: f32 = sphereT(ro, rd, c, r);
    var p: vec3<f32> = (ro + (rd * t));
    if ((t > 0.0)) {
        return Hit(t, p, normalize((p - c)), albedo, metal);
    } else {
        return Hit(1E+30, vec3<f32>(0.0, 0.0, 0.0), vec3<f32>(0.0, 0.0, 0.0), vec3<f32>(0.0, 0.0, 0.0), 0.0);
    }
}

fn sceneHit(ro: vec3<f32>, rd: vec3<f32>) -> Hit {
    var t: f32 = (uniforms.time * uniforms.sphereSpeed);
    var s1: Hit = hitSphere(ro, rd, vec3<f32>(-1.15, (0.62 + (0.18 * sin((t * 0.9)))), 0.1), 0.55, vec3<f32>(0.86, 0.24, 0.18), 0.05);
    var s2: Hit = hitSphere(ro, rd, vec3<f32>(0.95, 0.48, -0.25), 0.46, vec3<f32>(0.92, 0.92, 0.96), 1.0);
    var s3: Hit = hitSphere(ro, rd, vec3<f32>(0.05, 0.36, 0.95), 0.34, vec3<f32>(0.96, 0.74, 0.18), 0.9);
    var floorHit: Hit = hitPlane(ro, rd);
    if ((((s1.t < s2.t) && (s1.t < s3.t)) && (s1.t < floorHit.t))) {
        return s1;
    } else {
        if (((s2.t < s3.t) && (s2.t < floorHit.t))) {
            return s2;
        } else {
            if ((s3.t < floorHit.t)) {
                return s3;
            } else {
                return floorHit;
            }
        }
    }
}

fn sky(rd: vec3<f32>) -> vec3<f32> {
    return mix(vec3<f32>(0.015, 0.022, 0.045), vec3<f32>(0.22, 0.42, 0.82), clamp(((rd.y * 0.5) + 0.5), 0.0, 1.0));
}

@compute
@workgroup_size(8, 8, 1)
fn cs_main(@builtin(global_invocation_id) wgsl_global_id_in: vec3<u32>, @builtin(local_invocation_id) wgsl_local_id_in: vec3<u32>, @builtin(local_invocation_index) wgsl_local_index_in: u32, @builtin(workgroup_id) wgsl_workgroup_id_in: vec3<u32>, @builtin(num_workgroups) wgsl_num_workgroups_in: vec3<u32>) {
    wgsl_global_id = wgsl_global_id_in;
    wgsl_local_id = wgsl_local_id_in;
    wgsl_local_index = wgsl_local_index_in;
    wgsl_workgroup_id = wgsl_workgroup_id_in;
    wgsl_num_workgroups = wgsl_num_workgroups_in;
    var gid: vec3<i32> = vec3<i32>(wgsl_global_id);
    var w: i32 = i32(uniforms.width);
    var h: i32 = i32(uniforms.height);
    var fw: f32 = f32(w);
    var fh: f32 = f32(h);
    var aspect: f32 = (fw / fh);
    var _target: vec3<f32> = vec3<f32>(uniforms.targetX, uniforms.targetY, uniforms.targetZ);
    var cp: f32 = cos(uniforms.camPitch);
    var camPos: vec3<f32> = (_target + vec3<f32>(((uniforms.camDistance * cp) * sin(uniforms.camYaw)), (uniforms.camDistance * sin(uniforms.camPitch)), ((uniforms.camDistance * cp) * cos(uniforms.camYaw))));
    var fwd: vec3<f32> = normalize((_target - camPos));
    var right: vec3<f32> = normalize(cross(fwd, vec3<f32>(0.0, 1.0, 0.0)));
    var up: vec3<f32> = cross(right, fwd);
    var lightDir: vec3<f32> = normalize(vec3<f32>((cos(uniforms.lightAzimuth) * cos(uniforms.lightElevation)), sin(uniforms.lightElevation), (sin(uniforms.lightAzimuth) * cos(uniforms.lightElevation))));
    var col: vec3<f32> = vec3<f32>(0.0, 0.0, 0.0);
    var throughput: vec3<f32> = vec3<f32>(1.0, 1.0, 1.0);
    var ro: vec3<f32> = camPos;
    var rdir: vec3<f32> = vec3<f32>(0.0, 0.0, 0.0);
    var alive: bool = true;
    var hit: Hit = Hit(1E+30, vec3<f32>(0.0, 0.0, 0.0), vec3<f32>(0.0, 0.0, 0.0), vec3<f32>(0.0, 0.0, 0.0), 0.0);
    var n: vec3<f32> = vec3<f32>(0.0, 0.0, 0.0);
    var shadow: Hit = Hit(1E+30, vec3<f32>(0.0, 0.0, 0.0), vec3<f32>(0.0, 0.0, 0.0), vec3<f32>(0.0, 0.0, 0.0), 0.0);
    var lit: f32 = 0.0;
    var ndl: f32 = 0.0;
    if (((gid.x < w) && (gid.y < h))) {
        rdir = normalize(((fwd + (((right * ((((f32(gid.x) + 0.5) / fw) * 2.0) - 1.0)) * aspect) * 0.78)) + (up * ((1.0 - (((f32(gid.y) + 0.5) / fh) * 2.0)) * 0.78))));
        for (var i: i32 = 0; (i <= (i32(uniforms.bounces) - 1)); i = (i + 1)) {
            if (alive) {
                hit = sceneHit(ro, rdir);
                if ((hit.t > 5E+29)) {
                    col = (col + (throughput * sky(rdir)));
                    alive = false;
                } else {
                    n = hit.n;
                    shadow = sceneHit((hit.p + (n * 0.003)), lightDir);
                    lit = select(0.0, 1.0, (shadow.t > 5E+29));
                    ndl = max(0.0, dot(n, lightDir));
                    col = (col + ((throughput * hit.albedo) * (0.04 + ((0.96 * ndl) * lit))));
                    if ((hit.metal > 0.5)) {
                        rdir = reflect(rdir, n);
                        ro = (hit.p + (n * 0.003));
                        throughput = ((throughput * hit.albedo) * hit.metal);
                    } else {
                        alive = false;
                    }
                }
            }
        }
        pixels[((gid.y * w) + gid.x)] = vec4<f32>(col.x, col.y, col.z, 1.0);
    }
}
