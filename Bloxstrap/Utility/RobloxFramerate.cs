using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Linq;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// Sets Roblox's own "Maximum Frame Rate" option. The old FPS unlocker Fast Flag isn't on Roblox's allowlist any more,
    /// so this writes FramerateCap in GlobalBasicSettings_13.xml, the same value the in-game setting saves.
    /// </summary>
    public static class RobloxFramerate
    {
        /// <summary>Roblox never runs faster than the monitor, so "no limit" means the fastest monitor's refresh rate</summary>
        public const int NoLimit = int.MaxValue;

        /// <summary>0 means leave Roblox's setting alone</summary>
        public static readonly int[] Steps = { 0, 30, 60, 120, 144, 165, 240, 360, NoLimit };

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        /// <summary>Highest current refresh rate across all monitors, or 240 if Windows won't say</summary>
        public static int GetMaxRefreshRate()
        {
            int max = 0;

            foreach (var screen in Screen.AllScreens)
            {
                var mode = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };

                // -1 is ENUM_CURRENT_SETTINGS
                if (EnumDisplaySettings(screen.DeviceName, -1, ref mode))
                    max = Math.Max(max, mode.dmDisplayFrequency);
            }

            // 0 and 1 mean "hardware default"
            return max > 1 ? max : 240;
        }

        private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "GlobalBasicSettings_13.xml");

        public static void Apply()
        {
            const string LOG_IDENT = "RobloxFramerate::Apply";

            int cap = App.Settings.Prop.FramerateCap;

            if (cap <= 0)
                return;

            if (cap == NoLimit)
                cap = GetMaxRefreshRate();

            // Roblox writes this file on its first run; with no file there's nothing to change yet
            if (!File.Exists(SettingsPath))
            {
                App.Logger.WriteLine(LOG_IDENT, "Roblox settings file doesn't exist yet, skipping");
                return;
            }

            try
            {
                var doc = XDocument.Load(SettingsPath, LoadOptions.PreserveWhitespace);

                var properties = doc.Root?
                    .Elements("Item").FirstOrDefault(x => (string?)x.Attribute("class") == "UserGameSettings")?
                    .Element("Properties");

                if (properties is null)
                {
                    App.Logger.WriteLine(LOG_IDENT, "UserGameSettings not found, skipping");
                    return;
                }

                var element = properties.Elements("int").FirstOrDefault(x => (string?)x.Attribute("name") == "FramerateCap");

                if (element is null)
                    properties.Add(new XElement("int", new XAttribute("name", "FramerateCap"), cap));
                else
                    element.Value = cap.ToString();

                // some FPS guides tell people to make this file read-only, which would block the write
                var attributes = File.GetAttributes(SettingsPath);

                if (attributes.HasFlag(FileAttributes.ReadOnly))
                    File.SetAttributes(SettingsPath, attributes & ~FileAttributes.ReadOnly);

                // Roblox's file has no XML declaration, so write the root element as-is
                File.WriteAllText(SettingsPath, doc.Root!.ToString(SaveOptions.DisableFormatting));

                File.SetAttributes(SettingsPath, attributes);

                App.Logger.WriteLine(LOG_IDENT, $"Set FramerateCap to {cap}");
            }
            catch (Exception ex)
            {
                // never block a launch over this
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }
    }
}
