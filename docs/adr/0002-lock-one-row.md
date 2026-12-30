# 2. Lock the queue's row

**Decision.** Every change starts with `SELECT … WITH (UPDLOCK)` on the queue's row, in [QueueStore](../../src/MyTurn.Api/Data/QueueStore.cs). Changes to one queue happen one after another. Staff also send who they believe is in the room, and the change is refused if that is out of date.

**Why.** Almost every action moves several people at once, so row-by-row checks would be easy to get wrong. The lock solves "at the same moment". The number that staff send solves "my screen was old". Both are needed.

**What it costs.** Each change loads the day's tickets, and changes wait for each other. In the rush test 400 requests took about 8 seconds, roughly 20 ms each. That is plenty for a clinic and far too slow for selling concert tickets.
