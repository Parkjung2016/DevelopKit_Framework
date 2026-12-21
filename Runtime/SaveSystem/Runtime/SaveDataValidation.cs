namespace PJDev.DevelopKit.Framework.SaveSystem.Runtime
{
    internal static class SaveDataValidation
    {
        internal static bool HasData(byte[] bytes) => bytes != null && HasData(bytes.LongLength);

        internal static bool HasData(long length) => length > 0;
    }
}
