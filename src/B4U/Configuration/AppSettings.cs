using System.IO;
using System.Linq;

namespace B4U.Configuration
{
    public class AppSettings
    {
        public string? LogsFolder { get; private set; }
        
        /// <summary>
        /// Helix Swarm integration settings
        /// </summary>
        public SwarmSettings? SwarmSettings { get; set; }

        /// <summary>
        /// The path of the active log file. Used for log file opening button.
        /// </summary>
        public string? LogFilePath
        {
            get
            {
                if (string.IsNullOrEmpty(this.LogsFolder)) { return null; }

                // Grab the last modified txt file in the logs directory
                return new DirectoryInfo(this.LogsFolder).GetFiles()
                    .Where(f => f.Extension == ".txt")
                    ?.OrderByDescending(f => f.LastWriteTime)
                    .FirstOrDefault()
                    ?.FullName;
            }
        }

        public AppSettings(string? logFolder)
        {
            LogsFolder = logFolder;
        }
    }
    
    /// <summary>
    /// Configuration for Helix Swarm integration
    /// </summary>
    public class SwarmSettings
    {
        /// <summary>
        /// The base URL of the Swarm server (e.g., https://swarm.company.com)
        /// </summary>
        public string? ServerUrl { get; set; }
        
        /// <summary>
        /// Username for Swarm authentication (usually same as P4 username)
        /// </summary>
        public string? Username { get; set; }
        
        /// <summary>
        /// Explicit Swarm authentication ticket override.
        /// When set, B4U prefers this value over the default ticket found in the local P4 ticket file.
        /// Use a host-unlocked ticket from <c>p4 login -ap</c> when Swarm rejects the normal login ticket.
        /// </summary>
        public string? Ticket { get; set; }
        
        /// <summary>
        /// Whether to automatically fetch review status for pending changes
        /// </summary>
        public bool AutoFetchReviewStatus { get; set; } = true;
        
        /// <summary>
        /// Cache duration for review status in seconds
        /// </summary>
        public int CacheDurationSeconds { get; set; } = 120;
    }
}
