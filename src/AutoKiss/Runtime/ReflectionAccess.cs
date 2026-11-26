// AutoKiss source file: ReflectionAccess.cs
// Purpose: Centralizes tolerant reflection helpers used to bridge KK, KKS, and optional plugin API differences.
// Notes: Fail-soft helpers return null/defaults where possible because optional game/plugin members vary by version.

using System;
using System.Collections.Generic;
using System.Reflection;

namespace AutoKiss
{
    // Centralizes tolerant reflection used to support both KK and KKS without direct Assembly-CSharp references.
    internal static class ReflectionAccess
    {
        private const BindingFlags DeclaredInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private const BindingFlags DeclaredStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        // Optional-plugin type lookups used to walk every loaded assembly on each compatibility
        // poll. Cache both hits and misses; a later AssemblyLoad event invalidates only misses so
        // plugins loaded after AutoKiss can still be discovered without repeated assembly scans.
        private static readonly object LoadedTypeCacheSync = new object();
        private static readonly Dictionary<string, Type> LoadedTypeCache =
            new Dictionary<string, Type>(StringComparer.Ordinal);
        private static readonly HashSet<string> MissingLoadedTypes =
            new HashSet<string>(StringComparer.Ordinal);

        private static bool _assemblyLoadSubscribed;
        private static int _assemblyLoadGeneration;

        private static readonly object MemberCacheSync = new object();
        private static readonly Dictionary<MemberLookupKey, MemberInfo> MemberCache =
            new Dictionary<MemberLookupKey, MemberInfo>();

        private struct MemberLookupKey : IEquatable<MemberLookupKey>
        {
            private readonly Type _type;
            private readonly string _name;
            private readonly bool _isStatic;
            private readonly bool _isProperty;

            internal MemberLookupKey(Type type, string name, bool isStatic, bool isProperty)
            {
                _type = type;
                _name = name;
                _isStatic = isStatic;
                _isProperty = isProperty;
            }

            public bool Equals(MemberLookupKey other)
            {
                return _type == other._type && String.Equals(_name, other._name, StringComparison.Ordinal) &&
                    _isStatic == other._isStatic && _isProperty == other._isProperty;
            }

            public override bool Equals(object obj)
            {
                return obj is MemberLookupKey && Equals((MemberLookupKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = _type.GetHashCode();
                    hash = hash * 397 ^ StringComparer.Ordinal.GetHashCode(_name);
                    hash = hash * 397 ^ _isStatic.GetHashCode();
                    return hash * 397 ^ _isProperty.GetHashCode();
                }
            }
        }

        static ReflectionAccess()
        {
            try
            {
                AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoaded;
                _assemblyLoadSubscribed = true;
            }
            catch
            {
                // Cache invalidation is an optimization only. Lookup still works without the event.
            }
        }

        private static void OnAssemblyLoaded(object sender, AssemblyLoadEventArgs eventArgs)
        {
            lock (LoadedTypeCacheSync)
            {
                unchecked { _assemblyLoadGeneration++; }
                MissingLoadedTypes.Clear();
            }
        }

        // Hot-path overloads avoid the temporary string[] normally created by a params call. Most
        // runtime reads use one to three fallback names, so these overloads remove a steady source
        // of small per-frame managed allocations without changing call sites.
        internal static object GetMemberValue(object target, string name)
        {
            object value;
            return TryGetMemberValueByName(target, name, out value) ? value : null;
        }

        internal static object GetMemberValue(object target, string name1, string name2)
        {
            object value;
            if (TryGetMemberValueByName(target, name1, out value))
            {
                return value;
            }
            return TryGetMemberValueByName(target, name2, out value) ? value : null;
        }

        internal static object GetMemberValue(object target, string name1, string name2, string name3)
        {
            object value;
            if (TryGetMemberValueByName(target, name1, out value) ||
                TryGetMemberValueByName(target, name2, out value) ||
                TryGetMemberValueByName(target, name3, out value))
            {
                return value;
            }
            return null;
        }

        internal static object GetMemberValue(object target, params string[] names)
        {
            if (target == null || names == null)
            {
                return null;
            }

            object value;
            for (int i = 0; i < names.Length; i++)
            {
                if (TryGetMemberValueByName(target, names[i], out value))
                {
                    return value;
                }
            }
            return null;
        }

        internal static bool TryGetMemberValueByName(object target, string name, out object value)
        {
            value = null;
            if (target == null || String.IsNullOrEmpty(name))
            {
                return false;
            }

            Type type = target.GetType();
            FieldInfo field = FindField(type, name, false);
            if (field != null)
            {
                try
                {
                    value = field.GetValue(target);
                    return true;
                }
                catch { }
            }

            PropertyInfo property = FindProperty(type, name, false);
            if (property != null && property.GetIndexParameters().Length == 0)
            {
                try
                {
                    value = property.GetValue(target, null);
                    return true;
                }
                catch { }
            }
            return false;
        }

        internal static bool SetMemberValue(object target, object value, string name)
        {
            return SetMemberValueByName(target, value, name);
        }

        internal static bool SetMemberValue(object target, object value, string name1, string name2)
        {
            return SetMemberValueByName(target, value, name1) ||
                SetMemberValueByName(target, value, name2);
        }

        internal static bool SetMemberValue(object target, object value, params string[] names)
        {
            if (target == null || names == null)
            {
                return false;
            }

            for (int i = 0; i < names.Length; i++)
            {
                if (SetMemberValueByName(target, value, names[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool SetMemberValueByName(object target, object value, string name)
        {
            if (target == null || String.IsNullOrEmpty(name))
            {
                return false;
            }

            Type type = target.GetType();
            FieldInfo field = FindField(type, name, false);
            if (field != null)
            {
                try
                {
                    field.SetValue(target, value);
                    return true;
                }
                catch { }
            }

            PropertyInfo property = FindProperty(type, name, false);
            if (property != null && property.CanWrite && property.GetIndexParameters().Length == 0)
            {
                try
                {
                    property.SetValue(target, value, null);
                    return true;
                }
                catch { }
            }
            return false;
        }

        internal static Type GetMemberType(Type type, string name)
        {
            FieldInfo field = FindField(type, name, false);
            if (field != null)
            {
                return field.FieldType;
            }

            PropertyInfo property = FindProperty(type, name, false);
            return property == null ? null : property.PropertyType;
        }

        internal static MethodInfo FindMethod(Type type, string name, int parameterCount)
        {
            if (type == null || String.IsNullOrEmpty(name))
            {
                return null;
            }

            for (Type current = type; current != null; current = current.BaseType)
            {
                MethodInfo[] methods;
                try { methods = current.GetMethods(DeclaredInstance | DeclaredStatic); }
                catch { continue; }

                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (String.Equals(method.Name, name, StringComparison.Ordinal) &&
                        method.GetParameters().Length == parameterCount)
                    {
                        return method;
                    }
                }
            }

            return null;
        }

        internal static object FindEnumValue(Type enumType, params string[] names)
        {
            if (enumType == null || !enumType.IsEnum || names == null)
            {
                return null;
            }

            string[] enumNames;
            try { enumNames = Enum.GetNames(enumType); }
            catch { return null; }

            for (int requested = 0; requested < names.Length; requested++)
            {
                for (int i = 0; i < enumNames.Length; i++)
                {
                    if (String.Equals(enumNames[i], names[requested], StringComparison.OrdinalIgnoreCase))
                    {
                        try { return Enum.Parse(enumType, enumNames[i], true); }
                        catch { return null; }
                    }
                }
            }

            return null;
        }

        internal static Type FindLoadedType(string fullName)
        {
            if (String.IsNullOrEmpty(fullName))
            {
                return null;
            }

            int generation;
            lock (LoadedTypeCacheSync)
            {
                generation = _assemblyLoadGeneration;
                Type cached;
                if (LoadedTypeCache.TryGetValue(fullName, out cached))
                {
                    return cached;
                }
                if (MissingLoadedTypes.Contains(fullName))
                {
                    return null;
                }
            }

            Assembly[] assemblies;
            try { assemblies = AppDomain.CurrentDomain.GetAssemblies(); }
            catch { return null; }

            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type type = assemblies[i].GetType(fullName, false);
                    if (type != null)
                    {
                        lock (LoadedTypeCacheSync)
                        {
                            LoadedTypeCache[fullName] = type;
                            MissingLoadedTypes.Remove(fullName);
                        }
                        return type;
                    }
                }
                catch { }
            }

            lock (LoadedTypeCacheSync)
            {
                if (_assemblyLoadSubscribed && generation == _assemblyLoadGeneration)
                {
                    MissingLoadedTypes.Add(fullName);
                }
            }
            return null;
        }

        internal static object GetStaticMemberValue(Type type, params string[] names)
        {
            if (type == null || names == null)
            {
                return null;
            }

            for (int i = 0; i < names.Length; i++)
            {
                FieldInfo field = FindField(type, names[i], true);
                if (field != null)
                {
                    try { return field.GetValue(null); }
                    catch { }
                }

                PropertyInfo property = FindProperty(type, names[i], true);
                if (property != null && property.GetIndexParameters().Length == 0)
                {
                    try { return property.GetValue(null, null); }
                    catch { }
                }
            }

            return null;
        }

        internal static string NameOf(object value)
        {
            if (value == null)
            {
                return "-";
            }

            try { return value.ToString(); }
            catch { return "<unreadable>"; }
        }

        private static FieldInfo FindField(Type type, string name, bool isStatic)
        {
            return (FieldInfo)FindMember(type, name, isStatic, false);
        }

        private static PropertyInfo FindProperty(Type type, string name, bool isStatic)
        {
            return (PropertyInfo)FindMember(type, name, isStatic, true);
        }

        private static MemberInfo FindMember(Type type, string name, bool isStatic, bool isProperty)
        {
            if (type == null || String.IsNullOrEmpty(name))
            {
                return null;
            }

            MemberLookupKey key = new MemberLookupKey(type, name, isStatic, isProperty);
            MemberInfo member;
            lock (MemberCacheSync)
            {
                if (MemberCache.TryGetValue(key, out member))
                {
                    return member;
                }
            }

            BindingFlags flags = isStatic ? DeclaredStatic : DeclaredInstance;
            member = null;
            bool cacheable = true;
            for (Type current = type; current != null; current = current.BaseType)
            {
                try
                {
                    member = isProperty ? (MemberInfo)current.GetProperty(name, flags) : current.GetField(name, flags);
                    if (member != null)
                    {
                        break;
                    }
                }
                catch
                {
                    cacheable = false;
                }
            }

            if (cacheable)
            {
                lock (MemberCacheSync)
                {
                    MemberCache[key] = member;
                }
            }
            return member;
        }
    }
}
