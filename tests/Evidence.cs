namespace MyTurn.Tests;

/// <summary>Tests that measure something write their result to the evidence folder, when EVIDENCE_DIR is set.</summary>
internal static class Evidence
{
    public static void Write(string file, string text)
    {
        if (Environment.GetEnvironmentVariable("EVIDENCE_DIR") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, file), text.ReplaceLineEndings("\n"));
    }
}
