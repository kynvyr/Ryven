namespace Bloxstrap.Models.Persistable
{
    public class DistributionState
    {
        public string VersionGuid { get; set; } = string.Empty;

        public string? PreviousPlayerVersion { get; set; }
        public bool UsingPreviousPlayer { get; set; }

        public bool CanRestore(string? target) => !UsingPreviousPlayer && target == PreviousPlayerVersion &&
            target != VersionGuid && IsPlayerVersion(target);

        public static bool IsPlayerVersion(string? value) =>
            value != null && Regex.IsMatch(value, @"\Aversion-[0-9a-f]{16}\z");

        public void RecordPlayerChange(string next, bool rollback)
        {
            if (rollback)
            {
                PreviousPlayerVersion = null;
                UsingPreviousPlayer = true;
            }
            else
            {
                if (VersionGuid != next && IsPlayerVersion(VersionGuid))
                    PreviousPlayerVersion = VersionGuid;
                UsingPreviousPlayer = false;
            }
        }

        public Dictionary<string, string> PackageHashes { get; set; } = new();

        public int Size { get; set; }

        public List<string> ModManifest { get; set; } = new();
    }
}
