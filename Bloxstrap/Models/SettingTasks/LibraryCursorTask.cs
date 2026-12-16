namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// Applies a downloaded library cursor (normal or shift lock) to the mods folder when settings are saved; state is the library id
    /// </summary>
    public class LibraryCursorTask : StringBaseTask
    {
        private readonly CursorKind _kind;

        public LibraryCursorTask(CursorKind kind) : base("ModPreset", kind.TaskName)
        {
            _kind = kind;
            OriginalState = RyvenLibrary.GetAppliedCursorId(kind) ?? "";
        }

        private bool _reapply;

        public override bool Changed => base.Changed || _reapply;

        /// <summary>
        /// The cached files changed under the same id (a new custom import), so copy them again on Save
        /// </summary>
        public void Reapply()
        {
            _reapply = true;
            App.PendingSettingTasks[Name] = this;
        }

        public override void Execute()
        {
            if (!String.IsNullOrEmpty(NewState))
            {
                string dir = RyvenLibrary.CursorDirectory(_kind, NewState);

                foreach (string fileName in _kind.FileNames)
                {
                    string target = _kind.ModPath(fileName);

                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    Filesystem.AssertReadOnly(target);
                    File.Copy(Path.Combine(dir, fileName), target, true);
                }
            }
            else if (RyvenLibrary.GetAppliedCursorId(_kind) is not null)
            {
                // only remove the cursor if it's ours, so a Mods page preset isn't wiped
                foreach (string fileName in _kind.FileNames)
                {
                    string target = _kind.ModPath(fileName);

                    if (File.Exists(target))
                    {
                        Filesystem.AssertReadOnly(target);
                        File.Delete(target);
                    }
                }
            }

            OriginalState = NewState;
            _reapply = false;
        }
    }
}
