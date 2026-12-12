
import { toStringOrEmpty } from "./fable_modules/fable-library-js.5.28.0/Types.js";
import lil_gui$002Eesm from "../vendor/lil-gui.esm.js";
import { setItem, initialize, fill, item } from "./fable_modules/fable-library-js.5.28.0/Array.js";
import { task } from "./fable_modules/fable-library-js.5.28.0/TaskBuilder.js";
import { Browser_Types_HTMLCanvasElement__HTMLCanvasElement_get_getContextWebGPU } from "./src/WebGPU/Browser.WebGPU.Api.js";
import { printf, toConsole } from "./fable_modules/fable-library-js.5.28.0/String.js";
import { fragmentEntry, vertexEntry, code as code_1 } from "./generated/BackgroundShader.js";
import { group, fragmentEntry as fragmentEntry_1, vertexEntry as vertexEntry_1, offsets as offsets_2, bufferSize as bufferSize_2, code as code_2 } from "./generated/InteriorShader.js";
import { group as group_1, fragmentEntry as fragmentEntry_3, vertexEntry as vertexEntry_3, offsets as offsets_1, bufferSize as bufferSize_1, code as code_3 } from "./generated/SurfaceShader.js";
import { group as group_2, fragmentEntry as fragmentEntry_4, vertexEntry as vertexEntry_4, offsets as offsets_3, bufferSize as bufferSize_3, code as code_4 } from "./generated/GlassShader.js";
import { group as group_3, fragmentEntry as fragmentEntry_5, vertexEntry as vertexEntry_5, offsets, bufferSize, code as code_5 } from "./generated/LineShader.js";
import { group as group_4, fragmentEntry as fragmentEntry_2, vertexEntry as vertexEntry_2, offsets as offsets_4, bufferSize as bufferSize_4, code as code_6 } from "./generated/ShaftsShader.js";
import { FSharpMap__get_Item } from "./fable_modules/fable-library-js.5.28.0/Map.js";
import { disposeSafe, getEnumerator } from "./fable_modules/fable-library-js.5.28.0/Util.js";
import { rangeDouble } from "./fable_modules/fable-library-js.5.28.0/Range.js";
import { singleton as singleton_1, indexed, ofArray, item as item_1 } from "./fable_modules/fable-library-js.5.28.0/List.js";
import { singleton, collect, delay, toList } from "./fable_modules/fable-library-js.5.28.0/Seq.js";
import { min, max } from "./fable_modules/fable-library-js.5.28.0/Double.js";
import { value as value_11 } from "./fable_modules/fable-library-js.5.28.0/Option.js";

export const boxHalf = 3;

export const floorY = -2.2;

export const surfY = 1.3;

export const rimY = surfY + 0.12;

export const gridN = 96;

function buildPanel(p) {
    let ctrl, ctrl_1, ctrl_2, ctrl_3, ctrl_4, ctrl_5, ctrl_6, ctrl_7, ctrl_8, ctrl_9, ctrl_13;
    try {
        const gui = new lil_gui$002Eesm({ title: "ocean cube" });
        (ctrl = (gui.add(p, "paused")), ctrl.name("pause"));
        (ctrl_1 = (gui.add(p, "speed", 0, 3, 0.01)), ctrl_1.name("time scale"));
        const w = gui.addFolder("water");
        (ctrl_2 = (w.add(p, "waveAmp", 0, 0.2, 0.002)), ctrl_2.name("wave height"));
        (ctrl_3 = (w.add(p, "waveSpeed", 0, 3, 0.01)), ctrl_3.name("wave speed"));
        (ctrl_4 = (w.add(p, "absorb", 0, 1, 0.01)), ctrl_4.name("absorption"));
        const c = gui.addFolder("caustics");
        (ctrl_5 = (c.add(p, "causticI", 0, 3, 0.01)), ctrl_5.name("intensity"));
        (ctrl_6 = (c.add(p, "causticSpd", 0, 3, 0.01)), ctrl_6.name("speed"));
        const l = gui.addFolder("light");
        (ctrl_7 = (l.add(p, "shaftI", 0, 2, 0.01)), ctrl_7.name("shafts"));
        (ctrl_8 = (l.add(p, "sunAz", -180, 180, 1)), ctrl_8.name("sun azimuth"));
        (ctrl_9 = (l.add(p, "sunEl", 5, 85, 1)), ctrl_9.name("sun elevation"));
        const cam = gui.addFolder("camera");
        let cDist;
        const ctrl_10 = cam.add(p, "radius", 5, 30, 0.1);
        cDist = (ctrl_10.name("distance"));
        let cPitch;
        const ctrl_11 = cam.add(p, "pitch", -5, 75, 0.5);
        cPitch = (ctrl_11.name("pitch"));
        let cTgt;
        const ctrl_12 = cam.add(p, "height", -2, 2, 0.05);
        cTgt = (ctrl_12.name("look at Y"));
        const cFov = cam.add(p, "fov", 25, 80, 1);
        (ctrl_13 = (cam.add(p, "orbit", 0, 3, 0.01)), ctrl_13.name("auto orbit"));
        cam.close();
        return [cDist, cPitch, cTgt, cFov];
    }
    catch (ex) {
        console.warn("control panel unavailable: " + toStringOrEmpty(ex));
        return [];
    }
}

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

export const module$0027 = "ocean-cube";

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
                    const mkModule = (label, code) => {
                        const d_1 = {};
                        d_1.label = label;
                        d_1.code = code;
                        return device.createShaderModule(d_1);
                    };
                    const bgModule = mkModule("bg", code_1);
                    const interiorModule = mkModule("interior", code_2);
                    const surfaceModule = mkModule("surface", code_3);
                    const glassModule = mkModule("glass", code_4);
                    const lineModule = mkModule("lines", code_5);
                    const shaftModule = mkModule("shafts", code_6);
                    let lineUniformData;
                    const n = ~~(bufferSize / 4);
                    lineUniformData = fill(new Float32Array(n), 0, n, 0);
                    const lineUniformBuf = makeBuffer(device, "line-uniforms", bufferSize, (8 | 64) >>> 0);
                    const lineOff = (name) => ~~(FSharpMap__get_Item(offsets, name) / 4);
                    const offLView = lineOff("view") | 0;
                    const offLProj = lineOff("proj") | 0;
                    let surfUniformData;
                    const n_1 = ~~(bufferSize_1 / 4);
                    surfUniformData = fill(new Float32Array(n_1), 0, n_1, 0);
                    const surfUniformBuf = makeBuffer(device, "surface-uniforms", bufferSize_1, (8 | 64) >>> 0);
                    const surfOff = (name_1) => ~~(FSharpMap__get_Item(offsets_1, name_1) / 4);
                    const offView = surfOff("view") | 0;
                    const offProj = surfOff("proj") | 0;
                    const offCam = surfOff("camPos") | 0;
                    const offTime = surfOff("time") | 0;
                    const offLight = surfOff("lightDir") | 0;
                    const offAmp = surfOff("waveAmp") | 0;
                    const offSpeed = surfOff("waveSpeed") | 0;
                    let intUniformData;
                    const n_2 = ~~(bufferSize_2 / 4);
                    intUniformData = fill(new Float32Array(n_2), 0, n_2, 0);
                    const intUniformBuf = makeBuffer(device, "interior-uniforms", bufferSize_2, (8 | 64) >>> 0);
                    const intOff = (name_2) => ~~(FSharpMap__get_Item(offsets_2, name_2) / 4);
                    const offIAbsorb = intOff("absorb") | 0;
                    const offICam = intOff("camPos") | 0;
                    const offICausticI = intOff("causticI") | 0;
                    const offICausticSpd = intOff("causticSpd") | 0;
                    const offILight = intOff("lightDir") | 0;
                    const offIProj = intOff("proj") | 0;
                    const offITime = intOff("time") | 0;
                    const offIView = intOff("view") | 0;
                    let glassUniformData;
                    const n_3 = ~~(bufferSize_3 / 4);
                    glassUniformData = fill(new Float32Array(n_3), 0, n_3, 0);
                    const glassUniformBuf = makeBuffer(device, "glass-uniforms", bufferSize_3, (8 | 64) >>> 0);
                    const glassOff = (name_3) => ~~(FSharpMap__get_Item(offsets_3, name_3) / 4);
                    const offGCam = glassOff("camPos") | 0;
                    const offGProj = glassOff("proj") | 0;
                    const offGView = glassOff("view") | 0;
                    let shaftUniformData;
                    const n_4 = ~~(bufferSize_4 / 4);
                    shaftUniformData = fill(new Float32Array(n_4), 0, n_4, 0);
                    const shaftUniformBuf = makeBuffer(device, "shafts-uniforms", bufferSize_4, (8 | 64) >>> 0);
                    const shaftOff = (name_4) => ~~(FSharpMap__get_Item(offsets_4, name_4) / 4);
                    const offSCam = shaftOff("camPos") | 0;
                    const offSLight = shaftOff("lightDir") | 0;
                    const offSProj = shaftOff("proj") | 0;
                    const offShaftI = shaftOff("shaftI") | 0;
                    const offSTime = shaftOff("time") | 0;
                    const offSView = shaftOff("view") | 0;
                    const interiorVerts = [];
                    const addInteriorQuad = (corners, n_5, kind) => {
                        const arr = new Int32Array([0, 1, 2, 0, 2, 3]);
                        for (let idx = 0; idx <= ((arr.length - 1) | 0); idx++) {
                            const i = (arr[idx] ?? item(idx, arr)) | 0;
                            const patternInput = corners[i] ?? item(i, corners);
                            const enumerator = getEnumerator([patternInput[0], patternInput[1], patternInput[2], n_5[0], n_5[1], n_5[2], kind]);
                            try {
                                while (enumerator["System.Collections.IEnumerator.MoveNext"]()) {
                                    const v = enumerator["System.Collections.Generic.IEnumerator`1.get_Current"]();
                                    void (interiorVerts.push(Math.fround(v)));
                                }
                            }
                            finally {
                                disposeSafe(enumerator);
                            }
                        }
                    };
                    const f = floorY;
                    const r = rimY;
                    const h = boxHalf;
                    addInteriorQuad([[-h, f, -h], [h, f, -h], [h, f, h], [-h, f, h]], [0, 1, 0], 0);
                    addInteriorQuad([[h, f, -h], [h, f, h], [h, r, h], [h, r, -h]], [-1, 0, 0], 1);
                    addInteriorQuad([[-h, f, -h], [-h, r, -h], [-h, r, h], [-h, f, h]], [1, 0, 0], 1);
                    addInteriorQuad([[-h, f, h], [h, f, h], [h, r, h], [-h, r, h]], [0, 0, -1], 1);
                    addInteriorQuad([[-h, f, -h], [-h, r, -h], [h, r, -h], [h, f, -h]], [0, 0, 1], 1);
                    const interiorData = initialize(interiorVerts.length, (i_1) => (interiorVerts[i_1] ?? item(i_1, interiorVerts)), Float32Array);
                    const interiorVertCount = ~~(interiorData.length / 7);
                    const interiorBuf = makeBuffer(device, "interior", Math.imul(interiorData.length, 4), (8 | 32) >>> 0);
                    device.queue.writeBuffer(interiorBuf, 0, interiorData);
                    const surfVerts = [];
                    return builder$0040.Combine(builder$0040.For(rangeDouble(0, 1, (gridN - 1) | 0), (_arg_4) => {
                        const j = _arg_4 | 0;
                        return builder$0040.For(rangeDouble(0, 1, (gridN - 1) | 0), (_arg_5) => {
                            const i_2 = _arg_5 | 0;
                            const x0 = -boxHalf + (((2 * boxHalf) * i_2) / gridN);
                            const x1 = -boxHalf + (((2 * boxHalf) * ((i_2 + 1) | 0)) / gridN);
                            const z0 = -boxHalf + (((2 * boxHalf) * j) / gridN);
                            const z1 = -boxHalf + (((2 * boxHalf) * ((j + 1) | 0)) / gridN);
                            return builder$0040.For([[x0, z0], [x1, z0], [x1, z1], [x0, z0], [x1, z1], [x0, z1]], (_arg_6) => {
                                void (surfVerts.push(Math.fround(_arg_6[0])));
                                void (surfVerts.push(Math.fround(_arg_6[1])));
                                return builder$0040.Zero();
                            });
                        });
                    }), builder$0040.Delay(() => {
                        const surfData = initialize(surfVerts.length, (i_3) => (surfVerts[i_3] ?? item(i_3, surfVerts)), Float32Array);
                        const surfVertCount = ~~(surfData.length / 2);
                        const surfBuf = makeBuffer(device, "surface", Math.imul(surfData.length, 4), (8 | 32) >>> 0);
                        device.queue.writeBuffer(surfBuf, 0, surfData);
                        const glassVerts = [];
                        const addPane = (n_6, corners_1) => {
                            const order = new Int32Array([0, 1, 2, 0, 2, 3]);
                            for (let k = 0; k <= 5; k++) {
                                const patternInput_1 = item(order[k] ?? item(k, order), corners_1);
                                const patternInput_2 = item_1(k, ofArray([[0, 0], [1, 0], [1, 1], [0, 0], [1, 1], [0, 1]]));
                                const enumerator_1 = getEnumerator([patternInput_1[0], patternInput_1[1], patternInput_1[2], n_6[0], n_6[1], n_6[2], patternInput_2[0], patternInput_2[1]]);
                                try {
                                    while (enumerator_1["System.Collections.IEnumerator.MoveNext"]()) {
                                        const v_1 = enumerator_1["System.Collections.Generic.IEnumerator`1.get_Current"]();
                                        void (glassVerts.push(Math.fround(v_1)));
                                    }
                                }
                                finally {
                                    disposeSafe(enumerator_1);
                                }
                            }
                        };
                        addPane([1, 0, 0], [[h, f, -h], [h, f, h], [h, r, h], [h, r, -h]]);
                        addPane([-1, 0, 0], [[-h, f, h], [-h, f, -h], [-h, r, -h], [-h, r, h]]);
                        addPane([0, 0, 1], [[-h, f, h], [h, f, h], [h, r, h], [-h, r, h]]);
                        addPane([0, 0, -1], [[h, f, -h], [-h, f, -h], [-h, r, -h], [h, r, -h]]);
                        const glassData = initialize(glassVerts.length, (i_4) => (glassVerts[i_4] ?? item(i_4, glassVerts)), Float32Array);
                        const glassVertCount = ~~(glassData.length / 8);
                        const glassBuf = makeBuffer(device, "glass", Math.imul(glassData.length, 4), (8 | 32) >>> 0);
                        device.queue.writeBuffer(glassBuf, 0, glassData);
                        const edge = [];
                        const addLine = (a, b) => {
                            const enumerator_2 = getEnumerator([a, b]);
                            try {
                                while (enumerator_2["System.Collections.IEnumerator.MoveNext"]()) {
                                    const forLoopVar = enumerator_2["System.Collections.Generic.IEnumerator`1.get_Current"]();
                                    void (edge.push(Math.fround(forLoopVar[0])));
                                    void (edge.push(Math.fround(forLoopVar[1])));
                                    void (edge.push(Math.fround(forLoopVar[2])));
                                }
                            }
                            finally {
                                disposeSafe(enumerator_2);
                            }
                        };
                        const cornersXY = [[-h, -h], [h, -h], [h, h], [-h, h]];
                        return builder$0040.Combine(builder$0040.For(rangeDouble(0, 1, 3), (_arg_7) => {
                            const k_1 = _arg_7 | 0;
                            const patternInput_3 = cornersXY[k_1] ?? item(k_1, cornersXY);
                            const z0_1 = patternInput_3[1];
                            const x0_1 = patternInput_3[0];
                            const patternInput_4 = item(((k_1 + 1) | 0) % 4, cornersXY);
                            const z1_1 = patternInput_4[1];
                            const x1_1 = patternInput_4[0];
                            addLine([x0_1, f, z0_1], [x1_1, f, z1_1]);
                            addLine([x0_1, r, z0_1], [x1_1, r, z1_1]);
                            addLine([x0_1, f, z0_1], [x0_1, r, z0_1]);
                            return builder$0040.Zero();
                        }), builder$0040.Delay(() => {
                            const lineData = initialize(edge.length, (i_5) => (edge[i_5] ?? item(i_5, edge)), Float32Array);
                            const lineVertCount = ~~(lineData.length / 3);
                            const lineBuf = makeBuffer(device, "edges", Math.imul(lineData.length, 4), (8 | 32) >>> 0);
                            device.queue.writeBuffer(lineBuf, 0, lineData);
                            const shaftVerts = [];
                            const shaftMid = (floorY + surfY) * 0.5;
                            return builder$0040.Combine(builder$0040.For(rangeDouble(0, 1, 9), (_arg_8) => {
                                const k_2 = _arg_8 | 0;
                                const a_1 = k_2 * 2.399;
                                const rr = 0.5 + (1.7 * ((Math.imul(k_2, 37) % 100) / 100));
                                const cx = rr * Math.cos(a_1);
                                const cz = rr * Math.sin(a_1);
                                const seed = (k_2 * 0.173) + 0.21;
                                return builder$0040.For([[-1, -1], [1, -1], [1, 1], [-1, -1], [1, 1], [-1, 1]], (_arg_9) => builder$0040.For([cx, shaftMid, cz, seed, _arg_9[0], _arg_9[1]], (_arg_10) => {
                                    void (shaftVerts.push(Math.fround(_arg_10)));
                                    return builder$0040.Zero();
                                }));
                            }), builder$0040.Delay(() => {
                                let vs_1;
                                const shaftData = initialize(shaftVerts.length, (i_6) => (shaftVerts[i_6] ?? item(i_6, shaftVerts)), Float32Array);
                                const shaftVertCount = ~~(shaftData.length / 6);
                                const shaftBuf = makeBuffer(device, "shafts", Math.imul(shaftData.length, 4), (8 | 32) >>> 0);
                                device.queue.writeBuffer(shaftBuf, 0, shaftData);
                                const vertexStateAttrs = (mod$0027, entry, stride, attrsSpec) => {
                                    const vs = {};
                                    vs.module = mod$0027;
                                    vs.entryPoint = entry;
                                    const attrs = Array.from(toList(delay(() => collect((matchValue) => {
                                        const a_3 = {};
                                        a_3.format = matchValue[1][1];
                                        a_3.offset = matchValue[1][0];
                                        a_3.shaderLocation = matchValue[0];
                                        return singleton(a_3);
                                    }, indexed(attrsSpec)))));
                                    const buf = {};
                                    buf.arrayStride = stride;
                                    buf.stepMode = "vertex";
                                    buf.attributes = attrs;
                                    vs.buffers = [buf];
                                    return vs;
                                };
                                const depthState = (write, cmp) => {
                                    const d_2 = {};
                                    d_2.format = "depth24plus";
                                    d_2.depthWriteEnabled = write;
                                    d_2.depthCompare = cmp;
                                    return d_2;
                                };
                                const mkPipeline = (label_1, vs_2, fsEntry, mod$0027_2, topology, additive_2, depth) => {
                                    let t, bs, c, a_2;
                                    const d_3 = {};
                                    d_3.label = label_1;
                                    d_3.layout = "auto";
                                    d_3.vertex = vs_2;
                                    const fs = {};
                                    fs.module = mod$0027_2;
                                    fs.entryPoint = fsEntry;
                                    fs.targets = ((t = {}, (t.format = format, (t.blend = ((bs = {}, (c = {}, (additive_2 ? ((c.srcFactor = "one", c.dstFactor = "one")) : ((c.srcFactor = "src-alpha", c.dstFactor = "one-minus-src-alpha")), (a_2 = {}, (a_2.srcFactor = "one", (a_2.dstFactor = "one-minus-src-alpha", (bs.color = c, (bs.alpha = a_2, bs))))))))), [t]))));
                                    d_3.fragment = fs;
                                    const prim = {};
                                    prim.topology = topology;
                                    d_3.primitive = prim;
                                    if (depth == null) {
                                    }
                                    else {
                                        const ds = depth;
                                        d_3.depthStencil = ds;
                                    }
                                    return device.createRenderPipeline(d_3);
                                };
                                const bgPipeline = mkPipeline("bg", (vs_1 = {}, (vs_1.module = bgModule, (vs_1.entryPoint = vertexEntry, vs_1))), fragmentEntry, bgModule, "triangle-list", false, depthState(false, "always"));
                                const interiorPipeline = mkPipeline("interior", vertexStateAttrs(interiorModule, vertexEntry_1, 28, ofArray([[24, "float32"], [12, "float32x3"], [0, "float32x3"]])), fragmentEntry_1, interiorModule, "triangle-list", false, depthState(true, "less"));
                                const shaftPipeline = mkPipeline("shafts", vertexStateAttrs(shaftModule, vertexEntry_2, 24, ofArray([[0, "float32x3"], [16, "float32x2"], [12, "float32"]])), fragmentEntry_2, shaftModule, "triangle-list", true, depthState(false, "less"));
                                const surfacePipeline = mkPipeline("surface", vertexStateAttrs(surfaceModule, vertexEntry_3, 8, singleton_1([0, "float32x2"])), fragmentEntry_3, surfaceModule, "triangle-list", false, depthState(false, "less"));
                                const glassPipeline = mkPipeline("glass", vertexStateAttrs(glassModule, vertexEntry_4, 32, ofArray([[12, "float32x3"], [0, "float32x3"], [24, "float32x2"]])), fragmentEntry_4, glassModule, "triangle-list", false, depthState(false, "less"));
                                const linePipeline = mkPipeline("edges", vertexStateAttrs(lineModule, vertexEntry_5, 12, singleton_1([0, "float32x3"])), fragmentEntry_5, lineModule, "line-list", true, depthState(false, "less-equal"));
                                const mkBGWith = (layout, buffer) => {
                                    const d_4 = {};
                                    d_4.layout = layout;
                                    d_4.entries = [bindBuffer(0, buffer)];
                                    return device.createBindGroup(d_4);
                                };
                                const interiorBG = mkBGWith(interiorPipeline.getBindGroupLayout(group), intUniformBuf);
                                const surfaceBG = mkBGWith(surfacePipeline.getBindGroupLayout(group_1), surfUniformBuf);
                                const glassBG = mkBGWith(glassPipeline.getBindGroupLayout(group_2), glassUniformBuf);
                                const lineBG = mkBGWith(linePipeline.getBindGroupLayout(group_3), lineUniformBuf);
                                const shaftBG = mkBGWith(shaftPipeline.getBindGroupLayout(group_4), shaftUniformBuf);
                                const guiParams = {};
                                guiParams.paused = false;
                                guiParams.speed = 1;
                                guiParams.waveAmp = 0.22;
                                guiParams.waveSpeed = 1;
                                guiParams.absorb = 0.1;
                                guiParams.causticI = 1.3;
                                guiParams.causticSpd = 1;
                                guiParams.shaftI = 1;
                                guiParams.sunAz = -140;
                                guiParams.sunEl = 58;
                                guiParams.radius = 10.5;
                                guiParams.height = 0;
                                guiParams.pitch = 18;
                                guiParams.fov = 42;
                                guiParams.orbit = 1;
                                const camCtrls = buildPanel(guiParams);
                                const syncPanel = () => {
                                    for (let idx_1 = 0; idx_1 <= ((camCtrls.length - 1) | 0); idx_1++) {
                                        const c_1 = camCtrls[idx_1] ?? item(idx_1, camCtrls);
                                        c_1.updateDisplay();
                                    }
                                };
                                let camYaw = 0.72;
                                let panX = 0;
                                let panZ = 0;
                                let dragging = 0;
                                let lastX = 0;
                                let lastY = 0;
                                let lastInteract = 0;
                                const bumpPitch = (d_5) => {
                                    const p = guiParams.pitch;
                                    guiParams.pitch = max(-5, min(75, p + d_5));
                                };
                                const bumpZoom = (fac) => {
                                    const d_6 = guiParams.radius;
                                    guiParams.radius = max(5, min(30, d_6 * fac));
                                };
                                canvas.addEventListener("pointerdown", (e) => {
                                    const pe = e;
                                    dragging = ((((pe.button === 2) ? true : pe.shiftKey) ? 2 : 1) | 0);
                                    lastX = pe.clientX;
                                    lastY = pe.clientY;
                                    lastInteract = (performance.now() * 0.001);
                                    canvas.style.cursor = ((dragging === 2) ? "move" : "grabbing");
                                });
                                window.addEventListener("pointermove", (e_1) => {
                                    const pe_1 = e_1;
                                    if (dragging !== 0) {
                                        const dx = pe_1.clientX - lastX;
                                        const dy = pe_1.clientY - lastY;
                                        lastX = pe_1.clientX;
                                        lastY = pe_1.clientY;
                                        lastInteract = (performance.now() * 0.001);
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
                                    lastInteract = (performance.now() * 0.001);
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
                                        const matchValue_1 = ke.key;
                                        switch (matchValue_1) {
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
                                            lastInteract = (performance.now() * 0.001);
                                            syncPanel();
                                        }
                                    }
                                });
                                const put = (arr_1, i_8, src) => {
                                    for (let k_3 = 0; k_3 <= ((src.length - 1) | 0); k_3++) {
                                        setItem(arr_1, (i_8 + k_3) | 0, Math.fround(src[k_3] ?? item(k_3, src)));
                                    }
                                };
                                const putT = (arr_2, i_9, src_1) => {
                                    for (let r_1 = 0; r_1 <= 3; r_1++) {
                                        for (let c_2 = 0; c_2 <= 3; c_2++) {
                                            setItem(arr_2, ((i_9 + Math.imul(r_1, 4)) + c_2) | 0, Math.fround(item((Math.imul(c_2, 4) + r_1) | 0, src_1)));
                                        }
                                    }
                                };
                                let last = 0;
                                let frames = 0;
                                let simTime = 0;
                                const frame = (tms) => {
                                    let d_8, ca, da;
                                    const wall = tms * 0.001;
                                    const rawDt = (last === 0) ? 0.016 : max(0.0001, min(0.033, wall - last));
                                    last = wall;
                                    const paused = guiParams.paused;
                                    const speed = guiParams.speed;
                                    const dt = paused ? 0 : (rawDt * speed);
                                    simTime = (simTime + dt);
                                    const now = simTime;
                                    const azr = guiParams.sunAz * 0.0174533;
                                    const elr = guiParams.sunEl * 0.0174533;
                                    const lightDir = norm3(new Float64Array([Math.cos(elr) * Math.sin(azr), Math.sin(elr), Math.cos(elr) * Math.cos(azr)]));
                                    const waveAmp = guiParams.waveAmp;
                                    const waveSpeed = guiParams.waveSpeed;
                                    const causticI = guiParams.causticI;
                                    const causticSpd = guiParams.causticSpd;
                                    const absorb = guiParams.absorb;
                                    const shaftI = guiParams.shaftI;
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
                                    putT(lineUniformData, offLView, view);
                                    putT(lineUniformData, offLProj, proj);
                                    device.queue.writeBuffer(lineUniformBuf, 0, lineUniformData);
                                    putT(surfUniformData, offView, view);
                                    putT(surfUniformData, offProj, proj);
                                    put(surfUniformData, offCam, eye);
                                    setItem(surfUniformData, offTime, Math.fround(now));
                                    put(surfUniformData, offLight, lightDir);
                                    setItem(surfUniformData, offAmp, Math.fround(waveAmp));
                                    setItem(surfUniformData, offSpeed, Math.fround(waveSpeed));
                                    device.queue.writeBuffer(surfUniformBuf, 0, surfUniformData);
                                    putT(intUniformData, offIView, view);
                                    putT(intUniformData, offIProj, proj);
                                    put(intUniformData, offICam, eye);
                                    setItem(intUniformData, offITime, Math.fround(now));
                                    put(intUniformData, offILight, lightDir);
                                    setItem(intUniformData, offICausticI, Math.fround(causticI));
                                    setItem(intUniformData, offICausticSpd, Math.fround(causticSpd));
                                    setItem(intUniformData, offIAbsorb, Math.fround(absorb));
                                    device.queue.writeBuffer(intUniformBuf, 0, intUniformData);
                                    putT(glassUniformData, offGView, view);
                                    putT(glassUniformData, offGProj, proj);
                                    put(glassUniformData, offGCam, eye);
                                    device.queue.writeBuffer(glassUniformBuf, 0, glassUniformData);
                                    putT(shaftUniformData, offSView, view);
                                    putT(shaftUniformData, offSProj, proj);
                                    put(shaftUniformData, offSCam, eye);
                                    put(shaftUniformData, offSLight, lightDir);
                                    setItem(shaftUniformData, offSTime, Math.fround(now));
                                    setItem(shaftUniformData, offShaftI, Math.fround(shaftI));
                                    device.queue.writeBuffer(shaftUniformBuf, 0, shaftUniformData);
                                    const enc = device.createCommandEncoder();
                                    const pass = enc.beginRenderPass((d_8 = {}, (ca = {}, (ca.view = ctx.getCurrentTexture().createView(), (ca.clearValue = (new Float64Array([0.02, 0.035, 0.05, 1])), (ca.loadOp = "clear", (ca.storeOp = "store", (d_8.colorAttachments = [ca], (d_8.depthStencilAttachment = ((da = {}, (da.view = value_11(depthView), (da.depthLoadOp = "clear", (da.depthStoreOp = "discard", (da.depthClearValue = 1, da)))))), d_8)))))))));
                                    pass.setPipeline(bgPipeline);
                                    pass.draw(3);
                                    pass.setPipeline(interiorPipeline);
                                    pass.setVertexBuffer(0, interiorBuf);
                                    pass.setBindGroup(0, interiorBG);
                                    pass.draw(interiorVertCount);
                                    pass.setPipeline(shaftPipeline);
                                    pass.setVertexBuffer(0, shaftBuf);
                                    pass.setBindGroup(0, shaftBG);
                                    pass.draw(shaftVertCount);
                                    pass.setPipeline(surfacePipeline);
                                    pass.setVertexBuffer(0, surfBuf);
                                    pass.setBindGroup(0, surfaceBG);
                                    pass.draw(surfVertCount);
                                    pass.setPipeline(glassPipeline);
                                    pass.setVertexBuffer(0, glassBuf);
                                    pass.setBindGroup(0, glassBG);
                                    pass.draw(glassVertCount);
                                    pass.setPipeline(linePipeline);
                                    pass.setVertexBuffer(0, lineBuf);
                                    pass.setBindGroup(0, lineBG);
                                    pass.draw(lineVertCount);
                                    pass.end();
                                    device.queue.submit([enc.finish()]);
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
                        }));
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

