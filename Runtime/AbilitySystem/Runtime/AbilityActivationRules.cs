using PJDev.DevelopKit.Framework.GameplayTagSystem.Runtime;

namespace PJDev.DevelopKit.Framework.AbilitySystem.Runtime
{
    internal static class AbilityActivationRules
    {
        internal static bool CanAttempt(
            bool isActive,
            IReadOnlyGameplayTagContainer currentTags,
            IReadOnlyGameplayTagContainer blockedByTags) =>
            !isActive && (currentTags == null || !currentTags.HasAny(blockedByTags));
    }
}
