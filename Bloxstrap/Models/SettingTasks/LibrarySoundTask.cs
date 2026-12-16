namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// Applies a downloaded library sound pack to the mods folder when settings are saved; state is the library id
    /// </summary>
    public class LibrarySoundTask : StringBaseTask
    {
        public LibrarySoundTask() : base("ModPreset", "LibrarySound")
        {
            OriginalState = RyvenLibrary.GetAppliedSoundId() ?? "";
        }

        public override void Execute()
        {
            // take out the old pack first; only its own files, so other sound mods are kept
            if (!String.IsNullOrEmpty(OriginalState) && Directory.Exists(RyvenLibrary.SoundDirectory(OriginalState)))
            {
                foreach (string cached in Directory.GetFiles(RyvenLibrary.SoundDirectory(OriginalState)))
                {
                    string target = RyvenLibrary.ModSoundPath(Path.GetFileName(cached));

                    if (File.Exists(target) && MD5Hash.FromFile(target) == MD5Hash.FromFile(cached))
                    {
                        Filesystem.AssertReadOnly(target);
                        File.Delete(target);
                    }
                }
            }

            if (!String.IsNullOrEmpty(NewState))
            {
                foreach (string cached in Directory.GetFiles(RyvenLibrary.SoundDirectory(NewState)))
                {
                    string target = RyvenLibrary.ModSoundPath(Path.GetFileName(cached));

                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    Filesystem.AssertReadOnly(target);
                    File.Copy(cached, target, true);
                }
            }

            OriginalState = NewState;
        }
    }
}
