using System;
using System.Drawing;
using Dutchman.Export;
using Dutchman.Export.Inv;

namespace Dutchman.Export.Tests
{
    public static partial class Program
    {
        public sealed class ThemeApp { public ThemeManager ThemeManager { get; set; } }
        public sealed class ThemeManager { public object ActiveTheme { get; set; } }
        public sealed class NamedTheme { public string Name { get; set; } }
        public enum ThemeName { Light, Dark }

        private sealed class FakeTheme : IIconTheme
        {
            public string Name;
            public bool Unsupported;
            public string ActiveTheme { get { if (Unsupported) throw new NotSupportedException(); return Name; } }
        }
        private static void CommandIconTests()
        {
            foreach (int size in new[] { 16, 32 })
                foreach (bool about in new[] { false, true })
                    using (var light = (Bitmap)CommandIcon.Draw(size, about, false))
                    using (var dark = (Bitmap)CommandIcon.Draw(size, about, true))
                    {
                        Check(light.Width == size && light.Height == size && dark.Width == size && dark.Height == size, "Inventor icon dimensions");
                        Check(light.GetPixel(0,0).A == 0 && dark.GetPixel(0,0).A == 0, "rounded icon corners transparent");
                        int difference = 0, filled = 0;
                        for (int y = 0; y < size; y++)
                            for (int x = 0; x < size; x++)
                            {
                                if (light.GetPixel(x,y) != dark.GetPixel(x,y)) difference++;
                                if (light.GetPixel(x,y).A != 0) filled++;
                            }
                        Check(difference > size && filled > size*size/2, "both theme palettes contain the drawing");
                    }
            using (var export = (Bitmap)CommandIcon.Draw(32, false, false))
            using (var about = (Bitmap)CommandIcon.Draw(32, true, false))
            {
                int different = 0;
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                        if (export.GetPixel(x,y) != about.GetPixel(x,y)) different++;
                Check(different > 10, "export arrow and About badge differ");
            }
            var app = new ThemeApp { ThemeManager = new ThemeManager { ActiveTheme = "Dark" } };
            var adapter = new InventorTheme(app);
            Check(adapter.ActiveTheme == "Dark", "late-bound adapter reads string theme");
            app.ThemeManager.ActiveTheme = new NamedTheme { Name = "Light" };
            Check(adapter.ActiveTheme == "Light", "late-bound adapter reads named theme");
            app.ThemeManager.ActiveTheme = ThemeName.Dark;
            Check(adapter.ActiveTheme == "Dark", "late-bound adapter reads enum theme");
            var host = new FakeTheme { Unsupported = true };
            var theme = new IconTheme(host);
            Check(!theme.Refresh() && !theme.Dark, "older Inventor without theme API uses light icons");
            host.Unsupported = false; host.Name = "Dark";
            Check(theme.Refresh() && theme.Dark && !theme.Refresh(), "dark theme observed once");
            host.Name = "Light";
            Check(theme.Refresh() && !theme.Dark, "theme switch refreshes without restart");
            host.Name = "unknown";
            Check(!theme.Refresh() && !theme.Dark, "unknown theme leaves icons intact");
            host.Name = "Dark"; theme.Refresh(); host.Unsupported = true;
            Check(!theme.Refresh() && theme.Dark, "temporary API failure retains current theme");
        }
    }
}
