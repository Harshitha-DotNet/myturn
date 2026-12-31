# MyTurn: design handbook

This handbook takes you from "I have never seen this code" to "I can explain every decision in it". It has six sittings of about an hour. Each one tells you what to read, what to notice and what to break.

**How to use it.** Read the code first, then the explanation. Do every *Break it* exercise: change one line, watch a test fail, and put the line back with `git checkout .`. You will remember what you broke.

New to all of this? Read "MyTurn explained for a 10-year-old" first.

## The story

Lakshmi has a cough and goes to the clinic. Twenty people are already there. Nobody can say how long it will take, so she sits in a full room for two hours and is afraid to go to the toilet in case her name is called.

With MyTurn she scans a QR code and gets number 17. Her phone says "9 people before you, about 55 to 90 minutes". She goes for tea. When two people are left, the page says "Please come back now".

Five ordinary problems shaped the code:

| What goes wrong | What the code does |
|---|---|
| Many phones join in the same second, and two people get the same number | One change at a time per queue |
| Someone is called while the doctor is still busy | The doctor frees the room, and only then can reception call |
| The phone loses its signal in the lift | It asks for the whole board again, and old news is ignored |
| "10 minutes each" is a promise that is never true | A range, worked out from today's real visits |
| "Where do I get my medicines?" is asked 50 times a day | The clinic's own note is found by meaning |

## Before you start

Get it running with the [README](../README.md) and do the five-minute tour. Then open `MyTurn.slnx` in Visual Studio, Rider or VS Code, and check that `dotnet test --project tests/MyTurn.UnitTests` passes.

## The map

```
src/
  MyTurn.Core       the rules of a queue. References nothing.
  MyTurn.Api        the web server
    Data/           database, the one place that changes a queue, demo data
    Live/           the board, and SignalR
    Ask/            the model, and the search for the right note
    Endpoints/      the addresses that phones and staff call
  MyTurn.AppHost    starts everything for development (.NET Aspire)
web/                the Angular app
tests/              unit tests, and tests with a real SQL Server
evidence/           results that the tests wrote
docs/adr/           why each big decision was made
```

```mermaid
flowchart LR
  Phone[Patient's phone] -->|join, I'm here, ask| Api
  Doctor[Doctor] -->|finished| Api
  Desk[Reception] -->|call next, urgent| Api
  Api[ASP.NET Core] -->|one change at a time per queue| Sql[(SQL Server)]
  Api -.->|SignalR: the new board| Phone
  Api -.->|SignalR: the room is free| Desk
  Api -.->|SignalR: the new board| Screen[Waiting room screen]
  Api --- Model[Small embedding model]
```

A ticket moves through these states, and only through these:

```mermaid
stateDiagram-v2
  [*] --> Waiting: joins
  Waiting --> Called: reception calls
  Called --> Done: doctor finishes
  Called --> Missed: did not come
  Missed --> Waiting: I'm here
  Waiting --> Left: leaves
  Missed --> Left: leaves
  Done --> [*]
```

Copy this drawing by hand once. Most of the code protects one of its arrows.

## Sitting 1: use it and watch behind the screen

Do the tour with three windows next to each other: the desk, the waiting room screen and a patient. Then open the browser's developer tools on the patient page and look at *Network*, *WS* (WebSocket). Log in as Dr. Meera in a private window and press *Finished*, then press *Call* on Asha's desk. Each time one message arrives: the whole board.

Look at the message carefully. It has numbers and waiting times. It has no names, and it does not say who is urgent, because everyone in the clinic receives it.

**Check yourself.** Write down every step between "the doctor presses Finished" and "Lakshmi's phone changes". Correct your list after Sitting 4.

## Sitting 2: the rules

**Read:** [QueueDay.cs](../src/MyTurn.Core/QueueDay.cs), [Ticket.cs](../src/MyTurn.Core/Ticket.cs), [WaitEstimate.cs](../src/MyTurn.Core/WaitEstimate.cs), then [QueueRulesTests.cs](../tests/MyTurn.UnitTests/QueueRulesTests.cs).

**Notice:**

1. `QueueDay` is the only class that can change a ticket. The setters are `internal` or `private`, so the web project cannot skip a rule. An object that protects its own rules is called an **aggregate**.
2. The methods return a `Problem` instead of throwing. "The room is not free yet" is a normal answer. Exceptions are for things that should never happen.
3. `now` is a parameter. The rules never look at the clock, so a test can say "it is nine o'clock".
4. `Join` with the same `requestId` returns the same ticket. A phone that lost the answer can safely ask again. This is **idempotency**.
5. `MakeUrgent` refuses an empty reason, and the reason is saved in the history.

**The waiting time.** It is an average and a spread, the kind of maths taught at school.

- The last 12 real visits give an average. The doctor's usual pace counts as three more visits, so one strange first visit does not decide everything.
- Nine people before you means nine averages added together, plus the rest of the current visit and any delay.
- The range is built so that about 8 in 10 real waits fall inside. On 2,000 invented days it was [80%](../evidence/wait-estimate.md).
- The range gets wider the further back you are. That is honest, because the future is less certain.

**Break it:**

- In `CallNext`, delete the first line, which checks `Current`. `Nobody_is_called_while_the_doctor_is_busy` fails.
- Change `ReturnAfter` from 2 to 1. `Someone_who_missed_their_turn_comes_back_after_two_people` fails.

**Check yourself.** Why does someone who missed their turn go behind two people, and not to the very front? *(The next person has been told to come and may be at the door. Two is a compromise, and it is one constant if the clinic disagrees.)*

## Sitting 3: from "Finished" to "Call 8"

This is the heart of the project. Take your time.

**What happens in the clinic.** The doctor finishes with number 7. Asha at the front desk sees that the room is free, and she calls number 8. Two people, two jobs, and each button has one owner:

| Button | Who has it |
|---|---|
| *Finished* | Only that room's doctor |
| *Call 8*, *Did not come*, *Urgent*, *Remove* | Only reception |
| *Running late?* | Both, because either may hear about it first |

```mermaid
sequenceDiagram
  participant D as Doctor
  participant S as Server
  participant A as Asha's desk
  participant P as Phones
  D->>S: Finished with 7
  S-->>A: the new board: room 2 is free
  A->>S: Call next
  S-->>P: the new board: 8 is in the room
```

**Read:** the buttons in [desk.ts](../web/src/app/pages/desk.ts), [StaffEndpoints.cs](../src/MyTurn.Api/Endpoints/StaffEndpoints.cs), then [QueueStore.cs](../src/MyTurn.Api/Data/QueueStore.cs) line by line.

**Three guards:**

1. **The owner.** `/finish` needs the doctor's role and `/next` needs reception's. Hiding a button is not security, because anyone can send a request without the page. The server decides.
2. **The free room.** `CallNext` refuses while someone is in the room. So a double press, a slow connection that sends twice, or a second receptionist cannot skip a patient.
3. **The lock.** `SELECT … WITH (UPDLOCK)` on the queue's row. Changes to one queue happen one after another. This is **pessimistic locking**.

**If only Asha calls, why is there still a lock?** Because of the patients. Their phones change the same line: they join, leave and press *I'm here*, many at the same moment, while Asha is calling. Without the lock, two phones read "the last number is 16" together, and both try to become 17.

**Notice:**

1. Each doctor's queue has its own row. Two doctors never wait for each other.
2. The board is sent only after `CommitAsync`. A phone must never show something that is then undone.
3. `db.ChangeTracker.Clear()` is at the top, because SQL Server may ask for a retry, and the second attempt must start clean.
4. `(QueueDayId, Number)` has a unique index. If the code is wrong one day, the database still refuses a repeated number.
5. Every doctor's button at the top of Asha's desk listens to its own queue. She sees that room 5 is free while she looks at room 2.

**Break it.** In `QueueStore`, delete ` WITH (UPDLOCK, ROWLOCK)` and run:

```bash
dotnet test --project tests/MyTurn.IntegrationTests -- --filter-class "*QueueTests"
```

`A_rush_gives_every_person_one_number_and_calls_one_person_at_a_time` fails.

**Check yourself.** Would a C# `lock` statement do the same? *(Only while there is one server. The test runs two, as a load balancer would. The database is the one place both can see.)*

## Sitting 4: phones that are always right

**Read:** [Board.cs](../src/MyTurn.Api/Live/Board.cs), then [live-board.ts](../web/src/app/core/live-board.ts) and [ticket.ts](../web/src/app/pages/ticket.ts).

**SignalR** keeps a connection open between the phone and the server, so the server can speak first. Without it, every phone would have to ask "is it my turn?" again and again.

**Put your finger on each thing that can go wrong:**

| What happens | What makes it right again |
|---|---|
| The phone is offline for five minutes | After reconnecting it calls `Watch` and gets the whole board |
| Two messages arrive in the wrong order | Each board has a `version`, and an older one is ignored |
| A change happens while the phone is connecting | It joins the group first and reads the board second, so nothing falls in between |
| A message is simply lost | Every 30 seconds the phone also asks |
| The server saves a change and then crashes before sending it | The same 30-second check |

**Notice:** the server sends the *whole* board, not "number 7 left". A phone that missed "number 7 left" would be wrong forever. A phone that missed a whole board is right after the next one.

**Signals.** `status` in `ticket.ts` is a `computed` signal. It is worked out from the board and is never set by hand. That is why the page cannot show "waiting" and "your turn" at the same time.

**Break it.** In `take()` in `live-board.ts`, delete the line with `shown.version > board.version`, then run `npm test` in `web`. `ignores news that is older than what it shows` fails.

**Check yourself.** Why does the board not include names, although the waiting room screen could show them? *(It is public. Anyone with the QR code receives it.)*

## Sitting 5: how a computer finds the right note

Open [How it works](http://localhost:8080/how-it-works) while you read. Every picture on that page is made from the real numbers.

**The problem.** The clinic's note says "pharmacy". The patient writes "chemist". A normal search looks for the same letters and finds nothing.

**Read:** [Embedder.cs](../src/MyTurn.Api/Ask/Embedder.cs), [ClinicSearch.cs](../src/MyTurn.Api/Ask/ClinicSearch.cs), [HealthWords.cs](../src/MyTurn.Api/Ask/HealthWords.cs), and `/ask` in [PatientEndpoints.cs](../src/MyTurn.Api/Endpoints/PatientEndpoints.cs).

**The four steps:**

1. **Tokens.** The text is cut into pieces from a list of about 30,000. "Where" is piece 2073. A rare word becomes several pieces.
2. **Embedding.** A small trained model reads the pieces together and answers with 384 numbers. It learned from a very large number of sentence pairs that belong together, so sentences with a similar meaning get similar numbers. Nobody wrote a rule that says "chemist means pharmacy".
3. **Vector search.** Each note already has its own 384 numbers in SQL Server. `VECTOR_DISTANCE` measures how closely two lists point in the same direction. This is **cosine similarity**: 1 is the same direction, 0 is unrelated.
4. **A minimum.** If the best note is below 0.32, we say "please ask reception". Not knowing is a good answer.

**What we learned by measuring.** At first each note had one list of numbers, for its whole text. On the 24 practice questions the best note was the right one for 15 of 16, but some right answers scored very low. "I am thirsty" reached only 0.26, so a minimum of 0.32 would have thrown it away. A long note mixes several facts, and that blurs its meaning. Then the title got its own list, and the closer of the two counts. "I am thirsty" rose to 0.47. With a minimum of 0.32, all 16 are now right, and 2 of the 8 questions that no note answers still slip through. Deciding what gets its own list of numbers is called **chunking**, and it often matters more than the model.

The score that counts uses [28 other questions](../evidence/question-score.md), which nobody looked at while choosing: 17 of 18 right, and 9 of 10 correctly sent to reception. Read the two mistakes. "Which bus goes to the airport?" found *Toilets*. Similar numbers are a clue, not understanding.

**Health questions never reach the search.** "I feel dizzy" goes to a person because of a plain list of words. Safety must not depend on a similarity of 0.31 or 0.33.

### From here to RAG and LLMs

RAG means **retrieval-augmented generation**: first find the right text, then let a large language model write an answer from it.

| Step | In MyTurn |
|---|---|
| Cut the documents into parts and turn each into numbers | Real |
| Turn the question into numbers | Real |
| Find the nearest parts | Real |
| Put the question and those parts into a prompt | Real, and shown on the page |
| A large language model writes the answer | **Not here.** The patient sees the note itself |

**What is a large language model, then?** It starts the same way: tokens, then lists of numbers. The big difference is the last step. Our model answers with one list of numbers for the whole text. A large language model answers with "how likely is each possible next token?", picks one, adds it to the text and starts again, until the answer is complete. That is why it writes so well, and also why it can write something false in a confident voice: it was trained to continue text, not to check facts. RAG helps because the true text is right there in the prompt.

**How would you add it?** Write one class that sends `RagPrompt` to a model, for example through `Microsoft.Extensions.AI`. Keep the minimum and the health rule in front of it. Check that the answer names a note that was really in the prompt, and fall back to showing the note. Then measure again with the same questions.

**Break it:**

- Set `MinimumSimilarity` to `0.0` in `appsettings.json`. `Questions_find_the_right_note_or_go_to_reception` fails, because now it always guesses.
- Let `HealthWords.In` return `false`. `Health_questions_go_to_a_person` fails.

```bash
dotnet test --project tests/MyTurn.IntegrationTests -- --filter-class "*AskTests"
```

**Check yourself.** Somebody changes a note's text. What else must change? *(Its numbers. `SaveAsync` in `StaffEndpoints.cs` calls `Index` every time. Forgetting that is a classic mistake: the search would still answer to the old meaning.)*

## Sitting 6: privacy, login, tests and delivery

**Read:** [LoginEndpoints.cs](../src/MyTurn.Api/Endpoints/LoginEndpoints.cs), [Program.cs](../src/MyTurn.Api/Program.cs), [NightlyTidy.cs](../src/MyTurn.Api/NightlyTidy.cs), [ReportEndpoint.cs](../src/MyTurn.Api/Endpoints/ReportEndpoint.cs).

- **Patients have no account.** A random id in the link is the key to one ticket. It has 122 random bits, so guessing is hopeless.
- **Staff have a cookie** that scripts cannot read (`HttpOnly`) and that other websites cannot make the browser send (`SameSite=Strict`). The Angular app and the API share one address, so a token in the browser's storage is not needed.
- **A role is not enough.** "Is a doctor" is a role. "Is *this* queue's doctor" depends on the data, so `MayRun` is checked again inside the locked change.
- **A wrong email takes as long as a wrong password.** Otherwise the difference would tell an attacker which emails exist.
- **Rate limits** count per address. A whole clinic may share one Wi-Fi address, so the limit for joining is generous and the limit for login is strict.
- **Names are erased the next day.** The report only needs numbers. Data you do not have cannot leak.

**The tests:**

| Kind | What it proves |
|---|---|
| Unit tests, 2 seconds | Every rule, and the honesty of the waiting time |
| Integration tests, 30 seconds | A real SQL Server and two servers: the rush, SignalR, login, erasing names, questions |
| One browser test | A whole visit with a phone, a desk, a doctor and the waiting room screen |

**Why a real SQL Server in the tests?** The locks and the vector search are the interesting parts. A pretend database has neither, so its tests would pass and prove nothing.

**One command each.** `docker compose up` runs the finished app. Aspire (`MyTurn.AppHost`) starts everything for development and shows the logs in one place. GitHub Actions runs all the tests on every push.

## Interview practice

### The two-minute answer to "tell me about a project"

> MyTurn lets clinic patients wait anywhere and watch their turn live on their phone. They scan a QR code, get a number, and the page tells them when to come back. There is nothing to install.
>
> The flow is the one you see in a real clinic. The doctor presses "Finished", reception sees that the room is free, and reception calls the next person. The hard part is that many phones change the same line at once. So I lock the queue's row in SQL Server, and changes happen one at a time. A test has 200 people joining together on two servers, and no number is repeated or skipped.
>
> It is .NET 10, Angular and SignalR. There is also a small AI model inside the app that finds the right clinic note for a question, even when the words are different. That is the retrieval half of RAG.

Then stop, and let them choose the direction.

### Questions to expect

Say your answer aloud before you open mine.

<details><summary><b>Why can't the doctor call the next patient directly?</b></summary>

In most clinics reception does that, because reception sees who is really there. Giving each button one owner also keeps responsibility clear. The cost is that the line waits if the doctor forgets to press "Finished". A clinic without a front desk would need a doctor who can do both, and that is one permission to change.

</details>

<details><summary><b>Why a lock here, and not a row version?</b></summary>

A row version is best when conflicts are rare. In a queue almost every action changes the same few rows, and joining happens in bursts. With versions, 200 people joining together would mean many failed attempts and retries. With a lock they wait a few milliseconds each.

</details>

<details><summary><b>What happens with 10,000 people in one queue?</b></summary>

It would be too slow. Each change loads the day's tickets, and changes wait for each other, about 20 ms each. For a clinic that is fine. For a concert I would hand out numbers with one atomic update, keep only the waiting tickets in memory, and send each phone just its own position.

</details>

<details><summary><b>You have two servers. Does SignalR still work?</b></summary>

The queue stays correct, because the lock is in the database, and a test proves it. The live message only reaches phones on the same server. The others catch up within 30 seconds by asking. For real use I would add a backplane, for example Redis or Azure SignalR.

</details>

<details><summary><b>Is this RAG?</b></summary>

It is the retrieval part: chunking, embeddings, vector search and a minimum score. I build the prompt and show it, and I do not send it to a language model. For 15 clinic notes, showing the note itself is safer, because nothing can be made up. If answers had to combine several notes, I would add the generation step and measure it with the same questions.

</details>

<details><summary><b>How does the model know that "chemist" means "pharmacy"?</b></summary>

Nobody told it. During training it saw a huge number of sentence pairs that belong together, and it was adjusted until such pairs got similar numbers. Both words appear in similar sentences, so they ended up close to each other.

</details>

<details><summary><b>Why not call a big AI service?</b></summary>

It would cost money, need a key, and send patients' questions to another company. The small model runs inside the app, is free, and is good enough: 17 of 18 on questions I had not used for tuning.

</details>

<details><summary><b>How did you choose 0.32?</b></summary>

With 24 practice questions. A higher minimum sends more answerable questions to reception, and a lower one shows more wrong notes. Then I scored it on 28 different questions. If I had tuned and scored with the same questions, the result would only prove that I tuned well.

</details>

<details><summary><b>How accurate is the waiting time?</b></summary>

About 80% of real waits fell inside the range, which is what it is designed for. That was measured on invented days, so in a real clinic I would record the estimate and the real wait and check again. A single number would look more precise and be wrong more often.

</details>

<details><summary><b>Why is there no AI in the waiting time?</b></summary>

An average and a spread are easy to explain, need no training data and react to today. I would try machine learning only if it beat this on real data.

</details>

<details><summary><b>Why not microservices?</b></summary>

One clinic, one team, one database. Splitting it would turn a simple transaction into a distributed one. The rules are already in their own project, and the question feature depends on nothing else, so it could move out first.

</details>

<details><summary><b>What would you do next?</b></summary>

Messages when the page is closed, because that is what patients would miss most. Then Hindi and Telugu, with a multilingual model and the same question score to compare. Then a second server with a backplane.

</details>

<details><summary><b>What went wrong while you built it?</b></summary>

The first version of the search gave each note one list of numbers, and many right matches scored too low to trust. Measuring showed it, and giving the title its own numbers lifted them. *(Tell this one only after you have read Sitting 5 and the score file, so you can answer the next question.)*

</details>

## Resume lines

Use these under *Projects*. Every number comes from a file in [evidence](../evidence).

- Built MyTurn, a live clinic queue where patients track their turn on their phone, with .NET 10, ASP.NET Core, SignalR, Angular 22 and SQL Server.
- Designed concurrency-safe queue handling with row locks and idempotent requests, proved by a test with 400 simultaneous requests on two servers: no repeated or skipped number.
- Added semantic search with a local embedding model (ONNX) and SQL Server vectors, matching 17 of 18 unseen questions to the right clinic note.
- Automated unit, integration (Testcontainers) and browser (Playwright) tests in GitHub Actions, with a one-command start through Docker Compose and .NET Aspire.

You will be asked how each number was measured. Open the evidence file and practise the answer. If you change the code, run the tests again and use the new numbers.

## Make it yours

An interviewer can tell when someone has only read a project. Do at least two of these yourself:

1. **Easy:** let reception choose how many people someone waits behind after a missed turn. *Start in `QueueDay.ReturnAfter`.*
2. **Easy:** add five clinic notes and ten questions of your own, and run the score again.
3. **Medium:** show the average wait on the waiting room screen.
4. **Medium:** say the number aloud on the waiting room screen, with the browser's speech feature.
5. **Hard:** add the last step of RAG behind a setting, and compare the scores.

## Words to know

| Word | In one sentence |
|---|---|
| Aggregate | An object that protects its own rules, here `QueueDay` |
| Idempotent | Doing it twice has the same effect as doing it once |
| Race condition | The result depends on who is faster by a millisecond |
| Pessimistic lock | "Wait outside until I am finished" |
| WebSocket and SignalR | An open line, so the server can speak first |
| Token (AI) | A piece of text with a number |
| Embedding | A list of numbers that stands for a meaning |
| Cosine similarity | How closely two lists of numbers point the same way |
| Chunking | Deciding which piece of text gets its own numbers |
| RAG | Find the right text, then let a language model write from it |
| LLM | A large model that writes by predicting the next token |
