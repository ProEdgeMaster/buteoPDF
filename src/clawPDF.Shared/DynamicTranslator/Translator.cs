using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Media;
using ButeoPDF.Utilities.DataStorage;
using ButeoPDF.Utilities.DataStorage.Storage;

namespace ButeoPDF.Shared.DynamicTranslator
{
    public abstract class Translator
    {
        protected Data DataStorage;

        protected Translator(Data data)
        {
            DataStorage = data ?? Data.CreateDataStorage();
        }

        public Translator FallbackTranslator { get; set; }

        public static IList<Language> FindTranslations(string folder)
        {
            var list = new List<Language>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return list;

            foreach (var file in Directory.GetFiles(folder, "*.ini"))
            {
                try
                {
                    var data = Data.CreateDataStorage();
                    var ini = new IniStorage(Encoding.UTF8);
                    ini.SetData(data);
                    ini.ReadData(file);

                    var fileName = Path.GetFileName(file);
                    var baseName = Path.GetFileNameWithoutExtension(file);
                    var commonName = data.GetValue(@"General\CommonName");
                    var iso2 = data.GetValue(@"General\ISO2");
                    var nativeName = data.GetValue(@"General\NativeName");

                    list.Add(new Language
                    {
                        FileName = fileName,
                        CommonName = string.IsNullOrEmpty(commonName) ? baseName : commonName,
                        Iso2 = iso2 ?? "",
                        NativeName = string.IsNullOrEmpty(nativeName) ? baseName : nativeName
                    });
                }
                catch
                {
                }
            }

            list.Sort((a, b) => string.Compare(a.CommonName, b.CommonName, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public virtual string GetTranslation(string section, string key, string defaultText = "")
        {
            if (string.IsNullOrEmpty(section) || string.IsNullOrEmpty(key))
                return defaultText ?? "";

            var raw = DataStorage?.GetValue(section + "\\" + key);
            if (!string.IsNullOrEmpty(raw))
                return Data.UnescapeString(raw);

            if (FallbackTranslator != null)
            {
                var fallback = FallbackTranslator.GetTranslation(section, key, "");
                if (!string.IsNullOrEmpty(fallback))
                    return fallback;
            }

            return defaultText ?? "";
        }

        public virtual string GetFormattedTranslation(string section, string key, string defaultText, params object[] parameters)
        {
            var template = GetTranslation(section, key, defaultText);
            if (parameters == null || parameters.Length == 0)
                return template;

            try
            {
                return string.Format(template, parameters);
            }
            catch (FormatException)
            {
                try
                {
                    return !string.IsNullOrEmpty(defaultText)
                        ? string.Format(defaultText, parameters)
                        : template;
                }
                catch
                {
                    return template;
                }
            }
        }

        public virtual IEnumerable<EnumValue<T>> GetEnumTranslation<T>()
        {
            var enumType = typeof(T);
            var list = new List<EnumValue<T>>();

            foreach (T item in Enum.GetValues(enumType))
            {
                var memberName = item.ToString();
                var defaultLabel = GetEnumDescription(enumType, memberName);
                var translated = GetTranslation("Enums", enumType.Name + "." + memberName, defaultLabel);
                list.Add(new EnumValue<T>(translated, item));
            }

            return list;
        }

        public virtual void Translate(object target)
        {
            if (target == null)
                return;

            var visited = new HashSet<object>();
            TranslateRecursive(target, visited);
        }

        private void TranslateRecursive(object target, HashSet<object> visited)
        {
            if (target == null || !visited.Add(target))
                return;

            TranslateSingleObject(target);

            if (target is DependencyObject depObj)
            {
                foreach (var child in LogicalTreeHelper.GetChildren(depObj))
                {
                    if (child is DependencyObject childDep)
                        TranslateRecursive(childDep, visited);
                }

                if (depObj is Visual || depObj is System.Windows.Media.Media3D.Visual3D)
                {
                    var count = VisualTreeHelper.GetChildrenCount(depObj);
                    for (var i = 0; i < count; i++)
                    {
                        var vChild = VisualTreeHelper.GetChild(depObj, i);
                        if (vChild != null)
                            TranslateRecursive(vChild, visited);
                    }
                }
            }
        }

        private void TranslateSingleObject(object target)
        {
            var typeName = target.GetType().FullName;
            if (string.IsNullOrEmpty(typeName))
                return;

            var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (FallbackTranslator?.DataStorage != null)
            {
                foreach (var kvp in FallbackTranslator.DataStorage.GetValues(typeName))
                    keys[kvp.Key] = Data.UnescapeString(kvp.Value);
            }

            if (DataStorage != null)
            {
                foreach (var kvp in DataStorage.GetValues(typeName))
                {
                    if (!string.IsNullOrEmpty(kvp.Value))
                        keys[kvp.Key] = Data.UnescapeString(kvp.Value);
                }
            }

            if (keys.Count == 0)
                return;

            foreach (var kvp in keys)
            {
                ApplyTranslationEntry(target, kvp.Key, kvp.Value);
            }
        }

        private static void ApplyTranslationEntry(object root, string key, string text)
        {
            var dotIdx = key.IndexOf('.');
            if (dotIdx < 0)
            {
                SetPropertyValue(root, key, text);
                if (string.Equals(key, "Title", StringComparison.OrdinalIgnoreCase))
                {
                    var titleBar = FindNamedMember(root, "WindowTitleBar");
                    if (titleBar != null)
                        SetPropertyValue(titleBar, "Title", text);
                }
                return;
            }

            var memberName = key.Substring(0, dotIdx);
            var propertyName = key.Substring(dotIdx + 1);
            var element = FindNamedMember(root, memberName);
            if (element != null)
                SetPropertyValue(element, propertyName, text);
        }

        private static object FindNamedMember(object root, string name)
        {
            if (string.IsNullOrEmpty(name) || root == null)
                return null;

            var type = root.GetType();
            while (type != null && type != typeof(object))
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                {
                    var val = field.GetValue(root);
                    if (val != null)
                        return val;
                }
                type = type.BaseType;
            }

            if (root is FrameworkElement fe)
            {
                var found = fe.FindName(name);
                if (found != null)
                    return found;
            }

            if (root is DependencyObject depObj)
            {
                var logical = LogicalTreeHelper.FindLogicalNode(depObj, name);
                if (logical != null)
                    return logical;
            }

            return null;
        }

        private static void SetPropertyValue(object target, string propertyName, string text)
        {
            if (target == null || string.IsNullOrEmpty(propertyName))
                return;

            var prop = target.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
            if (prop == null || !prop.CanWrite)
                return;

            if (prop.PropertyType == typeof(string) || prop.PropertyType == typeof(object))
            {
                prop.SetValue(target, text, null);
            }
        }

        private static string GetEnumDescription(Type enumType, string memberName)
        {
            var field = enumType.GetField(memberName);
            if (field != null)
            {
                var attrs = (DescriptionAttribute[])field.GetCustomAttributes(typeof(DescriptionAttribute), false);
                if (attrs != null && attrs.Length > 0 && !string.IsNullOrEmpty(attrs[0].Description))
                    return attrs[0].Description;
            }
            return memberName;
        }
    }
}
