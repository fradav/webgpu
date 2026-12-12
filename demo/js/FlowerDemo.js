
import { setItem, item } from "./fable_modules/fable-library-js.5.28.0/Array.js";
import { TaskCompletionSource } from "./fable_modules/fable-library-js.5.28.0/Task.js";
import { Exception } from "./fable_modules/fable-library-js.5.28.0/Util.js";
import { toStringOrEmpty } from "./fable_modules/fable-library-js.5.28.0/Types.js";
import { task } from "./fable_modules/fable-library-js.5.28.0/TaskBuilder.js";
import { Browser_Types_HTMLCanvasElement__HTMLCanvasElement_get_getContextWebGPU } from "./src/WebGPU/Browser.WebGPU.Api.js";
import { printf, toConsole } from "./fable_modules/fable-library-js.5.28.0/String.js";
import { group, fragmentEntry, vertexEntry, offsets as offsets_2, bufferSize, code } from "./generated/FlowerShader.js";
import { group as group_1, fragmentEntry as fragmentEntry_1, vertexEntry as vertexEntry_1, offsets as offsets_1, bufferSize as bufferSize_2, code as code_1 } from "./generated/NormalShader.js";
import { group as group_2, fragmentEntry as fragmentEntry_2, vertexEntry as vertexEntry_2, offsets, bufferSize as bufferSize_1, code as code_2 } from "./generated/PostShader.js";
import { rangeDouble } from "./fable_modules/fable-library-js.5.28.0/Range.js";
import { FSharpMap__get_Item } from "./fable_modules/fable-library-js.5.28.0/Map.js";
import { singleton, collect, delay, toList } from "./fable_modules/fable-library-js.5.28.0/Seq.js";
import { ofArray, indexed } from "./fable_modules/fable-library-js.5.28.0/List.js";
import { value as value_15 } from "./fable_modules/fable-library-js.5.28.0/Option.js";
import { min, max } from "./fable_modules/fable-library-js.5.28.0/Double.js";
import lil_gui$002Eesm from "../vendor/lil-gui.esm.js";

export const segments = 100;

export const thickness = 0.0012;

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

export function loadImage(url) {
    const tcs = new TaskCompletionSource();
    const img = document.createElement("img");
    img.addEventListener("load", (_arg) => {
        tcs.SetResult(img);
    });
    img.addEventListener("error", (_arg_1) => {
        tcs.SetException(new Exception("failed to load " + url));
    });
    img.src = url;
    return tcs.get_Task();
}

/**
 * Run a thunk that may fail (e.g. missing lil-gui) without aborting the task CE.
 */
export function safeBuild(f) {
    try {
        return f();
    }
    catch (ex) {
        console.warn("control panel unavailable: " + toStringOrEmpty(ex));
        return [];
    }
}

export function srgbToLinear(c) {
    if (c <= 0.04045) {
        return c / 12.92;
    }
    else {
        const arg0__3 = (c + 0.055) / 1.055;
        return Math.pow(arg0__3, 2.4);
    }
}

export function lin3(r, g, b) {
    return new Float64Array([srgbToLinear(r), srgbToLinear(g), srgbToLinear(b)]);
}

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
                    let flowerModule;
                    const d = {};
                    d.label = "flower";
                    d.code = code;
                    flowerModule = device.createShaderModule(d);
                    let normalModule;
                    const d_1 = {};
                    d_1.label = "flower-normals";
                    d_1.code = code_1;
                    normalModule = device.createShaderModule(d_1);
                    let postModule;
                    const d_2 = {};
                    d_2.label = "flower-post";
                    d_2.code = code_2;
                    postModule = device.createShaderModule(d_2);
                    return builder$0040.Bind(loadImage("./assets/noise1.png"), (_arg_2) => {
                        const texDesc = {};
                        texDesc.label = "noise";
                        texDesc.size = (new Float64Array([256, 256, 1]));
                        texDesc.format = "rgba8unorm";
                        texDesc.usage = ((4 | 2) >>> 0);
                        const noiseTex = device.createTexture(texDesc);
                        const rgba = (function(){const c=document.createElement('canvas');c.width=256;c.height=256;const g=c.getContext('2d');g.drawImage(_arg_2,0,0);return g.getImageData(0,0,256,256).data;})();
                        const copyDst = {};
                        copyDst.texture = noiseTex;
                        copyDst.mipLevel = 0;
                        copyDst.origin = (new Float64Array([0, 0, 0]));
                        const copyLayout = {};
                        copyLayout.bytesPerRow = 1024;
                        copyLayout.rowsPerImage = 256;
                        device.queue.writeTexture(copyDst, rgba, copyLayout, new Float64Array([256, 256, 1]));
                        const noiseView = noiseTex.createView();
                        const samplerDesc = {};
                        samplerDesc.addressModeU = "repeat";
                        samplerDesc.addressModeV = "repeat";
                        samplerDesc.magFilter = "linear";
                        samplerDesc.minFilter = "linear";
                        samplerDesc.mipmapFilter = "nearest";
                        const noiseSampler = device.createSampler(samplerDesc);
                        const m = (segments + 1) | 0;
                        const vertsPerSheet = Math.imul(m, m);
                        const vertsPerPart = Math.imul(2, vertsPerSheet);
                        const totalVerts = Math.imul(4, vertsPerPart);
                        const vertexData = new Float32Array(Math.imul(totalVerts, 6));
                        const indexData = new Uint32Array(Math.imul(Math.imul(Math.imul(Math.imul(4, 2), segments), segments), 6));
                        let vi = 0;
                        let ib = 0;
                        return builder$0040.Combine(builder$0040.For(rangeDouble(0, 1, (4 - 1) | 0), (_arg_3) => {
                            const baseOuter = vi | 0;
                            const baseInner = (vi + vertsPerSheet) | 0;
                            return builder$0040.Combine(builder$0040.For(rangeDouble(0, 1, (segments - 1) | 0), (_arg_4) => {
                                const i = _arg_4 | 0;
                                return builder$0040.For(rangeDouble(0, 1, (segments - 1) | 0), (_arg_5) => {
                                    const j = _arg_5 | 0;
                                    const a = ((baseOuter + Math.imul(i, m)) + j) | 0;
                                    const b = (((baseOuter + Math.imul(i, m)) + j) + 1) | 0;
                                    const c = (((baseOuter + Math.imul(i + 1, m)) + j) + 1) | 0;
                                    const d_3 = ((baseOuter + Math.imul(i + 1, m)) + j) | 0;
                                    setItem(indexData, (ib + 0) | 0, a >>> 0);
                                    setItem(indexData, (ib + 1) | 0, b >>> 0);
                                    setItem(indexData, (ib + 2) | 0, d_3 >>> 0);
                                    setItem(indexData, (ib + 3) | 0, b >>> 0);
                                    setItem(indexData, (ib + 4) | 0, c >>> 0);
                                    setItem(indexData, (ib + 5) | 0, d_3 >>> 0);
                                    const a2 = ((baseInner + Math.imul(i, m)) + j) | 0;
                                    const b2 = (((baseInner + Math.imul(i, m)) + j) + 1) | 0;
                                    const c2 = (((baseInner + Math.imul(i + 1, m)) + j) + 1) | 0;
                                    const d2 = ((baseInner + Math.imul(i + 1, m)) + j) | 0;
                                    setItem(indexData, (ib + 6) | 0, a2 >>> 0);
                                    setItem(indexData, (ib + 7) | 0, d2 >>> 0);
                                    setItem(indexData, (ib + 8) | 0, b2 >>> 0);
                                    setItem(indexData, (ib + 9) | 0, b2 >>> 0);
                                    setItem(indexData, (ib + 10) | 0, d2 >>> 0);
                                    setItem(indexData, (ib + 11) | 0, c2 >>> 0);
                                    ib = ((ib + 12) | 0);
                                    return builder$0040.Zero();
                                });
                            }), builder$0040.Delay(() => {
                                vi = ((vi + vertsPerPart) | 0);
                                return builder$0040.Zero();
                            }));
                        }), builder$0040.Delay(() => {
                            const vertexBuf = makeBuffer(device, "flower-vertices", Math.imul(vertexData.length, 4), (8 | 32) >>> 0);
                            const indexBuf = makeBuffer(device, "flower-indices", Math.imul(indexData.length, 4), (8 | 16) >>> 0);
                            device.queue.writeBuffer(indexBuf, 0, indexData);
                            const indexCount = indexData.length | 0;
                            const posX = new Float64Array(vertsPerSheet);
                            const posY = new Float64Array(vertsPerSheet);
                            const posZ = new Float64Array(vertsPerSheet);
                            const uniData = new Float32Array(~~(bufferSize / 4));
                            const uniBuf = makeBuffer(device, "flower-uniforms", bufferSize, (8 | 64) >>> 0);
                            const postData = new Float32Array(~~(bufferSize_1 / 4));
                            const postBuf = makeBuffer(device, "flower-post-uniforms", bufferSize_1, (8 | 64) >>> 0);
                            const postOff = (name) => ~~(FSharpMap__get_Item(offsets, name) / 4);
                            const offOutline = postOff("outline") | 0;
                            const offTexel = postOff("texelSize") | 0;
                            const normalData = new Float32Array(~~(bufferSize_2 / 4));
                            const normalBuf = makeBuffer(device, "flower-normal-uniforms", bufferSize_2, (8 | 64) >>> 0);
                            const normalOff = (name_1) => ~~(FSharpMap__get_Item(offsets_1, name_1) / 4);
                            const offNView = normalOff("view") | 0;
                            const offNProj = normalOff("proj") | 0;
                            const off = (name_2) => ~~(FSharpMap__get_Item(offsets_2, name_2) / 4);
                            const offView = off("view") | 0;
                            const offProj = off("proj") | 0;
                            const offResolution = off("resolution") | 0;
                            const offNoiseSize = off("noiseSize") | 0;
                            const offScale = off("scale") | 0;
                            const offExposure = off("exposure") | 0;
                            const offLightDir = off("lightDir") | 0;
                            const offSky = off("skyColor") | 0;
                            const offGround = off("groundColor") | 0;
                            const offHemiI = off("hemiI") | 0;
                            const offDirI = off("dirI") | 0;
                            const vertexStateAttrs = (mod$0027, entry, stride, attrsSpec) => {
                                const vs = {};
                                vs.module = mod$0027;
                                vs.entryPoint = entry;
                                const attrs = Array.from(toList(delay(() => collect((matchValue) => {
                                    const a_1 = {};
                                    a_1.format = matchValue[1][1];
                                    a_1.offset = matchValue[1][0];
                                    a_1.shaderLocation = matchValue[0];
                                    return singleton(a_1);
                                }, indexed(attrsSpec)))));
                                const buf = {};
                                buf.arrayStride = stride;
                                buf.stepMode = "vertex";
                                buf.attributes = attrs;
                                vs.buffers = [buf];
                                return vs;
                            };
                            const colorTarget = (fmt_1) => {
                                const t = {};
                                t.format = fmt_1;
                                return [t];
                            };
                            const depthState = () => {
                                const d_4 = {};
                                d_4.format = "depth24plus";
                                d_4.depthWriteEnabled = true;
                                d_4.depthCompare = "less";
                                return d_4;
                            };
                            const pd = {};
                            pd.label = "flower";
                            pd.layout = "auto";
                            pd.vertex = vertexStateAttrs(flowerModule, vertexEntry, 24, ofArray([[12, "float32x3"], [0, "float32x3"]]));
                            const fs = {};
                            fs.module = flowerModule;
                            fs.entryPoint = fragmentEntry;
                            fs.targets = colorTarget(format);
                            pd.fragment = fs;
                            const prim = {};
                            prim.topology = "triangle-list";
                            prim.cullMode = "none";
                            pd.primitive = prim;
                            pd.depthStencil = depthState();
                            const pipeline = device.createRenderPipeline(pd);
                            const npd = {};
                            npd.label = "flower-normals";
                            npd.layout = "auto";
                            npd.vertex = vertexStateAttrs(normalModule, vertexEntry_1, 24, ofArray([[12, "float32x3"], [0, "float32x3"]]));
                            const nfs = {};
                            nfs.module = normalModule;
                            nfs.entryPoint = fragmentEntry_1;
                            nfs.targets = colorTarget("rgba8unorm");
                            npd.fragment = nfs;
                            const nprim = {};
                            nprim.topology = "triangle-list";
                            nprim.cullMode = "none";
                            npd.primitive = nprim;
                            npd.depthStencil = depthState();
                            const normalPipeline = device.createRenderPipeline(npd);
                            const ppd = {};
                            ppd.label = "flower-post";
                            ppd.layout = "auto";
                            const pvs = {};
                            pvs.module = postModule;
                            pvs.entryPoint = vertexEntry_2;
                            ppd.vertex = pvs;
                            const pfs = {};
                            pfs.module = postModule;
                            pfs.entryPoint = fragmentEntry_2;
                            pfs.targets = colorTarget(format);
                            ppd.fragment = pfs;
                            const pprim = {};
                            pprim.topology = "triangle-list";
                            pprim.cullMode = "none";
                            ppd.primitive = pprim;
                            const postPipeline = device.createRenderPipeline(ppd);
                            const entry_1 = (binding, res) => {
                                const e = {};
                                e.binding = binding;
                                e.resource = res;
                                return e;
                            };
                            const bgDesc = {};
                            bgDesc.layout = pipeline.getBindGroupLayout(group);
                            bgDesc.entries = [entry_1(0, uniBuf), entry_1(1, noiseView), entry_1(2, noiseSampler)];
                            const bindGroup = device.createBindGroup(bgDesc);
                            let normalBG;
                            const d_5 = {};
                            d_5.layout = normalPipeline.getBindGroupLayout(group_1);
                            d_5.entries = [entry_1(0, normalBuf)];
                            normalBG = device.createBindGroup(d_5);
                            let postSampler;
                            const d_6 = {};
                            d_6.addressModeU = "clamp-to-edge";
                            d_6.addressModeV = "clamp-to-edge";
                            d_6.magFilter = "linear";
                            d_6.minFilter = "linear";
                            postSampler = device.createSampler(d_6);
                            const makeView = (label, fmt_2, usage) => {
                                const d_7 = {};
                                d_7.label = label;
                                d_7.size = (new Float64Array([canvas.width, canvas.height, 1]));
                                d_7.format = fmt_2;
                                d_7.usage = usage;
                                return device.createTexture(d_7).createView();
                            };
                            let colorView = undefined;
                            let normalView = undefined;
                            let depthView = undefined;
                            let postBG = undefined;
                            const rebuildTargets = () => {
                                colorView = makeView("flower-color", format, (16 | 4) >>> 0);
                                normalView = makeView("flower-normal", "rgba8unorm", (16 | 4) >>> 0);
                                depthView = makeView("flower-depth", "depth24plus", 16);
                                const d_8 = {};
                                d_8.layout = postPipeline.getBindGroupLayout(group_2);
                                d_8.entries = [entry_1(0, postBuf), entry_1(1, value_15(colorView)), entry_1(2, value_15(normalView)), entry_1(3, postSampler), entry_1(4, postSampler)];
                                postBG = device.createBindGroup(d_8);
                                setItem(postData, offTexel, Math.fround(1 / (Math.fround(canvas.width))));
                                setItem(postData, (offTexel + 1) | 0, Math.fround(1 / (Math.fround(canvas.height))));
                                device.queue.writeBuffer(postBuf, 0, postData);
                            };
                            rebuildTargets();
                            window.addEventListener("resize", (_arg_6) => {
                                resize();
                                rebuildTargets();
                            });
                            const guiParams = {};
                            guiParams.tigeA = 1;
                            guiParams.tigeB = 0.4;
                            guiParams.etA = 0.9;
                            guiParams.etB = 0.2;
                            guiParams.petA = 1;
                            guiParams.petB = 0.1;
                            guiParams.petC = 0.2;
                            guiParams.petD = -0.3;
                            guiParams.petK = 5;
                            guiParams.sepA = 0.6;
                            guiParams.sepB = 0.1;
                            guiParams.sepC = 0.6;
                            guiParams.sepK = 5;
                            guiParams.scale = 14;
                            guiParams.exposure = 0.8;
                            guiParams.outline = 1;
                            guiParams.radius = 2.96;
                            guiParams.height = 0;
                            guiParams.pitch = 28.9;
                            guiParams.fov = 75;
                            guiParams.orbit = 0;
                            const rebuild = () => {
                                const tigeA = guiParams.tigeA;
                                const tigeB = guiParams.tigeB;
                                const etA = guiParams.etA;
                                const etB = guiParams.etB;
                                const petA = guiParams.petA;
                                const petB = guiParams.petB;
                                const petC = guiParams.petC;
                                const petD = guiParams.petD;
                                const petK = guiParams.petK;
                                const sepA = guiParams.sepA;
                                const sepB = guiParams.sepB;
                                const sepC = guiParams.sepC;
                                const sepK = guiParams.sepK;
                                let vbase = 0;
                                const addPart = (P) => {
                                    for (let i_2 = 0; i_2 <= segments; i_2++) {
                                        const r = i_2 / segments;
                                        for (let j_1 = 0; j_1 <= segments; j_1++) {
                                            const patternInput = P(r)(j_1 / segments);
                                            const o = (Math.imul(i_2, m) + j_1) | 0;
                                            setItem(posX, o, patternInput[0]);
                                            setItem(posY, o, patternInput[1]);
                                            setItem(posZ, o, patternInput[2]);
                                        }
                                    }
                                    for (let i_3 = 0; i_3 <= segments; i_3++) {
                                        const ic = max(0, (i_3 - 1) | 0) | 0;
                                        const ip = min(segments, (i_3 + 1) | 0) | 0;
                                        for (let j_2 = 0; j_2 <= segments; j_2++) {
                                            const jc = max(0, (j_2 - 1) | 0) | 0;
                                            const jp = min(segments, (j_2 + 1) | 0) | 0;
                                            const drx = item((Math.imul(ip, m) + j_2) | 0, posX) - item((Math.imul(ic, m) + j_2) | 0, posX);
                                            const dry = item((Math.imul(ip, m) + j_2) | 0, posY) - item((Math.imul(ic, m) + j_2) | 0, posY);
                                            const drz = item((Math.imul(ip, m) + j_2) | 0, posZ) - item((Math.imul(ic, m) + j_2) | 0, posZ);
                                            const rhx = item((Math.imul(i_3, m) + jp) | 0, posX) - item((Math.imul(i_3, m) + jc) | 0, posX);
                                            const rhy = item((Math.imul(i_3, m) + jp) | 0, posY) - item((Math.imul(i_3, m) + jc) | 0, posY);
                                            const rhz = item((Math.imul(i_3, m) + jp) | 0, posZ) - item((Math.imul(i_3, m) + jc) | 0, posZ);
                                            const nx = (rhy * drz) - (rhz * dry);
                                            const ny = (rhz * drx) - (rhx * drz);
                                            const nz = (rhx * dry) - (rhy * drx);
                                            const len = Math.sqrt(((nx * nx) + (ny * ny)) + (nz * nz));
                                            const patternInput_1 = (len > 1E-12) ? [nx / len, ny / len, nz / len] : [0, 1, 0];
                                            const nz_1 = patternInput_1[2];
                                            const ny_1 = patternInput_1[1];
                                            const nx_1 = patternInput_1[0];
                                            const o_1 = (Math.imul(i_3, m) + j_2) | 0;
                                            const x_1 = posX[o_1] ?? item(o_1, posX);
                                            const y_1 = posY[o_1] ?? item(o_1, posY);
                                            const z_1 = posZ[o_1] ?? item(o_1, posZ);
                                            const of_ = Math.imul(vbase + o_1, 6);
                                            setItem(vertexData, (of_ + 0) | 0, Math.fround(x_1 + (nx_1 * thickness)));
                                            setItem(vertexData, (of_ + 1) | 0, Math.fround(y_1 + (ny_1 * thickness)));
                                            setItem(vertexData, (of_ + 2) | 0, Math.fround(z_1 + (nz_1 * thickness)));
                                            setItem(vertexData, (of_ + 3) | 0, Math.fround(nx_1));
                                            setItem(vertexData, (of_ + 4) | 0, Math.fround(ny_1));
                                            setItem(vertexData, (of_ + 5) | 0, Math.fround(nz_1));
                                            const ob = Math.imul((vbase + vertsPerSheet) + o_1, 6);
                                            setItem(vertexData, (ob + 0) | 0, Math.fround(x_1));
                                            setItem(vertexData, (ob + 1) | 0, Math.fround(y_1));
                                            setItem(vertexData, (ob + 2) | 0, Math.fround(z_1));
                                            setItem(vertexData, (ob + 3) | 0, Math.fround(-nx_1));
                                            setItem(vertexData, (ob + 4) | 0, Math.fround(-ny_1));
                                            setItem(vertexData, (ob + 5) | 0, Math.fround(-nz_1));
                                        }
                                    }
                                    vbase = ((vbase + vertsPerPart) | 0);
                                };
                                const pi = Math.PI;
                                const petTheta = (40 * pi) / 180;
                                addPart((r_1) => ((rho) => {
                                    const phi = ((rho * 2) * pi) - 2;
                                    const rad = (petA * r_1) * (1 - (petC * Math.sin(petK * phi)));
                                    const tilt = petTheta - ((petD * r_1) * r_1);
                                    return [(rad * Math.sin(tilt)) * Math.cos(phi + (pi / petK)), (rad * Math.cos(tilt)) + ((petB * r_1) * r_1), (rad * Math.sin(tilt)) * Math.sin(phi + (pi / petK))];
                                }));
                                const sepTheta = (73 * pi) / 180;
                                addPart((r_2) => ((rho_1) => {
                                    const phi_1 = (rho_1 * 2) * pi;
                                    const rad_1 = (sepA * r_2) * (1 - (sepC * Math.sin(sepK * phi_1)));
                                    return [(rad_1 * Math.sin(sepTheta)) * Math.cos(phi_1), (rad_1 * Math.cos(sepTheta)) + ((sepB * r_2) * r_2), (rad_1 * Math.sin(sepTheta)) * Math.sin(phi_1)];
                                }));
                                const etTheta = pi / 64;
                                addPart((r_3) => ((rho_2) => {
                                    const phi_2 = (-rho_2 * 2) * pi;
                                    const radEt = ((etA * (etB + (1 - r_3))) * r_3) * Math.sin(etTheta);
                                    return [(2 * radEt) * Math.cos(phi_2), (1.2 * ((etA * r_3) * Math.cos(etTheta))) - 0.2, (2 * radEt) * Math.sin(phi_2)];
                                }));
                                const tigeTheta = (63 * pi) / 64;
                                addPart((r_4) => ((rho_3) => {
                                    const phi_3 = (rho_3 * 2) * pi;
                                    return [((tigeA * (tigeB + r_4)) * Math.sin(tigeTheta)) * Math.cos(phi_3), ((tigeA * r_4) * Math.cos(tigeTheta)) + 0.05, ((tigeA * (tigeB + r_4)) * Math.sin(tigeTheta)) * Math.sin(phi_3)];
                                }));
                                device.queue.writeBuffer(vertexBuf, 0, vertexData);
                            };
                            rebuild();
                            window.flowerParams = guiParams;
                            window.flowerRebuild = rebuild;
                            const camCtrls = safeBuild(() => {
                                let ctrl_2, ctrl_3, ctrl_4, ctrl_8;
                                const gui = new lil_gui$002Eesm({ title: "Des Fleurs pour Schrödinger" });
                                const fleur = gui.addFolder("Fleur");
                                const fs_1 = (folder, prop, mn, mx, step, label_1) => {
                                    let ctrl_1, ctrl;
                                    (ctrl_1 = ((ctrl = (folder.add(guiParams, prop, mn, mx, step)), ctrl.name(label_1))), ctrl_1.onChange(() => (() => {
                                        rebuild();
                                    })()));
                                };
                                const tige = fleur.addFolder("Tige");
                                fs_1(tige, "tigeA", 0, 2, 0.01, "a");
                                fs_1(tige, "tigeB", 0, 2, 0.01, "b");
                                tige.close();
                                const et = fleur.addFolder("Étamines");
                                fs_1(et, "etA", 0, 2, 0.01, "a");
                                fs_1(et, "etB", 0, 2, 0.01, "b");
                                et.close();
                                const pet = fleur.addFolder("Pétales");
                                fs_1(pet, "petA", 0.1, 2, 0.01, "a");
                                fs_1(pet, "petB", 0, 2, 0.01, "b");
                                fs_1(pet, "petC", 0, 2, 0.01, "c");
                                fs_1(pet, "petD", -1, 2, 0.01, "d");
                                fs_1(pet, "petK", 0, 12, 1, "k");
                                pet.close();
                                const sep = fleur.addFolder("Sépales");
                                fs_1(sep, "sepA", 0, 2, 0.01, "a");
                                fs_1(sep, "sepB", 0, 2, 0.01, "b");
                                fs_1(sep, "sepC", 0, 2, 0.01, "c");
                                fs_1(sep, "sepK", 0, 12, 1, "k");
                                sep.close();
                                const mat = gui.addFolder("Material");
                                (ctrl_2 = (mat.add(guiParams, "scale", 0, 20, 0.1)), ctrl_2.name("hatch scale"));
                                (ctrl_3 = (mat.add(guiParams, "exposure", 0, 3, 0.01)), ctrl_3.name("exposure"));
                                (ctrl_4 = (mat.add(guiParams, "outline", 0, 2, 0.01)), ctrl_4.name("outline"));
                                mat.close();
                                const cam = gui.addFolder("Camera");
                                let cDist;
                                const ctrl_5 = cam.add(guiParams, "radius", 1.5, 12, 0.05);
                                cDist = (ctrl_5.name("distance"));
                                let cPitch;
                                const ctrl_6 = cam.add(guiParams, "pitch", -10, 85, 0.5);
                                cPitch = (ctrl_6.name("pitch"));
                                let cTgt;
                                const ctrl_7 = cam.add(guiParams, "height", -2, 2, 0.02);
                                cTgt = (ctrl_7.name("look at Y"));
                                const cFov = cam.add(guiParams, "fov", 25, 100, 1);
                                (ctrl_8 = (cam.add(guiParams, "orbit", 0, 3, 0.01)), ctrl_8.name("auto orbit"));
                                cam.close();
                                return [cDist, cPitch, cTgt, cFov];
                            });
                            const syncPanel = () => {
                                for (let idx = 0; idx <= ((camCtrls.length - 1) | 0); idx++) {
                                    const c_1 = camCtrls[idx] ?? item(idx, camCtrls);
                                    c_1.updateDisplay();
                                }
                            };
                            let camYaw = -0.095;
                            let panX = 0;
                            let panZ = 0;
                            let dragging = 0;
                            let lastX = 0;
                            let lastY = 0;
                            let lastInteract = 0;
                            const bumpPitch = (d_9) => {
                                const p = guiParams.pitch;
                                guiParams.pitch = max(-10, min(85, p + d_9));
                            };
                            const bumpZoom = (fac) => {
                                const d_10 = guiParams.radius;
                                guiParams.radius = max(1.5, min(12, d_10 * fac));
                            };
                            canvas.addEventListener("pointerdown", (e_1) => {
                                const pe = e_1;
                                dragging = ((((pe.button === 2) ? true : pe.shiftKey) ? 2 : 1) | 0);
                                lastX = pe.clientX;
                                lastY = pe.clientY;
                                lastInteract = (performance.now() * 0.001);
                                canvas.style.cursor = ((dragging === 2) ? "move" : "grabbing");
                            });
                            window.addEventListener("pointermove", (e_2) => {
                                const pe_1 = e_2;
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
                            window.addEventListener("pointerup", (_arg_7) => {
                                dragging = 0;
                                canvas.style.cursor = "grab";
                            });
                            window.addEventListener("pointercancel", (_arg_8) => {
                                dragging = 0;
                                canvas.style.cursor = "grab";
                            });
                            canvas.addEventListener("wheel", (e_3) => {
                                const we = e_3;
                                bumpZoom(Math.exp(we.deltaY * 0.0012));
                                lastInteract = (performance.now() * 0.001);
                                syncPanel();
                            });
                            canvas.addEventListener("contextmenu", (e_4) => {
                                e_4.preventDefault();
                            });
                            window.addEventListener("keydown", (e_5) => {
                                const ke = e_5;
                                const t_1 = ke.target;
                                if (!(!(t_1 == null) && (t_1.tagName === "INPUT"))) {
                                    const step_1 = ke.shiftKey ? 4 : 1;
                                    let handled = true;
                                    const matchValue_1 = ke.key;
                                    switch (matchValue_1) {
                                        case "ArrowLeft": {
                                            camYaw = (camYaw + (0.06 * step_1));
                                            break;
                                        }
                                        case "ArrowRight": {
                                            camYaw = (camYaw - (0.06 * step_1));
                                            break;
                                        }
                                        case "ArrowUp": {
                                            bumpPitch(2.5 * step_1);
                                            break;
                                        }
                                        case "ArrowDown": {
                                            bumpPitch(-2.5 * step_1);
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
                            const put = (arr, i_4, src) => {
                                for (let k = 0; k <= ((src.length - 1) | 0); k++) {
                                    setItem(arr, (i_4 + k) | 0, Math.fround(src[k] ?? item(k, src)));
                                }
                            };
                            const putT = (arr_1, i_5, src_1) => {
                                for (let r_5 = 0; r_5 <= 3; r_5++) {
                                    for (let c_2 = 0; c_2 <= 3; c_2++) {
                                        setItem(arr_1, ((i_5 + Math.imul(r_5, 4)) + c_2) | 0, Math.fround(item((Math.imul(c_2, 4) + r_5) | 0, src_1)));
                                    }
                                }
                            };
                            const lightWorld = norm3(new Float64Array([-10, 10, -5]));
                            const skyLin = lin3(122 / 255, 49 / 255, 20 / 255);
                            const groundLin = lin3(72 / 255, 195 / 255, 255 / 255);
                            let last = 0;
                            let frames = 0;
                            const frame = (tms) => {
                                const wall = tms * 0.001;
                                const dt = (last === 0) ? 0.016 : max(0.0001, min(0.033, wall - last));
                                last = wall;
                                const camDist = guiParams.radius;
                                const camFov = guiParams.fov;
                                const orbit = guiParams.orbit;
                                if ((orbit > 0) && ((wall - lastInteract) > 2)) {
                                    camYaw = (camYaw + ((dt * 0.11) * orbit));
                                }
                                const pitch = guiParams.pitch * 0.0174533;
                                const tgtY = guiParams.height;
                                const cp = Math.cos(pitch);
                                const view = lookAt(new Float64Array([panX + ((camDist * cp) * Math.sin(camYaw)), tgtY + (camDist * Math.sin(pitch)), panZ + ((camDist * cp) * Math.cos(camYaw))]), new Float64Array([panX, tgtY, panZ]), new Float64Array([0, 1, 0]));
                                const proj = perspective(camFov, canvas.width / canvas.height, 0.1, 100);
                                const scale = guiParams.scale;
                                const exposure = guiParams.exposure;
                                const outline = guiParams.outline;
                                putT(uniData, offView, view);
                                putT(uniData, offProj, proj);
                                setItem(uniData, offResolution, 1);
                                setItem(uniData, (offResolution + 1) | 0, 1);
                                setItem(uniData, offNoiseSize, 256);
                                setItem(uniData, (offNoiseSize + 1) | 0, 256);
                                setItem(uniData, offScale, Math.fround(scale));
                                setItem(uniData, offExposure, Math.fround(exposure));
                                put(uniData, offLightDir, lightWorld);
                                put(uniData, offSky, skyLin);
                                put(uniData, offGround, groundLin);
                                setItem(uniData, offHemiI, 16);
                                setItem(uniData, offDirI, 12);
                                device.queue.writeBuffer(uniBuf, 0, uniData);
                                putT(normalData, offNView, view);
                                putT(normalData, offNProj, proj);
                                device.queue.writeBuffer(normalBuf, 0, normalData);
                                setItem(postData, offOutline, Math.fround(outline));
                                device.queue.writeBuffer(postBuf, 0, postData);
                                const enc = device.createCommandEncoder();
                                const depthAttach = () => {
                                    const da = {};
                                    da.view = value_15(depthView);
                                    da.depthLoadOp = "clear";
                                    da.depthStoreOp = "discard";
                                    da.depthClearValue = 1;
                                    return da;
                                };
                                const colorAttach = (view_1) => {
                                    const ca = {};
                                    ca.view = view_1;
                                    ca.clearValue = (new Float64Array([1, 1, 1, 1]));
                                    ca.loadOp = "clear";
                                    ca.storeOp = "store";
                                    return ca;
                                };
                                const d_12 = {};
                                d_12.colorAttachments = [colorAttach(value_15(colorView))];
                                d_12.depthStencilAttachment = depthAttach();
                                const pass = enc.beginRenderPass(d_12);
                                pass.setPipeline(pipeline);
                                pass.setVertexBuffer(0, vertexBuf);
                                pass.setIndexBuffer(indexBuf, "uint32");
                                pass.setBindGroup(0, bindGroup);
                                pass.drawIndexed(indexCount);
                                pass.end();
                                const d_13 = {};
                                d_13.colorAttachments = [colorAttach(value_15(normalView))];
                                d_13.depthStencilAttachment = depthAttach();
                                const pass_1 = enc.beginRenderPass(d_13);
                                pass_1.setPipeline(normalPipeline);
                                pass_1.setVertexBuffer(0, vertexBuf);
                                pass_1.setIndexBuffer(indexBuf, "uint32");
                                pass_1.setBindGroup(0, normalBG);
                                pass_1.drawIndexed(indexCount);
                                pass_1.end();
                                const d_14 = {};
                                d_14.colorAttachments = [colorAttach(ctx.getCurrentTexture().createView())];
                                const pass_2 = enc.beginRenderPass(d_14);
                                pass_2.setPipeline(postPipeline);
                                pass_2.setBindGroup(0, value_15(postBG));
                                pass_2.draw(3);
                                pass_2.end();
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
                    });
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

