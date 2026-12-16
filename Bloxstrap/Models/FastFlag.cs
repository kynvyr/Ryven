namespace Bloxstrap.Models
{
    public class FastFlag
    {
        // public bool Enabled { get; set; }
        public string Name { get; set; } = null!;
        public string Value { get; set; } = null!;

        public bool IsAllowed => FastFlagManager.AllowedFlags.Contains(Name);

        public string Status => IsAllowed ? "Allowed" : "Ignored by Roblox";
    }
}
