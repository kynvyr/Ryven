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

        public static void Apply(int? gameCap = null)
        {
            try
            {
                ApplyTo(SettingsPath, Path.Combine(Paths.Base, "Backups", "PreviousFPS.txt"),
                    App.Settings.Prop.FramerateCap, gameCap);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("RobloxFramerate::Apply", ex);
            }
        }

        internal static void ApplyTo(string path, string previous, int globalCap, int? gameCap)
        {
            int cap = gameCap ?? globalCap;
            bool pending = File.Exists(previous);
            if ((cap <= 0 && !pending) || !File.Exists(path))
                return;

            if (cap == NoLimit)
                cap = GetMaxRefreshRate();

            var doc = XDocument.Load(path, LoadOptions.PreserveWhitespace);
            var properties = doc.Root?.Elements("Item")
                .FirstOrDefault(x => (string?)x.Attribute("class") == "UserGameSettings")?.Element("Properties");
            if (properties == null)
                return;

            var element = properties.Elements("int").FirstOrDefault(x => (string?)x.Attribute("name") == "FramerateCap");
            bool temporary = gameCap > 0 && globalCap == 0;
            if (temporary && !pending)
                AtomicJson.Write(previous, element?.Value ?? "absent", null);

            string value = cap > 0 ? cap.ToString() : File.ReadAllText(previous);
            if (value == "absent")
                element?.Remove();
            else if (!int.TryParse(value, out _))
                return;
            else if (element == null)
                properties.Add(new XElement("int", new XAttribute("name", "FramerateCap"), value));
            else
                element.Value = value;

            var attributes = File.GetAttributes(path);
            try
            {
                if (attributes.HasFlag(FileAttributes.ReadOnly))
                    File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                AtomicJson.Write(path, doc.Root!.ToString(SaveOptions.DisableFormatting), null);
            }
            finally
            {
                File.SetAttributes(path, attributes);
            }

            if (!temporary && pending)
                File.Delete(previous);
        }
    }
}
