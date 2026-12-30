using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using MyTurn.Api.Data;

namespace MyTurn.Api.Ask;

public sealed record NoteMatch(string Title, string Text, double Similarity);

/// <summary>Finds the clinic note that is closest in meaning to a question. It never writes an answer of its own.</summary>
public sealed class ClinicSearch(MyTurnDb db, Embedder embedder, IConfiguration config)
{
    /// <summary>Below this, we say "please ask reception". See evidence/question-score.md for how it was chosen.</summary>
    public double MinimumSimilarity { get; } = config.GetValue("Ask:MinimumSimilarity", 0.32);

    /// <summary>The nearest notes, best first. SQL Server compares the numbers, and the closer of title and text counts.</summary>
    public async Task<List<NoteMatch>> NearestAsync(float[] question, int count, CancellationToken ct = default)
    {
        var vector = new SqlVector<float>(question);
        return await db.Notes
            .Where(n => n.TextEmbedding != null)
            .Select(n => new
            {
                n.Title,
                n.Text,
                Distance = Math.Min(
                    EF.Functions.VectorDistance("cosine", n.TitleEmbedding!.Value, vector),
                    EF.Functions.VectorDistance("cosine", n.TextEmbedding!.Value, vector)),
            })
            .OrderBy(n => n.Distance)
            .Take(count)
            .Select(n => new NoteMatch(n.Title, n.Text, 1 - n.Distance))
            .ToListAsync(ct);
    }

    public async Task<NoteMatch?> AnswerAsync(string question, CancellationToken ct = default) =>
        (await NearestAsync(embedder.Embed(question), 1, ct)).FirstOrDefault(m => m.Similarity >= MinimumSimilarity);

    public void Index(ClinicNote note)
    {
        note.TitleEmbedding = Numbers(note.Title);
        note.TextEmbedding = Numbers($"{note.Title}. {note.Text}");

        SqlVector<float>? Numbers(string text) => embedder.IsReady ? new SqlVector<float>(embedder.Embed(text)) : null;
    }

    /// <summary>
    /// What a RAG system would send to a large language model next. MyTurn stops here and shows the note itself.
    /// The prompt is real, and nothing sends it.
    /// </summary>
    public string RagPrompt(string question, IEnumerable<NoteMatch> matches)
    {
        var notes = matches.Where(m => m.Similarity >= MinimumSimilarity).Select((m, i) => $"[{i + 1}] {m.Title}: {m.Text}").ToList();
        return $"""
            You answer patients' questions for a clinic.
            Use only the notes below, and say which note you used, like [1].
            If the notes do not contain the answer, say: "Please ask reception."
            Never give medical advice.

            NOTES
            {(notes.Count > 0 ? string.Join("\n", notes) : "(no note was close enough)")}

            QUESTION
            {question}
            """;
    }
}
