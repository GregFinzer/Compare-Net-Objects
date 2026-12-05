using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace KellermanSoftware.CompareNetObjects
{
    /// <summary>
    /// Cache for properties, fields, and methods to speed up reflection.
    /// Uses ConcurrentDictionary for lock-free reads in concurrent scenarios.
    /// </summary>
    internal static class Cache
    {
        /// <summary>
        /// Reflection Cache for property info
        /// </summary>
        private static ConcurrentDictionary<Type, PropertyInfo[]> _propertyCache = new ConcurrentDictionary<Type, PropertyInfo[]>();

        /// <summary>
        /// Reflection Cache for field info
        /// </summary>
        private static ConcurrentDictionary<Type, FieldInfo[]> _fieldCache = new ConcurrentDictionary<Type, FieldInfo[]>();

        /// <summary>
        /// Reflection Cache for methods
        /// </summary>
        private static ConcurrentDictionary<Type, MethodInfo[]> _methodList = new ConcurrentDictionary<Type, MethodInfo[]>();

        /// <summary>
        /// Clear the cache
        /// </summary>
        public static void ClearCache()
        {
            _propertyCache.Clear();
            _fieldCache.Clear();
            _methodList.Clear();
        }

        /// <summary>
        /// Get a list of the fields within a type
        /// </summary>
        /// <param name="config"> </param>
        /// <param name="type"></param>
        /// <returns></returns>
        public static IEnumerable<FieldInfo> GetFieldInfo(ComparisonConfig config, Type type)
        {
            if (config.Caching && _fieldCache.TryGetValue(type, out var cached))
                return cached;

            bool isDynamicType = TypeHelper.IsDynamicObject(type);
            FieldInfo[] currentFields;

#if !NETSTANDARD1_3
            BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            if (config.ComparePrivateFields || isDynamicType)
            {
                flags |= BindingFlags.NonPublic;
            }
            if (config.CompareStaticFields)
            {
                flags |= BindingFlags.Static;
            }

            Func<FieldInfo, bool> fieldIsBacking = field => field.Name.Contains("k__BackingField");
            List<FieldInfo> list = new List<FieldInfo>();
            Type t = type;
            do
            {
                foreach (var field in t.GetFields(flags))
                {
                    if (!config.ComparePrivateFields)
                    {
                        list.Add(field);
                    }
                    else if (config.ComparePrivateFields && !config.CompareBackingFields && !fieldIsBacking(field))
                    {
                        list.Add(field);
                    }
                    else if (config.ComparePrivateFields && config.CompareBackingFields)
                    {
                        list.Add(field);
                    }
                    else if (isDynamicType)
                    {
                        list.Add(field);
                    }
                }
                t = t.BaseType;
            } while (t != null);
            currentFields = list.ToArray();
#else
            currentFields = type.GetFields(); //Default is public instance and static
#endif
            if (config.Caching)
                _fieldCache.TryAdd(type, currentFields);

            return currentFields;
        }



        /// <summary>
        /// Get the value of a property
        /// </summary>
        /// <param name="config"> </param>
        /// <param name="type"></param>
        /// <param name="objectValue"></param>
        /// <param name="propertyName"></param>
        /// <returns></returns>
        public static object GetPropertyValue(ComparisonConfig config, Type type, object objectValue, string propertyName)
        {
            return GetPropertyInfo(config, type).First(o => o.Name == propertyName).GetValue(objectValue, null);
        }

        /// <summary>
        /// Get a list of the properties in a type
        /// </summary>
        /// <param name="config"> </param>
        /// <param name="type"></param>
        /// <returns></returns>
        public static IEnumerable<PropertyInfo> GetPropertyInfo(ComparisonConfig config, Type type)
        {
            if (config.Caching && _propertyCache.TryGetValue(type, out var cached))
                return cached;

            bool isDynamicType = TypeHelper.IsDynamicObject(type);
            PropertyInfo[] currentProperties;

#if NETSTANDARD1_3
            if (!config.CompareStaticProperties)
                currentProperties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            else
                currentProperties = type.GetProperties(); //Default is public instance and static
#else
            //All the implementation examples that I have seen for dynamic objects use private fields or properties
            if ((config.ComparePrivateProperties || isDynamicType) && !config.CompareStaticProperties)
            {
                currentProperties =
                    type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            }
            else if ((config.ComparePrivateProperties || isDynamicType) && config.CompareStaticProperties)
            {
                currentProperties =
                    type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic |
                                       BindingFlags.Static);
            }
            else if (!config.CompareStaticProperties)
            {
                currentProperties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            }
            else
            {
                currentProperties = type.GetProperties(); //Default is public instance and static
            }
#endif

            if (config.Caching)
            {
                _propertyCache.TryAdd(type, currentProperties);
            }

            return currentProperties;
        }

        /// <summary>
        /// Get a method by name
        /// </summary>
        /// <param name="type"></param>
        /// <param name="methodName"></param>
        /// <returns></returns>
        public static MethodInfo GetMethod(Type type, string methodName)
        {
            return GetMethods(type).FirstOrDefault(m => m.Name == methodName);
        }

        /// <summary>
        /// Get the cached methods for a type
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        public static IEnumerable<MethodInfo> GetMethods(Type type)
        {
            return _methodList.GetOrAdd(type, t => t.GetMethods());
        }

    }
}
