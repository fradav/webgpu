struct GlobalsData {
    absorb: f32,
    camPos: vec3<f32>,
    causticI: f32,
    causticSpd: f32,
    lightDir: vec3<f32>,
    proj: mat4x4<f32>,
    time: f32,
    view: mat4x4<f32>,
};
@group(0) @binding(0) var<uniform> globals: GlobalsData;


struct vs_main_input {
    @location(0) Kind: f32,
    @location(1) Nrm: vec3<f32>,
    @location(2) Pos: vec3<f32>,
};

struct vs_main_output {
    @location(0) Kind: f32,
    @location(1) Nrm: vec3<f32>,
    @builtin(position) Positions: vec4<f32>,
    @location(2) World: vec3<f32>,
};

@vertex
fn vs_main(input: vs_main_input) -> vs_main_output {
    var output: vs_main_output;
    output.Kind = input.Kind;
    output.Nrm = input.Nrm;
    output.Positions = ((vec4<f32>(input.Pos, 1.0) * globals.view) * globals.proj);
    output.World = input.Pos;
    return output;
}

fn ShaderGen_Interior_h21_tZoSLOQXZjDGzbZB4SHul1MfZpw(p: vec2<f32>) -> f32 {
    var q: vec2<f32> = fract((p * vec2<f32>(269.5, 183.3000030517578)));
    return fract(((((q.x + q.y) * q.x) * q.y) * 43758.546875));
}

fn ShaderGen_Interior_ridge_mSVZgNhV8cJ6dAjgmb0ADBUQ5uM(x: f32) -> f32 {
    return exp((-5.0 * abs(sin(x))));
}

fn ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM(p: vec2<f32>) -> f32 {
    var i: vec2<f32> = floor(p);
    var f: vec2<f32> = fract(p);
    var w: vec2<f32> = ((f * f) * (vec2<f32>(3.0, 3.0) - (2.0 * f)));
    return mix(mix(ShaderGen_Interior_h21_tZoSLOQXZjDGzbZB4SHul1MfZpw(i), ShaderGen_Interior_h21_tZoSLOQXZjDGzbZB4SHul1MfZpw((i + vec2<f32>(1.0, 0.0))), w.x), mix(ShaderGen_Interior_h21_tZoSLOQXZjDGzbZB4SHul1MfZpw((i + vec2<f32>(0.0, 1.0))), ShaderGen_Interior_h21_tZoSLOQXZjDGzbZB4SHul1MfZpw((i + vec2<f32>(1.0, 1.0))), w.x), w.y);
}

fn ShaderGen_Interior_caustic_IZ600bhx3JJsHWHMIRcTmWK6eqEE(p: vec2<f32>, t: f32) -> f32 {
    var q: vec2<f32> = (p + ((vec2<f32>(ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM(((p * 0.2199999988079071) + vec2<f32>((t * 0.05000000074505806), 0.0))), ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM((((p * 0.2199999988079071) + vec2<f32>(0.0, (t * 0.04500000178813934))) + vec2<f32>(5.300000190734863, 1.7000000476837158)))) - vec2<f32>(0.5, 0.5)) * 1.600000023841858));
    var b: f32 = ShaderGen_Interior_ridge_mSVZgNhV8cJ6dAjgmb0ADBUQ5uM((((dot(q, vec2<f32>(-0.5139999985694885, 0.8569999933242798)) * 4.0) - (t * 0.44999998807907104)) + (sin(((q.x * 1.2999999523162842) - (t * 0.25))) * 0.800000011920929)));
    return (((ShaderGen_Interior_ridge_mSVZgNhV8cJ6dAjgmb0ADBUQ5uM((((dot(q, vec2<f32>(0.9430000185966492, 0.3330000042915344)) * 3.0) + (t * 0.550000011920929)) + (sin(((q.y * 1.100000023841858) + (t * 0.30000001192092896))) * 0.800000011920929))) * b) * 0.699999988079071) + ((b * ShaderGen_Interior_ridge_mSVZgNhV8cJ6dAjgmb0ADBUQ5uM((((dot(q, vec2<f32>(0.3709999918937683, -0.9290000200271606)) * 5.0) + (t * 0.699999988079071)) + (sin((((q.x + q.y) * 0.8999999761581421) + (t * 0.20000000298023224))) * 0.800000011920929)))) * 0.30000001192092896));
}

struct fs_main_input {
    @location(0) Kind: f32,
    @location(1) Nrm: vec3<f32>,
    @location(2) World: vec3<f32>,
};

struct fs_main_output {
    @location(0) Colors: vec4<f32>,
};

@fragment
fn fs_main(input: fs_main_input) -> fs_main_output {
    var output: fs_main_output;
    if ((dot(normalize(input.Nrm), normalize((globals.camPos - input.World))) <= 0.0)) {
        discard;
    }
    var lightDir1: vec3<f32> = normalize(globals.lightDir);
    var t: f32 = (globals.time * globals.causticSpd);
    var drop: f32 = max((1.2999999523162842 - input.World.y), 0.0);
    var surf: vec2<f32> = (vec2<f32>(input.World.x, input.World.z) + ((vec2<f32>(lightDir1.x, lightDir1.z) / max(lightDir1.y, 0.25)) * drop));
    var sun: f32 = (0.30000001192092896 + (0.699999988079071 * exp(((-dot(surf, surf)) * 0.1599999964237213))));
    output.Colors = vec4<f32>(mix(mix(vec3<f32>(0.05000000074505806, 0.20000000298023224, 0.23999999463558197), ((select(mix(vec3<f32>(0.23999999463558197, 0.2800000011920929, 0.28999999165534973), vec3<f32>(0.36000001430511475, 0.4099999964237213, 0.41999998688697815), ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM(((vec2<f32>(input.World.x, input.World.z) * 3.5) + vec2<f32>((input.World.y * 2.5))))), (mix(vec3<f32>(0.6000000238418579, 0.5600000023841858, 0.4699999988079071), vec3<f32>(0.8199999928474426, 0.7799999713897705, 0.6499999761581421), ((ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM((vec2<f32>(input.World.x, input.World.z) * 4.5)) * 0.75) + (ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM((vec2<f32>(input.World.x, input.World.z) * 26.0)) * 0.25))) * (0.550000011920929 + (0.44999998807907104 * smoothstep(0.0, 1.100000023841858, min((3.0 - abs(input.World.x)), (3.0 - abs(input.World.z))))))), (input.Kind < 0.5)) * (0.44999998807907104 + (0.8500000238418579 * sun))) + (((((ShaderGen_Interior_caustic_IZ600bhx3JJsHWHMIRcTmWK6eqEE(((surf * 2.0) + ((vec2<f32>(ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM(((surf * 1.2999999523162842) + vec2<f32>((t * 0.20000000298023224)))), ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM(((surf * 1.2999999523162842) - vec2<f32>((t * 0.17000000178813934))))) - vec2<f32>(0.5, 0.5)) * 0.5)), t) * globals.causticI) * (0.44999998807907104 + (0.8500000238418579 * ShaderGen_Interior_vnoise_JBMBmg1qD002RamHqO1rVONlRGaM(((surf * 0.8500000238418579) + vec2<f32>((t * 0.05000000074505806), 0.0)))))) * vec3<f32>(0.8500000238418579, 0.9700000286102295, 1.0)) * 4.0) * sun)), exp(((-globals.absorb) * drop))), vec3<f32>(0.05000000074505806, 0.20000000298023224, 0.23999999463558197), clamp(((length((globals.camPos - input.World)) - 9.0) / 30.0), 0.0, 0.44999998807907104)), 1.0);
    return output;
}

