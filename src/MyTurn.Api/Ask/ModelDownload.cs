using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace MyTurn.Api.Ask;

/// <summary>
/// Downloads the embedding model once. It is 80 MB, too big for a git repository. The copy comes from the
/// open source project Chroma, and the fingerprint below makes sure that it is exactly the expected file.
/// </summary>
public static class ModelDownload
{
    private const string Address = "https://chroma-onnx-models.s3.amazonaws.com/all-MiniLM-L6-v2/onnx.tar.gz";
    private const string Fingerprint = "913D7300CEAE3B2DBC2C50D1DE4BAACAB4BE7B9380491C27FAB7418616A16EC3";

    public static async Task RunAsync(string folder)
    {
        if (File.Exists(Path.Combine(folder, "model.onnx")) && File.Exists(Path.Combine(folder, "vocab.txt"))) return;
        Console.WriteLine($"Downloading the embedding model (80 MB) to {folder}");

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        var packed = await http.GetByteArrayAsync(Address);
        if (Convert.ToHexString(SHA256.HashData(packed)) != Fingerprint)
            throw new InvalidDataException("The downloaded model is not the expected file. Nothing was saved.");

        Directory.CreateDirectory(folder);
        await using var tar = new TarReader(new GZipStream(new MemoryStream(packed), CompressionMode.Decompress));
        while (await tar.GetNextEntryAsync() is { } entry)
        {
            // Only these two files, and only under these names, whatever the archive says.
            if (Path.GetFileName(entry.Name) is "model.onnx" or "vocab.txt")
                await entry.ExtractToFileAsync(Path.Combine(folder, Path.GetFileName(entry.Name)), overwrite: true);
        }
    }
}
