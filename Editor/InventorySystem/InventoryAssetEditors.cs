using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using UnityEditor;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors.InventorySystem
{
    public abstract class InventoryDataAssetEditor : Editor
    {
        public override VisualElement CreateInspectorGUI() =>
            InventoryEditorUIFactory.CreateToolbarButton("Open Data Editor",
                () => InventoryDataEditorNavigation.OpenAsset(target));
    }

    [CustomEditor(typeof(InventoryDatabaseSetupSO))]
    public sealed class InventoryDatabaseSetupSOEditor : InventoryDataAssetEditor { }

    [CustomEditor(typeof(InventorySetupSO))]
    public sealed class InventorySetupSOEditor : InventoryDataAssetEditor { }

    [CustomEditor(typeof(ItemDatabaseSO))]
    public sealed class ItemDatabaseSOEditor : InventoryDataAssetEditor { }

    [CustomEditor(typeof(ItemDefinitionSO))]
    public sealed class ItemDefinitionSOEditor : InventoryDataAssetEditor { }

    [CustomEditor(typeof(RecipeDatabaseSO))]
    public sealed class RecipeDatabaseSOEditor : InventoryDataAssetEditor { }

    [CustomEditor(typeof(RecipeSO))]
    public sealed class RecipeSOEditor : InventoryDataAssetEditor { }

    [CustomEditor(typeof(LootTableDatabaseSO))]
    public sealed class LootTableDatabaseSOEditor : InventoryDataAssetEditor { }

    [CustomEditor(typeof(LootTableSO))]
    public sealed class LootTableSOEditor : InventoryDataAssetEditor { }

    [CustomEditor(typeof(InventoryConfigSO))]
    public sealed class InventoryConfigSOEditor : InventoryDataAssetEditor { }
}
