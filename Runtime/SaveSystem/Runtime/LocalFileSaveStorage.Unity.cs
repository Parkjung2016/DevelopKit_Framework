using System.IO;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.SaveSystem.Runtime
{
    public sealed partial class LocalFileSaveStorage
    {
        private static string GetDefaultSaveDirectory() =>
            Path.Combine(Application.persistentDataPath, "Saves");
    }
}
