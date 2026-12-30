# 4. A small model inside the app, and no LLM

**Decision.** all-MiniLM-L6-v2 runs inside the API with ONNX Runtime. It turns text into 384 numbers. SQL Server's vector type compares them. The patient sees the clinic's note, word for word.

**Why.** It costs nothing, needs no key, and no patient's question leaves the clinic. Showing the note itself means nothing can be made up. Fifteen notes do not need a separate vector database or a vector index: comparing all of them is exact and fast.

**What it costs.** The answer does not adapt to the question, and two notes are never combined. An LLM could do both, and would need a budget, a privacy decision and a check that it stays with the notes. The *How it works* page shows the prompt it would get.
