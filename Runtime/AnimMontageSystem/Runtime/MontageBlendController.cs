using System;

namespace PJDev.DevelopKit.Framework.AnimMontageSystem.Runtime
{
    /// <summary>
    /// Montage 레이어의 Blend In과 Blend Out 진행 상태를 관리합니다.
    /// </summary>
    internal sealed class MontageBlendController
    {
        private float playbackElapsedTime;
        private float fadeOutElapsedTime;
        private float fadeOutDuration;
        private float fadeOutStartWeight;

        public bool IsFadingOut { get; private set; }
        public AnimMontageSO FadingOutMontage { get; private set; }
        public float FadeOutMontageTime { get; private set; }

        public void BeginPlayback()
        {
            playbackElapsedTime = 0f;
            ClearFadeOut();
        }

        public void AdvancePlayback(float deltaTime)
        {
            playbackElapsedTime += Math.Max(0f, deltaTime);
        }

        public float GetPlaybackWeight(AnimMontageSO montage, float montageTime, float duration)
        {
            if (montage == null)
                return 0f;

            return MontageBlendUtility.PlaybackWeight(playbackElapsedTime, montageTime, duration, montage.BlendIn, montage.BlendOut);
        }

        public void BeginFadeOut(AnimMontageSO montage, float montageTime, float startWeight)
        {
            IsFadingOut = montage != null;
            FadingOutMontage = montage;
            FadeOutMontageTime = montageTime;
            fadeOutElapsedTime = 0f;
            fadeOutDuration = montage != null ? montage.BlendOut : 0f;
            fadeOutStartWeight = MontageTimeMath.Clamp01(startWeight);
        }

        public float AdvanceFadeOut(float deltaTime, out bool completed)
        {
            if (!IsFadingOut || FadingOutMontage == null)
            {
                completed = true;
                return 0f;
            }

            fadeOutElapsedTime += Math.Max(0f, deltaTime);
            return MontageBlendUtility.FadeOutWeight(fadeOutStartWeight, fadeOutElapsedTime, fadeOutDuration, out completed);
        }

        public void ClearFadeOut()
        {
            IsFadingOut = false;
            FadingOutMontage = null;
            FadeOutMontageTime = 0f;
            fadeOutElapsedTime = 0f;
            fadeOutDuration = 0f;
            fadeOutStartWeight = 0f;
        }
    }
}
