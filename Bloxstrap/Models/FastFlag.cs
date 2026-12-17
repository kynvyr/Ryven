namespace Bloxstrap.Models
{
    public class FastFlag : UI.ViewModels.NotifyPropertyChangedViewModel
    {
        private string _name = "";
        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged(nameof(Name));
                OnPropertyChanged(nameof(IsAllowed));
                OnPropertyChanged(nameof(Status));
            }
        }
        public string Value { get; set; } = null!;

        public bool IsAllowed => FastFlagManager.AllowedFlags.Contains(Name);

        public string Status => IsAllowed ? "Player" : "Unlisted";
    }
}
