using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Escape.Rendering
{
    /// <summary>
    /// 默片（卓别林时代）胶片风格参数。挂在 Volume Profile 上，由 SilentFilmFeature 读取。
    /// 不是纯黑白：保留一部分原色（colorRetention），再叠加棕褐调色(toning)与整体染色(tinting)。
    /// </summary>
    [Serializable]
    [VolumeComponentMenu("Escape/Silent Film")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class SilentFilmVolume : VolumeComponent, IPostProcessComponent
    {
        [Header("总体")]
        [Tooltip("效果总强度，0 = 关闭。默认 1：不需要任何 Volume，全游戏默认开启；Volume 只用来调参数或关闭。")]
        public ClampedFloatParameter intensity = new ClampedFloatParameter(1f, 0f, 1f);

        [Tooltip("模拟手摇放映机的帧率：颗粒、闪烁、划痕、抖动都按这个帧率跳变。")]
        public ClampedIntParameter filmFrameRate = new ClampedIntParameter(18, 8, 30);

        [Header("色彩（非纯黑白）")]
        [Tooltip("保留原画面颜色的比例。0 = 纯单色，建议 0.3~0.5。")]
        public ClampedFloatParameter colorRetention = new ClampedFloatParameter(0.5f, 0f, 1f);

        [Tooltip("正色片(orthochromatic)模拟：红色偏暗、蓝色偏亮，是早期胶片的典型影调。")]
        public ClampedFloatParameter orthochromatic = new ClampedFloatParameter(0.3f, 0f, 1f);

        [Tooltip("对比度。默片常见强反差。")]
        public ClampedFloatParameter contrast = new ClampedFloatParameter(1.2f, 0.5f, 2f);

        [Tooltip("暗部调色（toning，银盐影像的棕褐色）。")]
        public ColorParameter shadowTone = new ColorParameter(new Color(0.72f, 0.58f, 0.44f), false, false, true);

        [Tooltip("亮部调色（拷贝片的奶油白）。")]
        public ColorParameter highlightTone = new ColorParameter(new Color(1.0f, 0.95f, 0.84f), false, false, true);

        [Tooltip("整体染色（tinting，片基染色）。白色 = 不染；琥珀 = 日间室内；蓝 = 夜景。")]
        public ColorParameter tint = new ColorParameter(new Color(1.0f, 0.97f, 0.92f), false, false, true);

        [Tooltip("提起黑位：放映出来的黑并非纯黑。")]
        public ClampedFloatParameter blackLift = new ClampedFloatParameter(0.05f, 0f, 0.3f);

        [Header("关键色保护（玩法颜色）")]
        [Tooltip("高饱和度的颜色（红/蓝/绿门、按钮等）保留原色，不受棕褐调色和正色片压暗影响。0 = 关闭。")]
        public ClampedFloatParameter keyColorProtection = new ClampedFloatParameter(1f, 0f, 1f);

        [Tooltip("饱和度超过这个值开始被保护（再往上 0.2 完全保护）。调低会让更多颜色保留，调高只保护最纯的颜色。")]
        public ClampedFloatParameter keyColorThreshold = new ClampedFloatParameter(0.55f, 0f, 0.8f);

        [Tooltip("被保护颜色的饱和度倍数，>1 让关键色更鲜艳（大红、正蓝）。")]
        public ClampedFloatParameter keyColorSaturation = new ClampedFloatParameter(1.25f, 0.5f, 2f);

        [Header("胶片瑕疵")]
        public ClampedFloatParameter grain = new ClampedFloatParameter(0.35f, 0f, 1f);

        [Tooltip("放映亮度闪烁。")]
        public ClampedFloatParameter flicker = new ClampedFloatParameter(0.3f, 0f, 1f);

        [Tooltip("片门晃动（画面轻微上下左右跳）。")]
        public ClampedFloatParameter gateWeave = new ClampedFloatParameter(0.35f, 0f, 1f);

        [Tooltip("暗角（放映光圈不均）。")]
        public ClampedFloatParameter vignette = new ClampedFloatParameter(0.5f, 0f, 1f);

        [Tooltip("纵向划痕出现频率。")]
        public ClampedFloatParameter scratches = new ClampedFloatParameter(0.3f, 0f, 1f);

        [Tooltip("灰尘斑点出现频率。")]
        public ClampedFloatParameter dust = new ClampedFloatParameter(0.3f, 0f, 1f);

        public bool IsActive() => active && intensity.value > 0f;
    }
}
