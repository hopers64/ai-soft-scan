using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;

namespace AISoftScan
{
    public static class ThemeLoader
    {
        public static void Load()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream("AISoftScan.Theme.xaml"))
            {
                if (stream == null) throw new InvalidOperationException("Встроенный ресурс темы не найден.");
                using (StreamReader reader = new StreamReader(stream))
                {
                    string xaml = reader.ReadToEnd();
                    ResourceDictionary dict = (ResourceDictionary)XamlReader.Parse(xaml);
                    Application.Current.Resources.MergedDictionaries.Add(dict);
                }
            }
        }
    }
}
