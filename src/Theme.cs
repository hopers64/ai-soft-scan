using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;

namespace AISoftScan
{
    public static class ThemeLoader
    {
        public static bool IsDarkActive { get; private set; }

        public static void Load() { Load("Light"); }

        public static void Load(string theme)
        {
            bool dark = ResolveDark(theme);
            IsDarkActive = dark;
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream("AISoftScan.Theme.xaml"))
            {
                if (stream == null) throw new InvalidOperationException("Встроенный ресурс темы не найден.");
                using (StreamReader reader = new StreamReader(stream))
                {
                    string xaml = reader.ReadToEnd();
                    if (dark) xaml = ApplyDark(xaml);
                    ResourceDictionary dict = (ResourceDictionary)XamlReader.Parse(xaml);
                    Application.Current.Resources.MergedDictionaries.Clear();
                    Application.Current.Resources.MergedDictionaries.Add(dict);
                }
            }
        }

        private static bool ResolveDark(string theme)
        {
            string mode = (theme ?? "Light").Trim();
            if (mode == "Dark") return true;
            if (mode == "System")
            {
                try
                {
                    object value = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                    return Convert.ToInt32(value) == 0;
                }
                catch { return false; }
            }
            return false;
        }

        private static string ApplyDark(string xaml)
        {
            string[,] map = new string[,]
            {
                {"#F3F4F6", "#12161C"}, {"#F8F9FB", "#171C24"}, {"#FFFFFF", "#1B222C"}, {"#F4F6F8", "#222B36"},
                {"#E9EDF2", "#2A3542"}, {"#EEF1F5", "#252F3B"}, {"#D3D9E1", "#3A4655"}, {"#E4E8ED", "#2C3643"},
                {"#B4BFCC", "#4A596B"}, {"#18212C", "#E8EDF3"}, {"#465466", "#B8C3D0"}, {"#5F6C7D", "#8D9BAC"},
                {"#1C5AA6", "#4F8FE0"}, {"#174B8D", "#3A7FD3"}, {"#123C73", "#275FA8"}, {"#E7F0FA", "#20364F"},
                {"#176B47", "#4CC38A"}, {"#E8F4EE", "#173327"}, {"#B42318", "#F07C72"}, {"#FCEDEC", "#3A2020"},
                {"#8A5A00", "#E5B454"}, {"#FFF5DF", "#392F1D"}, {"#1C5D99", "#5BA8E6"}, {"#E8F1FA", "#1B3147"},
                {"#E8EBEF", "#0E1218"}, {"#D4D9E1", "#293340"}, {"#FFF7F9FB", "#FF1B222C"}, {"#FF1B222C", "#FF1B222C"},
                {"#2467B8", "#2F6FC0"}, {"#17457F", "#22508F"}, {"#C3CBD6", "#425064"}, {"#9EA9B8", "#6B7B91"}, {"#7F8EA3", "#56667C"}
            };
            // The replacement order matters for #1C5AA6 (Accent) and its soft background; apply the map once per token.
            string result = xaml;
            for (int i = 0; i < map.GetLength(0); i++)
            {
                if (map[i, 0] == "#FF1B222C") continue;
                result = result.Replace(map[i, 0], map[i, 1]);
            }
            return result;
        }
    }
}
