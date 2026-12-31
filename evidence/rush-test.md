# Rush test

Two copies of the server, one real SQL Server.

| Measure | Value |
|---|---|
| People joining at the same moment | 200 |
| Join requests (every phone sent its request twice) | 400 |
| Tokens given | 200 |
| **Repeated or skipped numbers** | **0** |
| Time for all 400 requests | 6.7 seconds |
| "Call next" presses, 20 at the same moment, 10 times | 200 |
| People called | 10 |
| Presses told "number … has been called" | 190 |
| **People skipped** | **0** |

Written by `A_rush_gives_every_person_one_number_and_calls_one_person_at_a_time`.
