namespace Dutchman.Export
{
    public static class AddinInfo
    {
        // Release packaging stamps the tag into the source before compiling or shipping it.
        public const string Version = "0.1.0-preview.3";
        public const string ProjectPage = "https://github.com/dutchman-cad/dutchman-export-inventor";
        public const string Credits = "Dutchman contributors; based on the Dutchman Fusion exporter.\r\nSail and hull: the Apache-2.0 Dutchman app mark.";
        public const string Privacy = "When enabled, the add-in asks GitHub for the newest release at most once a day using one request bearing the add-in's fixed name; GitHub receives the connection's IP address but no design data, file, user, or computer names.";
    }
}
