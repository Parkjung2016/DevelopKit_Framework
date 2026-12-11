using System;
using System.Collections.Generic;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.NotificationDotSystem.Runtime
{
    /// <summary>프로젝트 전역 알림닷 시스템에 접근하는 간단한 진입점입니다.</summary>
    // 플레이 시작 시 ResetRuntime에서 현재 알림 상태를 새로 만듭니다.
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class NotificationDots
    {
        private static NotificationDotSystem current = new();

        internal static int RegisteredKeyCount => current.RegisteredKeyCount;
        internal static int RegisteredDefinitionCount => current.RegisteredDefinitionCount;

        internal static string NormalizeKey(string key) => NotificationDotSystem.NormalizeKey(key);

        /// <summary>알림 개수나 활성 상태가 바뀔 때 발생합니다.</summary>
        public static event Action<NotificationDotChange> Changed
        {
            add => current.Changed += value;
            remove => current.Changed -= value;
        }

        public static int GetCount(string key) => current.GetCount(key);
        public static int GetCount<TEnum>(TEnum key) where TEnum : struct, Enum => current.GetCount(key);
        public static int GetCount<TEnum>() where TEnum : struct, Enum => current.GetCount<TEnum>();

        internal static int GetDirectCount(string key) => current.GetDirectCount(key);
        internal static int GetDirectCount<TEnum>(TEnum key) where TEnum : struct, Enum =>
            current.GetDirectCount(key);

        internal static bool HasCountOverride(string key) => current.HasCountOverride(key);
        internal static void SetCountOverride(string key, int count) => current.SetCountOverride(key, count);
        internal static void ClearCountOverride(string key) => current.ClearCountOverride(key);

        public static bool IsActive(string key) => current.IsActive(key);
        public static bool IsActive<TEnum>(TEnum key) where TEnum : struct, Enum => current.IsActive(key);
        public static bool IsActive<TEnum>() where TEnum : struct, Enum => current.IsActive<TEnum>();

        public static void SetCount(string key, int count) => current.SetCount(key, count);
        public static void SetCount<TEnum>(TEnum key, int count) where TEnum : struct, Enum =>
            current.SetCount(key, count);

        public static void SetActive(string key, bool active) => current.SetActive(key, active);
        public static void SetActive<TEnum>(TEnum key, bool active) where TEnum : struct, Enum =>
            current.SetActive(key, active);

        public static void Add(string key, int amount = 1) => current.Add(key, amount);
        public static void Add<TEnum>(TEnum key, int amount = 1) where TEnum : struct, Enum =>
            current.Add(key, amount);

        public static void Remove(string key, int amount = 1) => current.Remove(key, amount);
        public static void Remove<TEnum>(TEnum key, int amount = 1) where TEnum : struct, Enum =>
            current.Remove(key, amount);

        public static void Clear(string key) => current.Clear(key);
        public static void Clear<TEnum>(TEnum key) where TEnum : struct, Enum => current.Clear(key);

        public static bool Visit(string key) => current.Visit(key);
        public static bool Visit<TEnum>(TEnum key) where TEnum : struct, Enum => current.Visit(key);


        internal static string GetViewKey(string key) => current.GetViewKey(key);
        internal static string GetViewKey<TEnum>(TEnum key) where TEnum : struct, Enum =>
            current.GetViewKey(key);

        public static bool TryGetDefinition(
            string key,
            out NotificationDotDefinition definition) =>
            current.TryGetDefinition(key, out definition);

        public static bool TryGetDefinition<TEnum>(
            TEnum key,
            out NotificationDotDefinition definition)
            where TEnum : struct, Enum =>
            current.TryGetDefinition(key, out definition);


        /// <summary>런타임 알림 정의를 등록합니다. 반환값을 Dispose하면 해당 등록만 해제됩니다.</summary>
        public static IDisposable Register(NotificationDotDefinition definition) =>
            current.Register(definition);


        /// <summary>문자열 키 하나의 변경을 구독합니다. 반환값을 Dispose하면 구독이 해제됩니다.</summary>
        public static IDisposable Subscribe(
            string key,
            Action<NotificationDotChange> callback,
            bool notifyImmediately = true) =>
            current.Subscribe(key, callback, notifyImmediately);

        /// <summary>Enum 값 하나의 변경을 구독합니다. 반환값을 Dispose하면 구독이 해제됩니다.</summary>
        public static IDisposable Subscribe<TEnum>(
            TEnum key,
            Action<NotificationDotChange> callback,
            bool notifyImmediately = true)
            where TEnum : struct, Enum =>
            current.Subscribe(key, callback, notifyImmediately);

        /// <summary>지정한 Enum 타입에 속한 모든 알림 변경을 구독합니다.</summary>
        public static IDisposable Subscribe<TEnum>(
            Action<NotificationDotChange> callback,
            bool notifyImmediately = true)
            where TEnum : struct, Enum =>
            current.Subscribe<TEnum>(callback, notifyImmediately);

        /// <summary>여러 변경 알림을 묶습니다. 반환값을 Dispose할 때 최종 변경 알림을 전달합니다.</summary>
        public static IDisposable BeginBatch() => current.BeginBatch();
        /// <summary>등록된 정의, 값과 구독을 포함한 런타임 상태를 초기화합니다.</summary>
        public static void Reset() => current.Reset();

        internal static void GetSnapshot(List<NotificationDotSnapshot> results, bool includeInactive = false) =>
            current.GetSnapshot(results, includeInactive);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime()
        {
            current = new NotificationDotSystem();
        }
    }

    /// <summary>Attribute의 대상이 종속 알림인지 부모 알림인지 지정합니다.</summary>
    public enum NotificationDotRelation
    {
        Dependency,
        Parent
    }
    /// <summary>Enum 알림의 경로, 동작, UI 표현과 종속성을 설정합니다.</summary>
    [AttributeUsage(AttributeTargets.Enum | AttributeTargets.Field, AllowMultiple = true, Inherited = false)]
    public sealed class NotificationDotAttribute : Attribute
    {
        public NotificationDotAttribute()
        {
        }

        public NotificationDotAttribute(
            object dependsOn,
            NotificationDotDependencyMode dependencyMode = NotificationDotDependencyMode.Active)
        {
            if (dependsOn == null)
                throw new ArgumentNullException(nameof(dependsOn));

            Type type = dependsOn.GetType();
            if (!type.IsEnum)
                throw new ArgumentException("Dependency must be an enum value.", nameof(dependsOn));

            DependencyEnumType = type;
            DependencyName = dependsOn.ToString();
            DependencyMode = dependencyMode;
        }

        public NotificationDotAttribute(
            Type dependencyEnumType,
            string dependencyName,
            NotificationDotDependencyMode dependencyMode = NotificationDotDependencyMode.Active)
        {
            if (dependencyEnumType == null)
                throw new ArgumentNullException(nameof(dependencyEnumType));
            if (!dependencyEnumType.IsEnum)
                throw new ArgumentException("Dependency type must be an enum.", nameof(dependencyEnumType));
            if (string.IsNullOrWhiteSpace(dependencyName))
                throw new ArgumentException("Dependency name cannot be empty.", nameof(dependencyName));

            DependencyEnumType = dependencyEnumType;
            DependencyName = dependencyName;
            DependencyMode = dependencyMode;
        }

        public NotificationDotAttribute(
            string dependencyKey,
            NotificationDotDependencyMode dependencyMode = NotificationDotDependencyMode.Active)
        {
            DependencyKey = NotificationDotSystem.NormalizeKey(dependencyKey);
            DependencyMode = dependencyMode;
        }


        /// <summary>현재 Enum 값을 포함할 부모 값의 이름입니다.</summary>
        public string Parent { get; set; }

        /// <summary>부모가 다른 Enum에 있을 때 타입을 명시합니다.</summary>
        public Type ParentType { get; set; }


        /// <summary>방문하거나 상호작용하면 현재 발생분을 숨깁니다.</summary>
        public bool ClearOnVisit { get; set; }

        /// <summary>UI 프리팹이나 Addressable을 찾을 표현 키입니다.</summary>
        public string ViewKey { get; set; }

        /// <summary>생성자로 전달한 enum 값의 관계를 지정합니다.</summary>
        public NotificationDotRelation Relation { get; set; }

        public NotificationDotDependencyMode DependencyMode { get; }

        internal Type DependencyEnumType { get; }
        internal string DependencyName { get; }
        internal string DependencyKey { get; }
        internal bool HasDependency => Relation == NotificationDotRelation.Dependency
            && (!string.IsNullOrWhiteSpace(DependencyKey) || DependencyEnumType != null);
        internal bool HasTypedParent => Relation == NotificationDotRelation.Parent
            && DependencyEnumType != null;
    }
}
