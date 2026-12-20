using System;
using System.IO;

internal static class Tests
{
    static void Check(bool result, string name)
    {
        if (!result) throw new Exception("Failed: " + name);
        Console.WriteLine("PASS " + name);
    }

    static void Main()
    {
        int actions = 0;
        Action record = () => actions++;
        Policy.Request(() => false, () => { throw new Exception("Unexpected prompt"); }, record);
        Check(actions == 0, "blocked before confirmation");
        Policy.Request(() => true, () => false, record);
        Check(actions == 0, "decline leaves files alone");
        bool valid = true;
        Policy.Request(() => valid, () => { valid = false; return true; }, record);
        Check(actions == 0, "eligibility rechecked after confirmation");
        Policy.Request(() => true, () => true, record);
        Check(actions == 1, "one approval authorizes one action");

        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N"));
        string modules = Path.Combine(root, "node_modules");
        string manifest = Path.Combine(root, "package.json");
        Directory.CreateDirectory(modules);
        try
        {
            Check(!Policy.Local(@"\\server\share"), "reject network paths");
            Check(!Policy.Local(Path.Combine(root, "..", "other")), "reject traversal");
            Check(!Policy.Eligible(modules, "Node", new[]{root}), "require manifest");
            File.WriteAllText(manifest, "{}");
            Check(!Policy.Eligible(modules, "Node", new string[0]), "read-only default");
            Check(!Policy.Eligible(modules, "Node", new[]{root.Substring(0, root.Length - 1)}), "root boundary");
            Check(!Policy.Eligible(modules, "Rust", new[]{root}), "match directory kind");
            Check(Policy.Eligible(modules, "Node", new[]{root}), "explicit project root");
            AnalysisTests.Run(root);
            FeatureTests.Run(Path.Combine(Path.GetTempPath(), "StorageWatchFeatureTests-" + Guid.NewGuid().ToString("N")));
            V3Tests.Run(Path.Combine(Path.GetTempPath(), "StorageWatchV3Tests-" + Guid.NewGuid().ToString("N")));
            Rc2Tests.Run(Path.Combine(Path.GetTempPath(), "StorageWatchRc2Tests-" + Guid.NewGuid().ToString("N")));
            using (Scan.output = new StreamWriter(new MemoryStream()))
            {
                long latest;
                Check(Scan.walk(root, 0, false, out latest) == 2 && latest > 0, "scan fixture bytes and time");
                Scan.output.Flush();
                Scan.output.BaseStream.Position = 0;
                Check(new StreamReader(Scan.output.BaseStream).ReadToEnd().Contains("Node\t0\t"), "recognize dependencies");
            }
        }
        finally
        {
            File.Delete(manifest);
            Directory.Delete(modules);
            Directory.Delete(root);
        }
    }
}

