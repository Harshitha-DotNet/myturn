# 2. Lock the queue's row

**Decision.** Every change starts with `SELECT … WITH (UPDLOCK)` on the queue's row, in [QueueStore](../../src/MyTurn.Api/Data/QueueStore.cs). Changes to one queue happen one after another.

**Why.** Almost every action moves several people at once, so row-by-row checks would be easy to get wrong. Only reception calls people, but patients' phones join, leave and come back at the same moment, and they change the same line.

**What it costs.** Each change loads the day's tickets, and changes wait for each other. In the rush test 400 requests took 7 to 9 seconds, roughly 20 ms each. That is plenty for a clinic and far too slow for selling concert tickets.
