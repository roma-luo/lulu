using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Lulu
{
    /// <summary>
    /// The gorge's painting filter (Hidden/Lulu/GorgePaint, an anisotropic Kuwahara: the Blender gorge's compositor
    /// PAINT_*). Not a renderer feature (the renderer asset is the whole game's): GorgeDirector enqueues this pass on the
    /// main camera only, while it owns the light and the filter's mix is above 0, from RenderPipelineManager.beginCameraRendering.
    /// Five full-screen passes: the structure tensor, its blur (two), the filter (mixed with the frame), the copy back.
    /// Render graph only (the project runs URP 17 with render graph on).
    /// </summary>
    public class GorgePaintPass : ScriptableRenderPass
    {
        public Material material;
        /// <summary>x mix 0..1, y radius px (at this resolution), z sharpness q, w eccentricity</summary>
        public Vector4 k = new Vector4(1f, 5.7f, 8f, 1f);
        /// <summary>the tensor's blur radius, px at this resolution</summary>
        public float tensorBlur = 5.7f;
        /// <summary>bright pixels (the sun) are clamped to this inside the filter, the rest added back</summary>
        public float clamp = 4f;

        static readonly int KId = Shader.PropertyToID("_GorgePaintK"), TexelId = Shader.PropertyToID("_GorgePaintTexel"),
            TensorId = Shader.PropertyToID("_GorgePaintTensor"), BlitTexId = Shader.PropertyToID("_BlitTexture"),
            BlitSBId = Shader.PropertyToID("_BlitScaleBias");

        class PassData
        {
            public TextureHandle src;
            public TextureHandle tensor;
            public Material mat;
            public int pass;
            public Vector4 k, texel;
            public MaterialPropertyBlock mpb;
        }

        readonly MaterialPropertyBlock[] blocks = { new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock(), new MaterialPropertyBlock() };

        public GorgePaintPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            profilingSampler = new ProfilingSampler("GorgePaint");
        }

        static void Draw(PassData d, RasterGraphContext ctx)
        {
            var mpb = d.mpb;
            mpb.Clear();
            mpb.SetTexture(BlitTexId, (RTHandle)d.src);
            mpb.SetVector(BlitSBId, new Vector4(1f, 1f, 0f, 0f));
            mpb.SetVector(KId, d.k);
            mpb.SetVector(TexelId, d.texel);
            if (d.tensor.IsValid()) mpb.SetTexture(TensorId, (RTHandle)d.tensor);
            ctx.cmd.DrawProcedural(Matrix4x4.identity, d.mat, d.pass, MeshTopology.Triangles, 3, 1, mpb);
        }

        void Add(RenderGraph rg, string name, int pass, TextureHandle src, TextureHandle tensor, TextureHandle dst, Vector4 texel)
        {
            using (var b = rg.AddRasterRenderPass<PassData>(name, out var d, profilingSampler))
            {
                d.src = src; d.tensor = tensor; d.mat = material; d.pass = pass; d.k = k; d.texel = texel; d.mpb = blocks[pass];
                b.UseTexture(src, AccessFlags.Read);
                if (tensor.IsValid()) b.UseTexture(tensor, AccessFlags.Read);
                b.SetRenderAttachment(dst, 0, AccessFlags.Write);
                b.SetRenderFunc((PassData data, RasterGraphContext ctx) => Draw(data, ctx));
            }
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null || k.x <= 0.001f) return;
            var res = frameData.Get<UniversalResourceData>();
            if (res.isActiveTargetBackBuffer) return;
            TextureHandle colour = res.activeColorTexture;
            var desc = renderGraph.GetTextureDesc(colour);
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.depthBufferBits = DepthBits.None;
            desc.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
            desc.filterMode = FilterMode.Bilinear;
            desc.wrapMode = TextureWrapMode.Clamp;
            desc.name = "_GorgePaintTensorA"; var tA = renderGraph.CreateTexture(desc);
            desc.name = "_GorgePaintTensorB"; var tB = renderGraph.CreateTexture(desc);
            desc.name = "_GorgePaintOut"; var outT = renderGraph.CreateTexture(desc);
            var size = renderGraph.GetTextureDesc(colour);
            int w = Mathf.Max(size.width, 1), h = Mathf.Max(size.height, 1);
            if (size.sizeMode != TextureSizeMode.Explicit)
            {
                var cam = frameData.Get<UniversalCameraData>();
                w = Mathf.Max(cam.cameraTargetDescriptor.width, 1); h = Mathf.Max(cam.cameraTargetDescriptor.height, 1);
            }
            var texel = new Vector4(1f / w, 1f / h, tensorBlur, clamp);
            Add(renderGraph, "GorgePaint tensor", 0, colour, TextureHandle.nullHandle, tA, texel);
            Add(renderGraph, "GorgePaint blur h", 1, tA, TextureHandle.nullHandle, tB, texel);
            Add(renderGraph, "GorgePaint blur v", 2, tB, TextureHandle.nullHandle, tA, texel);
            Add(renderGraph, "GorgePaint kuwahara", 3, colour, tA, outT, texel);
            Add(renderGraph, "GorgePaint copy", 4, outT, TextureHandle.nullHandle, colour, texel);
        }
    }
}
