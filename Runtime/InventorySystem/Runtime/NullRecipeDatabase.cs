using System.Collections.Generic;

namespace PJDev.DevelopKit.Framework.InventorySystem.Runtime
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class NullRecipeDatabase : IRecipeDatabase
    {
        public static readonly NullRecipeDatabase Instance = new();

        private NullRecipeDatabase() { }

        public bool TryGetRecipe(string recipeId, out RecipeDefinition recipe)
        {
            recipe = default;
            return false;
        }

        public void FindCraftable(InventoryGroup group, List<RecipeDefinition> results) =>
            results.Clear();
    }
}
