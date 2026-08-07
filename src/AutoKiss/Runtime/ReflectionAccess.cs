// AutoKiss source file: ReflectionAccess.cs
// Purpose: Centralizes tolerant reflection helpers used to bridge KK, KKS, and optional plugin API differences.
// Notes: Fail-soft helpers return null/defaults where possible because optional game/plugin members vary by version.

using System;
using System.Reflection;

namespace AutoKiss
{
    // Centralizes tolerant reflection used to support both KK and KKS without direct Assembly-CSharp references.
    internal static class ReflectionAccess
    {
        private const BindingFlags DeclaredInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private const BindingFlags DeclaredStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        internal static object GetMemberValue(object target, params string[] names)
        {
            if (target == null || names == null)
            {
                return null;
            }

            Type type = target.GetType();
            for (int i = 0; i < names.Length; i++)
            {
                FieldInfo field = FindField(type, names[i], false);
                if (field != null)
                {
                    try { return field.GetValue(target); }
                    catch { }
                }

                PropertyInfo property = FindProperty(type, names[i], false);
                if (property != null && property.GetIndexParameters().Length == 0)
                {
                    try { return property.GetValue(target, null); }
                    catch { }
                }
            }

            return null;
        }

        internal static bool SetMemberValue(object target, object value, params string[] names)
        {
            if (target == null || names == null)
            {
                return false;
            }

            Type type = target.GetType();
            for (int i = 0; i < names.Length; i++)
            {
                FieldInfo field = FindField(type, names[i], false);
                if (field != null)
                {
                    try
                    {
                        field.SetValue(target, value);
                        return true;
                    }
                    catch { }
                }

                PropertyInfo property = FindProperty(type, names[i], false);
                if (property != null && property.CanWrite && property.GetIndexParameters().Length == 0)
                {
                    try
                    {
                        property.SetValue(target, value, null);
                        return true;
                    }
                    catch { }
                }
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

        internal static bool HasMember(Type type, params string[] names)
        {
            if (type == null || names == null)
            {
                return false;
            }

            for (int i = 0; i < names.Length; i++)
            {
                if (FindField(type, names[i], false) != null || FindProperty(type, names[i], false) != null)
                {
                    return true;
                }
            }

            return false;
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
                        return type;
                    }
                }
                catch { }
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
            BindingFlags flags = isStatic ? DeclaredStatic : DeclaredInstance;
            for (Type current = type; current != null; current = current.BaseType)
            {
                try
                {
                    FieldInfo field = current.GetField(name, flags);
                    if (field != null)
                    {
                        return field;
                    }
                }
                catch { }
            }

            return null;
        }

        private static PropertyInfo FindProperty(Type type, string name, bool isStatic)
        {
            BindingFlags flags = isStatic ? DeclaredStatic : DeclaredInstance;
            for (Type current = type; current != null; current = current.BaseType)
            {
                try
                {
                    PropertyInfo property = current.GetProperty(name, flags);
                    if (property != null)
                    {
                        return property;
                    }
                }
                catch { }
            }

            return null;
        }
    }
}
