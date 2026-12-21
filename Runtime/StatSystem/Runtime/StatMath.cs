using System;

namespace PJDev.DevelopKit.Framework.StatSystem.Runtime
{
    internal static class StatMath
    {
        internal static float CalculateValue(float baseValue, float flat, float percent, float min, float max) =>
            Math.Clamp((baseValue + flat) * (1f + percent * 0.01f), min, max);

        // 값의 크기에 비례해 계산 과정에서 생기는 작은 오차를 무시합니다.
        internal static bool NearlyEqual(float left, float right) =>
            Math.Abs(right - left) < Math.Max(0.000001f * Math.Max(Math.Abs(left), Math.Abs(right)), float.Epsilon * 8f);
    }
}
