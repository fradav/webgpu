diagnostic(off, derivative_uniformity);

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

struct UniformsData {
    maxDepth: f32,
    zoom: f32,
};
@group(0) @binding(0) var<uniform> uniforms: UniformsData;

@group(0) @binding(1) var<storage, read> animated: array<AnimSegment>;
@group(0) @binding(2) var<storage, read> bounds: array<Bounds>;

struct vs_main_input {
    @location(0) corner: vec2<f32>,
    @builtin(instance_index) instanceId: u32,
};

struct vs_main_output {
    @location(0) color: vec3<f32>,
    @builtin(position) positions: vec4<f32>,
};

@vertex
fn vs_main(wgsl_in: vs_main_input) -> vs_main_output {
    var wgsl_out: vs_main_output;
    var seg: AnimSegment = animated[i32(wgsl_in.instanceId)];
    var b: Bounds = bounds[0];
    var centerX: f32 = (0.5 * (b.minX + b.maxX));
    var centerY: f32 = (0.5 * (b.minY + b.maxY));
    var scale: f32 = ((1.9 / max(0.001, max((b.maxX - b.minX), (b.maxY - b.minY)))) * uniforms.zoom);
    var ax: f32 = ((seg.ax - centerX) * scale);
    var ay: f32 = ((seg.ay - centerY) * scale);
    var dx: f32 = (((seg.bx - centerX) * scale) - ax);
    var dy: f32 = (((seg.by - centerY) * scale) - ay);
    var len: f32 = sqrt(((dx * dx) + (dy * dy)));
    var inv: f32 = select(0.0, (1.0 / len), (len > 1E-06));
    var dirX: f32 = (dx * inv);
    var dirY: f32 = (dy * inv);
    var t: f32 = clamp((seg.depth / max(1.0, uniforms.maxDepth)), 0.0, 1.0);
    var w: f32 = select(0.0, (0.0045 * (1.0 - (0.65 * t))), (len > 1E-06));
    wgsl_out.color = mix(vec3<f32>(0.52, 0.64, 0.34), vec3<f32>(0.82, 0.9, 0.62), t);
    wgsl_out.positions = vec4<f32>(((ax + (dirX * (wgsl_in.corner.x * len))) + ((-dirY) * (wgsl_in.corner.y * w))), ((ay + (dirY * (wgsl_in.corner.x * len))) + (dirX * (wgsl_in.corner.y * w))), 0.0, 1.0);
    return wgsl_out;
}

struct fs_main_input {
    @location(0) color: vec3<f32>,
};

struct fs_main_output {
    @location(0) colors: vec4<f32>,
};

@fragment
fn fs_main(wgsl_in: fs_main_input) -> fs_main_output {
    var wgsl_out: fs_main_output;
    wgsl_out.colors = vec4<f32>(wgsl_in.color.x, wgsl_in.color.y, wgsl_in.color.z, 1.0);
    return wgsl_out;
}
