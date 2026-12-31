namespace Dutchman.Export.Inv
{
    internal sealed class InventorTheme : IIconTheme
    {
        private readonly object _app;
        public InventorTheme(object app) { _app = app; }
        public string ActiveTheme
        {
            get
            {
                // Late binding keeps the Inventor 2016 interop usable on newer releases.
                // No theme manager on older releases: IconTheme retains its light default.
                dynamic app = _app;
                object theme = app.ThemeManager.ActiveTheme;
                string name = theme as string;
                if (name != null) return name;
                if (theme == null) return null;
                if (theme.GetType().IsEnum) return theme.ToString();
                return (string)((dynamic)theme).Name;
            }
        }
    }
}
