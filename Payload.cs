using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

internal sealed class Payload
{
    internal string Path;
    internal string Stock;
    internal string Chinese;
    internal string Id;
    internal string Previous;

    internal static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var file = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
    }

    internal static List<Payload> ReadManifest(string path)
    {
        var manifest = new List<Payload>();
        foreach (string line in File.ReadAllLines(path))
        {
            string[] fields = line.Split('\t');
            if ((fields.Length != 4 && fields.Length != 5) || !fields[0].StartsWith("Juice Galaxy_Data/", StringComparison.Ordinal)
                || fields[0].Split('/').Any(part => part == "." || part == ".." || part.Length == 0)
                || fields[0].IndexOfAny(new[] { ':', '\\' }) >= 0
                || fields[3] != manifest.Count.ToString("00"))
                throw new InvalidDataException("补丁清单损坏。");
            manifest.Add(new Payload { Path = fields[0], Stock = fields[1], Chinese = fields[2], Id = fields[3],
                Previous = fields.Length == 5 ? fields[4] : null });
        }
        if (manifest.Count == 0) throw new InvalidDataException("补丁清单为空。");
        return manifest;
    }
}
