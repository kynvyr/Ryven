namespace Bloxstrap.Utility
{
    internal static class AtomicJson
    {
        // Write and flush a complete file on the same volume before replacing the live one.
        internal static void Write(string path, string contents, string? previous)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            bool exists = File.Exists(path);
            if (exists && File.ReadAllText(path) == contents)
                return;

            string temp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(Encoding.UTF8.GetBytes(contents));
                    stream.Flush(true);
                }

                if (exists)
                {
                    if (previous != null)
                        Directory.CreateDirectory(Path.GetDirectoryName(previous)!);
                    File.Replace(temp, path, previous);
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }
    }
}
