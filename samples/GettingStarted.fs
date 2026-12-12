module Sample

open Fable.Core
open Fable.Core.JS
open Fable.Core.JsInterop
open Browser
open Browser.Types

let makeBuffer (device: GPUDevice) (data: float[]) =
    let d = createEmpty<GPUBufferDescriptor>
    d.size <- float data.Length * 4.
    d.usage <- GPUBufferUsage.CopySrc ||| GPUBufferUsage.Vertex
    device.createBuffer d

let upload (device: GPUDevice) (buffer: GPUBuffer) (data: float32[]) =
    device.queue.writeBuffer(buffer, 0., !!data)

let configure (canvas: HTMLCanvasElement) (device: GPUDevice) =
    let cfg = createEmpty<GPUCanvasConfiguration>
    cfg.device <- device
    cfg.format <- gpu.getPreferredCanvasFormat()
    cfg.alphaMode <- Some GPUCanvasAlphaMode.Opaque
    canvas.getContextWebGPU.configure cfg

let limits (limits: GPUSupportedLimits) = limits.maxTextureDimension2D

let pipeline (device: GPUDevice) (shaderModule: GPUShaderModule) =
    let vs = createEmpty<GPUVertexState>
    vs.``module`` <- shaderModule
    let fs = createEmpty<GPUFragmentState>
    fs.``module`` <- shaderModule
    let target = createEmpty<GPUColorTargetState>
    target.format <- GPUTextureFormat.Rgba8UnormSrgb
    fs.targets <- ResizeArray [ target ]
    let desc = createEmpty<GPURenderPipelineDescriptor>
    desc.vertex <- vs
    desc.fragment <- Some fs
    device.createRenderPipeline desc
