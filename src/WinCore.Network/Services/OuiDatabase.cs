using System.Collections.Frozen;

namespace WinCore.Network.Services;

public static class OuiDatabase
{
    private static readonly FrozenDictionary<string, string> Prefixes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        // Apple
        ["00:03:93"] = "Apple", ["00:0A:95"] = "Apple", ["00:1B:63"] = "Apple", ["00:1E:C2"] = "Apple",
        ["00:25:00"] = "Apple", ["10:DD:B1"] = "Apple", ["14:10:9F"] = "Apple", ["28:CF:E9"] = "Apple",
        ["3C:15:C2"] = "Apple", ["40:A6:D9"] = "Apple", ["5C:F9:38"] = "Apple", ["60:F8:1D"] = "Apple",
        ["68:5B:35"] = "Apple", ["70:56:81"] = "Apple", ["7C:D1:C3"] = "Apple", ["84:38:35"] = "Apple",
        ["88:66:A5"] = "Apple", ["98:01:A7"] = "Apple", ["A4:5E:60"] = "Apple", ["AC:BC:32"] = "Apple",
        ["B8:E8:56"] = "Apple", ["BC:52:B7"] = "Apple", ["C8:2A:14"] = "Apple", ["D0:03:4B"] = "Apple",
        ["DC:2B:2A"] = "Apple", ["E0:AC:CB"] = "Apple", ["F0:18:98"] = "Apple", ["F4:5C:89"] = "Apple",
        // Samsung
        ["00:07:AB"] = "Samsung", ["00:12:FB"] = "Samsung", ["00:15:99"] = "Samsung", ["00:1D:25"] = "Samsung",
        ["08:D4:2B"] = "Samsung", ["10:1D:C0"] = "Samsung", ["18:3A:2D"] = "Samsung", ["20:64:32"] = "Samsung",
        ["24:4B:81"] = "Samsung", ["34:23:BA"] = "Samsung", ["40:0E:85"] = "Samsung", ["50:CC:F8"] = "Samsung",
        ["5C:3C:27"] = "Samsung", ["6C:2F:2C"] = "Samsung", ["78:47:1D"] = "Samsung", ["84:25:DB"] = "Samsung",
        ["90:18:7C"] = "Samsung", ["A0:82:1F"] = "Samsung", ["B4:EF:39"] = "Samsung", ["BC:14:85"] = "Samsung",
        ["C4:73:1E"] = "Samsung", ["CC:07:AB"] = "Samsung", ["D0:22:BE"] = "Samsung", ["E4:7C:F9"] = "Samsung",
        ["F0:25:B7"] = "Samsung", ["F4:7B:5E"] = "Samsung",
        // TP-Link
        ["00:27:19"] = "TP-Link", ["14:CC:20"] = "TP-Link", ["18:A6:F7"] = "TP-Link", ["30:B5:C2"] = "TP-Link",
        ["50:C7:BF"] = "TP-Link", ["54:AF:97"] = "TP-Link", ["60:E3:27"] = "TP-Link", ["64:70:02"] = "TP-Link",
        ["74:DA:88"] = "TP-Link", ["84:16:F9"] = "TP-Link", ["90:F6:52"] = "TP-Link", ["98:DA:C4"] = "TP-Link",
        ["A4:2B:B0"] = "TP-Link", ["AC:84:C6"] = "TP-Link", ["B0:4E:26"] = "TP-Link", ["B0:BE:76"] = "TP-Link",
        ["C0:25:E9"] = "TP-Link", ["C4:6E:1F"] = "TP-Link", ["D8:07:B6"] = "TP-Link", ["E8:DE:27"] = "TP-Link",
        ["EC:08:6B"] = "TP-Link", ["F4:F2:6D"] = "TP-Link", ["F8:1A:67"] = "TP-Link",
        // ASUS
        ["00:0C:6E"] = "ASUS", ["00:11:D8"] = "ASUS", ["00:15:F2"] = "ASUS", ["00:1E:8C"] = "ASUS",
        ["04:92:26"] = "ASUS", ["08:60:6E"] = "ASUS", ["10:BF:48"] = "ASUS", ["1C:87:2C"] = "ASUS",
        ["2C:56:DC"] = "ASUS", ["30:85:A9"] = "ASUS", ["38:D5:47"] = "ASUS", ["40:16:7E"] = "ASUS",
        ["50:46:5D"] = "ASUS", ["60:45:CB"] = "ASUS", ["70:8B:CD"] = "ASUS", ["74:D0:2B"] = "ASUS",
        ["AC:9E:17"] = "ASUS", ["B0:6E:BF"] = "ASUS", ["BC:EE:7B"] = "ASUS", ["D8:50:E6"] = "ASUS",
        ["F4:6D:04"] = "ASUS",
        // Intel
        ["00:02:B3"] = "Intel", ["00:13:02"] = "Intel", ["00:15:17"] = "Intel", ["00:1B:21"] = "Intel",
        ["00:1E:64"] = "Intel", ["00:21:6A"] = "Intel", ["00:24:D7"] = "Intel", ["18:5E:0F"] = "Intel",
        ["34:02:86"] = "Intel", ["3C:A9:F4"] = "Intel", ["48:51:B7"] = "Intel", ["5C:51:4F"] = "Intel",
        ["68:05:CA"] = "Intel", ["7C:7A:91"] = "Intel", ["80:86:F2"] = "Intel", ["8C:EC:4B"] = "Intel",
        ["A0:36:9F"] = "Intel", ["A4:C4:94"] = "Intel", ["B4:6B:FC"] = "Intel", ["C8:5B:76"] = "Intel",
        ["D4:3B:04"] = "Intel", ["E8:B1:FC"] = "Intel", ["F4:8C:50"] = "Intel", ["00:21:5C"] = "Intel",
        // Realtek & Virtualization
        ["00:E0:4C"] = "Realtek", ["52:54:00"] = "QEMU / KVM", ["00:1C:42"] = "Parallels",
        ["00:0C:29"] = "VMware", ["00:50:56"] = "VMware", ["08:00:27"] = "VirtualBox",
        ["00:15:5D"] = "Microsoft Hyper-V",
        // Huawei & ZTE
        ["00:18:82"] = "Huawei", ["00:25:9E"] = "Huawei", ["00:46:4B"] = "Huawei", ["04:C0:6F"] = "Huawei",
        ["10:47:80"] = "Huawei", ["20:F3:A3"] = "Huawei", ["28:6E:D4"] = "Huawei", ["34:CD:BE"] = "Huawei",
        ["48:46:FB"] = "Huawei", ["54:89:98"] = "Huawei", ["64:3E:8C"] = "Huawei", ["70:72:3C"] = "Huawei",
        ["80:B6:86"] = "Huawei", ["88:28:B3"] = "Huawei", ["9C:28:EF"] = "Huawei", ["AC:E2:15"] = "Huawei",
        ["C8:D1:5E"] = "Huawei", ["D4:6A:A8"] = "Huawei", ["E0:24:7F"] = "Huawei", ["F4:DC:F9"] = "Huawei",
        ["00:19:C6"] = "ZTE", ["00:22:93"] = "ZTE", ["34:E0:CF"] = "ZTE", ["4C:16:F1"] = "ZTE",
        ["68:1A:B2"] = "ZTE", ["78:31:2B"] = "ZTE", ["94:A7:B7"] = "ZTE", ["C8:64:C7"] = "ZTE",
        ["CC:7B:35"] = "ZTE", ["D0:71:C4"] = "ZTE", ["DC:02:8E"] = "ZTE", ["F4:B8:A7"] = "ZTE",
        // ZyXEL, AirTies, Keenetic, Tenda
        ["00:13:49"] = "ZyXEL", ["00:19:CB"] = "ZyXEL", ["00:23:F8"] = "ZyXEL", ["40:4A:03"] = "ZyXEL",
        ["50:67:F0"] = "ZyXEL", ["5C:F4:AB"] = "ZyXEL", ["B0:B2:DC"] = "ZyXEL", ["CC:5D:4E"] = "ZyXEL",
        ["00:1C:A8"] = "AirTies", ["18:28:61"] = "AirTies", ["88:41:FC"] = "AirTies", ["B8:26:6C"] = "AirTies",
        ["50:FF:20"] = "Keenetic", ["E8:28:C1"] = "Keenetic",
        ["C8:3A:35"] = "Tenda", ["CC:2D:21"] = "Tenda", ["D8:32:14"] = "Tenda",
        // Xiaomi
        ["0C:1D:AF"] = "Xiaomi", ["14:F6:5A"] = "Xiaomi", ["28:6C:07"] = "Xiaomi", ["34:CE:00"] = "Xiaomi",
        ["50:8F:4C"] = "Xiaomi", ["64:09:80"] = "Xiaomi", ["64:CC:2E"] = "Xiaomi", ["74:23:44"] = "Xiaomi",
        ["78:11:DC"] = "Xiaomi", ["8C:BE:BE"] = "Xiaomi", ["98:FA:E3"] = "Xiaomi", ["B0:E2:35"] = "Xiaomi",
        ["C4:0B:CB"] = "Xiaomi", ["D4:97:0B"] = "Xiaomi", ["F0:B4:29"] = "Xiaomi", ["F8:A4:5F"] = "Xiaomi",
        // Raspberry Pi & Espressif
        ["B8:27:EB"] = "Raspberry Pi", ["DC:A6:32"] = "Raspberry Pi", ["E4:5F:01"] = "Raspberry Pi",
        ["28:CD:C1"] = "Raspberry Pi", ["D8:3A:DD"] = "Raspberry Pi",
        ["24:0A:C4"] = "Espressif (ESP)", ["24:6F:28"] = "Espressif (ESP)", ["30:AE:A4"] = "Espressif (ESP)",
        ["3C:71:BF"] = "Espressif (ESP)", ["84:CC:A8"] = "Espressif (ESP)", ["A4:CF:12"] = "Espressif (ESP)",
        ["CC:50:E3"] = "Espressif (ESP)", ["EC:FA:BC"] = "Espressif (ESP)",
        // Networking & Enterprise
        ["00:0C:42"] = "MikroTik", ["4C:5E:0C"] = "MikroTik", ["6C:3B:6B"] = "MikroTik", ["D4:CA:6D"] = "MikroTik",
        ["00:27:22"] = "Ubiquiti", ["04:18:D6"] = "Ubiquiti", ["18:E8:29"] = "Ubiquiti", ["24:A4:3C"] = "Ubiquiti",
        ["44:D9:E7"] = "Ubiquiti", ["74:83:C2"] = "Ubiquiti", ["80:2A:A8"] = "Ubiquiti", ["F0:9F:C2"] = "Ubiquiti",
        ["00:11:32"] = "Synology", ["00:08:9B"] = "QNAP",
        ["00:1D:7E"] = "Cisco / Linksys", ["00:23:69"] = "Cisco / Linksys", ["C0:56:27"] = "Linksys",
        ["00:09:5B"] = "Netgear", ["20:4E:7F"] = "Netgear", ["A4:2B:8C"] = "Netgear", ["C4:04:15"] = "Netgear",
        ["00:05:5D"] = "D-Link", ["1C:7E:E5"] = "D-Link", ["B8:A3:86"] = "D-Link",
        // Printers, Cameras, PCs, Consoles, Smart Home
        ["00:17:A4"] = "HP", ["3C:D9:2B"] = "HP", ["6C:C2:17"] = "HP", ["9C:B6:54"] = "HP", ["D4:85:64"] = "HP",
        ["00:14:22"] = "Dell", ["18:03:73"] = "Dell", ["34:17:EB"] = "Dell", ["B8:AC:6F"] = "Dell",
        ["00:09:2D"] = "HTC", ["54:EE:75"] = "Lenovo", ["98:FA:9B"] = "Lenovo",
        ["00:1B:A9"] = "Brother", ["00:00:48"] = "Epson", ["00:1E:8F"] = "Canon",
        ["44:19:B6"] = "Hikvision", ["54:C4:15"] = "Hikvision", ["C0:56:E3"] = "Hikvision",
        ["3C:EF:8C"] = "Dahua", ["90:02:A9"] = "Dahua",
        ["00:E0:91"] = "LG Electronics", ["10:68:3F"] = "LG Electronics", ["A8:23:FE"] = "LG Electronics",
        ["00:04:1F"] = "Sony", ["00:1D:BA"] = "Sony", ["28:0D:FC"] = "Sony", ["70:9E:29"] = "Sony",
        ["00:50:F2"] = "Microsoft", ["7C:1E:52"] = "Microsoft", ["98:5F:D3"] = "Microsoft",
        ["00:17:88"] = "Philips Hue", ["18:B4:30"] = "Google Nest", ["54:60:09"] = "Google", ["F4:F5:D8"] = "Google",
        ["44:65:0D"] = "Amazon", ["74:C2:46"] = "Amazon", ["FC:65:DE"] = "Amazon"
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static int Count => Prefixes.Count;

    public static string LookupVendor(string? mac)
    {
        if (string.IsNullOrWhiteSpace(mac)) return string.Empty;
        var norm = mac.Trim().ToUpperInvariant().Replace('-', ':');
        var parts = norm.Split(':');
        if (parts.Length < 3) return string.Empty;

        var prefix = $"{parts[0]}:{parts[1]}:{parts[2]}";
        if (Prefixes.TryGetValue(prefix, out var vendor))
            return vendor;

        if (byte.TryParse(parts[0], System.Globalization.NumberStyles.HexNumber, null, out var firstByte) &&
            (firstByte & 0x02) != 0)
        {
            return "Private / Randomized MAC";
        }

        return string.Empty;
    }
}
