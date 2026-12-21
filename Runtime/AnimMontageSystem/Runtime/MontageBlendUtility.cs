using System;

namespace PJDev.DevelopKit.Framework.AnimMontageSystem.Runtime
{
    internal static class MontageBlendUtility
    {
        public static float Evaluate(float normalizedTime)
        {
            float t = MontageTimeMath.Clamp01(normalizedTime);
            return t * t * (3f - 2f * t);
        }

        internal static float PlaybackWeight(float elapsed, float time, float duration, float blendIn, float blendOut)
        {
            float weight = blendIn > 0f ? Math.Min(1f, Evaluate(elapsed / blendIn)) : 1f;
            if (blendOut > 0f && duration > 0f)
                weight = Math.Min(weight, Evaluate((duration - time) / blendOut));

            return MontageTimeMath.Clamp01(weight);
        }

        internal static float FadeOutWeight(float startWeight, float elapsed, float duration, out bool completed)
        {
            float progress = duration > 0f ? MontageTimeMath.NormalizedTime(elapsed, duration) : 1f;
            completed = progress >= 1f;
            return startWeight + (0f - startWeight) * Evaluate(progress);
        }
    }
}
