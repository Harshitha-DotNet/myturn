# MyTurn

Wait for the doctor anywhere, and watch your turn live on your phone. A patient scans the QR code in the clinic, gets a number, and comes back when the page says so. Nothing to install and no password.

In the clinic, the doctor presses *Finished*, the front desk sees that the room is free, and reception calls the next person.

.NET 10, SQL Server 2025, SignalR, Angular 22, a small AI model that runs inside the app, .NET Aspire, Docker.

| The patient's phone | The desk |
|---|---|
| <img src="docs/images/ticket.png" width="260" alt="Number 17, nine people before you, about 55 to 90 minutes" /> | <img src="docs/images/desk.png" width="620" alt="Reception sees that room 2 is free and can call number 8" /> |

## What has been measured

| Question | Result | Evidence |
|---|---|---|
| Do 200 people joining at once get 200 different numbers? | Yes, with every request sent twice and two servers. None repeated, none skipped | [rush-test.md](evidence/rush-test.md) |
| "Call next" is sent 20 times at once. How many people are called? | One, each time | [rush-test.md](evidence/rush-test.md) |
| Is the waiting time honest? | 80% of 90,000 real waits were inside the range shown, on invented clinic days | [wait-estimate.md](evidence/wait-estimate.md) |
| Does a question find the right clinic note? | 17 of 18, and 9 of 10 questions without an answer went to reception | [question-score.md](evidence/question-score.md) |

## Run it

You need Docker with about 4 GB of memory. No accounts and no keys.

```bash
docker compose up --build
```

Open http://localhost:8080. The first start takes a few minutes, because it downloads SQL Server and the 80 MB model.

**A five-minute tour**

1. Choose *Staff login*, then *Asha, reception*, and log in. The demo clinic already has people waiting.
2. Under *Today's code*, open the waiting room screen and the patient page. Put them next to the desk.
3. Join as a patient. Ask "Is there a chemist here?". The clinic's note says "pharmacy", and it is still found.
4. In a private window, log in as that room's doctor and press *Finished*. The desk says the room is free. Press *Call* there, and watch the phone and the screen.
5. When your number is called, press *Did not come* on the desk, then *I'm here* on the phone.
6. Open http://localhost:8080/how-it-works to see how the question was understood.

`docker compose down -v` removes everything, including the data.

**With a real phone** on the same Wi-Fi: set `LISTEN=0.0.0.0:8080` in a `.env` file, start again, and open the desk through your computer's address, for example `http://192.168.1.20:8080`. The QR code then holds that address.

## How it fits together

```mermaid
flowchart LR
  Phone[Patient's phone] -->|join, I'm here, ask| Api
  Screen[Waiting room screen] <-.->|SignalR: the new board| Api
  Phone <-.->|SignalR: the new board| Api
  Doctor[Doctor] -->|finished| Api
  Desk[Reception] <-->|sees the free room, calls next| Api
  Api[ASP.NET Core] -->|one change at a time per queue| Sql[(SQL Server<br/>queues, notes, vectors)]
  Api --- Model[Small embedding model<br/>inside the API]
```

## Where to look first

- **[docs/HANDBOOK.md](docs/HANDBOOK.md) explains the whole project step by step.**
- [QueueDay.cs](src/MyTurn.Core/QueueDay.cs): every rule about the queue, with no framework in it.
- [QueueStore.cs](src/MyTurn.Api/Data/QueueStore.cs): why two phones never get the same number.
- [live-board.ts](web/src/app/core/live-board.ts): how a phone catches up after losing its signal.
- [Embedder.cs](src/MyTurn.Api/Ask/Embedder.cs) and [ClinicSearch.cs](src/MyTurn.Api/Ask/ClinicSearch.cs): from a sentence to the right note.
- [docs/adr](docs/adr): six decisions, and what each one costs.

## Work on it

You need the .NET 10 SDK, Node 24 and Docker.

```bash
cd web && npm ci && cd ..
dotnet run --project src/MyTurn.AppHost     # starts everything, and prints the dashboard's address
```

The app is then at http://localhost:4200, and the Aspire dashboard shows the logs of every part.

```bash
dotnet test --project tests/MyTurn.UnitTests          # about 2 seconds
dotnet run --project src/MyTurn.Api --no-launch-profile -- get-model   # once, before the next line
dotnet test --project tests/MyTurn.IntegrationTests   # about 30 seconds, needs Docker
cd web && npm run lint && npm test
cd web && npm run e2e                                  # needs a fresh docker compose up
```

## Known limits

- **A phone hears nothing when its page is closed.** Real use would add SMS, WhatsApp or push messages.
- Someone can press "I'm here" without being in the clinic. Reception would mark them again.
- Live messages reach only the phones connected to the same server. Several servers would need a SignalR backplane. The queue itself is already safe with several.
- Questions work in English. The model is weak in Hindi and Telugu.
- MyTurn finds and shows the clinic's own notes. It has no large language model, so it is the *retrieval* half of RAG, not all of it.
- The clinic, its people and the measured days are invented. No real patient data was used.
- The passwords in `docker-compose.yml` are for a demo on your own computer, and a real clinic needs HTTPS.

## Licence

[MIT](LICENSE). The embedding model is [all-MiniLM-L6-v2](https://huggingface.co/sentence-transformers/all-MiniLM-L6-v2), under Apache 2.0.
