using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Bloxstrap
{
    internal class StaticContent
    {
        public const string WebsiteBase = $"https://github.com/{App.ProjectRepository}";

        // shortcut: help/wiki links still use Corestrap's docs, which match this code; swap when Ryven has its own
        public const string UpstreamDocsBase = "https://corestrap.app";

        // TODO: replace with Ryven's own Roblox group
        public const string RobloxGroupURL = "https://www.roblox.com/communities/32380007/Corestrap";

        public const string DiscordURL = "https://discord.gg/raJBnFbeqf";

        public const string DownloadURL = $"{WebsiteBase}/releases/latest";

        public const string HelpURL = "https://soaxlabs.xyz/docs/";

        public const string NewsfeedURL = $"{WebsiteBase}/releases.atom";

        public const string NewsURL = $"{WebsiteBase}/releases";
    }
}

