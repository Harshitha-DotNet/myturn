using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.Tokenizers;
using MyTurn.Api.Data;

namespace MyTurn.Api.Ask;

/// <summary>A piece of a word and its row number in the model's word list.</summary>
public sealed record WordPiece(int Id, string Text);

/// <summary>
/// Turns text into 384 numbers that stand for its meaning. It runs a small trained language model
/// (all-MiniLM-L6-v2) inside this program: no key, no cost, and no question leaves the clinic.
/// </summary>
public sealed class Embedder : IDisposable
{
    private const int LongestText = 256; // the model was trained on texts of up to this many pieces

    private readonly BertTokenizer? _tokenizer;
    private readonly InferenceSession? _model;

    public Embedder(IConfiguration config, IHostEnvironment host, ILogger<Embedder> log)
    {
        var folder = Path.GetFullPath(config["Ask:ModelFolder"] ?? "models", host.ContentRootPath);
        var (model, words) = (Path.Combine(folder, "model.onnx"), Path.Combine(folder, "vocab.txt"));
        if (!File.Exists(model) || !File.Exists(words))
        {
            log.LogWarning("No model in {Folder}. Questions are switched off and the queue works as usual.", folder);
            return;
        }
        _tokenizer = BertTokenizer.Create(words);
        _model = new InferenceSession(model);
    }

    public bool IsReady => _model is not null;

    /// <summary>Step 1: cut the text into pieces the model knows. [CLS] and [SEP] mark the start and the end.</summary>
    public IReadOnlyList<WordPiece> Cut(string text) =>
        [.. _tokenizer!.EncodeToIds(text, LongestText, out _, out _).Select(id => new WordPiece(id, _tokenizer.Decode([id], skipSpecialTokens: false)))];

    /// <summary>Steps 2 to 4: let the model read the pieces together, average the result, make its length 1.</summary>
    public float[] Embed(string text)
    {
        var ids = _tokenizer!.EncodeToIds(text, LongestText, out _, out _).Select(id => (long)id).ToArray();
        long[] shape = [1, ids.Length];
        using var pieces = OrtValue.CreateTensorValueFromMemory(ids, shape);
        using var isText = OrtValue.CreateTensorValueFromMemory(Enumerable.Repeat(1L, ids.Length).ToArray(), shape);
        using var sentence = OrtValue.CreateTensorValueFromMemory(new long[ids.Length], shape);

        using var run = new RunOptions();
        using var output = _model!.Run(run,
            new Dictionary<string, OrtValue> { ["input_ids"] = pieces, ["attention_mask"] = isText, ["token_type_ids"] = sentence },
            [_model.OutputNames[0]]);

        // The model answers with 384 numbers for every piece. Their average stands for the whole text.
        var perPiece = output[0].GetTensorDataAsSpan<float>();
        var result = new float[ClinicNote.Dimensions];
        for (var i = 0; i < perPiece.Length; i++) result[i % result.Length] += perPiece[i];

        // With length 1, comparing two texts is one multiplication per number.
        var length = MathF.Sqrt(result.Sum(x => x * x));
        for (var i = 0; i < result.Length; i++) result[i] /= length;
        return result;
    }

    public void Dispose() => _model?.Dispose();
}
