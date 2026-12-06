using System;
using System.Collections.Generic;
using System.IO;

internal static class BuildPayload
{
    private static void Main(string[] args)
    {
        string original = args[0];
        string installed = args[1];
        string output = args[2];
        Directory.CreateDirectory(output);
        string[] changed = { "globalgamemanagers", "resources.assets", "sharedassets2.assets",
            "sharedassets3.assets", "sharedassets4.assets", "sharedassets5.assets",
            "Managed/Assembly-CSharp.dll", "Managed/Unity.TextMeshPro.dll" };
        string[] added = { "Managed/JuiceChinese.dll", "Chinese/interface.tsv", "Chinese/voice-captions.tsv",
            "Chinese/OFL-NotoSansSC.txt", "Chinese/OFL-ZCOOLKuaiLe.txt", "Chinese/OFL-Fusion-Pixel.txt" };
        var manifest = new List<string>();
        foreach (string name in changed)
        {
            string id = manifest.Count.ToString("00");
            string source = Path.Combine(original, name);
            string target = Path.Combine(installed, name);
            byte[] stock = File.ReadAllBytes(source);
            byte[] chinese = File.ReadAllBytes(target);
            File.WriteAllBytes(Path.Combine(output, id + ".install"), Delta.Create(stock, chinese));
            File.WriteAllBytes(Path.Combine(output, id + ".restore"), Delta.Create(chinese, stock));
            manifest.Add(string.Join("\t", "Juice Galaxy_Data/" + name, Payload.Hash(source), Payload.Hash(target), id));
        }
        var extra = new List<string>(added);
        string licenseDirectory = Path.Combine(installed, "Chinese/Fusion-Pixel-Licenses");
        foreach (string license in Directory.GetFiles(licenseDirectory, "*.txt", SearchOption.AllDirectories))
            extra.Add(license.Substring(installed.Length + 1).Replace('\\', '/'));
        foreach (string name in extra)
        {
            string id = manifest.Count.ToString("00");
            string target = Path.Combine(installed, name);
            File.Copy(target, Path.Combine(output, id + ".new"), true);
            manifest.Add(string.Join("\t", "Juice Galaxy_Data/" + name, "-", Payload.Hash(target), id));
        }
        File.WriteAllLines(Path.Combine(output, "manifest.tsv"), manifest);
    }
}
