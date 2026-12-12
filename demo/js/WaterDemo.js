
import { toStringOrEmpty } from "./fable_modules/fable-library-js.5.28.0/Types.js";
import lil_gui$002Eesm from "../vendor/lil-gui.esm.js";
import { setItem, initialize, item } from "./fable_modules/fable-library-js.5.28.0/Array.js";
import { task } from "./fable_modules/fable-library-js.5.28.0/TaskBuilder.js";
import { Browser_Types_HTMLCanvasElement__HTMLCanvasElement_get_getContextWebGPU } from "./src/WebGPU/Browser.WebGPU.Api.js";
import { printf, toConsole } from "./fable_modules/fable-library-js.5.28.0/String.js";
import { disposeSafe, getEnumerator } from "./fable_modules/fable-library-js.5.28.0/Util.js";
import { rangeDouble } from "./fable_modules/fable-library-js.5.28.0/Range.js";
import { indexed, iterateIndexed, ofArray } from "./fable_modules/fable-library-js.5.28.0/List.js";
import { singleton, collect, delay, toList } from "./fable_modules/fable-library-js.5.28.0/Seq.js";
import { min, max } from "./fable_modules/fable-library-js.5.28.0/Double.js";
import { value as value_11 } from "./fable_modules/fable-library-js.5.28.0/Option.js";

export const particleCount = 96000;

export const strideFloats = 8;

export const poolY = -2.2;

export const emitTop = 2.7;

export const emitHalfW = 0.55;

export const emitHalfZ = 0.08;

function buildPanel(p) {
    let ctrl, ctrl_1, ctrl_5;
    try {
        const gui = new lil_gui$002Eesm({ title: "waterfall" });
        (ctrl = (gui.add(p, "paused")), ctrl.name("pause"));
        (ctrl_1 = (gui.add(p, "speed", 0, 3, 0.01)), ctrl_1.name("time scale"));
        gui.add(p, "wind", 0, 8, 0.1);
        gui.add(p, "light", 0, 3, 0.01);
        const cam = gui.addFolder("camera");
        let cDist;
        const ctrl_2 = cam.add(p, "radius", 3, 24, 0.1);
        cDist = (ctrl_2.name("distance"));
        let cPitch;
        const ctrl_3 = cam.add(p, "pitch", -5, 75, 0.5);
        cPitch = (ctrl_3.name("pitch"));
        let cTgt;
        const ctrl_4 = cam.add(p, "height", -2, 4, 0.05);
        cTgt = (ctrl_4.name("look at Y"));
        const cFov = cam.add(p, "fov", 25, 80, 1);
        (ctrl_5 = (cam.add(p, "orbit", 0, 3, 0.01)), ctrl_5.name("auto orbit"));
        cam.close();
        return [cDist, cPitch, cTgt, cFov];
    }
    catch (ex) {
        console.warn("control panel unavailable: " + toStringOrEmpty(ex));
        return [];
    }
}

export const computeWGSL = "\nstruct Sim {\n  time : f32,\n  dt : f32,\n  count : f32,\n  poolY : f32,\n  gravity : vec3f,\n  windAmp : f32,\n  emitTop : f32,\n  emitHalfW : f32,\n  emitHalfZ : f32,\n  pad : f32,\n};\nstruct Particle { pos : vec3f, vel : vec3f, misc : vec2f };\n\n@group(0) @binding(0) var<storage, read> src : array<Particle>;\n@group(0) @binding(1) var<storage, read_write> dst : array<Particle>;\n@group(0) @binding(2) var<uniform> sim : Sim;\n\nfn hash(k : f32, salt : f32) -> f32 {\n  let x = sin(k * 12.9898 + salt * 78.233 + sim.time * 1.618) * 43758.5453;\n  return x - floor(x);\n}\n// Static 2-D value noise: coherent spatial structure (unlike per-particle\n// randomness, which averages into circles).\nfn h21c(ij : vec2f) -> f32 {\n  let x = sin(ij.x * 127.1 + ij.y * 311.7) * 43758.5453;\n  return x - floor(x);\n}\nfn n2(p : vec2f) -> f32 {\n  let i = floor(p);\n  let f = fract(p);\n  let w = f * f * (3.0 - 2.0 * f);\n  return mix(mix(h21c(i), h21c(i + vec2f(1.0, 0.0)), w.x),\n             mix(h21c(i + vec2f(0.0, 1.0)), h21c(i + vec2f(1.0, 1.0)), w.x),\n             w.y);\n}\n// Swirling current the foam is advected by. High spatial frequency on\n// purpose: a smooth field (period ~1 unit) drags bubbles into long coherent\n// filaments that read as white snakes. Short eddies chop them into patches.\nfn flow2(p : vec2f, t : f32) -> vec2f {\n  let a = n2(p * 1.9 + vec2f(t * 0.21, -t * 0.13)) * 12.5664\n        + 2.6 * n2(p * 3.7 - vec2f(t * 0.17, t * 0.11));\n  let s = 0.20 + 0.30 * n2(p * 3.1 - vec2f(t * 0.18, t * 0.10));\n  return vec2f(cos(a), sin(a)) * s;\n}\n\n@compute @workgroup_size(64)\nfn simStep(@builtin(global_invocation_id) gid : vec3u) {\n  let i = gid.x;\n  if (i >= u32(sim.count)) { return; }\n  var p = src[i];\n  let seed = p.misc.x;\n  let ph = seed * 6.2831;\n  // Species from seed bits: <0.55 fast core streaks, <0.85 flying droplets,\n  // else buoyant mist. Each gets its own drag/turbulence/buoyancy so sizes,\n  // speeds and trajectories differ the way real spray does.\n  let sp = fract(seed * 17.13 + 0.37);\n  var v = p.vel;\n  var pos = p.pos;\n  let floating = p.misc.y < 0.0 || (pos.y <= sim.poolY + 0.08 && v.y > -0.35 && v.y < 0.35);\n  if (floating) {\n    // Surface foam with momentum: the outward push from the impact decays,\n    // so each bubble stops at its own radius and the foam margin is ragged,\n    // not a prescribed expanding ring.\n    p.misc.y = min(p.misc.y, -0.35);\n    // Sample the current at a per-particle offset in the noise domain. Bubbles\n    // then see *different* swirls and cannot align onto shared streamlines —\n    // a common field is exactly what draws long white filaments.\n    let off2 = vec2f(fract(seed * 41.3), fract(seed * 67.9)) * 5.0;\n    let cur = flow2(pos.xz + off2, sim.time);\n    let kk = min(1.0, sim.dt * (0.5 + 0.8 * fract(seed * 29.3)));\n    v.x = v.x + (cur.x - v.x) * kk;\n    v.z = v.z + (cur.y - v.z) * kk;\n    // Random walk: surface foam diffuses, it does not ride rails.\n    v.x = v.x + (fract(sin(seed * 71.3 + sim.time * 3.1) * 437.5) - 0.5) * 0.55 * sim.dt;\n    v.z = v.z + (fract(sin(seed * 53.7 + sim.time * 2.7) * 811.3) - 0.5) * 0.55 * sim.dt;\n    v.y = 0.0;\n    pos = pos + v * sim.dt;\n    pos.y = sim.poolY + 0.015 + 0.02 * sin(sim.time * 5.0 + seed * 40.0);\n    // Short-lived foam: a filament needs seconds of coherent drift to form.\n    p.misc.y = p.misc.y + sim.dt * (0.90 + 0.40 * fract(seed * 13.7)\n                                  + 0.50 * n2(pos.xz * 0.7 - 4.0)\n                                  + 0.90 * smoothstep(0.9, 3.2, length(pos.xz)));\n    if (p.misc.y >= 0.0 || length(pos.xz) > 4.6) {\n      p.misc.y = 1.0 + fract(seed * 3.71) * 1.2;\n      pos = vec3f((fract(seed * 5.11) * 2.0 - 1.0) * sim.emitHalfW,\n                  sim.emitTop - fract(seed * 9.31) * 0.3,\n                  (fract(seed * 7.71) * 2.0 - 1.0) * sim.emitHalfZ);\n      v = vec3f(0.0, -3.0, 0.0);\n    }\n    p.pos = pos;\n    p.vel = v;\n    dst[i] = p;\n    return;\n  }\n  var gFac = 1.0;\n  var dragK = 1.6;\n  var turbAmp = 0.5;\n  if (sp < 0.55) {\n    gFac = 1.0;  dragK = 0.35; turbAmp = 0.45;   // dense core water: ballistic\n  } else if (sp < 0.85) {\n    gFac = 1.0;  dragK = 1.30; turbAmp = 1.50;   // droplets: thrown wide\n  } else {\n    gFac = 0.72; dragK = 3.40; turbAmp = 2.80;   // mist: low terminal velocity\n  }\n  v = v + sim.gravity * sim.dt * gFac;\n  let gust = sim.windAmp * sin(sim.time * 0.7 + pos.y * 1.8);\n  v.x = v.x + (gust * 0.6 + sin(sim.time * 3.1 + pos.y * 6.0 + ph) * turbAmp) * sim.dt;\n  v.z = v.z + (gust * 0.25 + cos(sim.time * 2.3 - pos.y * 5.0 + ph * 1.7) * turbAmp * 0.7) * sim.dt;\n  if (sp >= 0.85 && pos.y < sim.poolY + 1.2) {\n    v.y = v.y + 1.5 * sim.dt; // mist lingers and rises in the impact cloud\n  }\n  let drag = max(0.0, 1.0 - sim.dt * dragK);\n  v.x = v.x * drag;\n  v.z = v.z * drag;\n  pos = pos + v * sim.dt;\n  if (pos.y <= sim.poolY && v.y < 0.0) {\n    let energy = -v.y;\n    let ra = hash(seed, 5.0);\n    let foamChance = select(select(0.14, 0.30, sp >= 0.55), 0.50, sp >= 0.85);\n    if (ra < foamChance) {\n      // Impact converts this particle into floating foam with a per-particle\n      // outward kick: stopping radius varies with energy and seed, so the\n      // foam border never resolves to a circle.\n      p.misc.y = -(0.6 + ra * 1.1);\n      pos.y = sim.poolY + 0.02;\n      let a2 = hash(seed, 13.0) * 6.2831;\n      let dvec = vec2f(cos(a2), sin(a2));\n      // Reach keyed to DIRECTION through the static noise field: particles\n      // heading the same way stop in the same places, forming tongues with\n      // ragged coherent margins instead of a circular envelope.\n      let dirN = n2(dvec * 2.3 + vec2f(3.7, -1.9));\n      let push = energy * (0.05 + 0.26 * hash(seed, 17.0)) * (0.30 + 1.50 * dirN);\n      v.x = v.x * 0.25 + dvec.x * push;\n      v.z = v.z * 0.25 + dvec.y * push;\n      v.y = 0.0;\n    } else {\n      // Crown splash: convert downward energy into an upward + lateral burst.\n      v.y = energy * 0.45;\n      let a = hash(seed, 7.0) * 6.2831;\n      let bsp = energy * 0.55 * hash(seed, 11.0);\n      v.x = v.x + cos(a) * bsp;\n      v.z = v.z + sin(a) * bsp;\n      pos.y = sim.poolY + 0.002;\n      p.misc.y = min(p.misc.y, 0.85);\n    }\n  }\n  p.misc.y = p.misc.y - sim.dt * (0.30 + max(0.0, -v.y) * 0.012);\n  if (p.misc.y <= 0.0 || pos.y < sim.poolY - 3.0 || pos.y > sim.emitTop + 8.0) {\n    let r1 = hash(seed, 1.0);\n    let r2 = hash(seed, 2.0);\n    let r3 = hash(seed, 3.0);\n    let r4 = hash(seed, 4.0);\n    if (sp < 0.55) {\n      // Core: tight re-feed from the lip, fast and nearly straight down.\n      pos = vec3f((r1 * 2.0 - 1.0) * sim.emitHalfW * 0.85,\n                  sim.emitTop - r2 * 0.20,\n                  (r2 * 2.0 - 1.0) * sim.emitHalfZ);\n      v = vec3f((r1 - 0.5) * 0.35, -2.4 - r3 * 1.8, (r2 - 0.5) * 0.30);\n      p.misc.y = 1.2 + r4 * 1.4;\n    } else if (sp < 0.85) {\n      // Droplets: wider lip, lobed outward with real sideways velocity.\n      pos = vec3f((r1 * 2.0 - 1.0) * sim.emitHalfW * 1.15,\n                  sim.emitTop - r2 * 0.50,\n                  (r3 * 2.0 - 1.0) * sim.emitHalfZ * 2.0);\n      v = vec3f((r1 - 0.5) * 2.2, -1.0 - r3 * 1.8, (r3 - 0.5) * 2.2);\n      p.misc.y = 1.4 + r4 * 1.8;\n    } else {\n      // Mist: respawns inside the impact cloud, not at the lip.\n      pos = vec3f((r1 * 2.0 - 1.0) * 1.35,\n                  sim.poolY + r2 * 0.35,\n                  (r2 * 2.0 - 1.0) * 1.15);\n      v = vec3f((r1 - 0.5) * 0.9, 0.4 + r3 * 1.1, (r3 - 0.5) * 0.9);\n      p.misc.y = 1.0 + r4 * 1.4;\n    }\n    p.misc.x = fract(sin(seed * 91.7 + r4 * 47.3 + sim.time) * 1234.5);\n  }\n  p.pos = pos;\n  p.vel = v;\n  dst[i] = p;\n}\n";

export const renderUniformsWGSL = "\nstruct U {\n  view : mat4x4f,\n  proj : mat4x4f,\n  camPos : vec3f,\n  time : f32,\n  pad0 : f32,\n  pad1 : f32,\n  lightView : vec3f,\n  lightPow : f32,\n};\n";

export const particleWGSL = renderUniformsWGSL + "\nstruct Particle { pos : vec3f, vel : vec3f, misc : vec2f };\n@group(0) @binding(0) var<uniform> u : U;\n@group(0) @binding(1) var<storage, read> particles : array<Particle>;\n\nstruct VSOut {\n  @builtin(position) clip : vec4f,\n  @location(0) local : vec2f,\n  @location(1) stretch : f32,\n  @location(2) life : f32,\n  @location(3) viewPos : vec3f,\n  @location(4) kind : f32,\n  @location(5) jitter : f32,\n  @location(6) fade : f32,\n};\n\n@vertex\nfn vs_main(@location(0) quad : vec2f, @builtin(instance_index) idx : u32) -> VSOut {\n  var out : VSOut;\n  let p = particles[idx];\n  let seed = p.misc.x;\n  let sp = fract(seed * 17.13 + 0.37);\n  let floating = p.misc.y < 0.0;\n  let t = fract(seed * 7.31);\n  // Heavy-tailed size distribution per species: mostly fine spray, few big\n  // blobs — uniform sizes are what read as \"bricks\".\n  var size = 0.010 + pow(t, 3.0) * 0.024;\n  var minStretch = 1.0;\n  var maxStretch = 9.0;\n  var kind = 0.0;\n  if (floating) {\n    // Foam bubbles are small: large quads overlap into solid white ribbons.\n    size = 0.018 + t * 0.055;  maxStretch = 1.7; kind = 3.0;\n  } else if (sp >= 0.85) {\n    size = 0.09 + t * 0.14;  maxStretch = 1.0; kind = 2.0;\n  } else if (sp >= 0.55) {\n    // Droplets: small, heavy-tailed, never fully round while moving.\n    size = 0.010 + pow(t, 4.0) * 0.030;  minStretch = 2.0;  maxStretch = 7.0;  kind = 1.0;\n  } else {\n    // Core: fine threads, forced elongation — falling water is streaks,\n    // not spherical beads (spheres + specular read as hail).\n    size = 0.006 + pow(t, 4.0) * 0.020;  minStretch = 3.5;  maxStretch = 11.0;  kind = 0.0;\n  }\n  let speed = length(p.vel);\n  var vp = u.view * vec4f(p.pos, 1.0);\n  let vv = (u.view * vec4f(p.vel, 0.0)).xyz;\n  var dir = vv.xy;\n  if (dot(dir, dir) < 1e-8) { dir = vec2f(0.0, -1.0); }\n  dir = normalize(dir);\n  let perp = vec2f(-dir.y, dir.x);\n  let stretch = clamp(1.0 + speed * 0.55, minStretch, maxStretch);\n  let off = perp * ((quad.x - 0.5) * size * 2.0)\n          + dir * ((quad.y - 0.5) * size * 2.0 * stretch);\n  vp = vp + vec4f(off.x, off.y, 0.0, 0.0);\n  out.clip = u.proj * vp;\n  out.local = (quad - vec2f(0.5)) * 2.0;\n  out.stretch = stretch;\n  out.life = p.misc.y;\n  out.viewPos = vp.xyz;\n  out.kind = kind;\n  out.jitter = fract(seed * 5.71);\n  // Drifting foam fades with distance from the impact: dense white near the\n  // plunge, scattered specks further out.\n  out.fade = 1.0 - smoothstep(1.0, 3.4, length(p.pos.xz));\n  return out;\n}\n\n@fragment\nfn fs_main(in : VSOut) -> @location(0) vec4f {\n  let q = vec2f(in.local.x, in.local.y / max(in.stretch, 1.0001));\n  let r2 = dot(q, q);\n  if (r2 > 1.0) { discard; }\n  let lf = clamp(abs(in.life) / 0.6, 0.0, 1.0);\n  let jit = in.jitter;\n  let V = normalize(-in.viewPos);\n  let deep = vec3f(0.020, 0.150, 0.290);\n  let sky = vec3f(0.45, 0.62, 0.85);\n  let white = vec3f(0.92, 0.96, 1.0);\n  var col : vec3f;\n  var alpha : f32;\n  if (in.kind > 2.5) {\n    // Foam patch: soft matte white, thins as it dissolves.\n    col = vec3f(0.72, 0.82, 0.90);\n    alpha = 0.085 * (1.0 - smoothstep(0.35, 1.0, r2)) * min(1.0, lf * 2.0) * in.fade;\n  } else if (in.kind > 1.5) {\n    // Mist: broad gaussian wisp, no specular.\n    col = mix(sky, white, 0.25);\n    alpha = 0.06 * exp(-r2 * 2.3) * lf;\n  } else {\n    let n = normalize(vec3f(q.x, q.y, sqrt(max(1.0 - r2, 0.0)) + 0.12));\n    let L = normalize(u.lightView);\n    let H = normalize(L + V);\n    let shininess = select(90.0, 160.0, in.kind > 0.5);\n    let spec = pow(max(dot(n, H), 0.0), shininess) * u.lightPow;\n    let fres = pow(1.0 - max(dot(n, V), 0.0), 3.0);\n    if (in.kind > 0.5) {\n      // Droplet: mostly water-colored, faint highlight — no marble sheen.\n      col = mix(deep, sky, 0.25 + fres * 0.55) + vec3f(1.0, 0.98, 0.94) * spec * 0.7;\n      alpha = (0.12 + fres * 0.30 + spec * 0.45) * (1.0 - smoothstep(0.55, 1.0, r2)) * lf\n            * (0.55 + 0.85 * jit);\n    } else {\n      // Core thread: translucent water tinted per particle; density comes\n      // from 96k overlaps, so each thread stays faint and non-uniform.\n      let tint = mix(deep, vec3f(0.05, 0.22, 0.30), jit);\n      col = mix(tint, white, 0.22 + fres * 0.15) + vec3f(1.0) * spec * 0.5;\n      alpha = (0.13 + fres * 0.12 + spec * 0.25) * (1.0 - smoothstep(0.45, 1.0, r2)) * lf\n            * (0.55 + 0.90 * jit);\n    }\n  }\n  return vec4f(col * alpha, alpha); // premultiplied: pipeline blends additively\n}\n";

export const poolWGSL = renderUniformsWGSL + "\n@group(0) @binding(0) var<uniform> u : U;\n\nfn h21(p : vec2f) -> f32 {\n  let q = fract(p * vec2f(269.5, 183.3));\n  return fract((q.x + q.y) * q.x * q.y * 43758.5453);\n}\nfn vnoise(p : vec2f) -> f32 {\n  let i = floor(p);\n  let f = fract(p);\n  let w2 = f * f * (3.0 - 2.0 * f);\n  return mix(\n    mix(h21(i), h21(i + vec2f(1.0, 0.0)), w2.x),\n    mix(h21(i + vec2f(0.0, 1.0)), h21(i + vec2f(1.0, 1.0)), w2.x),\n    w2.y);\n}\n\nstruct PVSOut {\n  @builtin(position) clip : vec4f,\n  @location(0) world : vec3f,\n};\n\n@vertex\nfn vs_main(@location(0) xz : vec2f) -> PVSOut {\n  var out : PVSOut;\n  let w = vec3f(xz.x, -2.2, xz.y);\n  out.world = w;\n  out.clip = u.proj * (u.view * vec4f(w, 1.0));\n  return out;\n}\n\nfn waveH(p : vec2f) -> f32 {\n  let t = u.time;\n  // Warped radius: impact rings follow organic contours, not compass circles.\n  let r = length(p * vec2f(0.85, 1.25)) + 0.55 * vnoise(p * 1.1);\n  return sin(p.x * 2.3 + t * 1.9) * 0.020\n       + sin(p.y * 2.9 - t * 1.6 + 1.7) * 0.016\n       + sin(p.x * 5.7 + p.y * 4.1 + t * 3.3) * 0.007\n       + sin(p.x * 11.0 - p.y * 9.0 + t * 5.1) * 0.0030\n       // Rings radiating from the impact point: the pool reacting to the fall.\n       + sin(r * 26.0 - t * 16.0) * 0.022 * exp(-r * 1.3);\n}\n\n@fragment\nfn fs_main(@location(0) w : vec3f) -> @location(0) vec4f {\n  let e = 0.045;\n  let h = waveH(w.xz);\n  let hx = waveH(w.xz + vec2f(e, 0.0)) - h;\n  let hz = waveH(w.xz + vec2f(0.0, e)) - h;\n  let nW = normalize(vec3f(-(hx / e) * 0.55, 1.0, -(hz / e) * 0.55));\n  let L = normalize(vec3f(0.40, 0.75, 0.45));\n  let V = normalize(u.camPos - w);\n  let H = normalize(L + V);\n  let nh = max(dot(nW, H), 0.0);\n  let spec = pow(nh, 110.0) * 1.6 + pow(nh, 22.0) * 0.22;\n  let fres = pow(1.0 - max(dot(nW, V), 0.0), 4.0);\n  let deep = vec3f(0.016, 0.130, 0.250);\n  let sky = vec3f(0.45, 0.62, 0.85);\n  var col = mix(deep, sky, 0.16 + fres * 0.7);\n  col = col + spec * vec3f(1.0, 0.97, 0.92) * 1.4;\n  // Aerated foam at the impact: noise-warped radius breaks the circle, and a\n  // second drifting noise chops it into patches instead of clean rings.\n  let fw = w.xz * vec2f(1.0, 1.28) + vec2f(0.35, -0.15);\n  // Angle-varying reach: foam extends in tongues per direction, so its\n  // boundary is never a circle even in the long-time average.\n  let az = atan2(fw.y, fw.x);\n  let azN = vnoise(vec2f(az * 2.3, 4.0) * 2.5 + vec2f(u.time * 0.05, 0.0));\n  let fr = length(fw) * (1.4 - 0.6 * azN) + 0.7 * vnoise(fw * 1.4 - u.time * 0.22);\n  let ring = 0.55 + 0.10 * sin(fr * 22.0 - u.time * 11.0);\n  let patchN = vnoise(fw * 5.2 + u.time * 1.1);\n  let foam = exp(-fr * fr * 1.25) * ring * (0.18 + 1.25 * patchN) * (0.35 + 1.10 * azN);\n  col = mix(col, vec3f(0.68, 0.80, 0.90), clamp(foam, 0.0, 0.45));\n  // Distance fog into the sky color; reaches full sky well before the quad\n  // edge so the water plane has no visible horizon boundary.\n  let d = length(u.camPos - w);\n  col = mix(col, sky, clamp((d - 8.0) / 26.0, 0.0, 1.0));\n  return vec4f(col, 0.94);\n}\n";

export const sheetWGSL = renderUniformsWGSL + "\n@group(0) @binding(0) var<uniform> u : U;\n\nconst HW : f32 = 0.58;\nconst Y0 : f32 = -2.25;\nconst Y1 : f32 = 2.85;\n\nstruct VSOut {\n  @builtin(position) clip : vec4f,\n  @location(0) world : vec3f,\n  @location(1) nrm : vec3f,\n};\n\n@vertex\nfn vs_main(@location(0) pos : vec3f, @location(1) nrm : vec3f) -> VSOut {\n  var o : VSOut;\n  o.world = pos;\n  o.nrm = nrm;\n  o.clip = u.proj * (u.view * vec4f(pos, 1.0));\n  return o;\n}\n\nfn h21(p : vec2f) -> f32 {\n  let q = fract(p * vec2f(127.1, 311.7));\n  return fract((q.x + q.y) * q.x * q.y * 43758.5453);\n}\nfn vnoise(p : vec2f) -> f32 {\n  let i = floor(p);\n  let f = fract(p);\n  let w = f * f * (3.0 - 2.0 * f);\n  return mix(\n    mix(h21(i + vec2f(0.0, 0.0)), h21(i + vec2f(1.0, 0.0)), w.x),\n    mix(h21(i + vec2f(0.0, 1.0)), h21(i + vec2f(1.0, 1.0)), w.x),\n    w.y);\n}\n// Vertical streaks scrolling downward; the two layers use non-harmonic\n// scales and speeds so their repeat cycles never line up.\nfn streaks(h : f32, v : f32) -> f32 {\n  let a = vnoise(vec2f(h * 14.0, v * 2.1));\n  let b = vnoise(vec2f(h * 31.0 - 7.0, v * 3.7 - 5.0));\n  return a * 0.65 + b * 0.35;\n}\n\n@fragment\nfn fs_main(in : VSOut) -> @location(0) vec4f {\n  let w = in.world;\n  let N = in.nrm;\n  let V = normalize(u.camPos - w);\n  var horiz = vec3f(1.0, 0.0, 0.0);\n  if (abs(N.x) > 0.5) { horiz = vec3f(0.0, 0.0, 1.0); }\n  let h = dot(w, horiz);\n  let depth = clamp((w.y - Y0) / (Y1 - Y0), 0.0, 1.0);\n  // Deeper water scrolls faster: the fall accelerates.\n  let vflow = w.y * 1.15 + u.time * (2.4 + (1.0 - depth) * 3.2);\n  // UV warp so streaks meander instead of sliding like striped wallpaper.\n  let hW = h + 0.45 * vnoise(vec2f(h * 3.0, vflow * 0.7)) - 0.22;\n  let s = streaks(hW, vflow);\n  // Large slow mask: aerated patches vs clearer glassy water.\n  let aerMask = 0.55 + 0.75 * vnoise(vec2f(h * 1.7 + 3.0, w.y * 0.9 - u.time * 0.55));\n  let aer = clamp(s * 0.65 * aerMask + 0.12 * aerMask\n                + smoothstep(0.80, 1.0, depth) * 0.5\n                + smoothstep(0.22, 0.0, depth) * 0.55, 0.0, 1.0);\n  // Silhouette erosion: noise eats the edges so the sheet reads as liquid.\n  let erode = streaks(hW * 2.7 + 13.0, vflow * 0.8 - 5.0);\n  let silhouette = 1.0 - smoothstep(0.60, 1.05, abs(h) / HW - erode * 0.33);\n  if (silhouette < 0.02) { discard; }\n  let e = 0.05;\n  let gx = (streaks(hW + e, vflow) - streaks(hW - e, vflow)) / (2.0 * e);\n  let nW = normalize(N - horiz * gx * 0.25\n                    + vec3f(0.0, 0.12 * sin(h * 19.0 + u.time * 4.0), 0.0));\n  let L = normalize(u.lightView);\n  let H = normalize(L + V);\n  let spec = pow(max(dot(nW, H), 0.0), 90.0) * u.lightPow;\n  let fres = pow(1.0 - abs(dot(nW, V)), 3.0);\n  let deep = vec3f(0.028, 0.135, 0.255);\n  let aer3 = vec3f(0.40, 0.53, 0.66);\n  let sky = vec3f(0.45, 0.62, 0.85);\n  var col = mix(deep, aer3, aer);\n  col = mix(col, sky, fres * 0.30);\n  col = col + vec3f(1.0, 0.98, 0.94) * spec * 0.7;\n  let alpha = clamp((0.14 + aer * 0.50 + fres * 0.15) * silhouette, 0.0, 0.88);\n  return vec4f(col, alpha);\n}\n";

export const mistWGSL = renderUniformsWGSL + "\n@group(0) @binding(0) var<uniform> u : U;\n\nstruct VSOut {\n  @builtin(position) clip : vec4f,\n  @location(0) local : vec2f,\n  @location(1) seed : f32,\n};\n\n@vertex\nfn vs_main(@location(0) corner : vec2f, @location(1) center : vec3f,\n           @location(2) seed : f32) -> VSOut {\n  var o : VSOut;\n  let c = center + vec3f(sin(u.time * 0.23 + seed * 17.0) * 0.28,\n                         sin(u.time * 0.17 + seed * 9.0) * 0.14,\n                         cos(u.time * 0.19 + seed * 23.0) * 0.28);\n  let size = 0.55 + fract(seed * 7.13) * 0.55;\n  let toCam = normalize(u.camPos - c);\n  var right = cross(vec3f(0.0, 1.0, 0.0), toCam);\n  if (dot(right, right) < 1e-6) { right = vec3f(1.0, 0.0, 0.0); }\n  right = normalize(right);\n  let upv = cross(toCam, right);\n  let pos = c + right * (corner.x * size) + upv * (corner.y * size * 0.6);\n  let vp = u.view * vec4f(pos, 1.0);\n  o.clip = u.proj * vp;\n  o.local = corner * 2.0;\n  o.seed = seed;\n  return o;\n}\n\n@fragment\nfn fs_main(in : VSOut) -> @location(0) vec4f {\n  let r2 = dot(in.local, in.local);\n  let base = max(0.0, 1.0 - r2);\n  let a = base * base * (0.14 + 0.05 * sin(u.time * 0.7 + in.seed * 31.0));\n  let col = vec3f(0.62, 0.72, 0.82);\n  return vec4f(col * a, a);\n}\n";

export function dot3(a, b) {
    return (((a[0] ?? item(0, a)) * (b[0] ?? item(0, b))) + ((a[1] ?? item(1, a)) * (b[1] ?? item(1, b)))) + ((a[2] ?? item(2, a)) * (b[2] ?? item(2, b)));
}

export function cross3(a, b) {
    return new Float64Array([((a[1] ?? item(1, a)) * (b[2] ?? item(2, b))) - ((a[2] ?? item(2, a)) * (b[1] ?? item(1, b))), ((a[2] ?? item(2, a)) * (b[0] ?? item(0, b))) - ((a[0] ?? item(0, a)) * (b[2] ?? item(2, b))), ((a[0] ?? item(0, a)) * (b[1] ?? item(1, b))) - ((a[1] ?? item(1, a)) * (b[0] ?? item(0, b)))]);
}

export function norm3(a) {
    const l = Math.sqrt(dot3(a, a));
    return new Float64Array([(a[0] ?? item(0, a)) / l, (a[1] ?? item(1, a)) / l, (a[2] ?? item(2, a)) / l]);
}

export function perspective(fovDeg, aspect, nearZ, farZ) {
    const f = 1 / Math.tan(((fovDeg * 0.5) * Math.PI) / 180);
    return new Float64Array([f / aspect, 0, 0, 0, 0, f, 0, 0, 0, 0, (farZ + nearZ) / (nearZ - farZ), -1, 0, 0, ((2 * farZ) * nearZ) / (nearZ - farZ), 0]);
}

export function lookAt(eye, target, up) {
    const z = norm3(new Float64Array([(eye[0] ?? item(0, eye)) - (target[0] ?? item(0, target)), (eye[1] ?? item(1, eye)) - (target[1] ?? item(1, target)), (eye[2] ?? item(2, eye)) - (target[2] ?? item(2, target))]));
    const x = norm3(cross3(up, z));
    const y = cross3(z, x);
    return new Float64Array([x[0] ?? item(0, x), y[0] ?? item(0, y), z[0] ?? item(0, z), 0, x[1] ?? item(1, x), y[1] ?? item(1, y), z[1] ?? item(1, z), 0, x[2] ?? item(2, x), y[2] ?? item(2, y), z[2] ?? item(2, z), 0, -dot3(x, eye), -dot3(y, eye), -dot3(z, eye), 1]);
}

export function dirToView(view, d) {
    return new Float64Array([(((view[0] ?? item(0, view)) * (d[0] ?? item(0, d))) + ((view[4] ?? item(4, view)) * (d[1] ?? item(1, d)))) + ((view[8] ?? item(8, view)) * (d[2] ?? item(2, d))), (((view[1] ?? item(1, view)) * (d[0] ?? item(0, d))) + ((view[5] ?? item(5, view)) * (d[1] ?? item(1, d)))) + ((view[9] ?? item(9, view)) * (d[2] ?? item(2, d))), (((view[2] ?? item(2, view)) * (d[0] ?? item(0, d))) + ((view[6] ?? item(6, view)) * (d[1] ?? item(1, d)))) + ((view[10] ?? item(10, view)) * (d[2] ?? item(2, d)))]);
}

export function awaitAny(p) {
    return p;
}

export function makeBuffer(device, label, size, usage) {
    const d = {};
    d.label = label;
    d.size = size;
    d.usage = usage;
    return device.createBuffer(d);
}

export function bindBuffer(binding, buffer) {
    const e = {};
    e.binding = binding;
    e.resource = buffer;
    return e;
}

export const module$0027 = "water-demo";

export function init() {
    const builder$0040 = task();
    return builder$0040.Run(builder$0040.Delay(() => {
        const canvas = document.getElementById("gpu");
        const ctx = Browser_Types_HTMLCanvasElement__HTMLCanvasElement_get_getContextWebGPU(canvas);
        return builder$0040.Bind(awaitAny(navigator.gpu.requestAdapter()), (_arg) => {
            const adapterOpt = _arg;
            if (adapterOpt != null) {
                const adapter = adapterOpt;
                return builder$0040.Bind(awaitAny(adapter.requestDevice()), (_arg_1) => {
                    let arr, fract;
                    const device = _arg_1;
                    device.onuncapturederror = ((ev) => {
                        const arg = ev.error.message;
                        toConsole(printf("WebGPU error: %s"))(arg);
                        return undefined;
                    });
                    const format = navigator.gpu.getPreferredCanvasFormat();
                    const cfg = {};
                    cfg.device = device;
                    cfg.format = format;
                    cfg.alphaMode = "opaque";
                    ctx.configure(cfg);
                    const resize = () => {
                        const dpr = window.devicePixelRatio;
                        canvas.width = ~~(canvas.clientWidth * dpr);
                        canvas.height = ~~(canvas.clientHeight * dpr);
                    };
                    resize();
                    window.addEventListener("resize", (_arg_2) => {
                        resize();
                    });
                    let depthView = undefined;
                    const makeDepth = () => {
                        const d = {};
                        d.size = (new Float64Array([canvas.width, canvas.height, 1]));
                        d.format = "depth24plus";
                        d.usage = 16;
                        const tex = device.createTexture(d);
                        return tex.createView();
                    };
                    depthView = makeDepth();
                    window.addEventListener("resize", (_arg_3) => {
                        depthView = makeDepth();
                    });
                    const mkModule = (code) => {
                        const d_1 = {};
                        d_1.label = module$0027;
                        d_1.code = code;
                        return device.createShaderModule(d_1);
                    };
                    const computeModule = mkModule(computeWGSL);
                    const particleModule = mkModule(particleWGSL);
                    const poolModule = mkModule(poolWGSL);
                    const sheetModule = mkModule(sheetWGSL);
                    const mistModule = mkModule(mistWGSL);
                    const byteSize = Math.imul(Math.imul(particleCount, strideFloats), 4);
                    const storageUsage = (8 | 128) >>> 0;
                    const pbuf = [makeBuffer(device, "particles-a", byteSize, storageUsage), makeBuffer(device, "particles-b", byteSize, storageUsage)];
                    device.queue.writeBuffer(pbuf[0] ?? item(0, pbuf), 0, (arr = initialize(Math.imul(particleCount, strideFloats), (_arg_4) => 0, Float32Array), (fract = ((x) => (x - Math.floor(x))), ((() => {
                        for (let i = 0; i <= ((particleCount - 1) | 0); i++) {
                            const o = Math.imul(i, strideFloats);
                            const rnd = (k) => fract(Math.sin((((i + 1) | 0) * 0.103) + (k * 47.3)) * 43758.5453);
                            const seed = rnd(9);
                            const sp = fract((seed * 17.13) + 0.37);
                            const r1 = rnd(1);
                            const r2 = rnd(2);
                            const r3 = rnd(3);
                            const r4 = rnd(4);
                            let patternInput;
                            if (sp >= 0.85) {
                                patternInput = [((r1 * 2) - 1) * 1.35, poolY + (r2 * 0.35), ((r2 * 2) - 1) * 1.15, (r1 - 0.5) * 0.9, 0.4 + (r3 * 1.1), (r3 - 0.5) * 0.9, 1 + (r4 * 1.4)];
                            }
                            else if (r1 < 0.14) {
                                const a = r2 * 6.2831;
                                const rr = 0.25 + (r3 * 1.6);
                                patternInput = [rr * Math.cos(a), poolY + 0.02, rr * Math.sin(a), 0, 0, 0, -(0.6 + (r4 * 1))];
                            }
                            else {
                                patternInput = ((sp >= 0.55) ? [(((r1 * 2) - 1) * emitHalfW) * 1.15, (poolY + 0.1) + (r2 * (emitTop - poolY)), (((r3 * 2) - 1) * emitHalfZ) * 2, (r1 - 0.5) * 2.2, -1 - (r3 * 1.8), (r3 - 0.5) * 2.2, 1.4 + (r4 * 1.8)] : [(((r1 * 2) - 1) * emitHalfW) * 0.85, (poolY + 0.1) + (r2 * (emitTop - poolY)), ((r2 * 2) - 1) * emitHalfZ, (r1 - 0.5) * 0.35, -2.4 - (r3 * 1.8), (r2 - 0.5) * 0.3, 1.2 + (r4 * 1.4)]);
                            }
                            setItem(arr, o, Math.fround(patternInput[0]));
                            setItem(arr, (o + 1) | 0, Math.fround(patternInput[1]));
                            setItem(arr, (o + 2) | 0, Math.fround(patternInput[2]));
                            setItem(arr, (o + 3) | 0, Math.fround(patternInput[3]));
                            setItem(arr, (o + 4) | 0, Math.fround(patternInput[4]));
                            setItem(arr, (o + 5) | 0, Math.fround(patternInput[5]));
                            setItem(arr, (o + 6) | 0, Math.fround(seed));
                            setItem(arr, (o + 7) | 0, Math.fround(patternInput[6]));
                        }
                    })(), arr))));
                    const simData = initialize(16, (_arg_5) => 0, Float32Array);
                    const renderData = initialize(48, (_arg_6) => 0, Float32Array);
                    const simBuf = makeBuffer(device, "sim", 64, (8 | 64) >>> 0);
                    const renderBuf = makeBuffer(device, "render", 192, (8 | 64) >>> 0);
                    const quadData = new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]);
                    const quadBuf = makeBuffer(device, "quad", 32, (8 | 32) >>> 0);
                    device.queue.writeBuffer(quadBuf, 0, quadData);
                    const poolData = new Float32Array([-60, 60, 60, 60, -60, -60, 60, -60]);
                    const poolBuf = makeBuffer(device, "pool", 32, (8 | 32) >>> 0);
                    device.queue.writeBuffer(poolBuf, 0, poolData);
                    const sheetY1 = emitTop + 0.15;
                    const sheetY0 = poolY - 0.05;
                    const sheetVerts = [];
                    const addV = (vals) => {
                        const enumerator = getEnumerator(vals);
                        try {
                            while (enumerator["System.Collections.IEnumerator.MoveNext"]()) {
                                const v = enumerator["System.Collections.Generic.IEnumerator`1.get_Current"]();
                                void (sheetVerts.push(Math.fround(v)));
                            }
                        }
                        finally {
                            disposeSafe(enumerator);
                        }
                    };
                    return builder$0040.Combine(builder$0040.For(rangeDouble(0, 1, 1), (_arg_7) => builder$0040.For(rangeDouble(0, 1, (22 - 1) | 0), (_arg_8) => {
                        const j = _arg_8 | 0;
                        return builder$0040.For(rangeDouble(0, 1, (12 - 1) | 0), (_arg_9) => {
                            const i_1 = _arg_9 | 0;
                            const u0 = i_1 / 12;
                            const u1 = ((i_1 + 1) | 0) / 12;
                            const v0 = j / 22;
                            const v1 = ((j + 1) | 0) / 22;
                            return builder$0040.For([[u0, v0], [u1, v0], [u1, v1], [u0, v0], [u1, v1], [u0, v1]], (_arg_10) => {
                                const vv = _arg_10[1];
                                const hh = ((_arg_10[0] * 2) - 1) * 0.58;
                                const y = sheetY0 + (vv * (sheetY1 - sheetY0));
                                const bulge = 0.1 * Math.sin(vv * 3.14159);
                                if (_arg_7 === 0) {
                                    addV(ofArray([hh, y, bulge, 0, 0, 1]));
                                    return builder$0040.Zero();
                                }
                                else {
                                    addV(ofArray([bulge, y, hh, 1, 0, 0]));
                                    return builder$0040.Zero();
                                }
                            });
                        });
                    })), builder$0040.Delay(() => {
                        const sheetData = initialize(sheetVerts.length, (i_2) => (sheetVerts[i_2] ?? item(i_2, sheetVerts)), Float32Array);
                        const sheetVertCount = ~~(sheetData.length / 6);
                        const sheetBuf = makeBuffer(device, "sheet", Math.imul(sheetData.length, 4), (8 | 32) >>> 0);
                        device.queue.writeBuffer(sheetBuf, 0, sheetData);
                        const mistVerts = [];
                        iterateIndexed((k_1, tupledArg) => {
                            const seed_1 = ((k_1 + 1) | 0) * 0.137;
                            const enumerator_1 = getEnumerator([[-1, -1], [1, -1], [1, 1], [-1, -1], [1, 1], [-1, 1]]);
                            try {
                                while (enumerator_1["System.Collections.IEnumerator.MoveNext"]()) {
                                    const forLoopVar = enumerator_1["System.Collections.Generic.IEnumerator`1.get_Current"]();
                                    const enumerator_2 = getEnumerator([forLoopVar[0], forLoopVar[1], tupledArg[0], tupledArg[1], tupledArg[2], seed_1]);
                                    try {
                                        while (enumerator_2["System.Collections.IEnumerator.MoveNext"]()) {
                                            const v_1 = enumerator_2["System.Collections.Generic.IEnumerator`1.get_Current"]();
                                            void (mistVerts.push(Math.fround(v_1)));
                                        }
                                    }
                                    finally {
                                        disposeSafe(enumerator_2);
                                    }
                                }
                            }
                            finally {
                                disposeSafe(enumerator_1);
                            }
                        }, ofArray([[0, poolY + 0.55, 0], [0.75, poolY + 0.3, 0.15], [-0.7, poolY + 0.25, -0.2], [0.15, poolY + 0.2, 0.8], [-0.2, poolY + 0.35, -0.75], [0, poolY + 1.2, 0]]));
                        const mistData = initialize(mistVerts.length, (i_3) => (mistVerts[i_3] ?? item(i_3, mistVerts)), Float32Array);
                        const mistVertCount = ~~(mistData.length / 6);
                        const mistBuf = makeBuffer(device, "mist", Math.imul(mistData.length, 4), (8 | 32) >>> 0);
                        device.queue.writeBuffer(mistBuf, 0, mistData);
                        const vertexState = (mod$0027, entry, stride, loc, fmt) => {
                            const vs = {};
                            vs.module = mod$0027;
                            vs.entryPoint = entry;
                            const attr = {};
                            attr.format = fmt;
                            attr.offset = 0;
                            attr.shaderLocation = loc;
                            const buf = {};
                            buf.arrayStride = stride;
                            buf.stepMode = "vertex";
                            buf.attributes = [attr];
                            vs.buffers = [buf];
                            return vs;
                        };
                        const vertexStateAttrs = (mod$0027_1, entry_1, stride_1, attrsSpec) => {
                            const vs_1 = {};
                            vs_1.module = mod$0027_1;
                            vs_1.entryPoint = entry_1;
                            const attrs = Array.from(toList(delay(() => collect((matchValue_2) => {
                                const a_2 = {};
                                a_2.format = matchValue_2[1][1];
                                a_2.offset = matchValue_2[1][0];
                                a_2.shaderLocation = matchValue_2[0];
                                return singleton(a_2);
                            }, indexed(attrsSpec)))));
                            const buf_1 = {};
                            buf_1.arrayStride = stride_1;
                            buf_1.stepMode = "vertex";
                            buf_1.attributes = attrs;
                            vs_1.buffers = [buf_1];
                            return vs_1;
                        };
                        const colorTarget = (additive_1) => {
                            let bs, c, a_1;
                            const t = {};
                            t.format = format;
                            t.blend = ((bs = {}, (c = {}, (additive_1 ? ((c.srcFactor = "one", c.dstFactor = "one")) : ((c.srcFactor = "src-alpha", c.dstFactor = "one-minus-src-alpha")), (a_1 = {}, (a_1.srcFactor = "one", (a_1.dstFactor = "one-minus-src-alpha", (bs.color = c, (bs.alpha = a_1, bs)))))))));
                            return [t];
                        };
                        const depthState = (write) => {
                            const d_2 = {};
                            d_2.format = "depth24plus";
                            d_2.depthWriteEnabled = write;
                            d_2.depthCompare = "less";
                            return d_2;
                        };
                        const pd = {};
                        pd.label = "particles";
                        pd.layout = "auto";
                        pd.vertex = vertexState(particleModule, "vs_main", 8, 0, "float32x2");
                        const fs = {};
                        fs.module = particleModule;
                        fs.entryPoint = "fs_main";
                        fs.targets = colorTarget(true);
                        pd.fragment = fs;
                        const prim = {};
                        prim.topology = "triangle-strip";
                        pd.primitive = prim;
                        pd.depthStencil = depthState(false);
                        const particlePipeline = device.createRenderPipeline(pd);
                        const sd = {};
                        sd.label = "sheet";
                        sd.layout = "auto";
                        sd.vertex = vertexStateAttrs(sheetModule, "vs_main", 24, ofArray([[0, "float32x3"], [12, "float32x3"]]));
                        const fs3 = {};
                        fs3.module = sheetModule;
                        fs3.entryPoint = "fs_main";
                        fs3.targets = colorTarget(false);
                        sd.fragment = fs3;
                        const prim3 = {};
                        prim3.topology = "triangle-list";
                        prim3.cullMode = "none";
                        sd.primitive = prim3;
                        sd.depthStencil = depthState(false);
                        const sheetPipeline = device.createRenderPipeline(sd);
                        const md = {};
                        md.label = "mist";
                        md.layout = "auto";
                        md.vertex = vertexStateAttrs(mistModule, "vs_main", 24, ofArray([[0, "float32x2"], [8, "float32x3"], [20, "float32"]]));
                        const fs4 = {};
                        fs4.module = mistModule;
                        fs4.entryPoint = "fs_main";
                        fs4.targets = colorTarget(true);
                        md.fragment = fs4;
                        const prim4 = {};
                        prim4.topology = "triangle-list";
                        md.primitive = prim4;
                        md.depthStencil = depthState(false);
                        const mistPipeline = device.createRenderPipeline(md);
                        const pl = {};
                        pl.label = "pool";
                        pl.layout = "auto";
                        pl.vertex = vertexState(poolModule, "vs_main", 8, 0, "float32x2");
                        const fs2 = {};
                        fs2.module = poolModule;
                        fs2.entryPoint = "fs_main";
                        fs2.targets = colorTarget(false);
                        pl.fragment = fs2;
                        const prim2 = {};
                        prim2.topology = "triangle-strip";
                        pl.primitive = prim2;
                        pl.depthStencil = depthState(true);
                        const poolPipeline = device.createRenderPipeline(pl);
                        const cd = {};
                        cd.label = "physics";
                        cd.layout = "auto";
                        const cs = {};
                        cs.module = computeModule;
                        cs.entryPoint = "simStep";
                        cd.compute = cs;
                        const computePipeline = device.createComputePipeline(cd);
                        const mkRenderBG = (particles) => {
                            const d_3 = {};
                            d_3.layout = particlePipeline.getBindGroupLayout(0);
                            d_3.entries = [bindBuffer(0, renderBuf), bindBuffer(1, particles)];
                            return device.createBindGroup(d_3);
                        };
                        const renderBG = [mkRenderBG(pbuf[0] ?? item(0, pbuf)), mkRenderBG(pbuf[1] ?? item(1, pbuf))];
                        let poolBG;
                        const d_4 = {};
                        d_4.layout = poolPipeline.getBindGroupLayout(0);
                        d_4.entries = [bindBuffer(0, renderBuf)];
                        poolBG = device.createBindGroup(d_4);
                        const mkUniformBG = (layout, name) => {
                            const d_5 = {};
                            d_5.layout = layout;
                            d_5.entries = [bindBuffer(0, renderBuf)];
                            return device.createBindGroup(d_5);
                        };
                        const sheetBG = mkUniformBG(sheetPipeline.getBindGroupLayout(0), "sheetBG");
                        const mistBG = mkUniformBG(mistPipeline.getBindGroupLayout(0), "mistBG");
                        const mkSimBG = (srcB, dstB) => {
                            const d_6 = {};
                            d_6.layout = computePipeline.getBindGroupLayout(0);
                            d_6.entries = [bindBuffer(0, srcB), bindBuffer(1, dstB), bindBuffer(2, simBuf)];
                            return device.createBindGroup(d_6);
                        };
                        const simBG = [mkSimBG(pbuf[0] ?? item(0, pbuf), pbuf[1] ?? item(1, pbuf)), mkSimBG(pbuf[1] ?? item(1, pbuf), pbuf[0] ?? item(0, pbuf))];
                        const guiParams = {};
                        guiParams.paused = false;
                        guiParams.speed = 1;
                        guiParams.wind = 2.6;
                        guiParams.light = 1.2;
                        guiParams.radius = 7.6;
                        guiParams.height = 0.15;
                        guiParams.pitch = 7;
                        guiParams.fov = 48;
                        guiParams.orbit = 1;
                        const camCtrls = buildPanel(guiParams);
                        const syncPanel = () => {
                            for (let idx = 0; idx <= ((camCtrls.length - 1) | 0); idx++) {
                                const c_1 = camCtrls[idx] ?? item(idx, camCtrls);
                                c_1.updateDisplay();
                            }
                        };
                        let camYaw = 0.15;
                        let panX = 0;
                        let panZ = 0;
                        let dragging = 0;
                        let lastX = 0;
                        let lastY = 0;
                        let lastInteract = 0;
                        const nowS = () => (performance.now() * 0.001);
                        const bumpPitch = (d_7) => {
                            const p = guiParams.pitch;
                            guiParams.pitch = max(-5, min(75, p + d_7));
                        };
                        const bumpZoom = (f) => {
                            const d_8 = guiParams.radius;
                            guiParams.radius = max(3, min(24, d_8 * f));
                        };
                        canvas.addEventListener("pointerdown", (e) => {
                            const pe = e;
                            dragging = ((((pe.button === 2) ? true : pe.shiftKey) ? 2 : 1) | 0);
                            lastX = pe.clientX;
                            lastY = pe.clientY;
                            lastInteract = nowS();
                            canvas.style.cursor = ((dragging === 2) ? "move" : "grabbing");
                        });
                        window.addEventListener("pointermove", (e_1) => {
                            const pe_1 = e_1;
                            if (dragging !== 0) {
                                const dx = pe_1.clientX - lastX;
                                const dy = pe_1.clientY - lastY;
                                lastX = pe_1.clientX;
                                lastY = pe_1.clientY;
                                lastInteract = nowS();
                                if (dragging === 1) {
                                    camYaw = (camYaw - (dx * 0.006));
                                    bumpPitch(-dy * 0.25);
                                }
                                else {
                                    const s = guiParams.radius * 0.0016;
                                    panX = (panX - ((dx * s) * Math.cos(camYaw)));
                                    panZ = (panZ + ((dx * s) * Math.sin(camYaw)));
                                    const hy = guiParams.height;
                                    guiParams.height = (hy + (dy * s));
                                }
                                syncPanel();
                            }
                        });
                        window.addEventListener("pointerup", (_arg_11) => {
                            dragging = 0;
                            canvas.style.cursor = "grab";
                        });
                        window.addEventListener("pointercancel", (_arg_12) => {
                            dragging = 0;
                            canvas.style.cursor = "grab";
                        });
                        canvas.addEventListener("wheel", (e_2) => {
                            const we = e_2;
                            bumpZoom(Math.exp(we.deltaY * 0.0012));
                            lastInteract = nowS();
                            syncPanel();
                        });
                        canvas.addEventListener("contextmenu", (e_3) => {
                            e_3.preventDefault();
                        });
                        window.addEventListener("keydown", (e_4) => {
                            const ke = e_4;
                            const t_1 = ke.target;
                            if (!(!(t_1 == null) && (t_1.tagName === "INPUT"))) {
                                const step = ke.shiftKey ? 4 : 1;
                                let handled = true;
                                const matchValue_3 = ke.key;
                                switch (matchValue_3) {
                                    case "ArrowLeft": {
                                        camYaw = (camYaw + (0.06 * step));
                                        break;
                                    }
                                    case "ArrowRight": {
                                        camYaw = (camYaw - (0.06 * step));
                                        break;
                                    }
                                    case "ArrowUp": {
                                        bumpPitch(2.5 * step);
                                        break;
                                    }
                                    case "ArrowDown": {
                                        bumpPitch(-2.5 * step);
                                        break;
                                    }
                                    case "+":
                                    case "=": {
                                        bumpZoom(0.92);
                                        break;
                                    }
                                    case "-":
                                    case "_": {
                                        bumpZoom(1.08);
                                        break;
                                    }
                                    case " ": {
                                        const p_1 = guiParams.paused;
                                        guiParams.paused = !p_1;
                                        break;
                                    }
                                    default:
                                        handled = false;
                                }
                                if (handled) {
                                    ke.preventDefault();
                                    lastInteract = nowS();
                                    syncPanel();
                                }
                            }
                        });
                        const lightWorld = norm3(new Float64Array([0.4, 0.75, 0.45]));
                        const put = (arr_1, i_5, src) => {
                            for (let k_2 = 0; k_2 <= ((src.length - 1) | 0); k_2++) {
                                setItem(arr_1, (i_5 + k_2) | 0, Math.fround(src[k_2] ?? item(k_2, src)));
                            }
                        };
                        let last = 0;
                        let flip = 0;
                        let frames = 0;
                        let simTime = 0;
                        const frame = (tms) => {
                            let d_10, ca, da;
                            const wall = tms * 0.001;
                            const rawDt = (last === 0) ? 0.016 : max(0.0001, min(0.033, wall - last));
                            last = wall;
                            const paused = guiParams.paused;
                            const speed = guiParams.speed;
                            const dt = paused ? 0 : (rawDt * speed);
                            simTime = (simTime + dt);
                            const now = simTime;
                            const wind = guiParams.wind;
                            const light = guiParams.light;
                            setItem(simData, 0, Math.fround(now));
                            setItem(simData, 1, Math.fround(dt));
                            setItem(simData, 2, Math.fround(particleCount));
                            setItem(simData, 3, Math.fround(poolY));
                            put(simData, 4, new Float64Array([0, -19, 0]));
                            setItem(simData, 7, Math.fround(wind));
                            setItem(simData, 8, Math.fround(emitTop));
                            setItem(simData, 9, Math.fround(emitHalfW));
                            setItem(simData, 10, Math.fround(emitHalfZ));
                            device.queue.writeBuffer(simBuf, 0, simData);
                            const camDist = guiParams.radius;
                            const camFov = guiParams.fov;
                            const orbit = guiParams.orbit;
                            if ((orbit > 0) && ((wall - lastInteract) > 2)) {
                                camYaw = (camYaw + ((dt * 0.11) * orbit));
                            }
                            const pitch = guiParams.pitch * 0.0174533;
                            const tgtY = guiParams.height;
                            const cp = Math.cos(pitch);
                            const eye = new Float64Array([panX + ((camDist * cp) * Math.sin(camYaw)), tgtY + (camDist * Math.sin(pitch)), panZ + ((camDist * cp) * Math.cos(camYaw))]);
                            const view = lookAt(eye, new Float64Array([panX, tgtY, panZ]), new Float64Array([0, 1, 0]));
                            const proj = perspective(camFov, canvas.width / canvas.height, 0.1, 220);
                            put(renderData, 0, view);
                            put(renderData, 16, proj);
                            put(renderData, 32, eye);
                            setItem(renderData, 36, Math.fround(now));
                            put(renderData, 40, dirToView(view, lightWorld));
                            setItem(renderData, 44, Math.fround(light));
                            device.queue.writeBuffer(renderBuf, 0, renderData);
                            const enc = device.createCommandEncoder();
                            const next = flip ^ 1;
                            const cp_1 = enc.beginComputePass();
                            cp_1.setPipeline(computePipeline);
                            cp_1.setBindGroup(0, simBG[flip] ?? item(flip, simBG));
                            cp_1.dispatchWorkgroups(~~(particleCount / 64));
                            cp_1.end();
                            const pass = enc.beginRenderPass((d_10 = {}, (ca = {}, (ca.view = ctx.getCurrentTexture().createView(), (ca.clearValue = (new Float64Array([0.45, 0.62, 0.85, 1])), (ca.loadOp = "clear", (ca.storeOp = "store", (d_10.colorAttachments = [ca], (d_10.depthStencilAttachment = ((da = {}, (da.view = value_11(depthView), (da.depthLoadOp = "clear", (da.depthStoreOp = "discard", (da.depthClearValue = 1, da)))))), d_10)))))))));
                            pass.setPipeline(poolPipeline);
                            pass.setVertexBuffer(0, poolBuf);
                            pass.setBindGroup(0, poolBG);
                            pass.draw(4);
                            pass.setPipeline(sheetPipeline);
                            pass.setVertexBuffer(0, sheetBuf);
                            pass.setBindGroup(0, sheetBG);
                            pass.draw(sheetVertCount);
                            pass.setPipeline(particlePipeline);
                            pass.setVertexBuffer(0, quadBuf);
                            pass.setBindGroup(0, renderBG[next] ?? item(next, renderBG));
                            pass.draw(4, particleCount);
                            pass.setPipeline(mistPipeline);
                            pass.setVertexBuffer(0, mistBuf);
                            pass.setBindGroup(0, mistBG);
                            pass.draw(mistVertCount);
                            pass.end();
                            device.queue.submit([enc.finish()]);
                            flip = (next | 0);
                            frames = ((frames + 1) | 0);
                            window.__frames = frames;
                            window.requestAnimationFrame((t_2) => {
                                frame(t_2);
                            });
                        };
                        window.requestAnimationFrame((t_3) => {
                            frame(t_3);
                        });
                        return builder$0040.Zero();
                    }));
                });
            }
            else {
                console.log("WebGPU: no adapter available");
                return builder$0040.Return(undefined);
            }
        });
    }));
}

init();

