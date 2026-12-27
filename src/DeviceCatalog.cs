using System;
using System.Collections.Generic;
using System.Text;

namespace AISoftScan
{
    public sealed class DeviceFamily
    {
        public string Brand;
        public string Models;
        public string Note;
    }

    /// <summary>
    /// Каталог семейств МФУ/сканеров, для которых приложение умеет работать через системный WIA-драйвер.
    /// Список не является гарантией: физическая совместимость зависит от модели, драйвера и версии Windows.
    /// </summary>
    public static class DeviceCatalog
    {
        public static readonly DeviceFamily[] Families = new DeviceFamily[]
        {
            new DeviceFamily { Brand = "HP", Models = "LaserJet MFP M28–M31, M227–M234, M428–M431, M479–M480; OfficeJet Pro 8020/8030/9010/9020; Smart Tank 510/515/580/615/700; DeskJet 2700/4100/4200/4900; ENVY 6000/6400/7800", Note = "нужен полноценный HP WIA-сканер драйвер; модели без сканера не подходят" },
            new DeviceFamily { Brand = "Canon", Models = "PIXMA MG2500/3600/5700/6800/7700, TS3100/3300/5100/6300/8300, G3411/G3420/G4410; MAXIFY GX6040/GX7040/MB5400; i-SENSYS MF210/MF230/MF440/MF640; imageCLASS MF240/MF260/MF440", Note = "для серий i-SENSYS/imageCLASS обычно требуется полный пакет Canon с WIA-драйвером" },
            new DeviceFamily { Brand = "Pantum", Models = "M6500/M6500NW/M6500W/M6509NW, M6600/M6600NW/M6609NW/M6609FDN, M7100DW/M7100FDW, M7300FDW, BM5100ADW/BM5100FDW, CM2100ADW/CM2200FDW", Note = "поддерживаются только MFP-модели Pantum со сканером и установленным WIA-драйвером; принтеры без сканера не подходят" },
            new DeviceFamily { Brand = "Kayocera / Kyocera", Models = "Kayocera MA2001w (целевая модель), PA2001w; Kyocera ECOSYS M2040dn/M2540dn/M2635dn/M2640idw/M3145idn/M3655idn/M5526cdn; TASKalfa 2020/2021/2554ci", Note = "MA2001w проверена как целевое устройство; остальные — WIA-совместимые МФУ Kyocera" },
            new DeviceFamily { Brand = "Xerox", Models = "WorkCentre 3025/3215/3225/3325/3335/3345; VersaLink B405/B415/C405/C415; AltaLink B8045/C8145; Phaser 3020/3260 только для печати — без сканера", Note = "для AltaLink/VersaLink нужен сетевой или USB WIA-драйвер Xerox; список уточняется по драйверу" }
        };

        public static string DetectBrand(string text)
        {
            string s = (text ?? string.Empty).ToLowerInvariant();
            if (s.Contains("kayocera") || s.Contains("kyocera") || s.Contains("ma2001") || s.Contains("pa2001")) return "Kayocera / Kyocera";
            if (s.Contains("hewlett") || s.Contains("hp ") || s.StartsWith("hp") || s.Contains(" hp") || s.Contains("laserjet") || s.Contains("officejet") || s.Contains("deskjet") || s.Contains("smart tank")) return "HP";
            if (s.Contains("canon") || s.Contains("pixma") || s.Contains("maxify") || s.Contains("i-sensys") || s.Contains("imageclass")) return "Canon";
            if (s.Contains("pantum") || s.Contains("bm5100") || s.Contains("m6500") || s.Contains("m6600") || s.Contains("m7100") || s.Contains("m7300")) return "Pantum";
            if (s.Contains("xerox") || s.Contains("workcentre") || s.Contains("versalink") || s.Contains("altalink")) return "Xerox";
            return null;
        }

        public static bool IsKnownBrand(string text) { return DetectBrand(text) != null; }

        public static string BadgeFor(string deviceText)
        {
            string brand = DetectBrand(deviceText);
            return brand == null ? "WIA" : brand + " · WIA";
        }

        public static string DescribeAll()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("AI Soft Scan работает со сканерами и МФУ через системный драйвер Windows WIA 2.0.");
            sb.AppendLine("Перед использованием установите полный драйвер/пакет производителя (WIA). Печать документов в этой версии не является функцией программы.");
            sb.AppendLine();
            foreach (DeviceFamily f in Families)
            {
                sb.AppendLine(f.Brand + ":");
                sb.AppendLine("  " + f.Models);
                sb.AppendLine("  " + f.Note);
                sb.AppendLine();
            }
            sb.AppendLine("Проверено на реальном оборудовании: Kayocera MA2001w. Остальные семейства — заявленная WIA-совместимость; конкретная модель и драйвер требуют проверки.");
            return sb.ToString();
        }
    }
}
