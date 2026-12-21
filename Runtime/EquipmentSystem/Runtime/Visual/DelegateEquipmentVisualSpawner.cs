using System;
using PJDev.DevelopKit.BasicTemplate.Runtime.PoolSystem;
using PJDev.DevelopKit.Framework.SocketSystem.Runtime;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Runtime
{
    /// <summary><see cref="EquipmentVisualSpawnHandler"/>로 spawner를 구성합니다.</summary>
    public sealed class DelegateEquipmentVisualSpawner : IEquipmentVisualSpawner
    {
        private readonly EquipmentVisualSpawnHandler OnSpawn;
        private readonly EquipmentVisualReleaseHandler OnRelease;

        public DelegateEquipmentVisualSpawner(
            EquipmentVisualSpawnHandler OnSpawn,
            EquipmentVisualReleaseHandler OnRelease = null)
        {
            this.OnSpawn = OnSpawn ?? throw new ArgumentNullException(nameof(OnSpawn));
            this.OnRelease = OnRelease ?? ReleaseInstance;
        }

        public void Spawn(in EquipmentVisualSpawnRequest request, EquipmentVisualSpawnCompletedHandler onCompleted) =>
            OnSpawn(request, onCompleted);

        public void Release(ISocketItem socketItem) => OnRelease(socketItem);

        private static void ReleaseInstance(ISocketItem item)
        {
            var transform = item?.SocketTransform;
            if (transform != null && !PrefabPool.Release(transform.gameObject))
                SocketItemUtility.Destroy(item);
        }
    }
}
