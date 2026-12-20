using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

// Keep the same files open from verification through child exit. On Windows,
// FileShare.Read allows the CLI to read them but denies writes and deletion.
internal sealed class PackLease : IDisposable
{
    readonly string folder;
    readonly string[] names;
    readonly Dictionary<string, FileStream> files = new Dictionary<string, FileStream>();

    internal PackLease(string folder, string[] names)
    {
        this.folder = folder;
        this.names = names;
        CheckLayout();
        try
        {
            foreach (string name in names)
                files.Add(name, File.Open(Path.Combine(folder, name), FileMode.Open, FileAccess.Read, FileShare.Read));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void CheckLayout()
    {
        if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Use a local model folder without links.");
        string[] entries = Directory.GetFileSystemEntries(folder);
        if (entries.Length != names.Length || entries.Any(path =>
            !names.Contains(Path.GetFileName(path), StringComparer.Ordinal) ||
            (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0))
            throw new InvalidDataException("Unexpected model pack contents. Reinstall in an empty directory.");
    }

    internal string FileDigest(string name)
    {
        return FileDigest(name, CancellationToken.None);
    }

    internal string FileDigest(string name, CancellationToken token)
    {
        var file = files[name];
        file.Position = 0;
        using (var hash = new SHA256Cng())
        {
            byte[] bytes = new byte[256*1024];
            int read;
            while ((read = file.Read(bytes,0,bytes.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                hash.TransformBlock(bytes,0,read,null,0);
            }
            hash.TransformFinalBlock(bytes,0,0);
            return BitConverter.ToString(hash.Hash).Replace("-", "");
        }
    }

    public void Dispose()
    {
        foreach (var file in files.Values) file.Dispose();
        files.Clear();
    }
}
