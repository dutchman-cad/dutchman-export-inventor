using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Inventor;
using Path = System.IO.Path;
using File = System.IO.File;
using Environment = System.Environment;

namespace Dutchman.Export.Inv
{
    /// <summary>
    /// The Inventor add-in. Inventor finds this class by its GUID, which the .addin manifest names as ClassId, so
    /// nothing is registered in the registry.
    /// </summary>
    [ComVisible(true)]
    [Guid("0668f17c-c1b6-43a8-b6d3-57515f86b50c")]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class StandardAddInServer : ApplicationAddInServer
    {
        public const string ClientId = "{0668f17c-c1b6-43a8-b6d3-57515f86b50c}";
        private const string ButtonName = "Dutchman:ExportToSolidCraft";

        private Inventor.Application _app;
        private ButtonDefinition _button, _about;
        private ButtonDefinitionSink_OnExecuteEventHandler _onAbout;
        private NewVersionCheck _updates;
        private IconTheme _theme;
        private Timer _themeRefresh;
        private readonly List<RibbonPanel> _panels = new List<RibbonPanel>();
        private ButtonDefinitionSink_OnExecuteEventHandler _onExecute;

        public void Activate(ApplicationAddInSite addInSiteObject, bool firstTime)
        {
            try
            {
                _app = addInSiteObject.Application;
                _updates = new NewVersionCheck(AddinInfo.Version, new NewVersionFile(NewVersionFile.UserPath), new GitHubReleaseSource());
                _theme = new IconTheme(new InventorTheme(_app));
                _theme.Refresh();
                AddButton();
                // Read only Inventor's UI theme on its UI thread; never a network request at startup.
                _themeRefresh = new Timer { Interval = 2000 };
                _themeRefresh.Tick += delegate { if (_theme.Refresh()) RefreshIcons(); };
                _themeRefresh.Start();
            }
            catch (Exception ex)
            {
                Log("Activate failed: " + ex);
            }
        }

        public void Deactivate()
        {
            try
            {
                if (_themeRefresh != null) { _themeRefresh.Dispose(); _themeRefresh = null; }
                if (_button != null && _onExecute != null) _button.OnExecute -= _onExecute;
                if (_about != null && _onAbout != null) _about.OnExecute -= _onAbout;
            }
            catch (Exception) { }
            foreach (RibbonPanel panel in _panels)
            {
                try { panel.Delete(); } catch (Exception) { }
            }
            _panels.Clear();
            try { if (_button != null) _button.Delete(); } catch (Exception) { }
            try { if (_about != null) _about.Delete(); } catch (Exception) { }
            _onAbout = null;
            _about = null;
            _theme = null;
            _updates = null;
            _onExecute = null;
            _button = null;
            _app = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        public void ExecuteCommand(int commandId) { }

        public object Automation
        {
            get { return new Automation(this); }
        }

        internal Inventor.Application App { get { return _app; } }

        private void AddButton()
        {
            ControlDefinitions defs = _app.CommandManager.ControlDefinitions;

            try { _button = (ButtonDefinition)defs[ButtonName]; }
            catch (Exception) { _button = null; }
            if (_button == null)
            {
                _button = defs.AddButtonDefinition("Export to SolidCraft", ButtonName, CommandTypesEnum.kNonShapeEditCmdType, ClientId,
                    "Export this part or assembly as a SolidCraft design.",
                    "Writes the sketches, features, and placed parts as a command script, and saves them as a design when SolidCraft is installed.",
                    Type.Missing, Type.Missing, ButtonDisplayEnum.kAlwaysDisplayText);
            }
            _onExecute = new ButtonDefinitionSink_OnExecuteEventHandler(OnButton);
            _button.OnExecute += _onExecute;
            try { _about = (ButtonDefinition)defs["Dutchman:AboutExport"]; }
            catch (Exception) { _about = null; }
            if (_about == null)
                _about = defs.AddButtonDefinition("About Dutchman Export...", "Dutchman:AboutExport", CommandTypesEnum.kNonShapeEditCmdType, ClientId,
                    "Version, license, credits, privacy, and new releases.", "About Dutchman Export and the optional daily new-version check.",
                    Type.Missing, Type.Missing, ButtonDisplayEnum.kAlwaysDisplayText);
            _onAbout = new ButtonDefinitionSink_OnExecuteEventHandler(OnAbout);
            _about.OnExecute += _onAbout;
            RefreshIcons();

            // Inventor shows a different ribbon for each kind of document, so the button goes on both.
            foreach (string ribbon in new[] { "Part", "Assembly" })
            {
                try { AddPanel(ribbon); }
                catch (Exception ex) { Log("No button on the " + ribbon + " ribbon: " + ex); }
            }
        }

        private void AddPanel(string ribbon)
        {
            RibbonTab tab = _app.UserInterfaceManager.Ribbons[ribbon].RibbonTabs["id_TabTools"];
            RibbonPanel panel;
            try { panel = tab.RibbonPanels["dutchman.export.panel"]; }
            catch (Exception) { panel = null; }
            if (panel == null) panel = tab.RibbonPanels.Add("Dutchman", "dutchman.export.panel", ClientId, "", false);
            _panels.Add(panel);
            panel.CommandControls.AddButton(_button, true, true, "", false);
            panel.CommandControls.AddButton(_about, true, true, "", false);
        }

        private void RefreshIcons()
        {
            SetIcons(_button, false);
            SetIcons(_about, true);
        }

        private void SetIcons(ButtonDefinition button, bool about)
        {
            if (button == null) return;
            try
            {
                using (System.Drawing.Image small = CommandIcon.Draw(16, about, _theme.Dark))
                using (System.Drawing.Image large = CommandIcon.Draw(32, about, _theme.Dark))
                {
                    button.StandardIcon = Icons.ToPicture(small);
                    button.LargeIcon = Icons.ToPicture(large);
                }
            }
            catch (Exception ex) { Log("Could not refresh command icons: " + ex.Message); }
        }

        private void OnAbout(NameValueMap context)
        {
            try
            {
                _updates.Start();
                using (var window = new ReleaseWindow(_updates, null)) window.ShowDialog();
            }
            catch (Exception ex) { Log("About failed: " + ex); }
        }

        private void OnButton(NameValueMap context)
        {
            try
            {
                Document doc = _app.ActiveDocument;
                if (!(doc is PartDocument) && !(doc is AssemblyDocument))
                {
                    MessageBox.Show("Open a part (.ipt) or an assembly (.iam) first.", "Export to SolidCraft");
                    return;
                }
                string baseName = Path.GetFileNameWithoutExtension(doc.FullFileName ?? "");
                if (string.IsNullOrEmpty(baseName)) baseName = doc.DisplayName;
                using (SaveFileDialog dlg = new SaveFileDialog())
                {
                    dlg.Title = "Export to SolidCraft";
                    dlg.Filter = "SolidCraft design (*.sc)|*.sc";
                    dlg.FileName = baseName + ".sc";
                    // An existing file is never replaced: the export takes the next free name.
                    dlg.OverwritePrompt = false;
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    _updates.Start();
                    ExportResult r = ExportService.Export(_app, doc, DesignFiles.FreeScriptPath(dlg.FileName));
                    string msg = r.Emitted ? ExportService.SaveDesign(r.ScriptPath) + "\n\n" : "";
                    msg += "Model: " + r.ModelPath + "\n";
                    if (r.Emitted) msg += "Script: " + r.ScriptPath + "\n";
                    if (r.Validated.HasValue) msg += r.Validated.Value ? "Checked in SolidCraft: the bodies match.\n" : "Checked in SolidCraft: the bodies do NOT match.\n";
                    foreach (string m in r.Messages) msg += "\n" + m;
                    using (var window = new ReleaseWindow(_updates, msg)) window.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                Log("export failed: " + ex);
                MessageBox.Show("The export failed: " + ex.Message, "Export to SolidCraft");
            }
        }

        internal static void Log(string message)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dutchman");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "export-inventor.log"), DateTime.Now.ToString("o") + " " + message + Environment.NewLine);
            }
            catch (Exception) { }
        }
    }

    /// <summary>What other programs (iLogic, VBA, the batch exe) get from AddIn.Automation: export a part without any dialog.</summary>
    [ComVisible(true)]
    [Guid("5c4a3f0e-2b6f-4d63-9d0b-0f6a4f9a1e11")]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public sealed class Automation
    {
        private readonly StandardAddInServer _server;

        internal Automation(StandardAddInServer server) { _server = server; }

        public Automation() { }

        /// <summary>Export the given part's model to modelPath. Returns "" on success, else a sentence.</summary>
        public string ExportModel(PartDocument part, string scriptPath)
        {
            try
            {
                ExportService.ExportModel(_server.App, (Document)part, scriptPath);
                return "";
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
