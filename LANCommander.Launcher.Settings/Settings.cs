namespace LANCommander.Launcher.Settings
{
    public class Settings : SDK.Models.Settings
    {
        public int LaunchCount { get; set; } = 0;

        public DatabaseSettings Database { get; set; } = new();
        /// <summary>The games the user marked as favorites.</summary>
        public List<Guid> Favorites { get; set; } = [];

        public FilterSettings Filter { get; set; } = new();
        public NotificationSettings Notifications { get; set; } = new();
        public PluginSettings Plugins { get; set; } = new();
        public WindowSettings Window { get; set; } = new();
    }
}
