using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Escape.Rendering
{
    /// <summary>
    /// 默片后处理的 Renderer Feature。加到 URP Renderer 上，参数由 Volume 里的 SilentFilmVolume 控制。
    /// </summary>
    public sealed class SilentFilmFeature : ScriptableRendererFeature
    {
        const string k_ShaderName = "Hidden/Escape/SilentFilm";

        [SerializeField] Shader shader;
        [SerializeField] RenderPassEvent passEvent = RenderPassEvent.AfterRenderingPostProcessing;
        [Tooltip("Scene 视图里也显示效果（颗粒/划痕会干扰编辑，默认关）。")]
        [SerializeField] bool applyInSceneView;
        [Tooltip("渲染到 RenderTexture 的相机（镜子、监控画面）也加效果。默认关，避免与主相机叠加两次。")]
        [SerializeField] bool applyToRenderTextureCameras;

        Material _material;
        SilentFilmPass _pass;

        public override void Create()
        {
            if (shader == null)
                shader = Shader.Find(k_ShaderName);

            CoreUtils.Destroy(_material);
            _material = shader != null ? CoreUtils.CreateEngineMaterial(shader) : null;
            _pass = new SilentFilmPass { renderPassEvent = passEvent };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_material == null) return;

            var camType = renderingData.cameraData.cameraType;
            if (camType != CameraType.Game && !(applyInSceneView && camType == CameraType.SceneView))
                return;
            // 镜子/监控等渲染到 RenderTexture 的相机不加，否则主相机再处理一次会叠两层颗粒划痕
            if (!applyToRenderTextureCameras && renderingData.cameraData.camera.targetTexture != null) return;

            var settings = VolumeManager.instance.stack.GetComponent<SilentFilmVolume>();
            if (settings == null || !settings.IsActive()) return;

            _pass.Setup(_material, settings);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }

        sealed class SilentFilmPass : ScriptableRenderPass
        {
            static readonly int s_Params0 = Shader.PropertyToID("_SF_Params0");
            static readonly int s_Params1 = Shader.PropertyToID("_SF_Params1");
            static readonly int s_Params2 = Shader.PropertyToID("_SF_Params2");
            static readonly int s_Params3 = Shader.PropertyToID("_SF_Params3");
            static readonly int s_ShadowTone = Shader.PropertyToID("_SF_ShadowTone");
            static readonly int s_HighlightTone = Shader.PropertyToID("_SF_HighlightTone");
            static readonly int s_Tint = Shader.PropertyToID("_SF_Tint");

            Material _material;
            SilentFilmVolume _settings;

            public SilentFilmPass()
            {
                profilingSampler = new ProfilingSampler("Silent Film");
                requiresIntermediateTexture = true;
            }

            public void Setup(Material material, SilentFilmVolume settings)
            {
                _material = material;
                _settings = settings;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer) return;

                var s = _settings;
                float frame = Mathf.Floor(Time.time * s.filmFrameRate.value);

                _material.SetVector(s_Params0, new Vector4(
                    s.intensity.value, 1f - s.colorRetention.value, s.orthochromatic.value, s.contrast.value));
                _material.SetVector(s_Params1, new Vector4(
                    s.grain.value, s.flicker.value, s.vignette.value, s.gateWeave.value));
                _material.SetVector(s_Params2, new Vector4(
                    s.scratches.value, s.dust.value, frame % 10000f, s.blackLift.value));
                _material.SetVector(s_Params3, new Vector4(
                    s.keyColorProtection.value, s.keyColorThreshold.value, s.keyColorSaturation.value, 0f));
                // 着色器在 gamma 空间调色，用 SetVector 传原始颜色值，避免 SetColor 的线性转换把色调压暗
                _material.SetVector(s_ShadowTone, (Vector4)s.shadowTone.value);
                _material.SetVector(s_HighlightTone, (Vector4)s.highlightTone.value);
                _material.SetVector(s_Tint, (Vector4)s.tint.value);

                TextureHandle source = resourceData.activeColorTexture;
                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "_SilentFilmColor";
                desc.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(desc);

                renderGraph.AddBlitPass(
                    new RenderGraphUtils.BlitMaterialParameters(source, destination, _material, 0),
                    "Silent Film");

                resourceData.cameraColor = destination;
            }
        }
    }
}
