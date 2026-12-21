using System;

namespace PJDev.DevelopKit.Framework.AnimMontageSystem.Runtime
{
    internal static class MontageTimeMath
    {
        internal static float Clamp(float value, float min, float max)
        {
            if (value < min)
                return min;
            return value > max ? max : value;
        }

        internal static float Clamp01(float value) => Clamp(value, 0f, 1f);

        internal static float NormalizedTime(float time, float duration) =>
            duration > 0f ? Clamp01(time / duration) : 0f;

        internal static float InverseLerp(float start, float end, float time) =>
            start != end ? Clamp01((time - start) / (end - start)) : 0f;

        internal static float ToClipTime(float time, float segmentStart, float rate, float clipStart) =>
            clipStart + (time - segmentStart) * rate;

        internal static float WrapClipTime(float time, float loopStart, float loopEnd)
        {
            // 짧은 루프나 시작점 이전의 샘플도 같은 범위를 사용합니다.
            float end = Math.Max(loopStart + 0.0001f, loopEnd);
            float length = Math.Max(0.0001f, end - loopStart);
            float local = time - loopStart;
            return loopStart + Clamp(local - (float)Math.Floor(local / length) * length, 0f, length);
        }
    }
}
